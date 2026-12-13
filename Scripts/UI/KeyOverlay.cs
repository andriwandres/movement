using Godot;

namespace Movement.UI;

/// <summary>
/// Autoload with a translucent overlay of the main keys in the top-left corner (docs/key-overlay.md). The keys
/// sit where they are on a QWERTY keyboard, each key lights up while its action is held and has its function
/// written next to it. Right of R and F is a mouse whose wheel flashes when the wheel jumps. The main menu hides it like the other HUD layers.
/// </summary>
public partial class KeyOverlay : CanvasLayer
{
	/// <summary>The side of its key a function text is written on.</summary>
	private enum Side { Above, Left, Below, Right }

	/// <summary>Key cap text, input action that lights it, what it does, and where that is written.</summary>
	private static readonly (string Key, string Action, string Function, Side Side)[] Keys =
	{
		("W", "move_forward", "Forward", Side.Above),
		("A", "move_left", "Left", Side.Left),
		("S", "move_back", "Back", Side.Below),
		("D", "move_right", "Right", Side.Right),
		("F", "flip", "Flip", Side.Right),
		("SPACE", "jump", "Jump / Vault / Climb", Side.Right),
		("R", "respawn", "Respawn", Side.Right),
		("CTRL", "crouch", "Crouch", Side.Right),
		("C", "checkpoint", "Set checkpoint", Side.Right),
	};

	// Indices into Keys, for the layout.
	private const int W = 0, A = 1, S = 2, D = 3, F = 4, Space = 5, R = 6, Ctrl = 7, C = 8;

	/// <summary>Top-left corner of the overlay.</summary>
	private static readonly Vector2 Origin = new(16, 12);
	/// <summary>
	/// How much larger than its base sizes the overlay is drawn. Scales every size below, the fonts, borders and
	/// corners too, so the text stays sharp instead of being stretched.
	/// </summary>
	private const float UiScale = 1.5f;
	/// <summary>Size of a one-letter key cap.</summary>
	private static readonly Vector2 CapSize = new Vector2(34, 32) * UiScale;
	/// <summary>Space between neighbouring caps.</summary>
	private const float KeyGap = 4f * UiScale;
	/// <summary>Space between a cap and its function text.</summary>
	private const float LabelGap = 6f * UiScale;
	/// <summary>Width of the mouse; it is as tall as the R and F rows together.</summary>
	private const float MouseWidth = 44f * UiScale;
	/// <summary>What the mouse wheel does; scrolling down is bound to <c>jump</c>, scrolling up to nothing.</summary>
	private const string WheelFunction = "Jump / Vault / Climb";
	/// <summary>
	/// Seconds the wheel stays lit after a scroll. A wheel step presses and releases <c>jump</c> within one
	/// frame, so unlike the keys it cannot light while held.
	/// </summary>
	private const float WheelFlashTime = 0.15f;

	/// <summary>Same orange as the hovered buttons of the main menu.</summary>
	private static readonly Color Accent = new(0.85f, 0.45f, 0.15f);

	private readonly PanelContainer[] _caps = new PanelContainer[Keys.Length];
	private readonly Label[] _capLabels = new Label[Keys.Length];
	private readonly Label[] _functionLabels = new Label[Keys.Length];
	private readonly bool[] _pressed = new bool[Keys.Length];

	private MouseIcon _mouse = null!;
	private Label _wheelLabel = null!;
	private float _wheelTimer;

	private StyleBoxFlat _capIdle = null!;
	private StyleBoxFlat _capPressed = null!;
	private LabelSettings _capTextIdle = null!;
	private LabelSettings _capTextPressed = null!;
	private LabelSettings _functionIdle = null!;
	private LabelSettings _functionPressed = null!;

	public override void _Ready()
	{
		Layer = 10;

		_capIdle = MakeCapStyle(new Color(0.08f, 0.08f, 0.1f, 0.45f), new Color(1, 1, 1, 0.35f));
		_capPressed = MakeCapStyle(new Color(Accent, 0.85f), new Color(1, 1, 1, 0.9f));
		_capTextIdle = MakeText(16f, new Color(1, 1, 1, 0.6f));
		_capTextPressed = MakeText(16f, Colors.White);
		_functionIdle = MakeText(15f, new Color(1, 1, 1, 0.55f));
		_functionPressed = MakeText(15f, Colors.White);

		var root = new Control { Position = Origin, MouseFilter = Control.MouseFilterEnum.Ignore };
		AddChild(root);

		for (int i = 0; i < Keys.Length; i++)
		{
			var cap = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
			cap.AddThemeStyleboxOverride("panel", _capIdle);
			var capLabel = new Label
			{
				Text = Keys[i].Key,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				LabelSettings = _capTextIdle,
			};
			cap.AddChild(capLabel);
			root.AddChild(cap);

			var function = new Label { Text = Keys[i].Function, LabelSettings = _functionIdle };
			root.AddChild(function);

			_caps[i] = cap;
			_capLabels[i] = capLabel;
			_functionLabels[i] = function;
		}

		_mouse = new MouseIcon
		{
			Idle = _capIdle,
			Lit = _capPressed,
			UiScale = UiScale,
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		root.AddChild(_mouse);
		_wheelLabel = new Label { Text = WheelFunction, LabelSettings = _functionIdle };
		root.AddChild(_wheelLabel);

		Layout();
	}

	public override void _Input(InputEvent @event)
	{
		// Only watches: the player reads the same event in its own _UnhandledInput.
		if (@event is InputEventMouseButton && @event.IsActionPressed("jump"))
			_wheelTimer = WheelFlashTime;
	}

	public override void _Process(double delta)
	{
		for (int i = 0; i < Keys.Length; i++)
		{
			bool pressed = Input.IsActionPressed(Keys[i].Action);
			if (pressed == _pressed[i])
				continue;
			_pressed[i] = pressed;

			_caps[i].AddThemeStyleboxOverride("panel", pressed ? _capPressed : _capIdle);
			_capLabels[i].LabelSettings = pressed ? _capTextPressed : _capTextIdle;
			_functionLabels[i].LabelSettings = pressed ? _functionPressed : _functionIdle;
		}

		_wheelTimer = Mathf.Max(0f, _wheelTimer - (float)delta);
		bool wheelLit = _wheelTimer > 0f;
		if (wheelLit != _mouse.WheelLit)
		{
			_mouse.WheelLit = wheelLit;
			_wheelLabel.LabelSettings = wheelLit ? _functionPressed : _functionIdle;
		}
	}

	/// <summary>
	/// Places the caps as on a QWERTY keyboard, but on a grid without the stagger between the rows: W over S,
	/// R over F, C in the row below, one key right of D (between D and F), and the space bar in the row below C,
	/// starting under D. CTRL is in the space bar's row at the left edge, with "Crouch" between it and the space
	/// bar; if that text is too long, the space bar starts later. "Forward" is in the number row above W, "Back"
	/// in the Z row below S. D and F (and R with F) are pushed apart to make room for "Right".
	/// </summary>
	private void Layout()
	{
		float unit = CapSize.X + KeyGap;
		float textHeight = _functionLabels[W].GetMinimumSize().Y;

		float qRow = textHeight + LabelGap;
		float aRow = qRow + CapSize.Y + KeyGap;
		float zRow = aRow + CapSize.Y + KeyGap;
		float spaceRow = zRow + CapSize.Y + KeyGap;

		float a = _functionLabels[A].GetMinimumSize().X + LabelGap;
		float d = a + 2 * unit;
		float f = d + CapSize.X + LabelGap + _functionLabels[D].GetMinimumSize().X + 2 * LabelGap;

		PlaceCap(W, new Vector2(a + unit, qRow), CapSize.X);
		PlaceCap(R, new Vector2(f, qRow), CapSize.X);
		PlaceCap(A, new Vector2(a, aRow), CapSize.X);
		PlaceCap(S, new Vector2(a + unit, aRow), CapSize.X);
		PlaceCap(D, new Vector2(d, aRow), CapSize.X);
		PlaceCap(F, new Vector2(f, aRow), CapSize.X);
		PlaceCap(C, new Vector2(d + unit, zRow), CapSize.X);
		float ctrlWidth = 1.5f * CapSize.X;
		float space = Mathf.Max(d, ctrlWidth + LabelGap + _functionLabels[Ctrl].GetMinimumSize().X + 2 * LabelGap);
		PlaceCap(Ctrl, new Vector2(0, spaceRow), ctrlWidth);
		PlaceCap(Space, new Vector2(space, spaceRow), f + CapSize.X - space);

		// The mouse, right of R and F and their texts, as tall as their two rows; its text is level with the wheel.
		float rightTexts = Mathf.Max(_functionLabels[R].GetMinimumSize().X, _functionLabels[F].GetMinimumSize().X);
		var mouse = new Vector2(f + CapSize.X + LabelGap + rightTexts + 3 * LabelGap, qRow);
		_mouse.Position = mouse;
		_mouse.Size = new Vector2(MouseWidth, 2 * CapSize.Y + KeyGap);
		Vector2 text = _wheelLabel.GetMinimumSize();
		_wheelLabel.Size = text;
		_wheelLabel.Position = new Vector2(
			mouse.X + MouseWidth + _mouse.LeaderLength + LabelGap / 2, mouse.Y + _mouse.WheelCenterY - text.Y / 2);
	}

	/// <summary>Puts key <paramref name="i"/> at <paramref name="position"/> and its text on its side of it.</summary>
	private void PlaceCap(int i, Vector2 position, float width)
	{
		var size = new Vector2(width, CapSize.Y);
		_caps[i].CustomMinimumSize = size;
		_caps[i].Position = position;
		_caps[i].Size = size;

		Label label = _functionLabels[i];
		Vector2 text = label.GetMinimumSize();
		label.Size = text;
		label.Position = Keys[i].Side switch
		{
			Side.Above => new Vector2(position.X + (size.X - text.X) / 2, position.Y - LabelGap - text.Y),
			Side.Below => new Vector2(position.X + (size.X - text.X) / 2, position.Y + size.Y + LabelGap),
			Side.Left => new Vector2(position.X - LabelGap - text.X, position.Y + (size.Y - text.Y) / 2),
			_ => new Vector2(position.X + size.X + LabelGap, position.Y + (size.Y - text.Y) / 2),
		};
	}

	private static StyleBoxFlat MakeCapStyle(Color fill, Color border)
	{
		var style = new StyleBoxFlat { BgColor = fill, BorderColor = border };
		style.SetBorderWidthAll(Mathf.RoundToInt(2 * UiScale));
		style.SetCornerRadiusAll(Mathf.RoundToInt(5 * UiScale));
		return style;
	}

	/// <summary>Text of <paramref name="size"/> pixels at base size, scaled by <see cref="UiScale"/>.</summary>
	private static LabelSettings MakeText(float size, Color color) => new()
	{
		FontSize = Mathf.RoundToInt(size * UiScale),
		FontColor = color,
		OutlineSize = Mathf.RoundToInt(4 * UiScale),
		OutlineColor = new Color(0, 0, 0, 0.6f),
	};
}
