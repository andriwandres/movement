using System.Collections.Generic;
using Godot;

namespace Movement.World;

/// <summary>
/// A climbable ladder (docs/ladders.md). The player climbs any side face of its
/// solid box of <see cref="Width"/> × <see cref="Height"/> × <see cref="Depth"/>,
/// with the origin at the bottom centre. Rails and rungs are visual only and are
/// rebuilt from the exported size, also in the editor.
/// </summary>
[Tool]
[GlobalClass]
public partial class Ladder : StaticBody3D
{
	public const float RailWidth = 0.06f;
	private const float RungThickness = 0.04f;

	private float _height = 4f;
	private float _width = 0.6f;
	private float _depth = 0.1f;
	private float _rungSpacing = 0.3f;
	private Color _color = new(0.55f, 0.38f, 0.2f);

	private readonly List<Node> _parts = new();

	[Export(PropertyHint.Range, "0.5,50,0.01,or_greater")]
	public float Height { get => _height; set { _height = value; Rebuild(); } }

	[Export(PropertyHint.Range, "0.2,4,0.01,or_greater")]
	public float Width { get => _width; set { _width = value; Rebuild(); } }

	[Export(PropertyHint.Range, "0.02,1,0.01,or_greater")]
	public float Depth { get => _depth; set { _depth = value; Rebuild(); } }

	[Export(PropertyHint.Range, "0.1,1,0.01,or_greater")]
	public float RungSpacing { get => _rungSpacing; set { _rungSpacing = value; Rebuild(); } }

	[Export]
	public Color Color { get => _color; set { _color = value; Rebuild(); } }

	public override void _Ready() => Rebuild();

	private void Rebuild()
	{
		// Setters run while the scene loads; _Ready builds once everything is set.
		if (!IsNodeReady())
			return;

		foreach (Node part in _parts)
			part.QueueFree();
		_parts.Clear();

		// Internal children are neither saved with the scene nor shown in the scene tree.
		var collision = new CollisionShape3D
		{
			Shape = new BoxShape3D { Size = new Vector3(_width, _height, _depth) },
			Position = new Vector3(0f, _height * 0.5f, 0f),
		};
		AddPart(collision);

		var material = new StandardMaterial3D { AlbedoColor = _color, Roughness = 0.8f };

		var railMesh = new BoxMesh { Size = new Vector3(RailWidth, _height, _depth), Material = material };
		float railX = (_width - RailWidth) * 0.5f;
		AddPart(new MeshInstance3D { Mesh = railMesh, Position = new Vector3(-railX, _height * 0.5f, 0f) });
		AddPart(new MeshInstance3D { Mesh = railMesh, Position = new Vector3(railX, _height * 0.5f, 0f) });

		var rungMesh = new BoxMesh
		{
			Size = new Vector3(_width - 2f * RailWidth, RungThickness, RungThickness),
			Material = material,
		};
		foreach (float y in RungHeights())
			AddPart(new MeshInstance3D { Mesh = rungMesh, Position = new Vector3(0f, y, 0f) });
	}

	/// <summary>Heights of the rungs' centres above the origin, bottom to top. The rungs lie in the box's middle plane.</summary>
	public IEnumerable<float> RungHeights()
	{
		for (float y = _rungSpacing; y < _height - RungThickness; y += _rungSpacing)
			yield return y;
	}

	/// <summary>Height of the top rung's centre above the origin; 0 if there are no rungs.</summary>
	public float TopRungHeight
	{
		get
		{
			float top = 0f;
			foreach (float y in RungHeights())
				top = y;
			return top;
		}
	}

	private void AddPart(Node3D part)
	{
		AddChild(part, false, InternalMode.Front);
		_parts.Add(part);
	}
}
