using System;
using Godot;
using Movement.Player;

namespace Movement.Viewmodel;

/// <summary>
/// The player's first-person hands (docs/hands.md). Child of the player's camera.
///
/// The <c>AnimationPlayer</c> poses the hands in camera space and curls the fingers. While
/// vaulting it also animates <see cref="PlantWeight"/>, which moves the hands from that pose
/// onto the obstacle's edge in the world (the <c>LeftPlant</c> and <c>RightPlant</c> markers,
/// placed relative to the edge by <c>PlantFrame</c>), so they stay put while the body moves over them.
/// Each arm runs from its wrist to a fixed shoulder point behind the camera.
/// </summary>
public partial class ViewmodelHands : Node3D
{
	public const string IdleAnimation = "idle";
	public const string VaultAnimation = "vault";

	/// <summary>Whose vaults to play; its <c>VaultStarted</c> signal starts the vault animation.</summary>
	[Export] public PlayerController? Player;
	/// <summary>
	/// 0 = hands at their animated camera-space pose, 1 = planted on the obstacle. Animated by the vault animation.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float PlantWeight;
	/// <summary>The vault animation waits at this time while the player is still rising onto the edge.</summary>
	[Export] public float PlantHoldTime = 0.05f;
	/// <summary>Camera-space shoulder points the arms reach back to; behind and below the view.</summary>
	[Export] public Vector3 LeftShoulder = new(-0.2f, -0.3f, 0.15f);
	[Export] public Vector3 RightShoulder = new(0.2f, -0.3f, 0.15f);

	/// <summary>Where the sleeve starts along the arm, from the wrist; it stretches from there to the shoulder.</summary>
	private const float SleeveStart = 0.07f;

	private AnimationPlayer _animation = null!;
	private Node3D _plantFrame = null!;
	private Side _left;
	private Side _right;

	private readonly record struct Side(Node3D Hand, Node3D Plant, Node3D Arm, Node3D Sleeve);

	public override void _Ready()
	{
		_animation = GetNode<AnimationPlayer>("AnimationPlayer");
		_plantFrame = GetNode<Node3D>("PlantFrame");
		_left = GetSide("Left");
		_right = GetSide("Right");

		// Placed in the world at each vault, not carried along with the camera.
		_plantFrame.TopLevel = true;
		// Follows the camera, which is not physics-interpolated either.
		PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;

		// Advanced by hand in _Process, so the pose is known before the hands are placed.
		_animation.CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual;
		_animation.AnimationFinished += name =>
		{
			if (name == VaultAnimation)
				_animation.Play(IdleAnimation);
		};
		_animation.Play(IdleAnimation);

		if (Player != null)
			Player.VaultStarted += OnVaultStarted;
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

		_animation.Play(VaultAnimation, customBlend: 0.05);
		_animation.Seek(0.0, update: true);
	}

	public override void _Process(double delta)
	{
		// Runs after the player's _Process has moved the camera for this frame.
		double step = delta;
		if (Player is { IsVaulting: true } && _animation.CurrentAnimation == VaultAnimation)
			step = Math.Clamp(PlantHoldTime - _animation.CurrentAnimationPosition, 0.0, delta);
		_animation.Advance(step);

		Place(_left, LeftShoulder);
		Place(_right, RightShoulder);
	}

	private void Place(in Side side, Vector3 shoulder)
	{
		// The animation has just set the camera-space pose; blend it toward the planted one.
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
