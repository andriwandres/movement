using System;
using Godot;
using Movement.Player;
using Movement.World;

namespace Movement.Viewmodel;

/// <summary>
/// The player's first-person hands (docs/hands.md). Child of the player's camera.
///
/// The <c>AnimationPlayer</c> poses the hands in camera space and curls the fingers. While
/// vaulting or climbing a ladder it also animates <see cref="PlantWeight"/>, which moves the hands
/// from that pose to where they hold on in the world (the <c>LeftPlant</c> and <c>RightPlant</c>
/// markers, placed by <c>PlantFrame</c> on the obstacle's edge or on the ladder), so they stay
/// put while the body moves past them. Each arm runs from its wrist to a fixed shoulder point behind the camera.
/// </summary>
public partial class ViewmodelHands : Node3D
{
	public const string IdleAnimation = "idle";
	public const string VaultAnimation = "vault";
	public const string ClimbAnimation = "climb";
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

	private AnimationPlayer _animation = null!;
	private Node3D _plantFrame = null!;
	private Side _left;
	private Side _right;
	/// <summary>While letting go of a ladder: where the hands held on, kept while they blend back.</summary>
	private (Transform3D Left, Transform3D Right)? _letGo;

	private readonly record struct Side(Node3D Hand, Node3D Plant, Node3D Arm, Node3D Sleeve);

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
			if (name == VaultAnimation || name == BackflipAnimation || name == FrontflipAnimation || name == SideflipRightAnimation || name == SideflipLeftAnimation)
				_animation.Play(IdleAnimation);
		};
		_animation.Play(IdleAnimation);

		if (Player != null)
		{
			Player.VaultStarted += OnVaultStarted;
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

	public override void _Process(double delta)
	{
		// Runs after the player's _Process has moved the camera for this frame.
		Ladder? ladder = Player is { IsVaulting: false } ? Player.CurrentLadder : null;
		bool climbing = _animation.CurrentAnimation == ClimbAnimation;
		if (ladder != null && !climbing)
		{
			_letGo = null;
			_animation.Play(ClimbAnimation, customBlend: ClimbBlendTime);
		}
		else if (ladder == null && climbing)
		{
			_letGo = (_left.Plant.GlobalTransform, _right.Plant.GlobalTransform);
			_animation.Play(IdleAnimation, customBlend: ClimbBlendTime);
		}

		if (ladder != null)
		{
			Climb(ladder, Player!.LadderNormal, delta);
		}
		else
		{
			double step = delta;
			if (Player is { IsVaulting: true } && _animation.CurrentAnimation == VaultAnimation)
				step = Math.Clamp(PlantHoldTime - _animation.CurrentAnimationPosition, 0.0, delta);
			_animation.Advance(step);

			// The climb animation fading out would keep climbing; hold the hands where they let go instead.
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
