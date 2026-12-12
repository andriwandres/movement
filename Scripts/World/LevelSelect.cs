using Godot;

namespace Movement.World;

/// <summary>
/// Autoload that respawns: <c>respawn</c> (R) reloads the current level. Paused with the game, so R does
/// nothing while the main menu is open. The keys that switched to the test course (<c>Scenes/Main.tscn</c>) and
/// the playground are gone, so only the main scene, the playground, can be played.
/// </summary>
public partial class LevelSelect : Node
{
	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event.IsActionPressed("respawn"))
		{
			GetTree().ReloadCurrentScene();
			GetViewport().SetInputAsHandled();
		}
	}
}
