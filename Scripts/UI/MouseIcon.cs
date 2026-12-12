using Godot;

namespace Movement.UI;

/// <summary>
/// A mouse drawn in the style of the key caps of <see cref="KeyOverlay"/>: a body round at the top, the split
/// between the two buttons, and the wheel between them, which lights up while <see cref="WheelLit"/>.
/// </summary>
public partial class MouseIcon : Control
{
	/// <summary>Cap style the body and the dark wheel are drawn with.</summary>
	public StyleBoxFlat Idle = null!;
	/// <summary>Cap style of the lit wheel.</summary>
	public StyleBoxFlat Lit = null!;

	/// <summary>How much larger than the base sizes below the mouse is drawn; set to the overlay's scale.</summary>
	public float UiScale = 1f;

	private const float BaseWheelWidth = 10f;
	private const float BaseWheelHeight = 18f;
	private const float BaseWheelTop = 8f;
	private const float BaseLineWidth = 2f;
	private const float BaseDotRadius = 2.5f;
	private const float BaseLeaderLength = 12f;
	/// <summary>Where the buttons end, as a fraction of the height.</summary>
	private const float ButtonsFraction = 0.45f;

	private float WheelWidth => BaseWheelWidth * UiScale;
	private float WheelHeight => BaseWheelHeight * UiScale;
	private float WheelTop => BaseWheelTop * UiScale;
	private float LineWidth => BaseLineWidth * UiScale;

	/// <summary>
	/// How far the callout line from the wheel reaches past the right edge of the body; the wheel's text starts
	/// there, so the line ties it to the wheel rather than the right button it crosses.
	/// </summary>
	public float LeaderLength => BaseLeaderLength * UiScale;

	/// <summary>Height of the wheel's centre from the top, for the text next to it.</summary>
	public float WheelCenterY => WheelTop + WheelHeight / 2;

	public bool WheelLit
	{
		get => _wheelLit;
		set
		{
			_wheelLit = value;
			QueueRedraw();
		}
	}

	private bool _wheelLit;
	private StyleBoxFlat? _body;
	private StyleBoxFlat? _wheelIdle;
	private StyleBoxFlat? _wheelLitStyle;

	public override void _Draw()
	{
		_body ??= Rounded(Idle, Size.X / 2, Size.X / 2.5f);
		_wheelIdle ??= Rounded(Idle, WheelWidth / 2, WheelWidth / 2);
		_wheelLitStyle ??= Rounded(Lit, WheelWidth / 2, WheelWidth / 2);

		DrawStyleBox(_body, new Rect2(Vector2.Zero, Size));

		Color line = Idle.BorderColor;
		float center = Size.X / 2;
		float buttons = Size.Y * ButtonsFraction;
		float border = Idle.BorderWidthLeft;
		DrawLine(new Vector2(border, buttons), new Vector2(Size.X - border, buttons), line, LineWidth);
		DrawLine(new Vector2(center, border), new Vector2(center, WheelTop), line, LineWidth);
		DrawLine(new Vector2(center, WheelTop + WheelHeight), new Vector2(center, buttons), line, LineWidth);

		var wheel = new Rect2(center - WheelWidth / 2, WheelTop, WheelWidth, WheelHeight);
		DrawStyleBox(_wheelLit ? _wheelLitStyle : _wheelIdle, wheel);

		// Callout from the wheel to its text, over the right button; lit with the wheel.
		Color leader = _wheelLit ? Lit.BgColor : Idle.BorderColor;
		var from = new Vector2(wheel.End.X + LineWidth, WheelCenterY);
		var to = new Vector2(Size.X + LeaderLength, WheelCenterY);
		DrawLine(from, to, leader, LineWidth);
		DrawCircle(from, BaseDotRadius * UiScale, leader);
	}

	/// <summary>A copy of <paramref name="style"/> with the given corner radii at the top and the bottom.</summary>
	private static StyleBoxFlat Rounded(StyleBoxFlat style, float top, float bottom)
	{
		var copy = (StyleBoxFlat)style.Duplicate();
		copy.CornerRadiusTopLeft = copy.CornerRadiusTopRight = (int)top;
		copy.CornerRadiusBottomLeft = copy.CornerRadiusBottomRight = (int)bottom;
		copy.CornerDetail = 12;
		return copy;
	}
}
