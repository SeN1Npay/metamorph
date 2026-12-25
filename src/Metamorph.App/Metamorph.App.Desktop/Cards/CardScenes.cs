using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.App.Mascot;
using Metamorph.Core.Mascot;
using Metamorph.Core.Services;

namespace Metamorph.App.Desktop.Cards;

/// <summary>Рисованная подложка карточки. Кадры идут, только пока карточка на виду и ей есть чем двигаться (Moving).</summary>
internal abstract class CardScene : FrameworkElement
{
	private readonly DispatcherTimer _timer = new DispatcherTimer(DispatcherPriority.Background);

	private bool _moving;

	protected CardTheme Theme { get; }

	protected double Time { get; private set; }

	/// <summary>Включает кадры. При RDP, экономии заряда и отключённой в Windows анимации картинка остаётся неподвижной.</summary>
	public bool Moving
	{
		get => _moving;
		set
		{
			_moving = value;
			_timer.IsEnabled = value && !Motion.Reduced;
		}
	}

	protected CardScene(CardTheme theme, double fps)
	{
		Theme = theme;
		IsHitTestVisible = false;
		ClipToBounds = true;
		_timer.Interval = TimeSpan.FromSeconds(1.0 / fps);
		_timer.Tick += delegate
		{
			if (CardRing.Enabled)
			{
				Time += _timer.Interval.TotalSeconds;
				Step(_timer.Interval.TotalSeconds);
				InvalidateVisual();
			}
		};
	}

	/// <summary>Частота кадров: медленным облакам хватает нескольких, дождю нужно больше.</summary>
	public void Pace(double fps)
	{
		TimeSpan every = TimeSpan.FromSeconds(1.0 / fps);
		if (_timer.Interval != every)
		{
			_timer.Interval = every;
		}
	}

	protected virtual void Step(double dt)
	{
	}

	protected abstract void Paint(DrawingContext dc, double w, double h);

	protected override void OnRender(DrawingContext dc)
	{
		if (ActualWidth > 2.0 && ActualHeight > 2.0)
		{
			Paint(dc, ActualWidth, ActualHeight);
		}
	}

	protected static Brush Fill(Color c, double alpha = 1.0)
	{
		SolidColorBrush b = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255.0 * Math.Clamp(alpha, 0.0, 1.0)), c.R, c.G, c.B));
		b.Freeze();
		return b;
	}

	protected static Brush Down(Color top, Color bottom)
	{
		LinearGradientBrush b = new LinearGradientBrush(top, bottom, 90.0);
		b.Freeze();
		return b;
	}

	protected static void Hill(DrawingContext dc, double w, double h, Brush fill, double y, double amp, double phase, double waves)
	{
		StreamGeometry g = new StreamGeometry();
		using (StreamGeometryContext s = g.Open())
		{
			s.BeginFigure(new Point(0.0, h), isFilled: true, isClosed: true);
			for (int i = 0; i <= 40; i++)
			{
				double t = i / 40.0;
				double v = Math.Sin(phase + t * waves * Math.PI * 2.0) + 0.35 * Math.Sin(phase * 2.0 + t * waves * 11.0);
				s.LineTo(new Point(w * t, y + amp * v), isStroked: false, isSmoothJoin: true);
			}
			s.LineTo(new Point(w, h), isStroked: false, isSmoothJoin: false);
		}
		g.Freeze();
		dc.DrawGeometry(fill, null, g);
	}

	protected static double Seed(int i, int k)
	{
		double v = Math.Sin(i * 12.9898 + k * 78.233) * 43758.5453;
		return v - Math.Floor(v);
	}
}

/// <summary>Часы: небо по времени суток, днём солнце, ночью луна. Вокруг светила бегут секунды.</summary>
internal sealed class ClockScene : CardScene
{
	public const double Radius = 27.0;

	private readonly bool _seconds;

	public DateTime Now { get; set; } = DateTime.Now;

	public Point Light { get; set; }

	public ClockScene(CardTheme theme, bool seconds)
		: base(theme, 1.0)
	{
		_seconds = seconds;
	}

	public static Color Shine(CardTheme theme, bool day) => theme.Tint(day ? theme.Warm : theme.Mix(theme.Ink, theme.Second, 0.35), 0.92);

	public static bool IsDay(DateTime now) => now.Hour >= 7 && now.Hour < 20;

	protected override void Paint(DrawingContext dc, double w, double h)
	{
		bool day = IsDay(Now);
		dc.DrawRectangle(Down(Theme.Tint(day ? Theme.Second : Theme.Back, day ? 0.10 : 0.0), Theme.Tint(Theme.AccentColor, day ? 0.42 : 0.26)), null, new Rect(0.0, 0.0, w, h));
		if (!day)
		{
			for (int i = 0; i < 22; i++)
			{
				double r = 0.6 + 1.1 * Seed(i, 2);
				dc.DrawEllipse(Fill(Theme.Ink, 0.25 + 0.45 * Seed(i, 3)), null, new Point(w * Seed(i, 0), h * 0.62 * Seed(i, 1)), r, r);
			}
		}
		Color light = Shine(Theme, day);
		dc.DrawEllipse(Fill(light, 0.16), null, Light, Radius * 1.75, Radius * 1.75);
		dc.DrawEllipse(Fill(light), null, Light, Radius, Radius);
		if (_seconds)
		{
			// Шестьдесят делений: прошедшие секунды ярче.
			for (int i = 0; i < 60; i++)
			{
				double a = i / 60.0 * Math.PI * 2.0 - Math.PI / 2.0;
				bool past = i <= Now.Second;
				double r = i == Now.Second ? 2.6 : (past ? 1.5 : 1.0);
				dc.DrawEllipse(Fill(past ? light : Theme.Ink, past ? 1.0 : 0.3), null, new Point(Light.X + Math.Cos(a) * (Radius + 9.0), Light.Y + Math.Sin(a) * (Radius + 9.0)), r, r);
			}
		}
		Hill(dc, w, h, Fill(Theme.Tint(Theme.Second, 0.38)), h * 0.76, h * 0.05, 0.5, 1.1);
		Hill(dc, w, h, Fill(Theme.Tint(Theme.AccentColor, 0.22)), h * 0.86, h * 0.035, 2.4, 1.5);
	}
}

internal enum CardSky
{
	Clear,
	Partly,
	Cloudy,
	Fog,
	Rain,
	Snow,
	Storm
}

/// <summary>Погода за окном: солнце, облака, дождь, снег или гроза. В мороз холмы белые.</summary>
internal sealed class WeatherScene : CardScene
{
	public CardSky Sky { get; set; } = CardSky.Cloudy;

	public bool Frost { get; set; }

	public bool Night { get; set; }

	public double Wind { get; set; }

	public WeatherScene(CardTheme theme)
		: base(theme, 16.0)
	{
	}

	public static CardSky SkyOf(int code)
	{
		return code switch
		{
			0 => CardSky.Clear,
			1 or 2 => CardSky.Partly,
			45 or 48 => CardSky.Fog,
			>= 51 and <= 67 => CardSky.Rain,
			>= 71 and <= 77 => CardSky.Snow,
			>= 80 and <= 82 => CardSky.Rain,
			85 or 86 => CardSky.Snow,
			>= 95 => CardSky.Storm,
			_ => CardSky.Cloudy
		};
	}

	protected override void Paint(DrawingContext dc, double w, double h)
	{
		bool heavy = Sky is CardSky.Rain or CardSky.Storm;
		dc.DrawRectangle(Down(Theme.Tint(Theme.Second, heavy ? 0.12 : 0.24), Theme.Tint(Theme.AccentColor, Sky == CardSky.Clear ? 0.42 : 0.26)), null, new Rect(0.0, 0.0, w, h));
		Point sun = new Point(w - 66.0, 46.0);
		if (Sky is CardSky.Clear or CardSky.Partly)
		{
			Color c = Night ? Theme.Mix(Theme.Ink, Theme.Second, 0.3) : Theme.Warm;
			double pulse = 1.0 + 0.05 * Math.Sin(Time * 1.3);
			dc.DrawEllipse(Fill(c, 0.15), null, sun, 44.0 * pulse, 44.0 * pulse);
			dc.DrawEllipse(Fill(c), null, sun, 25.0, 25.0);
		}
		Color snow = Theme.Mix(Theme.Ink, Colors.White, 0.4);
		Hill(dc, w, h, Fill(Frost ? Theme.Mix(Theme.Tint(Theme.Second, 0.4), snow, 0.30) : Theme.Tint(Theme.Second, 0.42)), h * 0.80, h * 0.05, 0.9, 1.2);
		Hill(dc, w, h, Fill(Frost ? Theme.Mix(Theme.Tint(Theme.AccentColor, 0.2), snow, 0.14) : Theme.Tint(Theme.AccentColor, 0.24)), h * 0.90, h * 0.035, 2.7, 1.6);
		double drift = Math.Clamp(Wind, 0.0, 60.0) / 60.0;
		if (Sky is CardSky.Rain or CardSky.Storm or CardSky.Snow)
		{
			Pen rain = new Pen(Fill(Theme.Mix(Theme.Second, Theme.Ink, 0.4), 0.7), 1.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
			rain.Freeze();
			Brush flake = Fill(snow, 0.9);
			for (int i = 0; i < 26; i++)
			{
				double speed = Sky == CardSky.Snow ? 0.10 + 0.09 * Seed(i, 2) : 0.9 + 0.5 * Seed(i, 2);
				double t = (Seed(i, 1) + Time * speed) % 1.0;
				double x = w * (0.62 + 0.42 * Seed(i, 0)) - t * h * drift * 0.5;
				double y = 50.0 + t * (h - 50.0);
				if (Sky == CardSky.Snow)
				{
					double r = 1.2 + 1.7 * Seed(i, 3);
					dc.DrawEllipse(flake, null, new Point(x + Math.Sin(Time + i) * 5.0, y), r, r);
				}
				else
				{
					dc.DrawLine(rain, new Point(x, y), new Point(x - 7.0 * drift, y + 9.0));
				}
			}
		}
		if (Sky == CardSky.Fog)
		{
			for (int i = 0; i < 5; i++)
			{
				double x = w * 0.5 + Math.Sin(Time * 0.3 + i * 1.7) * 14.0 - i % 2 * 26.0;
				dc.DrawRoundedRectangle(Fill(Theme.Ink, 0.16 + 0.05 * (i % 3)), null, new Rect(x, 26.0 + i * 15.0, 130.0 - i * 9.0, 8.0), 4.0, 4.0);
			}
		}
		else if (Sky != CardSky.Clear)
		{
			double s = Math.Sin(Time * 0.35);
			Color c = Theme.Mix(Theme.Tint(Theme.Second, 0.5), Theme.Ink, heavy ? 0.12 : 0.34);
			if (Sky != CardSky.Partly)
			{
				Cloud(dc, w - 122.0 - s * 7.0, 50.0, 0.72, Theme.Mix(c, Theme.Back, 0.35));
			}
			Cloud(dc, w - 78.0 + s * 9.0, 60.0, 1.0, c);
		}
		if (Sky == CardSky.Storm && Time % 5.0 < 0.35)
		{
			StreamGeometry g = new StreamGeometry();
			using (StreamGeometryContext c = g.Open())
			{
				c.BeginFigure(new Point(w - 74.0, 66.0), isFilled: true, isClosed: true);
				c.PolyLineTo(new[] { new Point(w - 92.0, 96.0), new Point(w - 80.0, 96.0), new Point(w - 88.0, 122.0), new Point(w - 62.0, 88.0), new Point(w - 74.0, 88.0), new Point(w - 62.0, 66.0) }, isStroked: false, isSmoothJoin: false);
			}
			g.Freeze();
			dc.DrawGeometry(Fill(Theme.Warm), null, g);
		}
	}

	private static void Cloud(DrawingContext dc, double x, double y, double k, Color color)
	{
		GeometryGroup g = new GeometryGroup { FillRule = FillRule.Nonzero };
		g.Children.Add(new EllipseGeometry(new Point(x - 24.0 * k, y - 8.0 * k), 17.0 * k, 17.0 * k));
		g.Children.Add(new EllipseGeometry(new Point(x + 2.0 * k, y - 19.0 * k), 24.0 * k, 24.0 * k));
		g.Children.Add(new EllipseGeometry(new Point(x + 28.0 * k, y - 7.0 * k), 16.0 * k, 16.0 * k));
		g.Children.Add(new RectangleGeometry(new Rect(x - 41.0 * k, y - 11.0 * k, 85.0 * k, 20.0 * k), 10.0 * k, 10.0 * k));
		g.Freeze();
		dc.DrawGeometry(Fill(color), null, g);
	}
}

/// <summary>Пластинка видна целиком, обложка на ней вместо этикетки. Пока играет музыка, она крутится, а игла идёт от края к середине.</summary>
internal sealed class VinylScene : CardScene
{
	private double _angle;

	private double _arm = -1.0;

	private double _armTo = -1.0;

	private Brush? _label;

	private ImageSource? _art;

	public ImageSource? Art
	{
		get => _art;
		set
		{
			_art = value;
			_label = null;
			InvalidateVisual();
		}
	}

	public VinylScene(CardTheme theme)
		: base(theme, 24.0)
	{
	}

	/// <summary>Место иглы: 0 начало дорожки, 1 конец, меньше нуля игла снята с пластинки.</summary>
	public void Needle(double at)
	{
		_armTo = at;
		if (!Moving && Math.Abs(_arm - at) > 0.002)
		{
			_arm = at;
			InvalidateVisual();
		}
	}

	protected override void Step(double dt)
	{
		_angle = (_angle + dt * 60.0) % 360.0;
		_arm += (_armTo - _arm) * (1.0 - Math.Exp(-5.0 * dt));
	}

	protected override void Paint(DrawingContext dc, double w, double h)
	{
		double r = h / 2.0 - 1.0;
		Point c = new Point(r + 1.0, h / 2.0);
		dc.DrawEllipse(Fill(Color.FromRgb(22, 20, 27)), Line(Colors.White, 0.28, 1.2), c, r, r);
		Pen groove = Line(Colors.White, 0.1, 1.0);
		double label = r * 0.64;
		for (double g = label + 4.0; g < r - 2.0; g += 4.0)
		{
			dc.DrawEllipse(null, groove, c, g, g);
		}
		dc.PushTransform(new RotateTransform(_angle, c.X, c.Y));
		if (_label == null)
		{
			_label = _art != null ? new ImageBrush(_art) { Stretch = Stretch.UniformToFill } : Theme.AccentGradient;
			if (_label.CanFreeze)
			{
				_label.Freeze();
			}
		}
		// Два блика на дорожках: по ним видно вращение.
		Pen shine = Line(Colors.White, 0.2, r - label - 5.0);
		double middle = (r + label) / 2.0;
		for (int i = 0; i < 2; i++)
		{
			dc.PushTransform(new RotateTransform(i * 180.0 + 20.0, c.X, c.Y));
			StreamGeometry s = new StreamGeometry();
			using (StreamGeometryContext x = s.Open())
			{
				x.BeginFigure(new Point(c.X + middle * Math.Cos(-0.22), c.Y + middle * Math.Sin(-0.22)), isFilled: false, isClosed: false);
				x.ArcTo(new Point(c.X + middle * Math.Cos(0.22), c.Y + middle * Math.Sin(0.22)), new Size(middle, middle), 0.0, isLargeArc: false, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
			}
			s.Freeze();
			dc.DrawGeometry(null, shine, s);
			dc.Pop();
		}
		dc.DrawEllipse(_label, null, c, label, label);
		dc.Pop();
		dc.DrawEllipse(null, Line(Color.FromRgb(22, 20, 27), 0.9, 2.0), c, label, label);
		dc.DrawEllipse(Fill(Color.FromRgb(22, 20, 27)), Line(Colors.White, 0.7, 1.5), c, 3.5, 3.5);
		if (w >= h + 10.0)
		{
			Arm(dc, c, r, label, w);
		}
	}

	private void Arm(DrawingContext dc, Point c, double r, double label, double w)
	{
		// Снятая игла стоит рядом с пластинкой, играющая лежит на дорожках.
		double lifted = Math.Clamp(-_arm, 0.0, 1.0);
		double far = r - 4.0 - (r - label - 8.0) * Math.Clamp(_arm, 0.0, 1.0) + lifted * 12.0;
		double turn = 0.62 - lifted * 0.12;
		Point pivot = new Point(w - 7.0, c.Y - r * 0.74);
		Point tip = new Point(Math.Min(w - 5.0, c.X + far * Math.Cos(turn)), c.Y + far * Math.Sin(turn));
		Point elbow = new Point(w - 7.0, c.Y + r * 0.12);
		StreamGeometry s = new StreamGeometry();
		using (StreamGeometryContext x = s.Open())
		{
			x.BeginFigure(pivot, isFilled: false, isClosed: false);
			x.QuadraticBezierTo(elbow, tip, isStroked: true, isSmoothJoin: true);
		}
		s.Freeze();
		dc.DrawGeometry(null, Line(Color.FromRgb(22, 20, 27), 0.55, 5.0), s);
		dc.DrawGeometry(null, Line(Color.FromRgb(236, 232, 240), 1.0, 2.6), s);
		dc.DrawEllipse(Theme.AccentGradient, Line(Color.FromRgb(22, 20, 27), 0.55, 1.5), tip, 4.2, 4.2);
		dc.DrawEllipse(Fill(Color.FromRgb(236, 232, 240)), Line(Color.FromRgb(22, 20, 27), 0.55, 1.5), pivot, 5.5, 5.5);
	}

	private static Pen Line(Color color, double alpha, double thickness)
	{
		Pen pen = new Pen(Fill(color, alpha), Math.Max(0.5, thickness))
		{
			StartLineCap = PenLineCap.Round,
			EndLineCap = PenLineCap.Round
		};
		if (thickness > 8.0)
		{
			pen.StartLineCap = pen.EndLineCap = PenLineCap.Flat;
		}
		pen.Freeze();
		return pen;
	}
}

/// <summary>Сколько трека прозвучало: ровная линия с бегунком.</summary>
internal sealed class TrackLine : FrameworkElement
{
	private readonly CardTheme _theme;

	private readonly Brush _rest;

	private double _value;

	public TrackLine(CardTheme theme)
	{
		_theme = theme;
		_rest = theme.Foreground.Clone();
		_rest.Opacity = 0.28;
		_rest.Freeze();
		IsHitTestVisible = false;
	}

	public void Set(double value)
	{
		if (Math.Abs(value - _value) > 0.001)
		{
			_value = value;
			InvalidateVisual();
		}
	}

	protected override void OnRender(DrawingContext dc)
	{
		double r = ActualHeight / 2.0;
		double x = r + Math.Max(0.0, ActualWidth - ActualHeight) * Math.Clamp(_value, 0.0, 1.0);
		dc.DrawRoundedRectangle(_rest, null, new Rect(0.0, r - 2.0, ActualWidth, 4.0), 2.0, 2.0);
		dc.DrawRoundedRectangle(_theme.AccentGradient, null, new Rect(0.0, r - 2.0, x, 4.0), 2.0, 2.0);
		dc.DrawEllipse(_theme.Foreground, null, new Point(x, r), r, r);
	}
}

/// <summary>Нагрузка за последнюю минуту: у процессора, памяти и видеокарты по своей гряде холмов.</summary>
internal sealed class LoadScene : CardScene
{
	private const int Length = 48;

	private readonly List<double>[] _data = { new List<double>(), new List<double>(), new List<double>() };

	public double Top { get; set; } = 66.0;

	public LoadScene(CardTheme theme)
		: base(theme, 1.0)
	{
	}

	public void Push(params double?[] values)
	{
		for (int i = 0; i < 3; i++)
		{
			List<double> d = _data[i];
			double v = Math.Clamp(values[i] ?? 0.0, 0.0, 100.0);
			if (d.Count == 0)
			{
				d.AddRange(Enumerable.Repeat(v, Length));
			}
			d.Add(v);
			if (d.Count > Length)
			{
				d.RemoveAt(0);
			}
		}
		InvalidateVisual();
	}

	protected override void Paint(DrawingContext dc, double w, double h)
	{
		dc.DrawRectangle(Down(Theme.Tint(Theme.Back, 0.0), Theme.Tint(Theme.AccentColor, 0.20)), null, new Rect(0.0, 0.0, w, h));
		Color[] colors = Theme.LoadColors;
		// Самая высокая гряда сзади.
		foreach (int i in Enumerable.Range(0, 3).Where(k => _data[k].Count > 1).OrderByDescending(k => _data[k].Average()))
		{
			List<double> d = _data[i];
			Point P(int k) => new Point(w * k / (d.Count - 1.0), h - 30.0 - (h - 30.0 - Top) * d[Math.Clamp(k, 0, d.Count - 1)] / 100.0);
			StreamGeometry area = new StreamGeometry();
			StreamGeometry line = new StreamGeometry();
			using (StreamGeometryContext a = area.Open())
			using (StreamGeometryContext l = line.Open())
			{
				a.BeginFigure(new Point(0.0, h), isFilled: true, isClosed: true);
				a.LineTo(P(0), isStroked: false, isSmoothJoin: false);
				l.BeginFigure(P(0), isFilled: false, isClosed: false);
				for (int k = 1; k < d.Count; k++)
				{
					Point p = P(k - 1);
					Point q = P(k);
					double mid = (p.X + q.X) / 2.0;
					a.BezierTo(new Point(mid, p.Y), new Point(mid, q.Y), q, isStroked: false, isSmoothJoin: true);
					l.BezierTo(new Point(mid, p.Y), new Point(mid, q.Y), q, isStroked: true, isSmoothJoin: true);
				}
				a.LineTo(new Point(w, h), isStroked: false, isSmoothJoin: false);
			}
			area.Freeze();
			line.Freeze();
			dc.DrawGeometry(Fill(Theme.Tint(colors[i], 0.36)), null, area);
			Pen pen = new Pen(Fill(colors[i]), 2.0);
			pen.Freeze();
			dc.DrawGeometry(null, pen, line);
		}
	}
}

/// <summary>Помидор: полный до начала, пустеет по мере работы. В перерыве зеленеет и наполняется снова.</summary>
internal sealed class TomatoScene : CardScene
{
	public static readonly DependencyProperty LevelProperty = DependencyProperty.Register(nameof(Level), typeof(double), typeof(TomatoScene), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

	public double Level
	{
		get => (double)GetValue(LevelProperty);
		set => SetValue(LevelProperty, value);
	}

	public bool Break { get; set; }

	public TomatoScene(CardTheme theme)
		: base(theme, 16.0)
	{
	}

	protected override void Paint(DrawingContext dc, double w, double h)
	{
		Color juice = Break ? Theme.Leaf : Theme.Tomato;
		double top = h * 0.13;
		double bh = h - top - 2.0;
		Geometry body = Body(w, top, bh);
		dc.DrawGeometry(Fill(Theme.Tint(juice, 0.24)), null, body);
		double level = Math.Clamp(Level, 0.0, 1.0);
		if (level > 0.002)
		{
			dc.PushClip(body);
			double y = top + bh * (1.0 - level) - (level > 0.995 ? 6.0 : 0.0);
			Hill(dc, w, h, Fill(Theme.Tint(juice, 0.36)), y - 3.0, level > 0.995 ? 0.0 : 3.0, Time * 1.4 + 1.0, 1.0);
			Hill(dc, w, h, Fill(Theme.Tint(juice, 0.50)), y, level > 0.995 ? 0.0 : 3.0, -Time * 1.8, 1.2);
			dc.Pop();
		}
		// Блик сбоку.
		dc.PushTransform(new RotateTransform(-32.0, w * 0.22, top + bh * 0.30));
		dc.DrawEllipse(Fill(Colors.White, 0.20), null, new Point(w * 0.22, top + bh * 0.30), w * 0.035, bh * 0.10);
		dc.Pop();
		Brush leaf = Fill(Theme.Tint(Theme.Leaf, 0.85));
		Point c = new Point(w / 2.0, top + bh * 0.055);
		foreach (double angle in new[] { -78.0, -40.0, 40.0, 78.0, 0.0 })
		{
			dc.PushTransform(new RotateTransform(angle, c.X, c.Y));
			StreamGeometry g = new StreamGeometry();
			using (StreamGeometryContext s = g.Open())
			{
				double l = h * (angle == 0.0 ? 0.13 : 0.19);
				s.BeginFigure(new Point(c.X, c.Y - 4.0), isFilled: true, isClosed: true);
				s.QuadraticBezierTo(new Point(c.X + 9.0, c.Y + l * 0.4), new Point(c.X, c.Y + l), isStroked: false, isSmoothJoin: true);
				s.QuadraticBezierTo(new Point(c.X - 9.0, c.Y + l * 0.4), new Point(c.X, c.Y - 4.0), isStroked: false, isSmoothJoin: true);
			}
			g.Freeze();
			dc.DrawGeometry(leaf, null, g);
			dc.Pop();
		}
		Pen stem = new Pen(leaf, 5.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
		stem.Freeze();
		dc.DrawLine(stem, new Point(c.X, c.Y), new Point(c.X + 5.0, 4.0));
	}

	private static Geometry Body(double w, double y, double h)
	{
		StreamGeometry g = new StreamGeometry();
		using (StreamGeometryContext s = g.Open())
		{
			s.BeginFigure(new Point(w * 0.5, y + h * 0.05), isFilled: true, isClosed: true);
			s.BezierTo(new Point(w * 0.68, y - h * 0.05), new Point(w, y + h * 0.04), new Point(w, y + h * 0.48), isStroked: false, isSmoothJoin: true);
			s.BezierTo(new Point(w, y + h * 0.86), new Point(w * 0.74, y + h), new Point(w * 0.5, y + h), isStroked: false, isSmoothJoin: true);
			s.BezierTo(new Point(w * 0.26, y + h), new Point(0.0, y + h * 0.86), new Point(0.0, y + h * 0.48), isStroked: false, isSmoothJoin: true);
			s.BezierTo(new Point(0.0, y + h * 0.04), new Point(w * 0.32, y - h * 0.05), new Point(w * 0.5, y + h * 0.05), isStroked: false, isSmoothJoin: true);
		}
		g.Freeze();
		return g;
	}
}

/// <summary>Листок в линейку для заметки. Линейка прокручивается вместе с текстом.</summary>
internal sealed class PaperScene : CardScene
{
	public const double Line = 24.0;

	public double Top { get; set; }

	public double Offset { get; set; }

	public PaperScene(CardTheme theme)
		: base(theme, 1.0)
	{
	}

	protected override void Paint(DrawingContext dc, double w, double h)
	{
		dc.DrawRectangle(Fill(Theme.Tint(Theme.AccentColor, 0.16)), null, new Rect(0.0, 0.0, w, h));
		Brush rule = Fill(Theme.Tint(Theme.AccentColor, 0.38));
		for (double y = Top + Line - Offset % Line; y < h - 8.0; y += Line)
		{
			if (y > Top)
			{
				dc.DrawRectangle(rule, null, new Rect(20.0, Math.Round(y), w - 40.0, 1.0));
			}
		}
	}
}

/// <summary>Мета внутри карточки. Обычно замерла на одном кадре; после Play двигается несколько секунд.</summary>
internal sealed class CardMeta : FrameworkElement
{
	private readonly MascotCanvas _canvas = new MascotCanvas { IsHitTestVisible = false };

	private readonly MascotAnimator _anim = new MascotAnimator(5);

	private readonly DispatcherTimer _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(42.0) };

	private readonly MascotColors _colors;

	private readonly double _scale;

	private readonly MascotClip _rest;

	private double _left;

	public CardMeta(CardContext context, double scale, MascotClip rest)
	{
		_scale = scale;
		_rest = rest;
		_colors = MascotColors.From(context.Services?.Settings.Current.Mascot ?? new MascotSettings(), context.Profile.Palette);
		IsHitTestVisible = false;
		AddVisualChild(_canvas);
		_anim.Play(rest);
		_timer.Tick += delegate
		{
			_left -= 0.042;
			if (_left <= 0.0)
			{
				_anim.Play(_rest);
				if (_left < -0.6)
				{
					_timer.Stop();
				}
			}
			Frame(0.042);
		};
		SizeChanged += delegate
		{
			// Доводим позу до конца: карточка показывает готовый кадр, а не начало движения.
			for (int i = 0; i < 30; i++)
			{
				_anim.Update(0.04);
			}
			Frame(0.04);
		};
	}

	protected override int VisualChildrenCount => 1;

	protected override Visual GetVisualChild(int index) => _canvas;

	protected override Size ArrangeOverride(Size finalSize)
	{
		_canvas.Arrange(new Rect(finalSize));
		return finalSize;
	}

	public void Play(MascotClip clip, double seconds)
	{
		if (Motion.Reduced || !CardRing.Enabled)
		{
			return;
		}
		_left = seconds;
		_anim.Play(clip, restart: true);
		_timer.Start();
	}

	public void Stop()
	{
		_timer.Stop();
	}

	private void Frame(double dt)
	{
		try
		{
			Point feet = new Point(ActualWidth / 2.0, ActualHeight - 4.0);
			_canvas.SetShadow(feet, 84.0 * _scale, 0.8);
			_canvas.SetItems(MascotRig.Render(_anim.Update(dt), _colors, Affine.Scale(_scale, _scale).Then(Affine.Translate(feet.X, feet.Y))));
		}
		catch (Exception ex)
		{
			_timer.Stop();
			Log.Error("Карточки: Мета", ex);
		}
	}
}
