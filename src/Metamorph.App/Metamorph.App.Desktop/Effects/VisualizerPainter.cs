using System;
using System.Windows;
using System.Windows.Media;
using Metamorph.Core.Effects;
using Metamorph.Core.Models;

namespace Metamorph.App.Desktop.Effects;

// Визуализатор «Сцена»: только свет, без подложек и заливок, чтобы картинка обоев оставалась видна.
// Полосы: светящиеся штрихи от общей оси. Волна: пучок нитей. Кольцо: лучи и спутник.
// Кисти и перья готовятся в Layout, на кадр создаются только линии нитей.
internal sealed class VisualizerPainter
{
	private const int Strands = 5;

	private const int StrandPoints = 72;

	private readonly DesktopVisualizerSettings _s;

	private readonly int _bars;

	private readonly bool _mirror;

	private readonly bool _ring;

	// Медленное среднее каждой полосы и то, что в итоге рисуется.
	private readonly float[] _slow;

	private readonly double[] _raised;

	private readonly double[] _shape;

	private readonly Brush[] _core;

	private readonly Brush[] _halo;

	private readonly Brush[] _shade;

	private readonly Pen[] _ray;

	private readonly Pen[] _rayHalo;

	private readonly Pen[] _strand = new Pen[Strands];

	private readonly Pen[] _strandHalo = new Pen[Strands];

	private Pen _orbit = new Pen(Brushes.White, 1.0);

	private Brush _light = Brushes.White;

	private Brush _lightHalo = Brushes.White;

	private bool _middle;

	private double _left;

	private double _width;

	private double _baseline;

	private double _height;

	private double _barWidth;

	private double _slot;

	private Point _center;

	private double _radius;

	private double _time;

	private double _pulse;

	public VisualizerBands Bands { get; }

	public VisualizerPainter(DesktopVisualizerSettings settings)
	{
		_s = settings;
		_bars = Math.Clamp(settings.Bars, 8, 160);
		_mirror = settings.Style == VisualizerStyle.Mirror;
		_ring = settings.Style == VisualizerStyle.Ring;
		// Зеркало и кольцо симметричны: полос звука вдвое меньше, чем нарисованных.
		Bands = new VisualizerBands(_mirror || _ring ? (_bars + 1) / 2 : _bars);
		_slow = new float[Bands.Count];
		_raised = new double[Bands.Count];
		_shape = new double[Bands.Count];
		_core = new Brush[_bars];
		_halo = new Brush[_bars];
		_shade = new Brush[_bars];
		_ray = new Pen[_bars];
		_rayHalo = new Pen[_bars];
	}

	// surface и workArea — в локальных DIP подложки.
	public void Layout(Size surface, Rect workArea, EffectColors colors)
	{
		_height = Math.Clamp(double.IsFinite(_s.Height) ? _s.Height : 140.0, 30.0, surface.Height * 0.6);
		_middle = _s.Placement != VisualizerPlacement.Bottom;
		_width = surface.Width * (_middle ? 0.55 : 0.7);
		_left = (surface.Width - _width) / 2.0;
		_baseline = _middle ? surface.Height / 2.0 : Math.Min(surface.Height, workArea.Bottom) - 18.0;
		_slot = _width / _bars;
		_barWidth = Math.Clamp(_slot * 0.42, 2.0, 16.0);
		_center = new Point(surface.Width / 2.0, surface.Height / 2.0);
		_radius = Math.Clamp(_height * 0.75, 50.0, Math.Min(surface.Width, surface.Height) * 0.28);

		Color a = Vivid(colors.Accent);
		Color b = _s.Gradient ? Vivid(colors.Accent2) : a;
		double ray = Math.Clamp(Math.PI * 2.0 * _radius / _bars * 0.36, 1.5, 8.0);
		for (int i = 0; i < _bars; i++)
		{
			// В зеркале и кольце цвет идёт от середины к краям, как и сам звук.
			double t = _bars == 1 ? 0.0 : (double)i / (_bars - 1);
			double tint = _mirror || _ring ? Math.Abs(t * 2.0 - 1.0) : t;
			// Крайние полосы растворяются.
			double end = _ring ? 1.0 : Math.Clamp(Math.Min(t, 1.0 - t) * 9.0 + 0.15, 0.0, 1.0);
			Color c = EffectColors.Mix(a, b, tint);
			Color hot = EffectColors.Mix(c, Colors.White, 0.5);
			_core[i] = _middle
				? Vertical((c, end, 0.0), (hot, end, 0.5), (c, end, 1.0))
				: Vertical((hot, end, 0.0), (c, end, 0.35), (c, end * 0.75, 1.0));
			_halo[i] = Glow(c, 0.5 * end);
			_shade[i] = Solid(Color.FromRgb(12, 8, 20), 0.3 * end);
			_ray[i] = Round(Solid(EffectColors.Mix(c, Colors.White, 0.25), 1.0), ray);
			_rayHalo[i] = Round(Solid(c, 0.2), ray * 3.2);
		}
		for (int k = 0; k < Strands; k++)
		{
			double t = (double)k / (Strands - 1);
			Color from = EffectColors.Mix(a, b, t * 0.6);
			Color to = EffectColors.Mix(b, a, t * 0.6);
			bool lead = k == 0;
			_strand[k] = Round(Across(EffectColors.Mix(from, Colors.White, lead ? 0.55 : 0.15), EffectColors.Mix(to, Colors.White, lead ? 0.55 : 0.15), lead ? 1.0 : 0.85 - k * 0.12), lead ? 3.0 : 2.0);
			_strandHalo[k] = Round(Across(from, to, lead ? 0.38 : 0.2), lead ? 14.0 : 8.0);
		}
		_light = Solid(EffectColors.Mix(b, Colors.White, 0.8), 1.0);
		_lightHalo = Glow(EffectColors.Mix(a, b, 0.5), 0.9);
		_orbit = Round(Solid(EffectColors.Mix(EffectColors.Mix(a, b, 0.5), Colors.White, 0.3), 0.6), 1.4);
	}

	private static T Frozen<T>(T value) where T : Freezable
	{
		value.Freeze();
		return value;
	}

	// Пастельные акценты поверх яркой картинки выцветают, поэтому свет берём насыщеннее.
	private static Color Vivid(Color c)
	{
		double grey = (c.R + c.G + c.B) / 3.0;
		byte Push(byte v) => (byte)Math.Clamp(grey + (v - grey) * 1.45, 0.0, 255.0);
		return Color.FromRgb(Push(c.R), Push(c.G), Push(c.B));
	}

	private static Color Alpha(Color c, double alpha)
	{
		return Color.FromArgb((byte)Math.Round(255.0 * Math.Clamp(alpha, 0.0, 1.0)), c.R, c.G, c.B);
	}

	private static Brush Solid(Color c, double alpha)
	{
		return Frozen(new SolidColorBrush(Alpha(c, alpha)));
	}

	private static Brush Vertical(params (Color Color, double Alpha, double At)[] stops)
	{
		GradientStopCollection list = new GradientStopCollection();
		foreach ((Color color, double alpha, double at) in stops)
		{
			list.Add(new GradientStop(Alpha(color, alpha), at));
		}
		return Frozen(new LinearGradientBrush(list, new Point(0.0, 0.0), new Point(0.0, 1.0)));
	}

	private static Brush Glow(Color c, double alpha)
	{
		RadialGradientBrush brush = new RadialGradientBrush();
		brush.GradientStops.Add(new GradientStop(Alpha(c, alpha), 0.0));
		brush.GradientStops.Add(new GradientStop(Alpha(c, alpha * 0.4), 0.45));
		brush.GradientStops.Add(new GradientStop(Alpha(c, 0.0), 1.0));
		return Frozen(brush);
	}

	private Brush Across(Color a, Color b, double alpha)
	{
		LinearGradientBrush brush = new LinearGradientBrush
		{
			MappingMode = BrushMappingMode.Absolute,
			StartPoint = new Point(_left, 0.0),
			EndPoint = new Point(_left + _width, 0.0)
		};
		brush.GradientStops.Add(new GradientStop(Alpha(a, 0.0), 0.0));
		brush.GradientStops.Add(new GradientStop(Alpha(a, alpha), 0.16));
		brush.GradientStops.Add(new GradientStop(Alpha(b, alpha), 0.84));
		brush.GradientStops.Add(new GradientStop(Alpha(b, 0.0), 1.0));
		return Frozen(brush);
	}

	private static Pen Round(Brush brush, double thickness)
	{
		return Frozen(new Pen(brush, thickness)
		{
			StartLineCap = PenLineCap.Round,
			EndLineCap = PenLineCap.Round,
			LineJoin = PenLineJoin.Round
		});
	}

	// Номер полосы звука для нарисованной полосы.
	private int BandOf(int bar)
	{
		int last = Bands.Count - 1;
		if (_mirror)
		{
			// Низкие частоты в центре, расходятся к краям.
			int center = _bars / 2;
			return Math.Clamp(bar >= center ? bar - center : center - 1 - bar, 0, last);
		}
		if (_ring)
		{
			// Симметрично слева и справа: низкие частоты сверху.
			return Math.Clamp(bar <= _bars / 2 ? bar : _bars - bar, 0, last);
		}
		return Math.Clamp(bar, 0, last);
	}

	// Движение между кадрами. Вызывается после Bands.Update.
	public void Advance(double dt)
	{
		dt = Math.Clamp(dt, 0.0, 0.1);
		_time += dt;
		float[] v = Bands.Values;
		int n = v.Length;
		int reach = Math.Max(2, n / 9);
		double follow = 1.0 - Math.Exp(-2.2 * dt);
		double bass = 0.0;
		int low = Math.Max(1, n / 6);
		for (int i = 0; i < n; i++)
		{
			// Плотная музыка держит все полосы почти на одной высоте. Показываем то, что выделяется:
			// среди соседей и относительно собственного среднего. Так видны удары и рисунок мелодии.
			double sum = 0.0;
			int count = 0;
			for (int j = Math.Max(0, i - reach); j <= Math.Min(n - 1, i + reach); j++)
			{
				sum += v[j];
				count++;
			}
			double hit = v[i] - _slow[i];
			_raised[i] = v[i] * (0.24 + 0.1 * Math.Sin(i * 2.4 + _time * 1.7)) + 3.2 * Math.Max(0.0, v[i] - sum / count) + 2.6 * Math.Max(0.0, hit);
			_slow[i] += (float)(hit * follow);
			if (i < low)
			{
				bass += Math.Max(0.0, hit) / low;
			}
		}
		for (int i = 0; i < n; i++)
		{
			// Соседи тянутся за выделившейся полосой: получается всплеск, а не одинокая палка.
			double target = _raised[i] * 0.6 + (_raised[Math.Max(0, i - 1)] + _raised[Math.Min(n - 1, i + 1)]) * 0.2;
			target = 1.0 - Math.Exp(-1.5 * target);
			_shape[i] += (target - _shape[i]) * (1.0 - Math.Exp(-(target > _shape[i] ? 30.0 : 8.0) * dt));
		}
		bass = Math.Min(1.0, bass * 3.0);
		_pulse += (bass - _pulse) * (1.0 - Math.Exp(-(bass > _pulse ? 22.0 : 5.0) * dt));
	}

	public void Draw(DrawingContext dc, double fade)
	{
		// Свет тонкий, поэтому прозрачность из настроек смягчена: 0,55 даёт 0,8, единица остаётся единицей.
		double o = Math.Clamp(_s.Opacity, 0.05, 1.0);
		dc.PushOpacity((1.0 - (1.0 - o) * (1.0 - o)) * fade);
		if (_ring)
		{
			DrawRing(dc);
		}
		else if (_s.Style == VisualizerStyle.Wave)
		{
			DrawStrands(dc);
		}
		else
		{
			DrawBars(dc);
		}
		dc.Pop();
	}

	private void DrawBars(DrawingContext dc)
	{
		double r = _barWidth / 2.0;
		for (int pass = 0; pass < 2; pass++)
		{
			for (int b = 0; b < _bars; b++)
			{
				double x = _left + (b + 0.5) * _slot;
				double edge = 0.45 + 0.55 * Math.Sin(Math.PI * (b + 0.5) / _bars);
				double h = Math.Max(_barWidth, _shape[BandOf(b)] * _height * 1.25 * edge);
				double y = _middle ? _baseline : _baseline - h / 2.0;
				if (pass == 0)
				{
					// Свечение под штрихами: растёт вместе со звуком.
					if (h > _barWidth * 2.0)
					{
						dc.DrawEllipse(_halo[b], null, new Point(x, y), _slot * 1.5, h * 0.62 + 4.0);
					}
				}
				else
				{
					// Тонкая тень держит контраст на светлых обоях.
					dc.DrawRoundedRectangle(_shade[b], null, new Rect(x - r - 1.5, y - h / 2.0 - 1.5, _barWidth + 3.0, h + 3.0), r + 1.5, r + 1.5);
					dc.DrawRoundedRectangle(_core[b], null, new Rect(x - r, y - h / 2.0, _barWidth, h), r, r);
				}
			}
		}
	}

	private void DrawStrands(DrawingContext dc)
	{
		int n = _shape.Length;
		for (int k = Strands - 1; k >= 0; k--)
		{
			StreamGeometry geometry = new StreamGeometry();
			using (StreamGeometryContext g = geometry.Open())
			{
				for (int p = 0; p < StrandPoints; p++)
				{
					double t = (double)p / (StrandPoints - 1);
					// Сила нити в этой точке: звук вокруг неё, взятый широко, чтобы линия осталась плавной.
					double at = t * (n - 1);
					double sum = 0.0;
					double weight = 0.0;
					double reach = n * 0.07;
					for (int j = Math.Max(0, (int)(at - reach * 2.0)); j <= Math.Min(n - 1, (int)(at + reach * 2.0)); j++)
					{
						double w = Math.Exp(-(j - at) * (j - at) / (reach * reach));
						sum += _shape[j] * w;
						weight += w;
					}
					double power = weight > 0.0 ? sum / weight : 0.0;
					double window = Math.Sin(Math.PI * t);
					double swing = Math.Sin(t * Math.PI * (5.0 + k * 1.3) + _time * (2.3 - k * 0.25) + k * 1.1) * 0.75 + Math.Sin(t * Math.PI * 11.0 - _time * 3.1 + k * 0.7) * 0.25;
					double size = (0.1 + power * 1.5 + _pulse * 0.2) * _height * 0.7 * (1.0 - k * 0.1) * window;
					double y = _middle ? _baseline + swing * size : _baseline - _height * 0.4 * window - swing * size * 0.7;
					Point point = new Point(_left + t * _width, y);
					if (p == 0)
					{
						g.BeginFigure(point, isFilled: false, isClosed: false);
					}
					else
					{
						g.LineTo(point, isStroked: true, isSmoothJoin: true);
					}
				}
			}
			geometry.Freeze();
			dc.DrawGeometry(null, _strandHalo[k], geometry);
			dc.DrawGeometry(null, _strand[k], geometry);
		}
	}

	private void DrawRing(DrawingContext dc)
	{
		double orbit = _radius - 12.0 + _pulse * 5.0;
		dc.DrawEllipse(null, _orbit, _center, orbit, orbit);
		for (int pass = 0; pass < 2; pass++)
		{
			Pen[] pens = pass == 0 ? _rayHalo : _ray;
			for (int b = 0; b < _bars; b++)
			{
				double angle = -Math.PI / 2.0 + Math.PI * 2.0 * b / _bars;
				double l = Math.Max(1.0, _shape[BandOf(b)] * _height * 0.8);
				if (pass == 1 || l > 6.0)
				{
					dc.DrawLine(pens[b], At(angle, _radius), At(angle, _radius + l));
				}
			}
		}
		// Спутник с тающим хвостом.
		for (int k = 7; k >= 0; k--)
		{
			Point at = At(_time * 0.7 - k * 0.06, orbit);
			dc.PushOpacity(1.0 - k * 0.12);
			if (k == 0)
			{
				dc.DrawEllipse(_lightHalo, null, at, 14.0 + _pulse * 8.0, 14.0 + _pulse * 8.0);
			}
			dc.DrawEllipse(_light, null, at, 4.4 - k * 0.45, 4.4 - k * 0.45);
			dc.Pop();
		}
	}

	private Point At(double angle, double distance)
	{
		return new Point(_center.X + Math.Cos(angle) * distance, _center.Y + Math.Sin(angle) * distance);
	}
}
