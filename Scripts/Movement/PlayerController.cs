using Godot;
using Godot.Collections;
using Movement.Core;
using Movement.World;

namespace Movement.Player;

/// <summary>
/// First-person controller with Source-style ground and air movement,
/// allowing strafe jumping and bunny hopping (docs/strafe-jumping-spec.md)
/// Source-style crouching, including crouch jumps (docs/crouching.md),
/// and Source-style ladder climbing (docs/ladders.md).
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

	/// <summary>Hull height while crouched. 36 u.</summary>
	[ExportGroup("Crouch")]
	[Export] public float CrouchHullHeight = 0.91f;
	/// <summary>Eye height while crouched. 28 u.</summary>
	[Export] public float CrouchEyeHeight = 0.71f;
	/// <summary>Ground wish speed is multiplied by this while crouched. Air movement is unaffected.</summary>
	[Export] public float CrouchSpeedFactor = 0.333f;
	/// <summary>Seconds for the view to move between standing and crouched eye height. 0 = instant.</summary>
	[Export] public float CrouchViewTime = 0.15f;
	/// <summary>Collision shape that is resized when crouching. Must hold a BoxShape3D.</summary>
	[Export] public CollisionShape3D? Hull;

	/// <summary>Climb speed along the ladder, and push-off speed when backing away on the floor. 200 u/s.</summary>
	[ExportGroup("Ladder")]
	[Export] public float ClimbSpeed = 5.08f;
	/// <summary>Speed away from the ladder face when jumping off. 270 u/s.</summary>
	[Export] public float LadderJumpSpeed = 6.86f;
	/// <summary>How far ahead a ladder is looked for. 2 u.</summary>
	[Export] public float LadderReach = 0.0508f;
	/// <summary>How far the player drops onto a ladder when walking off the ledge above it. 10 u.</summary>
	[Export] public float LedgeLadderDrop = 0.25f;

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

	/// <summary>Shrinks the stand-up probe so touching floors and walls do not count as blocking.</summary>
	private const float ProbeSkin = 0.01f;

	private BoxShape3D? _standShape;
	private BoxShape3D? _crouchShape;
	private BoxShape3D? _standProbe;
	/// <summary>Eye height above the body origin, at the end of the current and the previous tick.</summary>
	private float _viewOffset;
	private float _prevViewOffset;

	/// <summary>Faces with a steeper normal than this (|y|) are not climbable, e.g. a ladder's top.</summary>
	private const float MaxLadderNormalY = 0.7f;

	/// <summary>Face normal of the ladder being climbed, pointing toward the player.</summary>
	private Vector3 _ladderNormal;
	private readonly KinematicCollision3D _ladderHit = new();

	public bool IsCrouched { get; private set; }
	public bool IsOnLadder { get; private set; }

	private float StandHullHeight => _standShape?.Size.Y ?? 0f;
	/// <summary>How far the feet move when crouching or standing up in the air.</summary>
	private float HullDelta => StandHullHeight - CrouchHullHeight;

	/// <summary>Horizontal speed in m/s.</summary>
	public float HorizontalSpeed => new Vector2(Velocity.X, Velocity.Z).Length();

	public override void _Ready()
	{
		_yaw = Rotation.Y;
		Rotation = Vector3.Zero; // The body never rotates; yaw only affects wishDir and the camera.

		if (Hull?.Shape is BoxShape3D box)
		{
			_standShape = new BoxShape3D { Size = box.Size };
			_crouchShape = new BoxShape3D { Size = new Vector3(box.Size.X, CrouchHullHeight, box.Size.Z) };
			_standProbe = new BoxShape3D { Size = box.Size - Vector3.One * (2f * ProbeSkin) };
			ApplyHull();
		}
		else
		{
			GD.PushWarning($"{Name}: Hull must be a CollisionShape3D with a BoxShape3D; crouching is disabled.");
		}

		_viewOffset = _prevViewOffset = EyeHeight;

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
		_prevViewOffset = _viewOffset;

		// Grounded state as of the start of this tick (result of last MoveAndSlide).
		bool grounded = IsOnFloor();

		// 0. Crouch first, so this tick already moves with the new hull and speed.
		UpdateCrouch(Input.IsActionPressed("crouch"), grounded);
		UpdateViewOffset(dt);

		Vector3 velocity = Velocity;

		// 1. Wish direction from view yaw only (horizontal plane), spec §4 step 1.
		Vector2 input = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
		var yawBasis = new Basis(Vector3.Up, _yaw);
		Vector3 wish = yawBasis * new Vector3(input.X, 0f, input.Y);
		float wishSpeed = Mathf.Min(wish.Length(), 1f) * MaxGroundSpeed;
		Vector3 wishDir = wish.LengthSquared() > 0f ? wish.Normalized() : Vector3.Zero;

		bool wantJump = _jumpBuffer > 0f || (AutoHop && Input.IsActionPressed("jump"));

		// 1b. Ladders replace all other movement: no gravity, no friction.
		if (UpdateLadder(wishDir))
		{
			if (wantJump)
			{
				// Push straight off the face; normal movement resumes next tick.
				velocity = _ladderNormal * LadderJumpSpeed;
				IsOnLadder = false;
				_jumpBuffer = 0f;
			}
			else
			{
				velocity = LadderVelocity(grounded);
			}

			_jumpBuffer = Mathf.Max(_jumpBuffer - dt, 0f);
			Velocity = velocity;
			MoveAndSlide();
			return;
		}

		// 2. Jump first: jumping on the landing tick skips friction entirely (spec §7).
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
			// 3a. Ground: friction, then accelerate up to MaxGroundSpeed (reduced while crouched).
			float groundWishSpeed = IsCrouched ? wishSpeed * CrouchSpeedFactor : wishSpeed;
			velocity = MovementMath.ApplyFriction(velocity, GroundFriction, StopSpeed, dt);
			velocity = MovementMath.Accelerate(velocity, wishDir, groundWishSpeed, groundWishSpeed, GroundAccel, dt);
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

		// 5. Walked (not jumped) off a ledge: grab a ladder leading down from it.
		if (grounded && !IsOnFloor() && Velocity.Y <= 0f)
			TryGrabLadderBelowLedge();
	}

	/// <summary>
	/// Looks for a ladder face within <see cref="LadderReach"/>: straight at the
	/// current ladder while climbing, otherwise in the wish direction, so a ladder is
	/// only grabbed by moving into it. Updates <see cref="IsOnLadder"/> and the face normal.
	/// </summary>
	private bool UpdateLadder(Vector3 wishDir)
	{
		Vector3 probeDir = IsOnLadder ? -_ladderNormal : wishDir;
		IsOnLadder = probeDir != Vector3.Zero
			&& FindLadderFace(GlobalTransform, probeDir * LadderReach, out _ladderNormal);
		return IsOnLadder;
	}

	/// <summary>
	/// Called on the tick the player walked off a ledge. A ladder face that the hull has
	/// just passed, facing the way the player walked, leads down from the ledge: the player
	/// drops <see cref="LedgeLadderDrop"/> onto it and hangs there, so holding forward
	/// (facing away from the ladder) then climbs down.
	/// </summary>
	private void TryGrabLadderBelowLedge()
	{
		Vector3 delta = GetPositionDelta();
		var walked = new Vector3(delta.X, 0f, delta.Z);
		if (walked.LengthSquared() < 1e-8f)
			return;
		Vector3 walkDir = walked.Normalized();

		// Probe from lower down, so the hull meets the ladder's face and not its top edge,
		// and the player ends up clearly overlapping the ladder instead of level with its top.
		Transform3D from = GlobalTransform;
		from.Origin += TestMove(from, Vector3.Down * LedgeLadderDrop, _ladderHit, SafeMargin)
			? _ladderHit.GetTravel()
			: Vector3.Down * LedgeLadderDrop;

		// The face is behind the hull, at most this tick's walk plus the usual reach away.
		Vector3 motion = -walkDir * (walked.Length() + LadderReach);
		if (!FindLadderFace(from, motion, out Vector3 normal) || normal.Dot(walkDir) <= 0f)
			return;

		GlobalPosition = from.Origin + _ladderHit.GetTravel();
		Velocity = Vector3.Zero;
		_ladderNormal = normal;
		IsOnLadder = true;
	}

	private bool FindLadderFace(Transform3D from, Vector3 motion, out Vector3 normal)
	{
		normal = Vector3.Zero;
		// Recovery counts as a hit, so a face the hull already touches is found too.
		if (!TestMove(from, motion, _ladderHit, SafeMargin, recoveryAsCollision: true, maxCollisions: 4))
			return false;

		for (int i = 0; i < _ladderHit.GetCollisionCount(); i++)
		{
			Vector3 n = _ladderHit.GetNormal(i);
			if (_ladderHit.GetCollider(i) is Ladder && Mathf.Abs(n.Y) < MaxLadderNormalY)
			{
				normal = n;
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// Climb velocity from the move keys. Like Source, keys are not normalised and
	/// the view pitch counts: looking up while pressing forward climbs, looking down descends.
	/// </summary>
	private Vector3 LadderVelocity(bool onFloor)
	{
		float forward = Input.GetAxis("move_back", "move_forward") * ClimbSpeed;
		float right = Input.GetAxis("move_left", "move_right") * ClimbSpeed;
		Basis view = Basis.FromEuler(new Vector3(_pitch, _yaw, 0f));
		Vector3 wishVelocity = -view.Z * forward + view.X * right;
		return MovementMath.ClimbVelocity(wishVelocity, _ladderNormal, onFloor, ClimbSpeed);
	}

	/// <summary>
	/// Source-style ducking. On the ground the head comes down; in the air the feet
	/// come up instead, which is what makes crouch jumps reach higher ledges.
	/// Standing up needs room for the standing hull, otherwise the player stays crouched.
	/// </summary>
	private void UpdateCrouch(bool wantCrouch, bool grounded)
	{
		if (_standShape == null)
			return;

		if (wantCrouch && !IsCrouched)
		{
			// The crouched hull lies inside the standing one, so this never needs a collision check.
			SetCrouched(true, grounded ? 0f : HullDelta);
		}
		else if (!wantCrouch && IsCrouched)
		{
			// In the air the feet go back down; the head never rises there, otherwise
			// toggling crouch in mid-air would climb without limit. Near the ground this
			// fails and the player stands up after landing instead.
			float shift = grounded ? 0f : -HullDelta;
			if (StandingHullFits(shift))
				SetCrouched(false, shift);
		}
	}

	private void SetCrouched(bool crouched, float originShift)
	{
		IsCrouched = crouched;
		ApplyHull();

		if (originShift != 0f)
		{
			// Keep the eye where it is in the world; the view offset then eases to its target.
			Position += Vector3.Up * originShift;
			_viewOffset -= originShift;
		}
	}

	private void ApplyHull()
	{
		if (Hull == null || _standShape == null || _crouchShape == null)
			return;

		BoxShape3D shape = IsCrouched ? _crouchShape : _standShape;
		Hull.Shape = shape;
		Hull.Position = new Vector3(0f, shape.Size.Y * 0.5f, 0f);
	}

	/// <summary>Whether the standing hull fits with the origin moved up by <paramref name="originShift"/>.</summary>
	private bool StandingHullFits(float originShift)
	{
		var query = new PhysicsShapeQueryParameters3D
		{
			Shape = _standProbe,
			Transform = new Transform3D(Basis.Identity, GlobalPosition + Vector3.Up * (originShift + StandHullHeight * 0.5f)),
			CollisionMask = CollisionMask,
			Exclude = new Array<Rid> { GetRid() },
		};
		return GetWorld3D().DirectSpaceState.IntersectShape(query, 1).Count == 0;
	}

	private void UpdateViewOffset(float dt)
	{
		float target = IsCrouched ? CrouchEyeHeight : EyeHeight;
		if (CrouchViewTime <= 0f)
		{
			_viewOffset = target;
			return;
		}

		float rate = Mathf.Abs(EyeHeight - CrouchEyeHeight) / CrouchViewTime;
		_viewOffset = Mathf.MoveToward(_viewOffset, target, rate * dt);
	}

	public override void _Process(double delta)
	{
		if (Camera != null)
		{
			// The view offset is a physics-tick value, so it is interpolated the same way as the body.
			float fraction = (float)Engine.GetPhysicsInterpolationFraction();
			float viewOffset = Mathf.Lerp(_prevViewOffset, _viewOffset, fraction);
			Vector3 origin = GetGlobalTransformInterpolated().Origin + Vector3.Up * viewOffset;
			Camera.GlobalTransform = new Transform3D(Basis.FromEuler(new Vector3(_pitch, _yaw, 0f)), origin);
		}

		if (SpeedLabel != null)
		{
			float speed = HorizontalSpeed;
			SpeedLabel.Text = $"{speed * UnitsPerMeter:0} u/s\n{speed:0.00} m/s";
		}
	}
}
