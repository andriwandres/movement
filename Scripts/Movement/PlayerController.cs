using Godot;
using Movement.Core;

namespace Movement.Player;

/// <summary>
/// First-person controller with Source-style ground and air movement,
/// allowing strafe jumping and bunny hopping (docs/strafe-jumping-spec.md).
///
/// Units are metres. Source units convert at 1 m ≈ 39.37 u; the defaults
/// mirror CS:S values (250 u/s run speed, 30 u/s air wish cap, 800 u/s² gravity).
/// </summary>
public partial class PlayerController : CharacterBody3D
{
	public const float UnitsPerMeter = 39.37f;

	/// <summary>Ground wish-speed cap. 250 u/s.</summary>
	[ExportGroup("Ground")]
	[Export] public float MaxGroundSpeed = 6.35f;
	[Export] public float GroundAccel = 5.5f;
	[Export] public float GroundFriction = 5.2f;
	/// <summary>Below this speed friction acts as if moving at this speed. 80 u/s.</summary>
	[Export] public float StopSpeed = 2.03f;

	[ExportGroup("Air")]
	[Export] public float AirAccel = 12f;
	/// <summary>Cap for the projected speed in air: the key strafe-jump knob. 30 u/s.</summary>
	[Export] public float AirWishCap = 0.762f;
	/// <summary>800 u/s².</summary>
	[Export] public float Gravity = 20.32f;

	/// <summary>Vertical speed on jump. 301.99 u/s (≈ 57 u jump height).</summary>
	[ExportGroup("Jumping")]
	[Export] public float JumpSpeed = 7.67f;
	/// <summary>Holding jump re-jumps on the landing tick.</summary>
	[Export] public bool AutoHop = false;
	/// <summary>A jump press is remembered this long, so it can land on the landing tick.</summary>
	[Export] public float JumpBufferTime = 0.1f;
	/// <summary>If &gt; 0, horizontal speed is clamped to this × MaxGroundSpeed on each jump. 0 = unlimited.</summary>
	[Export] public float BhopSpeedCapFactor = 0f;

	/// <summary>Degrees per mouse pixel, like Source's sensitivity × m_yaw (0.022).</summary>
	[ExportGroup("View")]
	[Export] public float Sensitivity = 2.0f;
	[Export] public float EyeHeight = 1.63f;
	[Export] public Camera3D? Camera;
	[Export] public Label? SpeedLabel;

	private const float MYaw = 0.022f;

	private float _yaw;
	private float _pitch;
	private float _jumpBuffer;

	/// <summary>Horizontal speed in m/s.</summary>
	public float HorizontalSpeed => new Vector2(Velocity.X, Velocity.Z).Length();

	public override void _Ready()
	{
		_yaw = Rotation.Y;
		Rotation = Vector3.Zero; // The body never rotates; yaw only affects wishDir and the camera.

		if (Camera != null)
		{
			// The camera follows the interpolated body position each frame but takes
			// mouse rotation immediately, so it must not be physics-interpolated itself.
			Camera.TopLevel = true;
			Camera.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
		}

		Input.MouseMode = Input.MouseModeEnum.Captured;
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured)
		{
			float degPerPixel = Sensitivity * MYaw;
			_yaw -= Mathf.DegToRad(motion.Relative.X * degPerPixel);
			_pitch -= Mathf.DegToRad(motion.Relative.Y * degPerPixel);
			_pitch = Mathf.Clamp(_pitch, Mathf.DegToRad(-89f), Mathf.DegToRad(89f));
		}
		else if (@event.IsActionPressed("ui_cancel"))
		{
			Input.MouseMode = Input.MouseModeEnum.Visible;
		}
		else if (@event is InputEventMouseButton { Pressed: true } && Input.MouseMode != Input.MouseModeEnum.Captured)
		{
			Input.MouseMode = Input.MouseModeEnum.Captured;
		}

		// Buffer jump presses from events, so scroll-wheel jumps (press and release
		// within one frame) are never missed between physics ticks.
		if (@event.IsActionPressed("jump"))
			_jumpBuffer = JumpBufferTime;
	}

	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;
		Vector3 velocity = Velocity;

		// 1. Wish direction from view yaw only (horizontal plane), spec §4 step 1.
		Vector2 input = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
		var yawBasis = new Basis(Vector3.Up, _yaw);
		Vector3 wish = yawBasis * new Vector3(input.X, 0f, input.Y);
		float wishSpeed = Mathf.Min(wish.Length(), 1f) * MaxGroundSpeed;
		Vector3 wishDir = wish.LengthSquared() > 0f ? wish.Normalized() : Vector3.Zero;

		// Grounded state as of the start of this tick (result of last MoveAndSlide).
		bool grounded = IsOnFloor();

		// 2. Jump first: jumping on the landing tick skips friction entirely (spec §7).
		bool wantJump = _jumpBuffer > 0f || (AutoHop && Input.IsActionPressed("jump"));
		if (grounded && wantJump)
		{
			if (BhopSpeedCapFactor > 0f)
				velocity = MovementMath.ClampHorizontal(velocity, BhopSpeedCapFactor * MaxGroundSpeed);

			velocity.Y = JumpSpeed;
			grounded = false;
			_jumpBuffer = 0f;
		}
		_jumpBuffer = Mathf.Max(_jumpBuffer - dt, 0f);

		if (grounded)
		{
			// 3a. Ground: friction, then accelerate up to MaxGroundSpeed.
			velocity = MovementMath.ApplyFriction(velocity, GroundFriction, StopSpeed, dt);
			velocity = MovementMath.Accelerate(velocity, wishDir, wishSpeed, wishSpeed, GroundAccel, dt);
		}
		else
		{
			// 3b. Air: no friction; projected speed capped at AirWishCap, gain scaled
			// by the uncapped wish speed. Total speed is never clamped.
			float cappedWishSpeed = Mathf.Min(wishSpeed, AirWishCap);
			velocity = MovementMath.Accelerate(velocity, wishDir, cappedWishSpeed, wishSpeed, AirAccel, dt);
			velocity.Y -= Gravity * dt;
		}

		// 4. Move, slide along walls, update grounded state for the next tick.
		Velocity = velocity;
		MoveAndSlide();
	}

	public override void _Process(double delta)
	{
		if (Camera != null)
		{
			Vector3 origin = GetGlobalTransformInterpolated().Origin + Vector3.Up * EyeHeight;
			Camera.GlobalTransform = new Transform3D(Basis.FromEuler(new Vector3(_pitch, _yaw, 0f)), origin);
		}

		if (SpeedLabel != null)
		{
			float speed = HorizontalSpeed;
			SpeedLabel.Text = $"{speed * UnitsPerMeter:0} u/s\n{speed:0.00} m/s";
		}
	}
}
