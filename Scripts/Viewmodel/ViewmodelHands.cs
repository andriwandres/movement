using System;
using Godot;
using Movement.Player;
using Movement.World;

namespace Movement.Viewmodel;

/// <summary>
/// The player's first-person hands (docs/hands.md). Child of the player's camera.
///
/// The <c>AnimationPlayer</c> poses the hands in camera space and curls the fingers. While
/// running it pumps the arms in step with the distance run. While
/// vaulting, climbing a ladder or a ledge, or crawling it also animates <see cref="PlantWeight"/>, which moves the hands
/// from that pose to where they hold on in the world (the <c>LeftPlant</c> and <c>RightPlant</c>
/// markers, placed by <c>PlantFrame</c> on the obstacle's edge or on the ladder), so they stay
/// put while the body moves past them. Each arm runs from its wrist to a fixed shoulder point behind the camera.
/// </summary>
public partial class ViewmodelHands : Node3D
{
	public const string IdleAnimation = "idle";
	public const string VaultAnimation = "vault";
	public const string ClimbAnimation = "climb";
	public const string CrawlAnimation = "crawl";
	public const string LedgeAnimation = "ledge";
	public const string RunAnimation = "run";
	public const string BackflipAnimation = "backflip";
	public const string FrontflipAnimation = "frontflip";
	public const string SideflipRightAnimation = "sideflip_right";
	public const string SideflipLeftAnimation = "sideflip_left";

	/// <summary>Whose vaults and climbs to play; its <c>VaultStarted</c> signal starts the vault animation.</summary>
	[Export] public PlayerController? Player;
	/// <summary>
	/// 0 = hands at their animated camera-space pose, 1 = holding on in the world. Animated by the vault and climb animations.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float PlantWeight;
	/// <summary>The vault animation waits at this time while the player is still rising onto the edge.</summary>
	[Export] public float PlantHoldTime = 0.05f;
	/// <summary>Height the camera rises in one cycle of the climb animation, in which each hand moves this far up. Must match <c>CLIMB_STRIDE</c> in the generator.</summary>
	[Export] public float ClimbStride = 1.2f;
	/// <summary>Camera height above the right hand's rung at the start of the climb animation. Must match <c>CLIMB_EYE</c> in the generator.</summary>
	[Export] public float ClimbEyeHeight = 0.45f;
	/// <summary>Seconds to blend the hands onto a ladder when grabbing it, and back when letting go.</summary>
	[Export] public float ClimbBlendTime = 0.15f;
	/// <summary>Distance crawled forward or back in one cycle of the crawl animation, in which each hand steps once.</summary>
	[Export] public float CrawlStride = 0.7f;
	/// <summary>Distance crawled sideways in one cycle; shorter, so the hands do not cross.</summary>
	[Export] public float CrawlSideStride = 0.4f;
	/// <summary>Horizontal distance from the camera to the point the wrists step around, ahead of it.</summary>
	[Export] public float CrawlReach = 0.65f;
	/// <summary>Distance of each wrist's resting point from the view's centre line.</summary>
	[Export] public float CrawlHandSpacing = 0.22f;
	/// <summary>How high a hand lifts off the floor midway through a step.</summary>
	[Export] public float CrawlLift = 0.06f;
	/// <summary>Turning the view by one radian counts as crawling this far, so the hands shuffle round when turning on the spot.</summary>
	[Export] public float CrawlTurnRadius = 0.4f;
	/// <summary>After stopping, a hand in the air is put down within this many seconds.</summary>
	[Export] public float CrawlSettleTime = 0.15f;
	/// <summary>Seconds to blend the hands down onto the floor when starting to crawl, and back when stopping.</summary>
	[Export] public float CrawlBlendTime = 0.2f;
	/// <summary>Distance run in one cycle of the run animation: two steps, one arm swing back and forth.</summary>
	[Export] public float RunStride = 3.6f;
	/// <summary>Horizontal speed (m/s) on the ground from which the hands start running.</summary>
	[Export] public float RunMinSpeed = 3f;
	/// <summary>Below this speed (m/s) running hands go back to the idle pose; under <see cref="RunMinSpeed"/>, so they do not flicker in between.</summary>
	[Export] public float RunStopSpeed = 2f;
	/// <summary>Seconds on the ground, fast enough, before the hands start running; a bunny hop's touch of the ground is shorter.</summary>
	[Export] public float RunStartDelay = 0.1f;
	/// <summary>Seconds in the air (a step down, a bump) before running hands go back to the idle pose.</summary>
	[Export] public float RunAirGrace = 0.12f;
	/// <summary>Seconds to blend into running and back.</summary>
	[Export] public float RunBlendTime = 0.2f;
	/// <summary>Camera-space shoulder points the arms reach back to; behind and below the view.</summary>
	[Export] public Vector3 LeftShoulder = new(-0.2f, -0.3f, 0.15f);
	[Export] public Vector3 RightShoulder = new(0.2f, -0.3f, 0.15f);

	/// <summary>Where the sleeve starts along the arm, from the wrist; it stretches from there to the shoulder.</summary>
	private const float SleeveStart = 0.07f;
	/// <summary>How far a gripping wrist is below its rung. Follows from <c>GRIP_ROT</c> and <c>RUNG_IN_HAND</c> in the generator.</summary>
	private const float GripRise = 0.0555f;
	/// <summary>Room kept between the ladder frame's centre and the end of the rungs, for a hand and its spacing from the centre.</summary>
	private const float GripSpan = 0.25f;
	/// <summary>
	/// Latest time in a climb cycle at which both hands are still holding on: the left hand lets go at 0.5.
	/// Past the top rung, the climb stops here, so the hands stay on the top rungs.
	/// </summary>
	private const float LastHoldPhase = 0.45f;

	/// <summary>Share of a crawl cycle a hand takes to step; the left hand starts half a cycle after the right. Must match <c>CRAWL_REACH</c> in the generator.</summary>
	private const float CrawlStepPhase = 0.35f;
	/// <summary>Height of a wrist flat on the floor above it, as for the vault plant.</summary>
	private const float CrawlWristHeight = 0.017f;
	/// <summary>
	/// Times in the ledge animation at which the catch, the pull-up and the mantle end; the climb's progress
	/// is mapped onto them. Must match <c>LEDGE_CAUGHT</c>, <c>LEDGE_PULLED</c> and <c>LEDGE_RELEASED</c> in the generator.
	/// </summary>
	private const float LedgeCaughtTime = 0.15f;
	private const float LedgePulledTime = 0.65f;
	private const float LedgeReleasedTime = 0.95f;
	/// <summary>Seconds to blend back to idle when a ledge climb is given up before the hands let go.</summary>
	private const float LedgeLetGoBlendTime = 0.15f;

	/// <summary>Planted hands turn their fingers outward by this many degrees.</summary>
	private const float CrawlFingerTurn = 16f;
	/// <summary>Heel lift (fingers tilting down) midway through a step, in degrees.</summary>
	private const float CrawlStepTilt = 20f;
	/// <summary>From the wrist to the fingertips; kept clear of walls in front of a hand.</summary>
	private const float CrawlHandLength = 0.17f;
	/// <summary>Below this speed (m/s) the player counts as stopped and a hand in the air is put down.</summary>
	private const float CrawlStopSpeed = 0.05f;

	private AnimationPlayer _animation = null!;
	private Node3D _plantFrame = null!;
	private Side _left;
	private Side _right;
	/// <summary>While letting go of a ladder or the floor: where the hands held on, kept while they blend back.</summary>
	private (Transform3D Left, Transform3D Right)? _letGo;
	/// <summary>The ledge animation is following a ledge climb.</summary>
	private bool _ledgeClimb;

	/// <summary>Cycles of the crawl animation so far, from the distance crawled and turned.</summary>
	private double _crawlCycles;
	private Vector3 _crawlLastPosition;
	private float _crawlLastYaw;
	private readonly CrawlHand _crawlLeft = new(-1f, 0.5f);
	private readonly CrawlHand _crawlRight = new(1f, 0f);

	/// <summary>Cycles of the run animation so far, from the distance run.</summary>
	private double _runCycles;
	private Vector3 _runLastPosition;
	/// <summary>Seconds on the ground and fast enough to run, so far.</summary>
	private double _runReadyTime;
	/// <summary>Seconds since the player was last on the ground.</summary>
	private double _runAirTime;

	private readonly record struct Side(Node3D Hand, Node3D Plant, Node3D Arm, Node3D Sleeve);

	/// <summary>One hand crawling: where it rests on the floor, and where its current step started.</summary>
	private sealed class CrawlHand(float sign, float start)
	{
		/// <summary>1 for the right hand, −1 for the left.</summary>
		public readonly float Sign = sign;
		/// <summary>Time in the crawl cycle at which this hand starts its step.</summary>
		public readonly float Start = start;
		public Transform3D Planted;
		public Transform3D From;
		public bool Stepping;
		/// <summary>The cycle (counted from <see cref="Start"/>) at the last update.</summary>
		public long Cycle;
	}

	public override void _Ready()
	{
		_animation = GetNode<AnimationPlayer>("AnimationPlayer");
		_plantFrame = GetNode<Node3D>("PlantFrame");
		_left = GetSide("Left");
		_right = GetSide("Right");

		// Placed in the world at each vault and while climbing, not carried along with the camera.
		_plantFrame.TopLevel = true;
		// Follows the camera, which is not physics-interpolated either.
		PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;

		// Advanced by hand in _Process, so the pose is known before the hands are placed.
		_animation.CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual;
		_animation.AnimationFinished += name =>
		{
			if (name == VaultAnimation || name == LedgeAnimation || name == BackflipAnimation || name == FrontflipAnimation || name == SideflipRightAnimation || name == SideflipLeftAnimation)
				_animation.Play(IdleAnimation);
		};
		_animation.Play(IdleAnimation);

		if (Player != null)
		{
			Player.VaultStarted += OnVaultStarted;
			Player.LedgeGrabbed += OnLedgeGrabbed;
			Player.FlipStarted += OnFlipStarted;
		}
	}

	/// <summary>
	/// Plays the animation of the flip, stretched to take as long as the wind-up and the view's turn.
	/// The launch is at the ground wind-up time in the animation; a flip with a shorter wind-up
	/// (none, in the air) starts that much later in it, skipping the swing back.
	/// </summary>
	private void OnFlipStarted(int kind, float windup, float duration)
	{
		var flipKind = (PlayerController.FlipKind)kind;
		string animation = flipKind switch
		{
			PlayerController.FlipKind.Front => FrontflipAnimation,
			PlayerController.FlipKind.Right => SideflipRightAnimation,
			PlayerController.FlipKind.Left => SideflipLeftAnimation,
			_ => BackflipAnimation,
		};
		float launch = Player?.WindupTime(flipKind) ?? windup;
		float start = Mathf.Clamp(launch - windup, 0f, launch);

		_letGo = null;
		float length = (float)_animation.GetAnimation(animation).Length;
		float speed = (length - start) / Mathf.Max(windup + duration, 0.01f);
		_animation.Play(animation, customBlend: 0.08, customSpeed: speed);
		_animation.Seek(start, update: true);
	}

	private Side GetSide(string side)
	{
		var hand = GetNode<Node3D>($"{side}Hand");
		var arm = hand.GetNode<Node3D>("Arm");
		return new Side(hand, GetNode<Node3D>($"PlantFrame/{side}Plant"), arm, arm.GetNode<Node3D>("Sleeve"));
	}

	/// <param name="edge">Point on the obstacle's top edge, in front of the player's centre.</param>
	/// <param name="direction">Horizontal direction of the vault, across the edge.</param>
	private void OnVaultStarted(Vector3 edge, Vector3 direction)
	{
		Vector3 right = direction.Cross(Vector3.Up);
		_plantFrame.GlobalTransform = new Transform3D(new Basis(right, Vector3.Up, -direction), edge);

		_letGo = null;
		_animation.Play(VaultAnimation, customBlend: 0.05);
		_animation.Seek(0.0, update: true);
	}

	/// <param name="edge">Point on the ledge's top edge, in front of the player's centre.</param>
	/// <param name="direction">Horizontal direction across the edge, away from the player.</param>
	private void OnLedgeGrabbed(Vector3 edge, Vector3 direction)
	{
		Vector3 right = direction.Cross(Vector3.Up);
		_plantFrame.GlobalTransform = new Transform3D(new Basis(right, Vector3.Up, -direction), edge);

		_letGo = null;
		_ledgeClimb = true;
		_animation.Play(LedgeAnimation, customBlend: 0.05);
		_animation.Seek(0.0, update: true);
	}

	public override void _Process(double delta)
	{
		// Runs after the player's _Process has moved the camera for this frame.
		bool ledge = false;
		if (_ledgeClimb)
		{
			bool playing = _animation.CurrentAnimation == LedgeAnimation;
			if (playing && Player is { IsLedgeClimbing: true })
			{
				ledge = true;
			}
			else
			{
				_ledgeClimb = false;
				if (playing && Player is { LedgeProgress: >= 3f })
				{
					// On the top: the hands let go and the animation runs on back to idle.
					_animation.Seek(LedgeReleasedTime, update: false);
				}
				else if (playing)
				{
					// Given up: the hands let go where they held on.
					_letGo = (_left.Plant.GlobalTransform, _right.Plant.GlobalTransform);
					_animation.Play(IdleAnimation, customBlend: LedgeLetGoBlendTime);
				}
			}
		}

		Ladder? ladder = Player is { IsVaulting: false } ? Player.CurrentLadder : null;
		bool crawl = ladder == null && Player is { IsCrawling: true, IsVaulting: false, IsFlipping: false };
		string current = _animation.CurrentAnimation;
		if (ladder != null && current != ClimbAnimation)
		{
			_letGo = null;
			_animation.Play(ClimbAnimation, customBlend: ClimbBlendTime);
		}
		else if (crawl && current != CrawlAnimation)
		{
			_letGo = null;
			StartCrawl();
			_animation.Play(CrawlAnimation, customBlend: CrawlBlendTime);
		}
		else if (ladder == null && !crawl && current is ClimbAnimation or CrawlAnimation)
		{
			_letGo = (_left.Plant.GlobalTransform, _right.Plant.GlobalTransform);
			_animation.Play(IdleAnimation, customBlend: current == ClimbAnimation ? ClimbBlendTime : CrawlBlendTime);
		}

		// Always updated, so its timers are current when nothing else is playing.
		bool run = Running(current, delta) && ladder == null && !crawl && !ledge;
		if (run && current == IdleAnimation && _letGo == null)
		{
			StartRun();
			_animation.Play(RunAnimation, customBlend: RunBlendTime);
		}
		else if (!run && current == RunAnimation)
		{
			_animation.Play(IdleAnimation, customBlend: RunBlendTime);
		}

		if (ladder != null)
		{
			Climb(ladder, Player!.LadderNormal, delta);
		}
		else if (crawl)
		{
			Crawl(delta);
		}
		else if (ledge)
		{
			LedgeClimb(delta);
		}
		else if (_animation.CurrentAnimation == RunAnimation)
		{
			Run(delta);
		}
		else
		{
			double step = delta;
			if (Player is { IsVaulting: true } && _animation.CurrentAnimation == VaultAnimation)
				step = Math.Clamp(PlantHoldTime - _animation.CurrentAnimationPosition, 0.0, delta);
			_animation.Advance(step);

			// The climb or crawl animation fading out would keep going; hold the hands where they let go instead.
			if (_letGo is { } held && PlantWeight > 0f)
			{
				_left.Plant.GlobalTransform = held.Left;
				_right.Plant.GlobalTransform = held.Right;
			}
			else
			{
				_letGo = null;
			}
		}

		Place(_left, LeftShoulder);
		Place(_right, RightShoulder);
	}

	/// <summary>
	/// Places <c>PlantFrame</c> on the ladder's rungs below the camera and sets the climb animation's
	/// time from the camera's height, so the hands move one stride up the ladder for each stride the
	/// camera climbs, hold still while hanging and run backwards when climbing down.
	/// </summary>
	private void Climb(Ladder ladder, Vector3 normal, double delta)
	{
		Transform3D ladderXform = ladder.GlobalTransform.Orthonormalized();
		Basis ladderBasis = ladderXform.Basis;
		Vector3 bottom = ladderXform.Origin;
		Vector3 toward = new Vector3(normal.X, 0f, normal.Z).Normalized();
		Vector3 right = Vector3.Up.Cross(toward);

		// The stride is a whole, even number of rungs, so each hand moves rung to rung
		// and the left one holds the rung half a stride up from the right one's.
		float spacing = ladder.RungSpacing;
		int rungs = 2 * Mathf.Max(1, Mathf.RoundToInt(ClimbStride * 0.5f / spacing));
		float stride = rungs * spacing;
		float scale = stride / ClimbStride;
		float cycles = (GlobalPosition.Y - bottom.Y) / stride - ClimbEyeHeight / ClimbStride;
		// A hand reaching up at cycle u (every half cycle) grabs the rung (u + 1) strides up. Once that
		// would be past the top rung, the hands stay where they are while the body climbs on.
		float lastReach = Mathf.Floor(2f * (ladder.TopRungHeight / stride - 1f) + 1e-3f) * 0.5f;
		cycles = Mathf.Min(cycles, lastReach + LastHoldPhase);
		float cycle = Mathf.Floor(cycles);
		float frameHeight = cycle * stride;

		// Across the rungs: follow the player, but keep both hands on them. On a front or back
		// face the frame is in the rungs' plane; on a side face, on the near rail.
		float rungsAcross = Mathf.Abs(right.Dot(ladderBasis.X)) * (ladder.Width - 2f * Ladder.RailWidth)
			+ Mathf.Abs(right.Dot(ladderBasis.Z)) * ladder.Depth;
		float reach = Mathf.Max(rungsAcross * 0.5f - GripSpan, 0f);
		float across = Mathf.Clamp((GlobalPosition - bottom).Dot(right), -reach, reach);
		float railOffset = Mathf.Abs(toward.Dot(ladderBasis.X)) * (ladder.Width - Ladder.RailWidth) * 0.5f;
		Vector3 origin = bottom + right * across + toward * railOffset + Vector3.Up * frameHeight;
		_plantFrame.GlobalTransform = new Transform3D(new Basis(right, Vector3.Up, toward), origin);

		// Sets the time to the phase, but advances by delta from just before it, so a blend onto
		// the ladder keeps going while the player hangs still.
		double length = _animation.CurrentAnimationLength;
		double time = (cycles - cycle) * length;
		_animation.Seek(Mathf.PosMod(time - delta, length), update: false);
		_animation.Advance(delta);

		// The animation is made for a stride of ClimbStride; stretch it to this ladder's rungs.
		if (!Mathf.IsEqualApprox(scale, 1f))
		{
			foreach (Node3D plant in new[] { _left.Plant, _right.Plant })
			{
				Vector3 position = plant.Position;
				position.Y = (position.Y + GripRise) * scale - GripRise;
				plant.Position = position;
			}
		}
	}

	/// <summary>
	/// Sets the ledge animation's time from how far the climb has got, interpolated between physics ticks:
	/// the catch, pull-up and mantle each map onto their part of the animation, so the hands keep pace
	/// with however long the pull-up takes.
	/// </summary>
	private void LedgeClimb(double delta)
	{
		float fraction = (float)Engine.GetPhysicsInterpolationFraction();
		float progress = Mathf.Lerp(Player!.PreviousLedgeProgress, Player.LedgeProgress, fraction);
		float time = progress switch
		{
			< 1f => progress * LedgeCaughtTime,
			< 2f => Mathf.Lerp(LedgeCaughtTime, LedgePulledTime, progress - 1f),
			_ => Mathf.Lerp(LedgePulledTime, LedgeReleasedTime, Mathf.Min(progress - 2f, 1f)),
		};
		// Sets the time, but advances by delta from just before it, so the blend into the grab keeps going.
		_animation.Seek(Math.Max(time - delta, 0.0), update: false);
		_animation.Advance(delta);
	}

	/// <summary>
	/// Whether the hands should run: on the ground, standing, and moving fast enough, for at least
	/// <see cref="RunStartDelay"/> to start; once running, until slower than <see cref="RunStopSpeed"/>
	/// or in the air for longer than <see cref="RunAirGrace"/>.
	/// </summary>
	private bool Running(string current, double delta)
	{
		if (Player is not { IsCrouched: false, IsVaulting: false, IsFlipping: false, IsLedgeClimbing: false, IsOnLadder: false })
		{
			_runReadyTime = 0.0;
			return false;
		}

		bool onFloor = Player.IsOnFloor();
		_runAirTime = onFloor ? 0.0 : _runAirTime + delta;
		float speed = Player.HorizontalSpeed;
		_runReadyTime = onFloor && speed >= RunMinSpeed ? _runReadyTime + delta : 0.0;

		if (current == RunAnimation)
			return _runAirTime <= RunAirGrace && speed >= RunStopSpeed;
		return _runReadyTime >= RunStartDelay;
	}

	private void StartRun()
	{
		// Both hands passing the middle, near their idle pose, so the blend in is short.
		_runCycles = 0.25;
		_runLastPosition = GlobalPosition;
	}

	/// <summary>Advances the run animation by the horizontal distance the camera moved since the last frame.</summary>
	private void Run(double delta)
	{
		Vector3 moved = GlobalPosition - _runLastPosition;
		moved.Y = 0f;
		_runLastPosition = GlobalPosition;
		_runCycles += moved.Length() / Mathf.Max(RunStride, 0.01f);

		// Sets the time to the phase, but advances by delta from just before it, so the blend in keeps going.
		double length = _animation.CurrentAnimationLength;
		double time = Mathf.PosMod(_runCycles, 1.0) * length;
		_animation.Seek(Mathf.PosMod(time - delta, length), update: false);
		_animation.Advance(delta);
	}

	/// <summary>Puts the hands down on the floor where they would be at this point of a stride in the crawl's direction.</summary>
	private void StartCrawl()
	{
		// Just before the right hand's step, so the hands start moving straight away.
		_crawlCycles = 0.9;
		_crawlLastPosition = GlobalPosition;
		_crawlLastYaw = Player!.ViewYaw;
		(Vector3 dir, float stride) = CrawlDirection();
		foreach (CrawlHand hand in new[] { _crawlRight, _crawlLeft })
		{
			double cycles = _crawlCycles - hand.Start;
			hand.Cycle = (long)Math.Floor(cycles);
			// A planted hand lands CrawlLead ahead of its rest point and falls behind as the body moves on.
			float along = CrawlLead(stride) - (float)(cycles - hand.Cycle - CrawlStepPhase) * stride;
			hand.Planted = CrawlRest(hand, dir * along);
			hand.Stepping = false;
		}
	}

	/// <summary>
	/// Advances the crawl by the distance moved and the angle turned since the last frame, sets the
	/// crawl animation (the fingers) to that point of the cycle, and steps the hands along the floor.
	/// </summary>
	private void Crawl(double delta)
	{
		float yaw = Player!.ViewYaw;
		Vector3 moved = GlobalPosition - _crawlLastPosition;
		moved.Y = 0f;
		float turned = Mathf.Abs(Mathf.AngleDifference(_crawlLastYaw, yaw));
		_crawlLastPosition = GlobalPosition;
		_crawlLastYaw = yaw;

		(Vector3 dir, float stride) = CrawlDirection();
		double advance = moved.Length() / stride + turned * CrawlTurnRadius / CrawlStride;
		if (dir == Vector3.Zero && turned < 1e-4f)
		{
			// Stopped: a hand in the air is put down, then both hold still.
			double cycle = Math.Floor(_crawlCycles);
			double phase = _crawlCycles - cycle;
			const double margin = 0.02;
			double rest = phase < CrawlStepPhase ? CrawlStepPhase + margin
				: phase is >= 0.5 and < 0.5 + CrawlStepPhase ? 0.5 + CrawlStepPhase + margin
				: phase;
			advance = Math.Min(rest - phase, delta * CrawlStepPhase / Math.Max(CrawlSettleTime, 0.01f));
		}
		_crawlCycles += advance;

		// Sets the time to the phase, but advances by delta from just before it, so a blend onto
		// the floor keeps going while the player keeps still.
		double length = _animation.CurrentAnimationLength;
		double time = Mathf.PosMod(_crawlCycles, 1.0) * length;
		_animation.Seek(Mathf.PosMod(time - delta, length), update: false);
		_animation.Advance(delta);

		Vector3 lead = dir * CrawlLead(stride);
		CrawlStep(_crawlRight, _right, lead);
		CrawlStep(_crawlLeft, _left, lead);
	}

	/// <summary>
	/// Places one crawling hand: on the floor where it last landed, or, during its step, lifted on the
	/// way from there to its rest point shifted by <paramref name="lead"/>.
	/// </summary>
	private void CrawlStep(CrawlHand hand, in Side side, Vector3 lead)
	{
		double cycles = _crawlCycles - hand.Start;
		long cycle = (long)Math.Floor(cycles);
		float phase = (float)(cycles - cycle);
		bool stepping = phase < CrawlStepPhase;
		// A step ends when its phase is over; a frame long enough to skip a whole step still lands the hand.
		bool landed = hand.Stepping ? !stepping || cycle != hand.Cycle : !stepping && cycle != hand.Cycle;
		bool lifted = stepping && (!hand.Stepping || cycle != hand.Cycle);

		Transform3D target = stepping || landed ? CrawlRest(hand, lead) : hand.Planted;
		if (landed)
			hand.Planted = target;
		if (lifted)
			hand.From = hand.Planted;
		hand.Stepping = stepping;
		hand.Cycle = cycle;

		if (!stepping)
		{
			side.Plant.GlobalTransform = hand.Planted;
			return;
		}

		float t = phase / CrawlStepPhase;
		float eased = Mathf.SmoothStep(0f, 1f, t);
		float arc = Mathf.Sin(Mathf.Pi * t);
		Vector3 position = hand.From.Origin.Lerp(target.Origin, eased) + Vector3.Up * (CrawlLift * arc);
		// The heel comes up first, tilting the fingers down.
		Basis basis = hand.From.Basis.Slerp(target.Basis, eased) * new Basis(Vector3.Right, Mathf.DegToRad(-CrawlStepTilt * arc));
		side.Plant.GlobalTransform = new Transform3D(basis, position);
	}

	/// <summary>How far ahead of its rest point a hand lands: it then falls as far behind before its next step.</summary>
	private static float CrawlLead(float stride) => stride * (1f - CrawlStepPhase) * 0.5f;

	/// <summary>
	/// The horizontal direction the player is crawling in (zero when still), and the distance crawled
	/// that way per cycle: <see cref="CrawlStride"/> forward or back, <see cref="CrawlSideStride"/> sideways, in between diagonally.
	/// </summary>
	private (Vector3 Dir, float Stride) CrawlDirection()
	{
		Vector3 velocity = Player!.Velocity;
		velocity.Y = 0f;
		float speed = velocity.Length();
		if (speed < CrawlStopSpeed)
			return (Vector3.Zero, CrawlStride);

		Vector3 dir = velocity / speed;
		var yaw = new Basis(Vector3.Up, Player.ViewYaw);
		float forward = dir.Dot(-yaw.Z) / CrawlStride;
		float side = dir.Dot(yaw.X) / CrawlSideStride;
		return (dir, 1f / Mathf.Sqrt(forward * forward + side * side));
	}

	/// <summary>
	/// Where a hand rests flat on the floor: <see cref="CrawlReach"/> ahead of the camera and
	/// <see cref="CrawlHandSpacing"/> to its side, shifted by <paramref name="offset"/>, fingers along
	/// the view and turned outward, and pulled back from a wall in front of the fingers.
	/// </summary>
	private Transform3D CrawlRest(CrawlHand hand, Vector3 offset)
	{
		var yaw = new Basis(Vector3.Up, Player!.ViewYaw);
		Vector3 camera = GlobalPosition;
		Vector3 point = camera - yaw.Z * CrawlReach + yaw.X * (hand.Sign * CrawlHandSpacing) + offset;
		PhysicsDirectSpaceState3D space = GetWorld3D().DirectSpaceState;
		var exclude = new Godot.Collections.Array<Rid> { Player.GetRid() };

		// The floor under the hand; the player's feet if there is none.
		float feet = Player.GlobalPosition.Y;
		var down = PhysicsRayQueryParameters3D.Create(
			new Vector3(point.X, feet + 0.4f, point.Z), new Vector3(point.X, feet - 0.5f, point.Z), Player.CollisionMask, exclude);
		Godot.Collections.Dictionary floor = space.IntersectRay(down);
		point.Y = (floor.Count > 0 ? ((Vector3)floor["position"]).Y : feet) + CrawlWristHeight;

		Basis basis = yaw * new Basis(Vector3.Up, Mathf.DegToRad(-CrawlFingerTurn * hand.Sign));
		Vector3 tip = point + basis * Vector3.Forward * CrawlHandLength;
		var ahead = PhysicsRayQueryParameters3D.Create(new Vector3(camera.X, point.Y, camera.Z), tip, Player.CollisionMask, exclude);
		Godot.Collections.Dictionary wall = space.IntersectRay(ahead);
		if (wall.Count > 0)
			point -= tip - (Vector3)wall["position"];

		return new Transform3D(basis, point);
	}

	private void Place(in Side side, Vector3 shoulder)
	{
		// The animation has just set the camera-space pose; blend it toward the one holding on.
		if (PlantWeight > 0f)
			side.Hand.GlobalTransform = side.Hand.GlobalTransform.InterpolateWith(side.Plant.GlobalTransform, PlantWeight);

		Vector3 wrist = side.Hand.GlobalPosition;
		Vector3 toShoulder = ToGlobal(shoulder) - wrist;
		float length = toShoulder.Length();
		if (length < 1e-3f)
			return;

		// +Z runs from the wrist to the shoulder, keeping the arm's roll with the back of the hand.
		Vector3 up = side.Hand.GlobalBasis.Y;
		if (Mathf.Abs(up.Normalized().Dot(toShoulder / length)) > 0.99f)
			up = GlobalBasis.Y;
		side.Arm.GlobalTransform = new Transform3D(Basis.LookingAt(-toShoulder, up), wrist);
		side.Sleeve.Scale = new Vector3(1f, 1f, Mathf.Max(length - SleeveStart, 0.01f));
	}
}
