using Godot;

namespace Movement.World;

/// <summary>
/// Autoload that switches between the levels and respawns: `level_1` / `level_2` (1 / 2) load the
/// test course or the playground (docs/playground.md), `respawn` (R) reloads the current level.
/// Shows the keys in the top-left corner.
/// </summary>
public partial class LevelSelect : CanvasLayer
{
	private static readonly string[] Levels =
	{
		"res://Scenes/Main.tscn",
		"res://Scenes/Playground.tscn",
	};

	public override void _Ready()
	{
		Layer = 10;
		var label = new Label
		{
			Text = "[1] Test course   [2] Playground   [R] Respawn",
			Position = new Vector2(16, 12),
			LabelSettings = new LabelSettings
			{
				FontSize = 16,
				OutlineSize = 4,
				OutlineColor = Colors.Black,
				FontColor = new Color(1, 1, 1, 0.8f),
			},
		};
		AddChild(label);
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event.IsActionPressed("respawn"))
		{
			GetTree().ReloadCurrentScene();
			GetViewport().SetInputAsHandled();
			return;
		}

		for (int i = 0; i < Levels.Length; i++)
		{
			if (@event.IsActionPressed($"level_{i + 1}"))
			{
				GetTree().ChangeSceneToFile(Levels[i]);
				GetViewport().SetInputAsHandled();
				return;
			}
		}
	}
}
