using System.Collections.Generic;
using Godot;

namespace Movement.UI;

/// <summary>
/// The main menu's heading (docs/main-menu.md). <see cref="Play"/> shows "Move me not" and, after
/// <see cref="HoldTime"/>, slams the words together: "Move" and "not" crash into "me", the "t" crushes the
/// "o" against the "n" and the "o" bursts into pieces. "n" and "t" bounce back, and one piece of the "o" hops
/// over the "n" and lands in the gap as the apostrophe of "Moveme'nt". Until <see cref="Play"/>, and once it
/// is over, it shows "Moveme'nt". Drawn with the font, colours, outline and shadow of <see cref="Style"/>.
/// </summary>
[Tool]
public partial class MenuTitle : Control
{
	/// <summary>Font, size, colours, outline and shadow of the heading.</summary>
	[Export]
	public LabelSettings? Style
	{
		get => _style;
		set
		{
			_style = value;
			UpdateMinimumSize();
			QueueRedraw();
		}
	}

	/// <summary>Seconds "Move me not" is shown before the words crash together.</summary>
	[Export] public float HoldTime = 1f;

	// Phases after the hold, in seconds.
	private const float WindupTime = 0.18f; // "Move" and "not" pull back
	private const float SlamTime = 0.12f; // ... and slam into "me"
	private const float CrushTime = 0.07f; // the "t" crushes the "o" against the "n"
	private const float RecoilTime = 0.32f; // "n" and "t" bounce back to make room for the apostrophe
	private const float FlightTime = 0.42f; // the apostrophe hops over the "n"
	private const float LandTime = 0.2f; // ... and squashes as it lands
	private const float SquashTime = 0.22f; // the letters hit at the slam squash and spring back
	private const float ShakeTime = 0.4f;
	private const float ShardLife = 1.1f;

	// Distances and forces as fractions of the font size, so the animation scales with the heading.
	private const float Pullback = 0.12f;
	private const float CrushedWidth = 0.3f; // of the "o"'s width when it bursts
	private const float HopHeight = 0.9f;
	private const float ShakeAmount = 0.05f;
	private const float Gravity = 22f;

	private const float Done = 1000f;

	private LabelSettings? _style;
	private float _time = Done;
	private readonly List<Shard> _shards = new();
	private readonly RandomNumberGenerator _rng = new();

	private float SlamStart => HoldTime + WindupTime;
	private float ImpactTime => SlamStart + SlamTime;
	private float BurstTime => ImpactTime + CrushTime;
	private float EndTime => BurstTime + Mathf.Max(RecoilTime, FlightTime + LandTime);

	/// <summary>Starts over with "Move me not".</summary>
	public void Play()
	{
		_time = 0f;
		_shards.Clear();
		QueueRedraw();
	}

	/// <summary>Skips to "Moveme'nt".</summary>
	public void Finish()
	{
		_time = Done;
		_shards.Clear();
		QueueRedraw();
	}

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		UpdateMinimumSize();
	}

	public override Vector2 _GetMinimumSize()
	{
		Metrics m = Measure();
		return new Vector2(Mathf.Max(m.StartWidth, m.EndWidth), m.Ascent + m.Descent);
	}

	public override void _Process(double delta)
	{
		if (Engine.IsEditorHint() || (_time >= Done && _shards.Count == 0))
			return;

		// Clamped so a loading hitch while the menu opens doesn't skip the crash.
		float dt = Mathf.Min((float)delta, 1f / 20f);

		if (_time < Done)
		{
			float before = _time;
			_time += dt;
			if (before < BurstTime && _time >= BurstTime)
				Burst();
			if (_time > EndTime)
				_time = Done;
		}

		float gravity = Gravity * Measure().FontSize;
		for (int i = _shards.Count - 1; i >= 0; i--)
		{
			Shard s = _shards[i];
			s.Age += dt;
			if (s.Age >= ShardLife)
			{
				_shards.RemoveAt(i);
				continue;
			}
			s.Velocity.Y += gravity * dt;
			s.Position += s.Velocity * dt;
			s.Rotation += s.Spin * dt;
		}

		QueueRedraw();
	}

	public override void _Draw()
	{
		Metrics m = Measure();
		float t = _time;
		float fs = m.FontSize;

		// Left ends of the pieces on the baseline: "Move me not" at the start, "Moveme'nt" at the end, and the
		// "n" against "me" at the moment of impact.
		float startLeft = (Size.X - m.StartWidth) / 2f;
		float moveStart = startLeft;
		float meStart = moveStart + m.Move + m.Space;
		float nStart = meStart + m.Me + m.Space;

		float endLeft = (Size.X - m.EndWidth) / 2f;
		float moveEnd = endLeft;
		float meEnd = moveEnd + m.Move;
		float aposEnd = meEnd + m.Me;
		float nEnd = aposEnd + m.Apostrophe;
		float tEnd = nEnd + m.N;
		float nImpact = meEnd + m.Me;

		float pull = Pullback * fs;
		float windup = EaseOut(Phase(t, HoldTime, WindupTime));
		float slam = EaseIn(Phase(t, SlamStart, SlamTime));
		float crush = EaseOut(Phase(t, ImpactTime, CrushTime));
		float recoil = EaseOutBack(Phase(t, BurstTime, RecoilTime));
		bool burst = t >= BurstTime;

		float moveX = Mathf.Lerp(moveStart - pull * windup, moveEnd, slam);
		float meX = Mathf.Lerp(meStart, meEnd, slam);
		float nX = burst
			? Mathf.Lerp(nImpact, nEnd, recoil)
			: Mathf.Lerp(nStart + pull * windup, nImpact, slam);
		float oScale = Mathf.Lerp(1f, CrushedWidth, crush);
		float tX = burst
			? Mathf.Lerp(nImpact + m.N + m.O * CrushedWidth, tEnd, recoil)
			: nX + m.N + m.O * oScale;

		Vector2 shake = Shake(t, fs);
		// Hit from the side, the letters squeeze narrow and tall.
		Vector2 impactSquash = Squash(Phase(t, ImpactTime, SquashTime), -0.1f);
		float y = m.Baseline(Size.Y) + m.MidY;

		DrawPiece(m, "Move", new Vector2(moveX + m.Move / 2f, y) + shake, 0f, impactSquash);
		DrawPiece(m, "me", new Vector2(meX + m.Me / 2f, y) + shake, 0f, impactSquash);
		DrawPiece(m, "n", new Vector2(nX + m.N / 2f, y) + shake, 0f, impactSquash);
		if (!burst)
		{
			// Crushed sideways, the "o" bulges up and down.
			var scale = new Vector2(oScale, 1f + (1f - oScale) * 0.4f);
			DrawPiece(m, "o", new Vector2(nX + m.N + m.O * oScale / 2f, y) + shake, 0f, scale);
		}
		DrawPiece(m, "t", new Vector2(tX + m.T / 2f, y) + shake, 0f, Vector2.One);

		if (burst)
		{
			// The apostrophe flies from where the "o" burst, over the "n", into the gap after "me".
			var from = new Vector2(nImpact + m.N + m.O * CrushedWidth / 2f, y);
			var to = new Vector2(aposEnd + m.Apostrophe / 2f, y);
			float flight = Phase(t, BurstTime, FlightTime);
			Vector2 pos = from.Lerp(to, flight);
			pos.Y -= HopHeight * fs * 4f * flight * (1f - flight);
			float spin = -Mathf.Tau * (1f - EaseOut(flight));
			Vector2 scale = Vector2.One * Mathf.Lerp(0.6f, 1f, flight) * Squash(Phase(t, BurstTime + FlightTime, LandTime), 0.3f);
			DrawPiece(m, "'", pos + shake, spin, scale);
		}

		foreach (Shard s in _shards)
			DrawShard(m, s);
	}

	/// <summary>Breaks the crushed "o" into pieces of its ring and a few chips.</summary>
	private void Burst()
	{
		Metrics m = Measure();
		float fs = m.FontSize;
		float endLeft = (Size.X - m.EndWidth) / 2f;
		float nImpact = endLeft + m.Move + m.Me;
		var center = new Vector2(nImpact + m.N + m.O * CrushedWidth / 2f, m.Baseline(Size.Y) - m.ORadius - m.OThickness / 2f);

		const int pieces = 7;
		float startAngle = _rng.RandfRange(0f, Mathf.Tau);
		for (int i = 0; i < pieces; i++)
		{
			float span = Mathf.Tau / pieces * _rng.RandfRange(0.6f, 0.95f);
			float from = startAngle + Mathf.Tau * i / pieces;
			float mid = from + span / 2f;
			var dir = new Vector2(Mathf.Cos(mid), Mathf.Sin(mid));
			// Squeezed from the sides, the pieces mostly fly up and down.
			Vector2 velocity = new Vector2(dir.X * 0.6f, dir.Y * 1.3f).Normalized() * fs * _rng.RandfRange(4f, 8f);
			velocity.Y -= fs * 3f;
			_shards.Add(new Shard
			{
				Position = center + new Vector2(dir.X * m.ORadius * CrushedWidth, dir.Y * m.ORadius * 1.25f),
				Velocity = velocity,
				Spin = _rng.RandfRange(-14f, 14f),
				From = from,
				To = from + span,
				Mid = mid,
			});
		}

		const int chips = 10;
		for (int i = 0; i < chips; i++)
		{
			float angle = _rng.RandfRange(0f, Mathf.Tau);
			Vector2 velocity = Vector2.FromAngle(angle) * fs * _rng.RandfRange(4f, 11f);
			velocity.Y -= fs * 3f;
			_shards.Add(new Shard
			{
				Position = center,
				Velocity = velocity,
				Chip = true,
				Radius = fs * _rng.RandfRange(0.03f, 0.055f),
			});
		}
	}

	/// <summary>Draws <paramref name="text"/> centred on <paramref name="center"/>, turned and scaled about its centre.</summary>
	private void DrawPiece(Metrics m, string text, Vector2 center, float rotation, Vector2 scale)
	{
		var pivot = new Vector2(m.Font.GetStringSize(text, HorizontalAlignment.Left, -1f, m.FontSize).X / 2f, m.MidY);
		DrawSetTransformMatrix(new Transform2D(rotation, scale, 0f, center) * new Transform2D(0f, -pivot));

		LabelSettings? style = _style;
		Color color = style?.FontColor ?? Colors.White;
		int outline = style?.OutlineSize ?? 0;
		int shadow = style?.ShadowSize ?? 0;
		Color shadowColor = style?.ShadowColor ?? Colors.Transparent;
		Vector2 shadowOffset = style?.ShadowOffset ?? Vector2.Zero;

		if (shadowColor.A > 0f)
		{
			if (shadow > 0)
				DrawStringOutline(m.Font, shadowOffset, text, HorizontalAlignment.Left, -1f, m.FontSize, shadow, shadowColor);
			DrawString(m.Font, shadowOffset, text, HorizontalAlignment.Left, -1f, m.FontSize, shadowColor);
		}
		if (outline > 0)
			DrawStringOutline(m.Font, Vector2.Zero, text, HorizontalAlignment.Left, -1f, m.FontSize, outline, style!.OutlineColor);
		DrawString(m.Font, Vector2.Zero, text, HorizontalAlignment.Left, -1f, m.FontSize, color);

		DrawSetTransformMatrix(Transform2D.Identity);
	}

	private void DrawShard(Metrics m, Shard s)
	{
		LabelSettings? style = _style;
		float fade = 1f - Mathf.SmoothStep(0.6f, 1f, s.Age / ShardLife);
		Color color = (style?.FontColor ?? Colors.White) * new Color(1f, 1f, 1f, fade);
		Color outlineColor = (style?.OutlineColor ?? Colors.Black) * new Color(1f, 1f, 1f, fade);
		Color shadowColor = (style?.ShadowColor ?? Colors.Transparent) * new Color(1f, 1f, 1f, fade);
		Vector2 shadowOffset = style?.ShadowOffset ?? Vector2.Zero;
		float outline = style?.OutlineSize ?? 0;

		if (s.Chip)
		{
			DrawCircle(s.Position + shadowOffset, s.Radius + outline / 4f, shadowColor);
			DrawCircle(s.Position, s.Radius + outline / 4f, outlineColor);
			DrawCircle(s.Position, s.Radius, color);
			return;
		}

		// A piece of the ring, turning about its own middle.
		DrawSetTransform(s.Position, s.Rotation);
		Vector2 ring = -Vector2.FromAngle(s.Mid) * m.ORadius;
		float width = m.OThickness;
		DrawArc(ring + shadowOffset, m.ORadius, s.From, s.To, 8, shadowColor, width + outline / 2f, true);
		DrawArc(ring, m.ORadius, s.From, s.To, 8, outlineColor, width + outline / 2f, true);
		DrawArc(ring, m.ORadius, s.From, s.To, 8, color, width, true);
		DrawSetTransform(Vector2.Zero);
	}

	private Vector2 Shake(float t, float fontSize)
	{
		float p = Phase(t, ImpactTime, ShakeTime);
		if (p <= 0f || p >= 1f)
			return Vector2.Zero;
		float amount = ShakeAmount * fontSize * (1f - p) * (1f - p);
		return new Vector2(Mathf.Sin(t * 90f), Mathf.Cos(t * 71f) * 0.6f) * amount;
	}

	/// <summary>Squashed flat at the start (narrow and tall for a negative <paramref name="amount"/>), springing back to <see cref="Vector2.One"/> with a wobble.</summary>
	private static Vector2 Squash(float p, float amount)
	{
		if (p <= 0f || p >= 1f)
			return Vector2.One;
		float k = Mathf.Cos(p * Mathf.Pi * 1.5f) * (1f - p) * amount;
		return new Vector2(1f + k, 1f - k);
	}

	/// <summary>How far <paramref name="t"/> is through the phase from <paramref name="start"/>, from 0 to 1.</summary>
	private static float Phase(float t, float start, float duration) => Mathf.Clamp((t - start) / duration, 0f, 1f);

	private static float EaseIn(float p) => p * p * p;

	private static float EaseOut(float p) => 1f - (1f - p) * (1f - p);

	private static float EaseOutBack(float p)
	{
		const float c1 = 1.70158f;
		const float c3 = c1 + 1f;
		float q = p - 1f;
		return 1f + c3 * q * q * q + c1 * q * q;
	}

	private Metrics Measure()
	{
		Font font = _style?.Font ?? GetThemeDefaultFont();
		int size = _style?.FontSize ?? GetThemeDefaultFontSize();
		return new Metrics(font, size);
	}

	/// <summary>Widths of the pieces and the vertical metrics of the font, in pixels.</summary>
	private readonly struct Metrics
	{
		public readonly Font Font;
		public readonly int FontSize;
		public readonly float Move, Me, N, O, T, Apostrophe, Space;
		public readonly float Ascent, Descent;
		/// <summary>Centre of the line box relative to the baseline.</summary>
		public readonly float MidY;
		/// <summary>Radius to the middle of the "o"'s ring, and the ring's thickness (approximations of the glyph).</summary>
		public readonly float ORadius, OThickness;

		public Metrics(Font font, int fontSize)
		{
			Font = font;
			FontSize = fontSize;
			Move = Width("Move");
			Me = Width("me");
			N = Width("n");
			O = Width("o");
			T = Width("t");
			Apostrophe = Width("'");
			Space = Width(" ");
			Ascent = font.GetAscent(fontSize);
			Descent = font.GetDescent(fontSize);
			MidY = (Descent - Ascent) / 2f;
			OThickness = fontSize * 0.08f;
			ORadius = O * 0.42f - OThickness / 2f;

			float Width(string text) => font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize).X;
		}

		public float StartWidth => Move + Space + Me + Space + N + O + T;
		public float EndWidth => Move + Me + Apostrophe + N + T;

		/// <summary>The baseline for the line centred in a control <paramref name="height"/> tall.</summary>
		public float Baseline(float height) => (height - Ascent - Descent) / 2f + Ascent;
	}

	private sealed class Shard
	{
		public Vector2 Position;
		public Vector2 Velocity;
		public float Rotation;
		public float Spin;
		/// <summary>A chip is a small dot; otherwise the shard is the piece of the "o"'s ring from <see cref="From"/> to <see cref="To"/>.</summary>
		public bool Chip;
		public float Radius;
		public float From, To, Mid;
		public float Age;
	}
}
