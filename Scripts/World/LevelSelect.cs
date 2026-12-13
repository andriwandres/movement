using Godot;

namespace Movement.World;

/// <summary>
/// Autoload that respawns: <c>respawn</c> (R) reloads the current level. Paused with the game, so R does
/// nothing while the main menu is open. The keys that switched to the test course (<c>Scenes/Main.tscn</c>) and
/// the playground are gone, so only the main scene, the playground, can be played.
///
/// It also keeps the checkpoint (docs/checkpoints.md): the player sets it with <c>checkpoint</c> (C), and after
/// a respawn starts there instead of at the level's spawn. Kept here because the player is freed with the level.
/// </summary>
public partial class LevelSelect : Node
{
	/// <summary>Where the player respawns in the level at <paramref name="Level"/>, and the view it had there.</summary>
	public readonly record struct Checkpoint(string Level, Vector3 Position, float Yaw, float Pitch);

	/// <summary>The last checkpoint set, or null. Static, so it outlives the reloads it is used by.</summary>
	private static Checkpoint? _checkpoint;

	/// <summary>Makes <paramref name="checkpoint"/> the respawn point, replacing the one before.</summary>
	public static void SetCheckpoint(Checkpoint checkpoint) => _checkpoint = checkpoint;

	/// <summary>The checkpoint set in the level at <paramref name="level"/>, if there is one.</summary>
	public static bool TryGetCheckpoint(string level, out Checkpoint checkpoint)
	{
		checkpoint = _checkpoint.GetValueOrDefault();
		return _checkpoint is { } current && current.Level == level;
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event.IsActionPressed("respawn"))
		{
			GetTree().ReloadCurrentScene();
			GetViewport().SetInputAsHandled();
		}
	}
}
