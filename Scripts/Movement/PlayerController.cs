using Godot;
using Godot.Collections;
using Movement.Core;
using Movement.World;

namespace Movement.Player;

/// <summary>
/// First-person controller with Source-style ground and air movement,
/// allowing strafe jumping and bunny hopping (docs/strafe-jumping-spec.md)
/// Source-style crouching, including crouch jumps (docs/crouching.md),
/// Source-style ladder climbing (docs/ladders.md),
/// vaulting over low obstacles (docs/vaulting.md),
/// and grabbing ledges in the air and climbing onto them (docs/ledge-grab.md).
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
	/// <summary>While crawling (<see cref="IsCrawling"/>) the view pitches down this far, so the hands on the floor are seen; the aim is unchanged.</summary>
	[Export(PropertyHint.Range, "0,45,1")] public float CrawlViewDip = 20f;
	/// <summary>Seconds for the crawl view dip to come in and to go again.</summary>
	[Export] public float CrawlDipTime = 0.25f;
	/// <summary>Collision shape that is resized when crouching. Must hold a BoxShape3D.</summary>
	[Export] public CollisionShape3D? Hull;

	/// <summary>Climb speed along the ladder, and push-off speed when backing away on the floor. 100 u/s; Source: 200 u/s, slowed so the hands can keep up.</summary>
	[ExportGroup("Ladder")]
	[Export] public float ClimbSpeed = 2.54f;
	/// <summary>Speed away from the ladder face when jumping off. 270 u/s.</summary>
	[Export] public float LadderJumpSpeed = 6.86f;
	/// <summary>How far ahead a ladder is looked for. 2 u.</summary>
	[Export] public float LadderReach = 0.0508f;
	/// <summary>How far the player drops onto a ladder when walking off the ledge above it. 10 u.</summary>
	[Export] public float LedgeLadderDrop = 0.25f;
	/// <summary>
	/// Share of the forward/back keys' sideways part kept on a ladder. Source: 1, which drifts
	/// the player off the side when the view is a little off-axis. 0 = forward only climbs.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float LadderForwardDrift = 0f;
	/// <summary>Share of the strafe keys' sideways speed kept on a ladder. Source: 1.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float LadderStrafeFactor = 0.5f;

	/// <summary>Lowest obstacle top, above the feet, that can be vaulted. 8 u.</summary>
	[ExportGroup("Vault")]
	[Export] public float MinVaultHeight = 0.2f;
	/// <summary>Highest obstacle top, above the feet, that can be vaulted. 79 u.</summary>
	[Export] public float MaxVaultHeight = 2f;
	/// <summary>Above this obstacle height the push-off's forward speed is reduced, down to <see cref="HighVaultSpeedFactor"/> at <see cref="MaxVaultHeight"/>. 48 u.</summary>
	[Export] public float HighVaultHeight = 1.2f;
	/// <summary>Share of the push-off's forward speed kept when vaulting an obstacle <see cref="MaxVaultHeight"/> high.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float HighVaultSpeedFactor = 0.85f;
	/// <summary>Thickest obstacle that is vaulted over, measured across its edge; thicker ones are vaulted onto. 40 u.</summary>
	[Export] public float MaxVaultDepth = 1.0f;
	/// <summary>Largest horizontal gap between the hull and the obstacle's near face. 59 u.</summary>
	[Export] public float VaultReach = 1.5f;
	/// <summary>Largest angle, in degrees, between the view yaw and the perpendicular to the obstacle's edge.</summary>
	[Export(PropertyHint.Range, "0,89,1")] public float MaxVaultAngle = 30f;
	/// <summary>Upward speed while planting the hands and lifting the feet above the edge; slower when a long lunge onto the edge takes longer. 197 u/s.</summary>
	[Export] public float VaultRiseSpeed = 5f;
	/// <summary>Least upward speed of the push-off; more is used when needed to clear a deep obstacle. 118 u/s.</summary>
	[Export] public float VaultUpSpeed = 3f;
	/// <summary>Forward speed added by the push-off. 50 u/s.</summary>
	[Export] public float VaultSpeedBoost = 1.27f;
	/// <summary>Least forward speed after the push-off. 250 u/s.</summary>
	[Export] public float VaultMinSpeed = 6.35f;
	/// <summary>Gap between the feet and the obstacle's top at the push-off. 2 u.</summary>
	[Export] public float VaultClearance = 0.05f;
	/// <summary>Degrees the view dips while vaulting, to look at the hands on the obstacle. Only the view moves, not the aim.</summary>
	[Export(PropertyHint.Range, "0,45,1")] public float VaultViewDip = 18f;
	/// <summary>Seconds for the view to dip at the start of a vault, and to come back up after it.</summary>
	[Export] public float VaultDipInTime = 0.08f;
	[Export] public float VaultDipOutTime = 0.3f;

	/// <summary>Lowest ledge, above the feet, that can be grabbed in the air. 20 u.</summary>
	[ExportGroup("Ledge")]
	[Export] public float MinLedgeHeight = 0.5f;
	/// <summary>Highest ledge that can be grabbed, above the top of the head: the arms reaching up. 37 u.</summary>
	[Export] public float LedgeReachAboveHead = 0.95f;
	/// <summary>Largest horizontal gap between the hull and the ledge's face. 16 u.</summary>
	[Export] public float LedgeReach = 0.4f;
	/// <summary>Largest angle, in degrees, between the view yaw and the perpendicular to the ledge.</summary>
	[Export(PropertyHint.Range, "0,89,1")] public float MaxLedgeAngle = 45f;
	/// <summary>Seconds for the hands to catch the ledge, while the body stops, closes the gap to the wall and is pulled up to the hang.</summary>
	[Export] public float LedgeCatchTime = 0.2f;
	/// <summary>Height of the ledge above the eye once hanging from it, arms bent: a body lower down is pulled up this far during the catch. 18 u.</summary>
	[Export] public float LedgeHangDepth = 0.45f;
	/// <summary>Average upward speed of the pull-up, until the feet are above the ledge. 138 u/s.</summary>
	[Export] public float LedgePullSpeed = 3.5f;
	/// <summary>Least time the pull-up takes, for low ledges.</summary>
	[Export] public float LedgeMinPullTime = 0.2f;
	/// <summary>Seconds to move across the edge onto the top once the feet are above it.</summary>
	[Export] public float LedgeMantleTime = 0.3f;
	/// <summary>How much the view turns to look at the hands on the ledge while climbing: 0 not at all, 1 fully. The aim is unchanged.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float LedgeViewFollow = 0.85f;
	/// <summary>Seconds for the view to turn toward the hands when grabbing, and back to the aim after climbing.</summary>
	[Export] public float LedgeLookInTime = 0.12f;
	[Export] public float LedgeLookOutTime = 0.3f;

	/// <summary>Upward speed of a backflip. Slightly above a jump, so the flip fits in the air time.</summary>
	[ExportGroup("Flip")]
	[Export] public float BackflipUpSpeed = 8.2f;
	/// <summary>Least speed away from the view direction after a backflip's launch; faster backwards momentum is kept. 0 = standing still lands on the same spot.</summary>
	[Export] public float BackflipBackSpeed = 0f;
	/// <summary>A backflip needs the speed along the view direction to be at most this: standing still, or moving backwards.</summary>
	[Export] public float BackflipMaxForwardSpeed = 0.5f;
	/// <summary>Seconds the view takes to turn a full backwards somersault.</summary>
	[Export] public float BackflipDuration = 0.75f;
	/// <summary>Seconds between pressing flip and the launch, while the hands swing back. Must match <c>FLIP_WINDUP</c> in the hands generator.</summary>
	[Export] public float BackflipWindupTime = 0.35f;
	/// <summary>How far the view sinks during the wind-up, like bending the knees. Only the view moves, not the hull.</summary>
	[Export] public float BackflipDuckDepth = 0.3f;
	/// <summary>Seconds for the view to spring back up after the launch.</summary>
	[Export] public float BackflipDuckRecoverTime = 0.12f;
	/// <summary>Horizontal speed away from the ladder face when backflipping off a ladder; the upward speed is <see cref="BackflipUpSpeed"/>. 157 u/s.</summary>
	[Export] public float LadderBackflipAwaySpeed = 4f;
	/// <summary>Largest angle, in degrees, between the view yaw and the direction into the ladder face at which a ladder backflip is possible.</summary>
	[Export(PropertyHint.Range, "0,89,1")] public float MaxLadderBackflipAngle = 60f;

	/// <summary>Upward speed of a frontflip, done when flipping with forward momentum. The forward momentum is kept.</summary>
	[Export] public float FrontflipUpSpeed = 8.2f;
	/// <summary>Seconds the view takes to turn a full forwards somersault.</summary>
	[Export] public float FrontflipDuration = 0.75f;
	/// <summary>Seconds between pressing flip and the launch of a frontflip; shorter than a backflip's, as the player is already moving. Must match <c>FRONTFLIP_WINDUP</c> in the hands generator.</summary>
	[Export] public float FrontflipWindupTime = 0.2f;

	/// <summary>A side flip needs a sideways speed above this, and above the forward or backward speed.</summary>
	[Export] public float SideflipMinSideSpeed = 0.5f;
	/// <summary>Upward speed of a side flip. The sideways momentum is kept.</summary>
	[Export] public float SideflipUpSpeed = 8.2f;
	/// <summary>Seconds the view takes to roll a full turn sideways.</summary>
	[Export] public float SideflipDuration = 0.75f;
	/// <summary>Seconds between pressing flip and the launch of a side flip. Must match <c>SIDEFLIP_WINDUP</c> in the hands generator.</summary>
	[Export] public float SideflipWindupTime = 0.25f;

	/// <summary>Degrees per mouse pixel, like Source's sensitivity × m_yaw (0.022).</summary>
	[ExportGroup("View")]
	[Export] public float Sensitivity = 2.0f;
	[Export] public float EyeHeight = 1.63f;
	[Export] public Camera3D? Camera;
	[Export] public Label? SpeedLabel;
	/// <summary>
	/// Shown while a jump press would vault (<see cref="CanVault"/>) or grab a ledge (<see cref="CanGrabLedge"/>).
	/// Its text is set from the jump binding.
	/// </summary>
	[Export] public Label? VaultPrompt;

	private const float MYaw = 0.022f;

	private string _vaultPromptText = "";
	private string _grabPromptText = "";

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
	/// <summary>The ladder whose face was found last.</summary>
	private Ladder? _ladder;
	private readonly KinematicCollision3D _ladderHit = new();

	/// <summary>A plant that has not lifted the feet above the edge after this long is given up.</summary>
	private const float MaxVaultRiseTime = 0.5f;
	/// <summary>How far past the far face the hull is aimed to be before the feet sink back to the push-off height.</summary>
	private const float VaultExitMargin = 0.05f;
	/// <summary>How far past a face a probe point is placed, to land inside the obstacle or just below its top.</summary>
	private const float VaultProbeInset = 0.02f;
	/// <summary>How far the hull is lifted off the floor for the obstacle sweep, so the floor is not hit.</summary>
	private const float VaultSweepLift = 0.05f;
	private readonly KinematicCollision3D _vaultHit = new();

	/// <summary>Horizontal unit direction of the vault: perpendicular to the obstacle's edge, away from the player.</summary>
	private Vector3 _vaultDir;
	/// <summary>Upward and forward speed while planting, and forward speed after the push-off.</summary>
	private float _vaultRiseSpeed;
	private float _vaultPlantSpeed;
	private float _vaultLaunchSpeed;
	/// <summary>Origin height at which the feet clear the obstacle's top.</summary>
	private float _vaultLiftY;
	/// <summary>A point on the obstacle's far face; null when vaulting onto a platform.</summary>
	private Vector3? _vaultFarFace;
	private float _vaultTime;
	/// <summary>How far the view has dipped for a vault, 0 to 1; eased when applied.</summary>
	private float _vaultDip;
	/// <summary>Time left in which the view keeps dipping, even if the plant is already over.</summary>
	private float _vaultDipHold;
	/// <summary>Least time the view dips for, from the start of a vault.</summary>
	private const float MinVaultDipTime = 0.12f;
	/// <summary>How far the view has dipped for crawling, 0 to 1; eased when applied.</summary>
	private float _crawlDip;

	/// <summary>The stages of a ledge climb, in order.</summary>
	public enum LedgeStage { Catch, Pull, Mantle }

	/// <summary>Gap between the feet and the ledge's top while moving across it. 2 u.</summary>
	private const float LedgeClearance = 0.05f;
	/// <summary>How far past the near face the back of the hull ends up on the top.</summary>
	private const float LedgeExitMargin = 0.05f;
	/// <summary>After a climb is given up (blocked), no ledge is grabbed for this long.</summary>
	private const float LedgeRegrabDelay = 0.3f;
	/// <summary>The view looks at a point this far onto the top from the edge, between the hands.</summary>
	private const float LedgeLookInset = 0.15f;
	/// <summary>Limits of the view's pitch toward the hands, in degrees, and the least horizontal distance used to aim it.</summary>
	private const float LedgeLookUp = 60f;
	private const float LedgeLookDown = 60f;
	private const float LedgeLookMinDistance = 0.25f;

	/// <summary>Body positions at the start of the climb, at the wall (caught), with the feet above the ledge (pulled) and on the top.</summary>
	private Vector3 _ledgeStart, _ledgeCaught, _ledgePulled, _ledgeOnTop;
	private float _ledgePullTime;
	private float _ledgeTime;
	/// <summary>Eye height above the origin when the ledge was grabbed; it sinks to crouched height during the pull-up.</summary>
	private float _ledgeEyeStart;
	private Vector3 _ledgeDir;
	private Vector3 _ledgeEdge;
	private float _ledgeCooldown;
	/// <summary>How far the view has turned toward the hands, 0 to 1; eased when applied.</summary>
	private float _ledgeLook;
	private readonly KinematicCollision3D _ledgeHit = new();

	/// <summary>A ledge in reach, as found by <see cref="FindLedge"/>.</summary>
	/// <param name="Edge">Point on the top edge of the ledge's face, in front of the player's centre.</param>
	/// <param name="Catch">Move to be against the face, and up to the hang if the body is below it.</param>
	/// <param name="LiftY">Origin height at which the feet clear the top.</param>
	/// <param name="Across">Distance to move across the edge from there to stand on the top.</param>
	private readonly record struct LedgeTarget(Vector3 Dir, Vector3 Edge, Vector3 Catch, float LiftY, float Across);

	/// <summary>The kinds of flip; more (front flips, …) are to follow.</summary>
	public enum FlipKind { Back, Front, Right, Left }

	/// <summary>Same buffering as jump, so a press between two physics ticks is not missed.</summary>
	private float _flipBuffer;
	/// <summary>Seconds into the current flip; only meaningful while <see cref="IsFlipping"/>.</summary>
	private float _flipTime;
	private FlipKind _flipKind;
	/// <summary>Time left until the launch of a flip that is winding up; 0 when none is.</summary>
	private float _windupLeft;
	/// <summary>How far the view has sunk for the wind-up, 0 to 1; eased when applied.</summary>
	private float _flipDuck;
	/// <summary>Horizontal unit direction away from the ladder a backflip left; zero for other flips. Only meaningful while <see cref="IsFlipping"/>.</summary>
	private Vector3 _flipAwayFrom;

	/// <summary>A flip is turning the view. Ends after the flip's duration, or when a ladder is grabbed.</summary>
	public bool IsFlipping { get; private set; }

	/// <summary>A flip has started. <paramref name="windup"/> and <paramref name="duration"/> are how long the wind-up and the turn take, for animations to match.</summary>
	/// <param name="windup">Seconds until the launch: <see cref="WindupTime"/> on the ground, 0 for a flip started in the air.</param>
	[Signal] public delegate void FlipStartedEventHandler(int kind, float windup, float duration);

	public bool IsCrouched { get; private set; }
	/// <summary>Crouched on the ground with no room to stand up: the hands crawl (docs/crouching.md).</summary>
	public bool IsCrawling { get; private set; }
	/// <summary>Yaw of the view, in radians; 0 looks along −Z.</summary>
	public float ViewYaw => _yaw;
	public bool IsOnLadder { get; private set; }
	/// <summary>The ladder being climbed, while <see cref="IsOnLadder"/>.</summary>
	public Ladder? CurrentLadder => IsOnLadder ? _ladder : null;
	/// <summary>Face normal of the ladder being climbed, pointing toward the player.</summary>
	public Vector3 LadderNormal => _ladderNormal;
	/// <summary>Planting the hands on an obstacle, before the push-off.</summary>
	public bool IsVaulting { get; private set; }
	/// <summary>Whether pressing jump now would vault: on the ground, facing a vaultable obstacle.</summary>
	public bool CanVault { get; private set; }

	/// <summary>A vaultable obstacle, as found by <see cref="FindVault"/>.</summary>
	/// <param name="Edge">Point on the top edge of the near face, in front of the player's centre.</param>
	private readonly record struct VaultTarget(Vector3 Dir, float LiftY, Vector3? FarFace, float LungeDistance, Vector3 Edge);

	/// <summary>A vault has started: the hands plant at <paramref name="edge"/> and the body moves along <paramref name="direction"/>.</summary>
	/// <param name="edge">Point on the obstacle's top edge, in front of the player's centre.</param>
	/// <param name="direction">Horizontal unit direction of the vault, across the edge.</param>
	[Signal] public delegate void VaultStartedEventHandler(Vector3 edge, Vector3 direction);

	/// <summary>Climbing up a ledge grabbed in the air (docs/ledge-grab.md).</summary>
	public bool IsLedgeClimbing { get; private set; }
	/// <summary>Whether pressing jump now would grab a ledge: in the air, facing a ledge in reach.</summary>
	public bool CanGrabLedge { get; private set; }
	/// <summary>
	/// How far the ledge climb has got: the stage (<see cref="LedgeStage"/> as a number) plus the share of it done,
	/// so 0 at the grab and 3 standing on the top. Kept after the climb ends; below 3 if it was given up.
	/// </summary>
	public float LedgeProgress { get; private set; }
	/// <summary><see cref="LedgeProgress"/> at the end of the previous physics tick, for interpolating between ticks.</summary>
	public float PreviousLedgeProgress { get; private set; }

	/// <summary>A ledge was grabbed: the hands hold on at <paramref name="edge"/> and the body climbs across it along <paramref name="direction"/>.</summary>
	/// <param name="edge">Point on the ledge's top edge, in front of the player's centre.</param>
	/// <param name="direction">Horizontal unit direction across the edge, away from the player.</param>
	[Signal] public delegate void LedgeGrabbedEventHandler(Vector3 edge, Vector3 direction);

	private float StandHullHeight => _standShape?.Size.Y ?? 0f;
	/// <summary>How far the feet move when crouching or standing up in the air.</summary>
	private float HullDelta => StandHullHeight - CrouchHullHeight;

	/// <summary>Horizontal speed in m/s.</summary>
	public float HorizontalSpeed => new Vector2(Velocity.X, Velocity.Z).Length();

	public override void _Ready()
	{
		_yaw = Rotation.Y;
		Rotation = Vector3.Zero; // The body never rotates; yaw only affects wishDir and the camera.

		// After a respawn, start at the checkpoint set in this level, if any (docs/checkpoints.md).
		if (LevelSelect.TryGetCheckpoint(LevelPath, out LevelSelect.Checkpoint checkpoint))
		{
			GlobalPosition = checkpoint.Position;
			_yaw = checkpoint.Yaw;
			_pitch = checkpoint.Pitch;
			ResetPhysicsInterpolation(); // Appear there, rather than glide over from the level's spawn.
			PlaceCheckpointFlag(checkpoint.Position);
		}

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

			// When the level is reloaded (respawn) or switched, the old camera is freed and the viewport falls
			// back to the main menu's orbit camera, the only one left; take the view back. At the start the menu
			// opens after this and takes it over itself.
			Camera.MakeCurrent();
		}

		string jumpKey = ActionKeyName("jump");
		_vaultPromptText = $"Press [{jumpKey}] to Vault";
		_grabPromptText = $"Press [{jumpKey}] to Grab";
		if (VaultPrompt != null)
		{
			VaultPrompt.Text = _vaultPromptText;
			VaultPrompt.Visible = false;
		}

		Input.MouseMode = Input.MouseModeEnum.Captured;
	}

	/// <summary>Name of the first keyboard key bound to <paramref name="action"/>, on the current keyboard layout.</summary>
	private static string ActionKeyName(string action)
	{
		foreach (InputEvent ev in InputMap.ActionGetEvents(action))
		{
			if (ev is not InputEventKey key)
				continue;

			// The headless display server has no keyboard layout to map physical keys with.
			Key keycode = key.PhysicalKeycode != Key.None && DisplayServer.GetName() != "headless"
				? DisplayServer.KeyboardGetKeycodeFromPhysical(key.PhysicalKeycode)
				: key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
			string name = OS.GetKeycodeString(keycode);
			return name.Length > 0 ? name : key.AsTextPhysicalKeycode();
		}
		return action;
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
		// Escape (ui_cancel) is handled by the main menu (Scripts/UI/MainMenu.cs), which frees the mouse.
		else if (@event is InputEventMouseButton { Pressed: true } && Input.MouseMode != Input.MouseModeEnum.Captured)
		{
			Input.MouseMode = Input.MouseModeEnum.Captured;
		}

		// Buffer jump presses from events, so scroll-wheel jumps (press and release
		// within one frame) are never missed between physics ticks.
		if (@event.IsActionPressed("jump"))
			_jumpBuffer = JumpBufferTime;
		if (@event.IsActionPressed("flip"))
			_flipBuffer = JumpBufferTime;

		if (@event.IsActionPressed("checkpoint"))
			SetCheckpoint();
	}

	/// <summary>Path of the level the player is in, which a checkpoint belongs to.</summary>
	private string LevelPath => (Owner ?? this).SceneFilePath;

	/// <summary>
	/// Makes where the player stands, and where it looks, the respawn point (docs/checkpoints.md). Only on the
	/// floor and where the standing hull fits, so a respawn, which starts standing and still, never starts in a
	/// fall, a ceiling or a vault.
	/// </summary>
	private void SetCheckpoint()
	{
		bool busy = IsVaulting || IsLedgeClimbing || IsOnLadder;
		if (busy || !IsOnFloor() || !StandingHullFits(0f))
			return;

		LevelSelect.SetCheckpoint(new LevelSelect.Checkpoint(LevelPath, GlobalPosition, _yaw, _pitch));
		PlaceCheckpointFlag(GlobalPosition);
	}

	/// <summary>The flag marking the checkpoint, once one is set or respawned at.</summary>
	private CheckpointFlag? _checkpointFlag;

	/// <summary>
	/// Puts the checkpoint flag at <paramref name="position"/>, the player's feet, making it the first time.
	/// It is a child of the level, so the next respawn frees it with the level and the new player makes its own.
	/// </summary>
	private void PlaceCheckpointFlag(Vector3 position)
	{
		if (_checkpointFlag == null || !IsInstanceValid(_checkpointFlag))
		{
			_checkpointFlag = new CheckpointFlag { Player = this };
			// Deferred: in _Ready the level is still adding its children and refuses new ones.
			(Owner ?? this).CallDeferred(Node.MethodName.AddChild, _checkpointFlag);
		}
		_checkpointFlag.Position = position; // Top level, so this is the world position.
	}

	public override void _PhysicsProcess(double delta)
	{
		PhysicsStep((float)delta);

		// Checked after the move, so it holds for where the player now is.
		bool busy = IsVaulting || IsLedgeClimbing || IsOnLadder;
		IsCrawling = IsCrouched && !busy && IsOnFloor() && !StandingHullFits(0f);

		// Whether a jump press on the next tick would vault or grab a ledge, for the HUD prompt.
		bool onFloor = IsOnFloor();
		CanVault = !busy && onFloor && FindVault(out _);
		CanGrabLedge = !busy && !onFloor && _ledgeCooldown <= 0f && FindLedge(out _);
	}

	private void PhysicsStep(float dt)
	{
		_prevViewOffset = _viewOffset;
		PreviousLedgeProgress = LedgeProgress;
		_ledgeCooldown = Mathf.Max(_ledgeCooldown - dt, 0f);

		// Grounded state as of the start of this tick (result of last MoveAndSlide).
		bool grounded = IsOnFloor();

		// 0. Crouch first, so this tick already moves with the new hull and speed.
		//    Not while climbing a ledge: an air crouch would move the feet off the planned path.
		//    The ledge climb also sets the view offset itself.
		if (!IsLedgeClimbing)
		{
			UpdateCrouch(Input.IsActionPressed("crouch"), grounded);
			UpdateViewOffset(dt);
		}

		Vector3 velocity = Velocity;

		// 1. Wish direction from view yaw only (horizontal plane), spec §4 step 1.
		Vector2 input = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
		var yawBasis = new Basis(Vector3.Up, _yaw);
		Vector3 wish = yawBasis * new Vector3(input.X, 0f, input.Y);
		// After a backflip off a ladder, the move keys do not steer back toward it while the flip lasts,
		// so forward held from climbing does not pull the player straight back onto the ladder.
		if (IsFlipping && _flipAwayFrom != Vector3.Zero && !grounded)
			wish = MovementMath.RemoveOpposing(wish, _flipAwayFrom);
		float wishSpeed = Mathf.Min(wish.Length(), 1f) * MaxGroundSpeed;
		Vector3 wishDir = wish.LengthSquared() > 0f ? wish.Normalized() : Vector3.Zero;

		bool wantJump = _jumpBuffer > 0f || (AutoHop && Input.IsActionPressed("jump"));
		bool wantFlip = _flipBuffer > 0f;
		_flipBuffer = Mathf.Max(_flipBuffer - dt, 0f);

		// 1a. A vault or ledge climb in progress replaces all other movement.
		if (IsVaulting)
		{
			_jumpBuffer = Mathf.Max(_jumpBuffer - dt, 0f);
			UpdateVault(dt);
			return;
		}
		if (IsLedgeClimbing)
		{
			_jumpBuffer = 0f; // Presses during the climb are not kept for a jump after it.
			UpdateLedgeClimb(dt);
			return;
		}

		// 1b. Ladders replace all other movement: no gravity, no friction.
		if (UpdateLadder(wishDir))
		{
			IsFlipping = false; // Grabbing a ladder cuts a flip short.
			_windupLeft = 0f;
			if (wantJump)
			{
				// Push straight off the face; normal movement resumes next tick.
				velocity = _ladderNormal * LadderJumpSpeed;
				IsOnLadder = false;
				_jumpBuffer = 0f;
			}
			else if (wantFlip && IsFacingLadder())
			{
				velocity = StartLadderBackflip();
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
		//    Facing a low obstacle turns the jump into a vault over it.
		if (grounded && wantJump && FindVault(out VaultTarget vault))
		{
			_jumpBuffer = 0f;
			StartVault(vault, velocity);
			UpdateVault(dt);
			return;
		}

		// 2'. In the air, a jump press facing a ledge in reach grabs it and climbs up.
		if (!grounded && wantJump && _ledgeCooldown <= 0f && FindLedge(out LedgeTarget ledge))
		{
			_jumpBuffer = 0f;
			StartLedgeClimb(ledge);
			UpdateLedgeClimb(dt);
			return;
		}

		// 2a. A flip from the ground: up and away from the view direction, like a jump.
		if (grounded && wantFlip && !IsFlipping && _windupLeft <= 0f)
		{
			// The momentum picks the flip (ChooseFlip). The hands wind up first;
			// the launch comes when the wind-up is over.
			_flipKind = ChooseFlip(velocity);
			_windupLeft = WindupTime(_flipKind);
			_flipBuffer = 0f;
			EmitSignal(SignalName.FlipStarted, (int)_flipKind, WindupTime(_flipKind), FlipDuration(_flipKind));
		}
		// 2b. A flip in the air, while still rising: no wind-up and no push-off, the view just turns.
		//     Chosen by momentum like on the ground.
		else if (!grounded && wantFlip && !IsFlipping && _windupLeft <= 0f && velocity.Y > 0f)
		{
			_flipKind = ChooseFlip(velocity);
			IsFlipping = true;
			_flipTime = 0f;
			_flipBuffer = 0f;
			_flipAwayFrom = Vector3.Zero;
			EmitSignal(SignalName.FlipStarted, (int)_flipKind, 0f, FlipDuration(_flipKind));
		}
		if (_windupLeft > 0f)
		{
			_windupLeft -= dt;
			if (_windupLeft <= 0f && grounded)
			{
				velocity = StartFlip(velocity);
				grounded = false;
				_jumpBuffer = 0f;
			}
			else if (!grounded)
			{
				_windupLeft = 0f; // Left the ground during the wind-up (walked off a ledge).
			}
		}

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

	/// <summary>Wind-up of a flip started on the ground; also where the launch is in the hands animation.</summary>
	public float WindupTime(FlipKind kind) => kind switch
	{
		FlipKind.Front => FrontflipWindupTime,
		FlipKind.Right or FlipKind.Left => SideflipWindupTime,
		_ => BackflipWindupTime,
	};

	public float FlipDuration(FlipKind kind) => kind switch
	{
		FlipKind.Front => FrontflipDuration,
		FlipKind.Right or FlipKind.Left => SideflipDuration,
		_ => BackflipDuration,
	};

	private float FlipUpSpeed(FlipKind kind) => kind switch
	{
		FlipKind.Front => FrontflipUpSpeed,
		FlipKind.Right or FlipKind.Left => SideflipUpSpeed,
		_ => BackflipUpSpeed,
	};

	/// <summary>
	/// The flip that the horizontal momentum calls for: more sideways than forward or backward → side flip
	/// that way; otherwise forward → front flip; backward or standing still → backflip.
	/// </summary>
	private FlipKind ChooseFlip(Vector3 velocity)
	{
		var yawBasis = new Basis(Vector3.Up, _yaw);
		float forward = velocity.Dot(yawBasis * Vector3.Forward);
		float right = velocity.Dot(yawBasis * Vector3.Right);
		// Mostly sideways (diagonals included) flips that way.
		if (Mathf.Abs(right) > SideflipMinSideSpeed && Mathf.Abs(right) > Mathf.Abs(forward))
			return right > 0f ? FlipKind.Right : FlipKind.Left;
		if (forward > BackflipMaxForwardSpeed)
			return FlipKind.Front;
		return FlipKind.Back;
	}

	/// <summary>
	/// Launches the flip of <see cref="_flipKind"/>: jumps up and keeps the horizontal momentum.
	/// A backflip also backs away from the view direction at least <see cref="BackflipBackSpeed"/>.
	/// Returns the new velocity.
	/// </summary>
	private Vector3 StartFlip(Vector3 velocity)
	{
		if (_flipKind == FlipKind.Back)
		{
			Vector3 back = new Basis(Vector3.Up, _yaw) * Vector3.Back;
			float backSpeed = velocity.Dot(back);
			if (backSpeed < BackflipBackSpeed)
				velocity += back * (BackflipBackSpeed - backSpeed);
		}
		velocity.Y = FlipUpSpeed(_flipKind);

		IsFlipping = true;
		_flipTime = 0f;
		_flipAwayFrom = Vector3.Zero;
		return velocity;
	}

	/// <summary>Whether the view yaw is within <see cref="MaxLadderBackflipAngle"/> of the direction into the ladder face.</summary>
	private bool IsFacingLadder()
	{
		Vector3 into = -new Vector3(_ladderNormal.X, 0f, _ladderNormal.Z).Normalized();
		Vector3 viewDir = new Basis(Vector3.Up, _yaw) * Vector3.Forward;
		return viewDir.Dot(into) >= Mathf.Cos(Mathf.DegToRad(MaxLadderBackflipAngle));
	}

	/// <summary>
	/// Backflip off the ladder being climbed (docs/flips.md): no wind-up, the player lets go and pushes
	/// off the face at <see cref="LadderBackflipAwaySpeed"/>, up at <see cref="BackflipUpSpeed"/>, and the
	/// view turns a backwards somersault. Returns the new velocity.
	/// </summary>
	private Vector3 StartLadderBackflip()
	{
		Vector3 away = new Vector3(_ladderNormal.X, 0f, _ladderNormal.Z).Normalized();
		IsOnLadder = false;
		_flipKind = FlipKind.Back;
		_flipBuffer = 0f;
		_flipAwayFrom = away;
		IsFlipping = true;
		_flipTime = 0f;
		// Like a flip started in the air, the hands start at the launch: they let go of the rungs and thrust up.
		EmitSignal(SignalName.FlipStarted, (int)FlipKind.Back, 0f, BackflipDuration);
		return away * LadderBackflipAwaySpeed + Vector3.Up * BackflipUpSpeed;
	}

	/// <summary>
	/// Advances the flip and returns the view's extra turn in radians, one full turn, eased: pitch for
	/// front and back flips (back: up and over, front: down and over), and roll about the horizontal
	/// view direction for side flips (positive: the head goes right). Only the view turns, not the aim.
	/// </summary>
	private (float Pitch, float Roll) UpdateFlipTurn(float dt)
	{
		if (!IsFlipping)
			return (0f, 0f);

		_flipTime += dt;
		float duration = FlipDuration(_flipKind);
		if (_flipTime >= duration)
		{
			IsFlipping = false;
			return (0f, 0f);
		}

		float turn = Mathf.Tau * Mathf.SmoothStep(0f, 1f, _flipTime / duration);
		return _flipKind switch
		{
			FlipKind.Front => (-turn, 0f),
			FlipKind.Right => (0f, turn),
			FlipKind.Left => (0f, -turn),
			_ => (turn, 0f),
		};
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
			if (_ladderHit.GetCollider(i) is Ladder ladder && Mathf.Abs(n.Y) < MaxLadderNormalY)
			{
				normal = n;
				_ladder = ladder;
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// Climb velocity from the move keys. Like Source, keys are not normalised and
	/// the view pitch counts: looking up while pressing forward climbs, looking down descends.
	/// Unlike Source, sideways movement along the ladder is damped, mostly for the forward keys,
	/// so a slightly turned view does not drift the player off the side.
	/// </summary>
	private Vector3 LadderVelocity(bool onFloor)
	{
		float forward = Input.GetAxis("move_back", "move_forward") * ClimbSpeed;
		float right = Input.GetAxis("move_left", "move_right") * ClimbSpeed;
		Basis view = Basis.FromEuler(new Vector3(_pitch, _yaw, 0f));
		Vector3 wishVelocity =
			MovementMath.ScaleLadderSideways(-view.Z * forward, _ladderNormal, LadderForwardDrift)
			+ MovementMath.ScaleLadderSideways(view.X * right, _ladderNormal, LadderStrafeFactor);
		return MovementMath.ClimbVelocity(wishVelocity, _ladderNormal, onFloor, ClimbSpeed);
	}

	/// <summary>
	/// Finds the obstacle the player would vault over or onto (docs/vaulting.md), if any. Only
	/// the view yaw counts, not where the player looks up or down. The hull, swept along the view
	/// yaw, must meet the obstacle's near face within <see cref="VaultReach"/>, with the view
	/// yaw within <see cref="MaxVaultAngle"/> of perpendicular to it. Its top must lie between
	/// <see cref="MinVaultHeight"/> and <see cref="MaxVaultHeight"/> above the feet. An obstacle
	/// at most <see cref="MaxVaultDepth"/> thick across the edge is vaulted over, a thicker one
	/// (a platform) onto; either way the hull must have room to get onto the edge and then
	/// past the far face, or fully onto the platform.
	/// </summary>
	private bool FindVault(out VaultTarget target)
	{
		target = default;
		if (Hull?.Shape is not BoxShape3D hullBox)
			return false;

		Vector3 viewDir = new Basis(Vector3.Up, _yaw) * Vector3.Forward;
		Vector3 feet = GlobalPosition;
		float minFacing = Mathf.Cos(Mathf.DegToRad(MaxVaultAngle));

		// 1. Sweep the hull, lifted off the floor, along the view yaw. A face up to
		//    MaxVaultAngle off is VaultReach away perpendicularly after VaultReach / cos.
		Transform3D sweepFrom = GlobalTransform;
		sweepFrom.Origin.Y += VaultSweepLift;
		if (!TestMove(sweepFrom, viewDir * (VaultReach / minFacing), _vaultHit, SafeMargin, maxCollisions: 4))
			return false;

		// The contacts are the corners of the touching area, often right on the obstacle's
		// edges where probe rays would graze it; their centre lies well inside the face.
		Vector3 contact = Vector3.Zero;
		Vector3 contactNormal = Vector3.Zero;
		int contacts = _vaultHit.GetCollisionCount();
		for (int i = 0; i < contacts; i++)
		{
			contact += _vaultHit.GetPosition(i);
			contactNormal += _vaultHit.GetNormal(i);
		}
		contact /= contacts;
		contactNormal = contactNormal.Normalized();
		if (Mathf.Abs(contactNormal.Y) >= MaxLadderNormalY)
			return false;

		// 2. The vault goes straight across the face, so the view must meet it head-on.
		Vector3 dir = -new Vector3(contactNormal.X, 0f, contactNormal.Z).Normalized();
		if (viewDir.Dot(dir) < minFacing)
			return false;

		// 3. Its top, found straight down from just above the highest vaultable height (a top
		//    right at it would hold the ray's start). A taller obstacle contains the ray's start,
		//    and rays do not hit shapes from inside.
		Vector3 topProbe = contact + dir * VaultProbeInset;
		topProbe.Y = feet.Y + MaxVaultHeight + VaultProbeInset;
		Vector3 topProbeEnd = new(topProbe.X, feet.Y + MinVaultHeight, topProbe.Z);
		if (!CastRay(topProbe, topProbeEnd, out Vector3 top, out Vector3 topNormal) || topNormal.Y < MaxLadderNormalY
			|| top.Y - feet.Y > MaxVaultHeight + 1e-3f)
			return false;

		// 4. Its near face just below the top edge, within reach of the hull. The ray
		//    starts level with the hull's centre, beside the contact.
		Vector3 edgeProbe = new(contact.X, top.Y - VaultProbeInset, contact.Z);
		Vector3 edgeFrom = edgeProbe - dir * (contact - feet).Dot(dir);
		if (!CastRay(edgeFrom, edgeProbe + dir * VaultProbeInset, out Vector3 nearFace, out Vector3 nearNormal)
			|| Mathf.Abs(nearNormal.Y) >= MaxLadderNormalY)
			return false;

		float extent = MovementMath.BoxExtentAlong(hullBox.Size, dir);
		float gap = Mathf.Max((nearFace - feet).Dot(dir) - extent, 0f);
		if (gap > VaultReach)
			return false;

		// 5. Its far face, found from beyond the thickest vaultable-over depth looking back.
		//    A thicker obstacle contains the ray's start, so nothing is hit: it is a
		//    platform, and the player vaults onto it instead of over it.
		Vector3 beyond = nearFace + dir * (MaxVaultDepth + VaultProbeInset);
		Vector3? farFace = CastRay(beyond, nearFace, out Vector3 farHit, out _) ? farHit : null;

		// 6. Room to lunge diagonally up onto the edge, stopping just short of the face,
		//    then to pass over the top, or to get the whole hull onto a platform.
		float liftY = top.Y + VaultClearance;
		float lungeDistance = Mathf.Max(gap - VaultProbeInset, 0f);
		Vector3 lunge = dir * lungeDistance + Vector3.Up * (liftY - feet.Y);
		if (TestMove(GlobalTransform, lunge))
			return false;
		Transform3D planted = GlobalTransform;
		planted.Origin += lunge;
		float across = farFace is Vector3 far
			? (far - planted.Origin).Dot(dir) + extent + VaultExitMargin
			: 2f * extent + VaultExitMargin;
		if (TestMove(planted, dir * across))
			return false;

		Vector3 edge = feet + dir * (nearFace - feet).Dot(dir);
		edge.Y = top.Y;
		target = new VaultTarget(dir, liftY, farFace, lungeDistance, edge);
		return true;
	}

	private void StartVault(in VaultTarget target, Vector3 velocity)
	{
		// Like a jump, the speed cap (if any) applies to the speed going into the vault.
		float forward = Mathf.Max(velocity.Dot(target.Dir), 0f);
		if (BhopSpeedCapFactor > 0f)
			forward = Mathf.Min(forward, BhopSpeedCapFactor * MaxGroundSpeed);

		// The plant moves diagonally onto the edge: up at VaultRiseSpeed and across at
		// the forward speed (at least run speed), whichever takes longer sets the time,
		// so the feet clear the top just as the hull reaches the face.
		float lift = target.LiftY - GlobalPosition.Y;
		float lungeSpeed = Mathf.Max(forward, MaxGroundSpeed);
		float plantTime = Mathf.Max(lift / VaultRiseSpeed, target.LungeDistance / lungeSpeed);

		IsVaulting = true;
		_windupLeft = 0f;
		_vaultDir = target.Dir;
		_vaultRiseSpeed = lift / plantTime;
		_vaultPlantSpeed = target.LungeDistance / plantTime;
		_vaultLaunchSpeed = Mathf.Max(forward + VaultSpeedBoost, VaultMinSpeed)
			* MovementMath.HighVaultSpeedScale(target.Edge.Y - GlobalPosition.Y, HighVaultHeight, MaxVaultHeight, HighVaultSpeedFactor);
		_vaultLiftY = target.LiftY;
		_vaultFarFace = target.FarFace;
		_vaultTime = 0f;
		_vaultDipHold = MinVaultDipTime;

		EmitSignal(SignalName.VaultStarted, target.Edge, target.Dir);
	}

	/// <summary>
	/// One tick of the plant: move diagonally up onto the edge until the feet clear the
	/// top, sliding up the near face if it is reached early. Then the push-off launches the
	/// player up and forward over the obstacle, and normal air movement takes over.
	/// A blocked or overlong plant ends without a push-off.
	/// </summary>
	private void UpdateVault(float dt)
	{
		_vaultTime += dt;
		float rise = Mathf.Min(_vaultRiseSpeed, (_vaultLiftY - GlobalPosition.Y) / dt);
		if (rise > 0f)
		{
			float startY = GlobalPosition.Y;
			Velocity = _vaultDir * _vaultPlantSpeed + Vector3.Up * rise;
			MoveAndSlide();

			if (GlobalPosition.Y - startY < 0.5f * rise * dt || _vaultTime > MaxVaultRiseTime)
			{
				IsVaulting = false;
				Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
				return;
			}
		}

		if (GlobalPosition.Y >= _vaultLiftY - 1e-4f)
			LaunchVault(dt);
	}

	/// <summary>
	/// The push-off: forward at the launch speed, and up at <see cref="VaultUpSpeed"/>.
	/// Over an obstacle the upward speed is raised if needed, so the hull is past the far
	/// face before the feet sink back to the edge's height; onto a platform it is not.
	/// </summary>
	private void LaunchVault(float dt)
	{
		float up = VaultUpSpeed;
		if (_vaultFarFace is Vector3 farFace)
		{
			// One tick of extra distance, as gravity is applied before each air move.
			float distance = (farFace - GlobalPosition).Dot(_vaultDir) + HullExtent(_vaultDir)
				+ VaultExitMargin + _vaultLaunchSpeed * dt;
			up = MovementMath.VaultLaunchUpSpeed(distance, _vaultLaunchSpeed, Gravity, VaultUpSpeed);
		}
		Velocity = _vaultDir * _vaultLaunchSpeed + Vector3.Up * up;
		IsVaulting = false;
	}

	/// <summary>
	/// Finds a ledge the player can grab in the air and climb onto (docs/ledge-grab.md), if any. Like
	/// <see cref="FindVault"/>, only the view yaw counts. The hull, swept along it, must meet a steep face
	/// within <see cref="LedgeReach"/>, with the view yaw within <see cref="MaxLedgeAngle"/> of perpendicular
	/// to it. Its walkable top must be between <see cref="MinLedgeHeight"/> above the feet and
	/// <see cref="LedgeReachAboveHead"/> above the head. The hull must have room to move against the face,
	/// rise until the feet clear the top, and move across onto it, and the standing hull must fit there.
	/// </summary>
	private bool FindLedge(out LedgeTarget target)
	{
		target = default;
		if (Hull?.Shape is not BoxShape3D hullBox || _standProbe == null)
			return false;

		Vector3 viewDir = new Basis(Vector3.Up, _yaw) * Vector3.Forward;
		Vector3 feet = GlobalPosition;
		float reachY = feet.Y + hullBox.Size.Y + LedgeReachAboveHead;
		float minFacing = Mathf.Cos(Mathf.DegToRad(MaxLedgeAngle));

		// 1. Sweep the hull along the view yaw for the face.
		if (!TestMove(GlobalTransform, viewDir * (LedgeReach / minFacing), _ledgeHit, SafeMargin, maxCollisions: 4))
			return false;

		Vector3 contact = Vector3.Zero;
		Vector3 contactNormal = Vector3.Zero;
		int contacts = _ledgeHit.GetCollisionCount();
		for (int i = 0; i < contacts; i++)
		{
			contact += _ledgeHit.GetPosition(i);
			contactNormal += _ledgeHit.GetNormal(i);
		}
		contact /= contacts;
		contactNormal = contactNormal.Normalized();
		if (Mathf.Abs(contactNormal.Y) >= MaxLadderNormalY)
			return false;

		// 2. Facing the face.
		Vector3 dir = -new Vector3(contactNormal.X, 0f, contactNormal.Z).Normalized();
		if (viewDir.Dot(dir) < minFacing)
			return false;

		// 3. Its top, straight down from just above the highest reach. A face that goes on
		//    above the reach contains the ray's start, so nothing is hit.
		Vector3 topProbe = contact + dir * VaultProbeInset;
		topProbe.Y = reachY + VaultProbeInset;
		Vector3 topProbeEnd = new(topProbe.X, feet.Y + MinLedgeHeight, topProbe.Z);
		if (!CastRay(topProbe, topProbeEnd, out Vector3 top, out Vector3 topNormal) || topNormal.Y < MaxLadderNormalY
			|| top.Y > reachY + 1e-3f)
			return false;

		// 4. Its face just below the top edge, within reach of the hull.
		Vector3 edgeProbe = new(contact.X, top.Y - VaultProbeInset, contact.Z);
		Vector3 edgeFrom = edgeProbe - dir * (contact - feet).Dot(dir);
		if (!CastRay(edgeFrom, edgeProbe + dir * VaultProbeInset, out Vector3 nearFace, out Vector3 nearNormal)
			|| Mathf.Abs(nearNormal.Y) >= MaxLadderNormalY)
			return false;

		float extent = MovementMath.BoxExtentAlong(hullBox.Size, dir);
		float gap = Mathf.Max((nearFace - feet).Dot(dir) - extent, 0f);
		if (gap > LedgeReach)
			return false;

		// 5. Room for the climb: against the face (and up to the hang, if below it), straight up,
		//    then across onto the top.
		float approach = Mathf.Max(gap - VaultProbeInset, 0f);
		float eye = IsCrouched ? CrouchEyeHeight : EyeHeight;
		float hangY = Mathf.Max(feet.Y, top.Y - LedgeHangDepth - eye);
		float liftY = top.Y + LedgeClearance;
		float across = 2f * extent + VaultProbeInset + LedgeExitMargin;
		Transform3D path = GlobalTransform;
		Vector3 catchMove = dir * approach + Vector3.Up * (hangY - feet.Y);
		if (catchMove.LengthSquared() > 1e-8f)
		{
			if (TestMove(path, catchMove))
				return false;
			path.Origin += catchMove;
		}
		Vector3 rise = Vector3.Up * (liftY - hangY);
		if (TestMove(path, rise))
			return false;
		path.Origin += rise;
		if (TestMove(path, dir * across))
			return false;
		path.Origin += dir * across;

		// 6. The climb ends standing on the top: the standing hull must fit there, over the top
		//    (not past a thin wall's far side).
		if (!StandingHullFitsAt(path.Origin)
			|| !CastRay(path.Origin, path.Origin + Vector3.Down * (LedgeClearance + VaultProbeInset), out _, out Vector3 floorNormal)
			|| floorNormal.Y < MaxLadderNormalY)
			return false;

		Vector3 edge = feet + dir * (nearFace - feet).Dot(dir);
		edge.Y = top.Y;
		target = new LedgeTarget(dir, edge, catchMove, liftY, across);
		return true;
	}

	private void StartLedgeClimb(in LedgeTarget target)
	{
		IsLedgeClimbing = true;
		// Grabbing a ledge cuts a flip short, like grabbing a ladder.
		IsFlipping = false;
		_windupLeft = 0f;

		_ledgeDir = target.Dir;
		_ledgeEdge = target.Edge;
		_ledgeStart = GlobalPosition;
		_ledgeCaught = _ledgeStart + target.Catch;
		_ledgePulled = new Vector3(_ledgeCaught.X, target.LiftY, _ledgeCaught.Z);
		_ledgeOnTop = _ledgePulled + target.Dir * target.Across;
		_ledgePullTime = Mathf.Max((target.LiftY - _ledgeCaught.Y) / LedgePullSpeed, LedgeMinPullTime);
		_ledgeTime = 0f;
		_ledgeEyeStart = _viewOffset;
		LedgeProgress = PreviousLedgeProgress = 0f;
		Velocity = Vector3.Zero;

		EmitSignal(SignalName.LedgeGrabbed, target.Edge, target.Dir);
	}

	/// <summary>
	/// One tick of the ledge climb. The body follows a fixed path, each stage eased in and out:
	/// the catch closes the gap to the face, the pull-up lifts the feet above the top, and the
	/// mantle moves across onto it, where the player is put down on the top, standing still.
	/// A blocked move ends the climb where it is, and the player falls.
	/// </summary>
	private void UpdateLedgeClimb(float dt)
	{
		_ledgeTime += dt;
		float t = _ledgeTime;
		Vector3 target;
		float tuck = 0f;
		bool done = false;
		if (t < LedgeCatchTime)
		{
			float p = t / LedgeCatchTime;
			LedgeProgress = (float)LedgeStage.Catch + p;
			target = _ledgeStart.Lerp(_ledgeCaught, Mathf.SmoothStep(0f, 1f, p));
		}
		else if ((t -= LedgeCatchTime) < _ledgePullTime)
		{
			float p = t / _ledgePullTime;
			LedgeProgress = (float)LedgeStage.Pull + p;
			tuck = Mathf.SmoothStep(0f, 1f, p);
			target = _ledgeCaught.Lerp(_ledgePulled, tuck);
		}
		else
		{
			float p = Mathf.Min((t - _ledgePullTime) / LedgeMantleTime, 1f);
			LedgeProgress = (float)LedgeStage.Mantle + p;
			tuck = 1f;
			target = _ledgePulled.Lerp(_ledgeOnTop, Mathf.SmoothStep(0f, 1f, p));
			done = p >= 1f;
		}

		// The knees come up during the pull-up, so the eye sinks to crouched height, like mantling;
		// once on the top, the view rises again as the player stands up.
		_viewOffset = Mathf.Lerp(_ledgeEyeStart, Mathf.Min(_ledgeEyeStart, CrouchEyeHeight), tuck);

		Vector3 start = GlobalPosition;
		Vector3 move = target - start;
		Velocity = move / dt;
		MoveAndSlide();

		if ((GlobalPosition - start).Length() < 0.5f * move.Length() - 1e-4f)
		{
			// Blocked: let go and fall from here.
			IsLedgeClimbing = false;
			Velocity = Vector3.Zero;
			_ledgeCooldown = LedgeRegrabDelay;
			return;
		}

		if (done)
		{
			// Set down on the top, so the player is on the floor from the next tick, standing still.
			Velocity = Vector3.Down * ((LedgeClearance + 0.02f) / dt);
			MoveAndSlide();
			Velocity = Vector3.Zero;
			IsLedgeClimbing = false;
		}
	}

	private bool StandingHullFitsAt(Vector3 origin)
	{
		var query = new PhysicsShapeQueryParameters3D
		{
			Shape = _standProbe,
			Transform = new Transform3D(Basis.Identity, origin + Vector3.Up * (StandHullHeight * 0.5f)),
			CollisionMask = CollisionMask,
			Exclude = new Array<Rid> { GetRid() },
		};
		return GetWorld3D().DirectSpaceState.IntersectShape(query, 1).Count == 0;
	}

	private float HullExtent(Vector3 dir) =>
		Hull?.Shape is BoxShape3D box ? MovementMath.BoxExtentAlong(box.Size, dir) : 0f;

	private bool CastRay(Vector3 from, Vector3 to, out Vector3 point, out Vector3 normal)
	{
		var query = PhysicsRayQueryParameters3D.Create(from, to, CollisionMask, new Array<Rid> { GetRid() });
		Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
		if (hit.Count == 0)
		{
			point = normal = Vector3.Zero;
			return false;
		}

		point = hit["position"].AsVector3();
		normal = hit["normal"].AsVector3();
		return true;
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
	private bool StandingHullFits(float originShift) => StandingHullFitsAt(GlobalPosition + Vector3.Up * originShift);

	private void UpdateViewOffset(float dt)
	{
		// Bending the knees for a backflip: the view sinks during the wind-up and springs back at the launch.
		bool ducking = _windupLeft > 0f;
		float duckTime = ducking ? WindupTime(_flipKind) * 0.85f : BackflipDuckRecoverTime;
		_flipDuck = duckTime > 0f ? Mathf.MoveToward(_flipDuck, ducking ? 1f : 0f, dt / duckTime) : (ducking ? 1f : 0f);

		float target = (IsCrouched ? CrouchEyeHeight : EyeHeight) - BackflipDuckDepth * Mathf.SmoothStep(0f, 1f, _flipDuck);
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
			// The vault and crawl dips only tilt the view; _pitch, the aim, is unchanged.
			float dip = Mathf.Max(VaultViewDip * UpdateVaultDip((float)delta), CrawlViewDip * UpdateCrawlDip((float)delta));
			float pitch = Mathf.Max(_pitch - Mathf.DegToRad(dip), Mathf.DegToRad(-89f));
			// Climbing a ledge, the view turns toward the hands on it.
			float ledgeLook = UpdateLedgeLook((float)delta) * LedgeViewFollow;
			if (ledgeLook > 0f)
				pitch = Mathf.Lerp(pitch, LedgeLookPitch(origin), ledgeLook);
			(float flipPitch, float flipRoll) = UpdateFlipTurn((float)delta);
			Basis view = Basis.FromEuler(new Vector3(pitch + flipPitch, _yaw, 0f));
			// A side flip rolls about the horizontal view direction, wherever the player looks up or down.
			if (flipRoll != 0f)
				view = new Basis(new Basis(Vector3.Up, _yaw) * Vector3.Forward, flipRoll) * view;
			Camera.GlobalTransform = new Transform3D(view, origin);
		}

		if (VaultPrompt != null)
		{
			VaultPrompt.Visible = CanVault || CanGrabLedge;
			VaultPrompt.Text = CanGrabLedge ? _grabPromptText : _vaultPromptText;
		}

		if (SpeedLabel != null)
		{
			float speed = HorizontalSpeed;
			SpeedLabel.Text = $"{speed * UnitsPerMeter:0} u/s\n{speed:0.00} m/s";
		}
	}

	/// <summary>
	/// Moves the vault dip toward full while vaulting (and for at least <see cref="MinVaultDipTime"/>
	/// after a vault starts, so short plants still dip), otherwise back toward none.
	/// Returns the eased dip, 0 to 1.
	/// </summary>
	private float UpdateVaultDip(float dt)
	{
		_vaultDipHold = Mathf.Max(_vaultDipHold - dt, 0f);
		bool dipping = IsVaulting || _vaultDipHold > 0f;
		float time = dipping ? VaultDipInTime : VaultDipOutTime;
		_vaultDip = time > 0f ? Mathf.MoveToward(_vaultDip, dipping ? 1f : 0f, dt / time) : (dipping ? 1f : 0f);
		return Mathf.SmoothStep(0f, 1f, _vaultDip);
	}

	/// <summary>Moves the ledge look toward full while climbing a ledge, otherwise back toward none. Returns the eased look, 0 to 1.</summary>
	private float UpdateLedgeLook(float dt)
	{
		bool looking = IsLedgeClimbing;
		float time = looking ? LedgeLookInTime : LedgeLookOutTime;
		_ledgeLook = time > 0f ? Mathf.MoveToward(_ledgeLook, looking ? 1f : 0f, dt / time) : (looking ? 1f : 0f);
		return Mathf.SmoothStep(0f, 1f, _ledgeLook);
	}

	/// <summary>
	/// Pitch, in radians, that looks from <paramref name="eye"/> at the hands on the ledge: up at them while
	/// hanging, down at them once above the edge, within <see cref="LedgeLookUp"/> and <see cref="LedgeLookDown"/>.
	/// </summary>
	private float LedgeLookPitch(Vector3 eye)
	{
		Vector3 to = _ledgeEdge + _ledgeDir * LedgeLookInset - eye;
		float distance = Mathf.Max(to.Dot(_ledgeDir), LedgeLookMinDistance);
		return Mathf.Clamp(Mathf.Atan2(to.Y, distance), Mathf.DegToRad(-LedgeLookDown), Mathf.DegToRad(LedgeLookUp));
	}

	/// <summary>Moves the crawl dip toward full while crawling, otherwise back toward none. Returns the eased dip, 0 to 1.</summary>
	private float UpdateCrawlDip(float dt)
	{
		float target = IsCrawling ? 1f : 0f;
		_crawlDip = CrawlDipTime > 0f ? Mathf.MoveToward(_crawlDip, target, dt / CrawlDipTime) : target;
		return Mathf.SmoothStep(0f, 1f, _crawlDip);
	}
}
