using Godot;

namespace Movement.World;

/// <summary>
/// Red triangular flag on a pole that marks the checkpoint (docs/checkpoints.md). Built in code; its origin is
/// the foot of the pole, on the floor. It has no collision. Top level, so its position is in world space
/// whatever it is a child of. Hidden while <see cref="Player"/> stands on it, as after a respawn, so the pole
/// and cloth do not fill the view.
/// </summary>
public partial class CheckpointFlag : Node3D
{
	/// <summary>Height of the pole.</summary>
	private const float PoleHeight = 1.4f;
	private const float PoleRadius = 0.025f;
	/// <summary>Height of the cloth along the pole, at its top.</summary>
	private const float ClothHeight = 0.45f;
	/// <summary>How far the cloth's tip sticks out from the pole.</summary>
	private const float ClothLength = 0.6f;
	/// <summary>The flag is hidden while the player is closer than this, horizontally, to the pole.</summary>
	private const float HideRadius = 0.6f;

	private static readonly Color Red = new(0.85f, 0.08f, 0.08f);
	private static readonly Color PoleColor = new(0.85f, 0.85f, 0.85f);

	/// <summary>The flag hides while this node is on top of it.</summary>
	public Node3D? Player { get; set; }

	public CheckpointFlag()
	{
		TopLevel = true;
		// Moved only by setting a checkpoint; it should jump to the new spot, not glide there.
		PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
	}

	public override void _Ready()
	{
		var pole = new MeshInstance3D
		{
			Mesh = new CylinderMesh
			{
				TopRadius = PoleRadius,
				BottomRadius = PoleRadius,
				Height = PoleHeight,
				RadialSegments = 8,
				Rings = 1,
			},
			MaterialOverride = new StandardMaterial3D { AlbedoColor = PoleColor },
			Position = new Vector3(0f, PoleHeight / 2f, 0f),
		};
		AddChild(pole);

		// A triangle in the XY plane: two corners on the pole's side at its top, the tip pointing along +X.
		float top = PoleHeight;
		var mesh = new ArrayMesh();
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = new[]
		{
			new Vector3(PoleRadius, top, 0f),
			new Vector3(PoleRadius + ClothLength, top - ClothHeight / 2f, 0f),
			new Vector3(PoleRadius, top - ClothHeight, 0f),
		};
		arrays[(int)Mesh.ArrayType.Normal] = new[] { Vector3.Back, Vector3.Back, Vector3.Back };
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

		var cloth = new MeshInstance3D
		{
			Mesh = mesh,
			// Seen from both sides, and a little self-lit so it stays red in the shade.
			MaterialOverride = new StandardMaterial3D
			{
				AlbedoColor = Red,
				CullMode = BaseMaterial3D.CullModeEnum.Disabled,
				EmissionEnabled = true,
				Emission = Red,
				EmissionEnergyMultiplier = 0.3f,
			},
		};
		AddChild(cloth);
	}

	public override void _Process(double delta)
	{
		if (Player == null || !IsInstanceValid(Player))
			return;

		Vector3 offset = Player.GlobalPosition - GlobalPosition;
		Visible = new Vector2(offset.X, offset.Z).Length() > HideRadius;
	}
}
