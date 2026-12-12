using System.Collections.Generic;
using Godot;

namespace Movement.UI;

/// <summary>
/// Autoload with the main menu (docs/main-menu.md). The game starts with the menu open over the level, seen
/// from <see cref="Camera"/> circling high above it. While the menu is open the tree is paused, the level's
/// HUD and the key overlay are hidden and the mouse is free. <c>ui_cancel</c> (Escape) during
/// the game opens the menu again with "Resume" in place of "Play" and a "Quit" button; Escape in that menu
/// resumes.
/// </summary>
public partial class MainMenu : Node
{
	/// <summary>The orbiting camera that shows the level behind the menu.</summary>
	[Export] public Camera3D? Camera;
	/// <summary>The layer holding the menu's controls; shown only while the menu is open.</summary>
	[Export] public CanvasLayer? Ui;
	/// <summary>The heading; crashes "Move me not" into "Moveme'nt" when the game starts.</summary>
	[Export] public MenuTitle? Title;
	/// <summary>"Play" at the start, "Resume" after that.</summary>
	[Export] public Button? PlayButton;
	/// <summary>Shuts the game down; only shown once the game has started.</summary>
	[Export] public Button? QuitButton;

	/// <summary>The point the camera circles around and looks at.</summary>
	[Export] public Vector3 OrbitCenter = Vector3.Zero;
	/// <summary>Horizontal distance of the camera from <see cref="OrbitCenter"/>. The playground's walls are 64 m out.</summary>
	[Export] public float OrbitRadius = 55f;
	/// <summary>Height of the camera above <see cref="OrbitCenter"/>; above the playground's 24 m walls and 18 m crane.</summary>
	[Export] public float OrbitHeight = 32f;
	/// <summary>Seconds for one full circle.</summary>
	[Export] public float OrbitPeriod = 120f;

	public bool IsOpen { get; private set; }

	private bool _started;
	private float _angle;
	private Camera3D? _gameCamera;
	private readonly List<CanvasLayer> _hiddenLayers = new();

	public override void _Ready()
	{
		// Keeps running, and taking input, while the menu pauses the rest of the game.
		ProcessMode = ProcessModeEnum.Always;

		if (Camera != null)
		{
			Camera.TopLevel = true;
			Camera.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
		}
		if (Ui != null)
			Ui.Visible = false;

		PlayButton?.Connect(BaseButton.SignalName.Pressed, Callable.From(Close));
		QuitButton?.Connect(BaseButton.SignalName.Pressed, Callable.From(Quit));

		// Deferred: the main scene, its camera and its HUD only enter the tree after the autoloads,
		// and the player captures the mouse in its own _Ready.
		CallDeferred(MethodName.Open);
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!@event.IsActionPressed("ui_cancel"))
			return;

		if (!IsOpen)
			Open();
		else if (_started)
			Close();
		GetViewport().SetInputAsHandled();
	}

	public override void _Process(double delta)
	{
		if (!IsOpen)
			return;

		_angle = Mathf.Wrap(_angle + Mathf.Tau * (float)delta / OrbitPeriod, 0f, Mathf.Tau);
		PlaceCamera();
	}

	/// <summary>Pauses the game and shows the menu over the level.</summary>
	public void Open()
	{
		if (IsOpen)
			return;
		IsOpen = true;
		GetTree().Paused = true;

		Camera3D? current = GetViewport().GetCamera3D();
		if (current != Camera)
			_gameCamera = current;
		if (_gameCamera != null && !IsInstanceValid(_gameCamera))
			_gameCamera = FindLevelCamera(); // Freed with the level it was in, by a respawn or a level switch.
		if (_gameCamera != null)
			_gameCamera.Visible = false; // Hides the first-person hands, which would float in the level.

		if (Camera != null)
		{
			PlaceCamera();
			Camera.MakeCurrent();
		}

		HideOtherLayers();
		if (!_started)
			Title?.Play();
		if (PlayButton != null)
			PlayButton.Text = _started ? "Resume" : "Play";
		if (QuitButton != null)
			QuitButton.Visible = _started;
		if (Ui != null)
			Ui.Visible = true;

		Input.MouseMode = Input.MouseModeEnum.Visible;
		PlayButton?.GrabFocus();
	}

	/// <summary>Hides the menu and returns to the game where it was left.</summary>
	public void Close()
	{
		if (!IsOpen)
			return;
		IsOpen = false;
		_started = true;

		if (Ui != null)
			Ui.Visible = false;
		Title?.Finish(); // Played only at the start; when the menu opens again it reads "Moveme'nt".
		foreach (CanvasLayer layer in _hiddenLayers)
		{
			if (IsInstanceValid(layer))
				layer.Visible = true;
		}
		_hiddenLayers.Clear();

		if (_gameCamera == null || !IsInstanceValid(_gameCamera))
			_gameCamera = FindLevelCamera();
		if (_gameCamera != null)
		{
			_gameCamera.Visible = true;
			_gameCamera.MakeCurrent();
		}

		Input.MouseMode = Input.MouseModeEnum.Captured;
		GetTree().Paused = false;
	}

	private void Quit() => GetTree().Quit();

	/// <summary>The first camera in the level, for when the menu was opened before the level had one current.</summary>
	private Camera3D? FindLevelCamera()
	{
		Node? scene = GetTree().CurrentScene;
		if (scene == null)
			return null;
		foreach (Node node in scene.FindChildren("*", nameof(Camera3D), true, false))
			return (Camera3D)node;
		return null;
	}

	private void PlaceCamera()
	{
		if (Camera == null)
			return;

		var offset = new Vector3(Mathf.Sin(_angle) * OrbitRadius, OrbitHeight, Mathf.Cos(_angle) * OrbitRadius);
		Camera.GlobalPosition = OrbitCenter + offset;
		Camera.LookAt(OrbitCenter, Vector3.Up);
	}

	/// <summary>Hides the HUD layers of the level and of the other autoloads (the key overlay of <c>KeyOverlay</c>).</summary>
	private void HideOtherLayers()
	{
		var candidates = new List<Node>(GetTree().Root.GetChildren());
		Node? scene = GetTree().CurrentScene;
		if (scene != null)
			candidates.AddRange(scene.GetChildren());

		foreach (Node node in candidates)
		{
			if (node is CanvasLayer { Visible: true } layer && layer != Ui)
			{
				layer.Visible = false;
				_hiddenLayers.Add(layer);
			}
		}
	}
}
