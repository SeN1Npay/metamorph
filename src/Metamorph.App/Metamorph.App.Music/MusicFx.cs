using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Metamorph.App.Audio;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Music;

// Формы обложек в духе Material 3 Expressive: сквиркл, печенька, цветок, клевер, круг, пластинка.
internal enum CoverShape
{
	Auto,
	Rounded,
	Squircle,
	Circle,
	Cookie,
	Flower,
	Clover,
	Vinyl
}

internal static class CoverShapes
{
	private static readonly Dictionary<string, Geometry> Cache = new Dictionary<string, Geometry>();

	public static CoverShape Current { get; set; } = CoverShape.Auto;

	public static double Radius { get; set; } = 8.0;

	// Метод, а не статическое поле: подписи читаются заново при каждом вызове,
	// чтобы переключение языка на лету (Loc.SetLanguage) сразу отражалось в настройках.
	public static (CoverShape Shape, string Label)[] Options => new[]
	{
		(CoverShape.Auto, Loc.T("Авто — разные для треков, артистов и плейлистов")),
		(CoverShape.Squircle, Loc.T("Сквиркл (как иконки iOS)")),
		(CoverShape.Rounded, Loc.T("Скруглённый квадрат")),
		(CoverShape.Circle, Loc.T("Круг")),
		(CoverShape.Cookie, Loc.T("Печенька (Material You)")),
		(CoverShape.Flower, Loc.T("Цветок")),
		(CoverShape.Clover, Loc.T("Клевер")),
		(CoverShape.Vinyl, Loc.T("Пластинка (крутится, пока играет)"))
	};

	public static CoverShape ForTrack() => Current == CoverShape.Auto ? CoverShape.Squircle : Current;

	public static CoverShape ForNowPlaying() => Current == CoverShape.Auto ? CoverShape.Cookie : Current;

	public static CoverShape ForHero() => Current == CoverShape.Auto ? CoverShape.Flower : Current;

	public static CoverShape ForCollection(CollectionKind kind)
	{
		if (Current != CoverShape.Auto)
		{
			return Current;
		}
		return kind switch
		{
			CollectionKind.Artist => CoverShape.Circle,
			CollectionKind.Playlist => CoverShape.Cookie,
			_ => CoverShape.Squircle
		};
	}

	public static Geometry Get(CoverShape shape, double size, double? radius = null)
	{
		string key = shape + "|" + size.ToString("0.#", CultureInfo.InvariantCulture) + "|" + (radius ?? Radius).ToString("0.#", CultureInfo.InvariantCulture);
		if (!Cache.TryGetValue(key, out Geometry? geometry))
		{
			geometry = Geometry.Parse(PathData(shape, size, radius));
			geometry.Freeze();
			Cache[key] = geometry;
		}
		return geometry;
	}

	public static string PathData(CoverShape shape, double size, double? radius = null)
	{
		double r = Math.Min(size / 2.0, Math.Max(0.0, radius ?? Radius));
		return shape switch
		{
			CoverShape.Rounded => RoundRect(size, r),
			CoverShape.Circle => Polar(size, 0, 0.0, 96),
			CoverShape.Vinyl => Polar(size, 0, 0.0, 96),
			CoverShape.Cookie => Polar(size, 9, 0.075, 216),
			CoverShape.Flower => Polar(size, 6, 0.15, 216),
			CoverShape.Clover => Polar(size, 4, 0.22, 200),
			_ => Superellipse(size, 4.4, 160)
		};
	}

	private static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

	private static string RoundRect(double s, double r)
	{
		if (r < 0.01)
		{
			return "M0,0 H" + N(s) + " V" + N(s) + " H0 Z";
		}
		string a = N(r);
		string b = N(s - r);
		string c = N(s);
		return $"M{a},0 H{b} A{a},{a} 0 0 1 {c},{a} V{b} A{a},{a} 0 0 1 {b},{c} H{a} A{a},{a} 0 0 1 0,{b} V{a} A{a},{a} 0 0 1 {a},0 Z";
	}

	// r(θ) = R·(1 − depth·(1 − cos(lobes·θ))/2): lobes «лепестков», вписано в квадрат size×size.
	private static string Polar(double s, int lobes, double depth, int points)
	{
		double R = s / 2.0;
		StringBuilder sb = new StringBuilder();
		for (int i = 0; i < points; i++)
		{
			double t = Math.PI * 2.0 * i / points;
			double rr = lobes == 0 ? R : R * (1.0 - depth * (1.0 - Math.Cos(lobes * t)) / 2.0);
			double x = R + rr * Math.Cos(t - Math.PI / 2.0);
			double y = R + rr * Math.Sin(t - Math.PI / 2.0);
			sb.Append(i == 0 ? "M" : (i == 1 ? " L" : " ")).Append(N(x)).Append(',').Append(N(y));
		}
		return sb.Append(" Z").ToString();
	}

	private static string Superellipse(double s, double n, int points)
	{
		double R = s / 2.0;
		StringBuilder sb = new StringBuilder();
		for (int i = 0; i < points; i++)
		{
			double t = Math.PI * 2.0 * i / points;
			double c = Math.Cos(t);
			double si = Math.Sin(t);
			double x = R + R * Math.Sign(c) * Math.Pow(Math.Abs(c), 2.0 / n);
			double y = R + R * Math.Sign(si) * Math.Pow(Math.Abs(si), 2.0 / n);
			sb.Append(i == 0 ? "M" : (i == 1 ? " L" : " ")).Append(N(x)).Append(',').Append(N(y));
		}
		return sb.Append(" Z").ToString();
	}

	// Волнистая линия-украшение (подчёркивание заголовков, разделители).
	public static Path Squiggle(double width, Brush brush, double thickness = 2.6, double amplitude = 2.6, double wavelength = 13.0)
	{
		double h = amplitude * 2.0 + thickness * 2.0;
		StringBuilder sb = new StringBuilder();
		int steps = Math.Max(8, (int)(width / 2.0));
		for (int i = 0; i <= steps; i++)
		{
			double x = width * i / steps;
			double y = h / 2.0 + amplitude * Math.Sin(x / wavelength * Math.PI * 2.0);
			sb.Append(i == 0 ? "M" : (i == 1 ? " L" : " ")).Append(N(x)).Append(',').Append(N(y));
		}
		Geometry g = Geometry.Parse(sb.ToString());
		g.Freeze();
		return new Path
		{
			Data = g,
			Stroke = brush,
			StrokeThickness = thickness,
			StrokeStartLineCap = PenLineCap.Round,
			StrokeEndLineCap = PenLineCap.Round,
			StrokeLineJoin = PenLineJoin.Round,
			Width = width,
			Height = h,
			HorizontalAlignment = HorizontalAlignment.Left,
			IsHitTestVisible = false
		};
	}

	// Канавки пластинки поверх обложки и отверстие в центре.
	public static UIElement VinylOverlay(double size)
	{
		Grid g = new Grid { Width = size, Height = size, IsHitTestVisible = false };
		for (double k = 0.92; k > 0.38; k -= 0.11)
		{
			g.Children.Add(new Ellipse { Width = size * k, Height = size * k, Stroke = new SolidColorBrush(Color.FromArgb(46, 0, 0, 0)), StrokeThickness = Math.Max(1.0, size / 90.0) });
		}
		g.Children.Add(new Ellipse { Width = size * 0.3, Height = size * 0.3, Fill = new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)) });
		g.Children.Add(new Ellipse { Width = size * 0.08, Height = size * 0.08, Fill = MusicTheme.Bg });
		return g;
	}
}

// Цвет из обложки: среднее по «ярким» пикселям, затем подгонка яркости под тему.
internal static class ColorTools
{
	public static void FromCover(ImageSource? image, Action<Color> apply)
	{
		if (image is not BitmapSource bitmap)
		{
			return;
		}
		if (bitmap is BitmapImage bi && bi.IsDownloading && !bi.IsFrozen)
		{
			bi.DownloadCompleted += delegate
			{
				Try(bitmap, apply);
			};
			return;
		}
		Try(bitmap, apply);
	}

	private static void Try(BitmapSource bitmap, Action<Color> apply)
	{
		try
		{
			Color? c = Dominant(bitmap);
			if (c.HasValue)
			{
				apply(c.Value);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка: цвет обложки — " + ex.Message);
		}
	}

	public static Color? Dominant(BitmapSource source)
	{
		if (source.PixelWidth <= 0 || source.PixelHeight <= 0)
		{
			return null;
		}
		BitmapSource bgra = source.Format == PixelFormats.Bgra32 ? source : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0.0);
		int w = bgra.PixelWidth;
		int h = bgra.PixelHeight;
		int stride = w * 4;
		byte[] px = new byte[stride * h];
		bgra.CopyPixels(px, stride, 0);
		double r = 0.0, g = 0.0, b = 0.0, total = 0.0;
		for (int i = 0; i < px.Length; i += 4)
		{
			double pb = px[i], pg = px[i + 1], pr = px[i + 2];
			double max = Math.Max(pr, Math.Max(pg, pb));
			double min = Math.Min(pr, Math.Min(pg, pb));
			double sat = max <= 0.0 ? 0.0 : (max - min) / max;
			double weight = 0.03 + sat * sat * (max / 255.0);
			r += pr * weight;
			g += pg * weight;
			b += pb * weight;
			total += weight;
		}
		if (total <= 0.0)
		{
			return null;
		}
		return Color.FromRgb((byte)(r / total), (byte)(g / total), (byte)(b / total));
	}

	// Делает цвет сочным и читаемым на фоне темы; hueShift — сдвиг оттенка для второго пятна.
	public static Color Vivid(Color c, bool dark, double hueShift = 0.0)
	{
		ToHsl(c, out double hue, out double sat, out double light);
		hue = (hue + hueShift + 360.0) % 360.0;
		sat = Math.Max(sat, 0.5);
		light = dark ? Math.Clamp(light, 0.58, 0.74) : Math.Clamp(light, 0.38, 0.52);
		return FromHsl(hue, sat, light);
	}

	public static void AnimateTo(SolidColorBrush brush, Color color, double ms = 800.0)
	{
		brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(color, new Duration(TimeSpan.FromMilliseconds(ms)))
		{
			EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
		});
	}

	private static void ToHsl(Color c, out double h, out double s, out double l)
	{
		double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
		double max = Math.Max(r, Math.Max(g, b));
		double min = Math.Min(r, Math.Min(g, b));
		l = (max + min) / 2.0;
		double d = max - min;
		if (d < 1e-6)
		{
			h = 0.0;
			s = 0.0;
			return;
		}
		s = l > 0.5 ? d / (2.0 - max - min) : d / (max + min);
		if (max == r)
		{
			h = (g - b) / d + (g < b ? 6.0 : 0.0);
		}
		else if (max == g)
		{
			h = (b - r) / d + 2.0;
		}
		else
		{
			h = (r - g) / d + 4.0;
		}
		h *= 60.0;
	}

	private static Color FromHsl(double h, double s, double l)
	{
		double q = l < 0.5 ? l * (1.0 + s) : l + s - l * s;
		double p = 2.0 * l - q;
		double hk = h / 360.0;
		return Color.FromRgb(Channel(p, q, hk + 1.0 / 3.0), Channel(p, q, hk), Channel(p, q, hk - 1.0 / 3.0));
	}

	private static byte Channel(double p, double q, double t)
	{
		if (t < 0.0)
		{
			t += 1.0;
		}
		if (t > 1.0)
		{
			t -= 1.0;
		}
		double v = t < 1.0 / 6.0 ? p + (q - p) * 6.0 * t : (t < 0.5 ? q : (t < 2.0 / 3.0 ? p + (q - p) * (2.0 / 3.0 - t) * 6.0 : p));
		return (byte)Math.Round(Math.Clamp(v, 0.0, 1.0) * 255.0);
	}
}

// Цвет кисти с другой прозрачностью — для градиентов, привязанных к «живом» цвету.
internal sealed class AlphaColorConverter : IValueConverter
{
	private readonly byte _alpha;

	public AlphaColorConverter(double alpha)
	{
		_alpha = (byte)Math.Round(Math.Clamp(alpha, 0.0, 1.0) * 255.0);
	}

	public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
	{
		Color c = value is Color color ? color : Colors.Transparent;
		return Color.FromArgb(_alpha, c.R, c.G, c.B);
	}

	public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
	{
		return Binding.DoNothing;
	}

	public static RadialGradientBrush Glow(SolidColorBrush source, double inner, double middle)
	{
		RadialGradientBrush brush = new RadialGradientBrush();
		foreach ((double offset, double alpha) in new[] { (0.0, inner), (0.5, middle), (1.0, 0.0) })
		{
			GradientStop stop = new GradientStop { Offset = offset };
			BindingOperations.SetBinding(stop, GradientStop.ColorProperty, new Binding("Color") { Source = source, Converter = new AlphaColorConverter(alpha) });
			brush.GradientStops.Add(stop);
		}
		return brush;
	}
}

// Живой фон «аврора»: три мягких цветных пятна медленно плавают за контентом (как фон текстов в Apple Music).
internal static class Aurora
{
	public static Canvas Build(SolidColorBrush first, SolidColorBrush second, SolidColorBrush third)
	{
		Canvas canvas = new Canvas { IsHitTestVisible = false, ClipToBounds = true };
		List<(Ellipse Blob, double X, double Y)> blobs = new List<(Ellipse, double, double)>
		{
			(Blob(first, 0.75, 17.0, 23.0, 0.0), -0.12, -0.25),
			(Blob(second, 0.62, 21.0, 19.0, 3.0), 0.5, 0.15),
			(Blob(third, 0.5, 26.0, 15.0, 6.0), 0.05, 0.55)
		};
		foreach ((Ellipse Blob, double X, double Y) b in blobs)
		{
			canvas.Children.Add(b.Blob);
		}
		canvas.SizeChanged += delegate
		{
			foreach ((Ellipse blob, double x, double y) in blobs)
			{
				blob.Width = Math.Max(400.0, canvas.ActualWidth * 0.75);
				blob.Height = Math.Max(320.0, canvas.ActualHeight * 0.85);
				Canvas.SetLeft(blob, canvas.ActualWidth * x);
				Canvas.SetTop(blob, canvas.ActualHeight * y);
			}
		};
		return canvas;
	}

	private static Ellipse Blob(SolidColorBrush color, double opacity, double xSeconds, double ySeconds, double delay)
	{
		TranslateTransform move = new TranslateTransform();
		ScaleTransform scale = new ScaleTransform(1.0, 1.0);
		TransformGroup group = new TransformGroup();
		group.Children.Add(scale);
		group.Children.Add(move);
		Ellipse blob = new Ellipse
		{
			Fill = AlphaColorConverter.Glow(color, 0.85, 0.4),
			Opacity = opacity,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = group
		};
		move.BeginAnimation(TranslateTransform.XProperty, Drift(-140.0, 160.0, xSeconds, delay));
		move.BeginAnimation(TranslateTransform.YProperty, Drift(-90.0, 110.0, ySeconds, delay));
		DoubleAnimation breathe = Drift(0.9, 1.18, (xSeconds + ySeconds) / 2.0, delay);
		scale.BeginAnimation(ScaleTransform.ScaleXProperty, breathe);
		scale.BeginAnimation(ScaleTransform.ScaleYProperty, breathe);
		return blob;
	}

	private static DoubleAnimation Drift(double from, double to, double seconds, double delay)
	{
		DoubleAnimation a = new DoubleAnimation(from, to, new Duration(TimeSpan.FromSeconds(seconds)))
		{
			AutoReverse = true,
			RepeatBehavior = RepeatBehavior.Forever,
			BeginTime = TimeSpan.FromSeconds(-delay),
			EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
		};
		Timeline.SetDesiredFrameRate(a, 30);
		return a;
	}
}

// Общий спектр для визуализаторов (захват звука Metamorph — тот же, что у острова и Меты).
internal static class Viz
{
	private static readonly float[] Raw = new float[AudioSpectrum.BandCount];

	public static readonly double[] Level = new double[AudioSpectrum.BandCount];

	private static long _frame;

	private static bool _active;

	public static bool Enabled { get; set; } = true;

	public static bool Active => _active;

	public static IDisposable? Acquire()
	{
		if (!Enabled)
		{
			return null;
		}
		try
		{
			return AudioSpectrum.Shared.Acquire();
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка: визуализатор — " + ex.Message);
			return null;
		}
	}

	public static void Sample()
	{
		long now = Environment.TickCount64;
		if (now - _frame < 12)
		{
			return;
		}
		_frame = now;
		_active = Enabled && AudioSpectrum.Shared.Read(Raw);
		for (int i = 0; i < Level.Length; i++)
		{
			double target = _active ? Math.Clamp(Raw[i], 0.0f, 1.0f) : 0.0;
			Level[i] += (target - Level[i]) * (target > Level[i] ? 0.5 : 0.12);
		}
	}

	public static double Band(double from, double to)
	{
		int a = Math.Clamp((int)(from * Level.Length), 0, Level.Length - 1);
		int b = Math.Clamp((int)(to * Level.Length), a + 1, Level.Length);
		double sum = 0.0;
		for (int i = a; i < b; i++)
		{
			sum += Level[i];
		}
		return sum / (b - a);
	}
}

// База для элементов, которые рисуются каждый кадр, пока видны.
internal abstract class FrameElement : FrameworkElement
{
	private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

	private double _last;

	private bool _hooked;

	private TimeSpan _lastRender;

	protected FrameElement()
	{
		Loaded += delegate
		{
			Hook(true);
		};
		Unloaded += delegate
		{
			Hook(false);
		};
		IsVisibleChanged += delegate
		{
			Hook(IsVisible && IsLoaded);
		};
	}

	protected double Time => _clock.Elapsed.TotalSeconds;

	protected virtual void OnHook(bool on)
	{
	}

	private void Hook(bool on)
	{
		if (on == _hooked)
		{
			return;
		}
		_hooked = on;
		if (on)
		{
			_last = Time;
			CompositionTarget.Rendering += OnRendering;
		}
		else
		{
			CompositionTarget.Rendering -= OnRendering;
		}
		OnHook(on);
	}

	private void OnRendering(object? sender, EventArgs e)
	{
		if (e is RenderingEventArgs re)
		{
			if (re.RenderingTime == _lastRender)
			{
				return;
			}
			_lastRender = re.RenderingTime;
		}
		double now = Time;
		double dt = Math.Clamp(now - _last, 0.0, 0.1);
		_last = now;
		if (Tick(dt))
		{
			InvalidateVisual();
		}
	}

	// true — нужно перерисовать.
	protected abstract bool Tick(double dt);
}

// Волнистая полоса прогресса (Material 3 Expressive): сыгранная часть — бегущая волна,
// на паузе плавно распрямляется; бегунок-пилюля растёт при наведении. Перетаскиванием — перемотка.
internal sealed class WaveSlider : FrameElement
{
	private double _maximum = 1.0;
	private double _value;
	private double _amp;
	private double _phase;
	private double _hover;
	private bool _hovered;
	private bool _dragging;
	private Pen? _wavePen;
	private Pen? _trackPen;

	public WaveSlider()
	{
		Height = 24.0;
		Cursor = Cursors.Hand;
		Focusable = false;
		WaveBrush = MusicTheme.Accent;
		TrackBrush = MusicTheme.Alpha(MusicTheme.Muted, 0.45);
		ThumbBrush = MusicTheme.Fg;
		MouseEnter += delegate
		{
			_hovered = true;
		};
		MouseLeave += delegate
		{
			_hovered = false;
		};
		MouseLeftButtonDown += (_, e) =>
		{
			_dragging = true;
			CaptureMouse();
			Value = ValueAt(e.GetPosition(this).X);
			DragStarted?.Invoke();
			Dragging?.Invoke(_value);
			e.Handled = true;
		};
		MouseMove += (_, e) =>
		{
			if (_dragging)
			{
				Value = ValueAt(e.GetPosition(this).X);
				Dragging?.Invoke(_value);
			}
		};
		MouseLeftButtonUp += (_, e) =>
		{
			if (!_dragging)
			{
				return;
			}
			_dragging = false;
			ReleaseMouseCapture();
			Seeked?.Invoke(_value);
			e.Handled = true;
		};
		LostMouseCapture += delegate
		{
			if (_dragging)
			{
				_dragging = false;
				Seeked?.Invoke(_value);
			}
		};
	}

	public event Action? DragStarted;

	public event Action<double>? Dragging;

	public event Action<double>? Seeked;

	public Brush WaveBrush { get; set; }

	public Brush TrackBrush { get; set; }

	public Brush ThumbBrush { get; set; }

	public bool Wavy { get; set; } = true;

	public bool Playing { get; set; }

	public double Maximum
	{
		get => _maximum;
		set
		{
			_maximum = Math.Max(0.001, value);
			InvalidateVisual();
		}
	}

	public double Value
	{
		get => _value;
		set
		{
			double v = Math.Clamp(value, 0.0, _maximum);
			if (Math.Abs(v - _value) > 1e-6)
			{
				_value = v;
				InvalidateVisual();
			}
		}
	}

	private double ValueAt(double x)
	{
		return ActualWidth <= 0.0 ? 0.0 : Math.Clamp(x / ActualWidth, 0.0, 1.0) * _maximum;
	}

	protected override bool Tick(double dt)
	{
		double ampTarget = Wavy && Playing && !_dragging ? 1.0 : 0.0;
		double hoverTarget = _hovered || _dragging ? 1.0 : 0.0;
		double oldAmp = _amp;
		double oldHover = _hover;
		_amp += (ampTarget - _amp) * Math.Min(1.0, dt * 5.0);
		_hover += (hoverTarget - _hover) * Math.Min(1.0, dt * 12.0);
		if (Math.Abs(_amp - ampTarget) < 0.002)
		{
			_amp = ampTarget;
		}
		if (Math.Abs(_hover - hoverTarget) < 0.002)
		{
			_hover = hoverTarget;
		}
		if (_amp > 0.0)
		{
			_phase = (_phase + dt * Math.PI * 2.0 * 0.85) % (Math.PI * 2.0);
		}
		return _amp > 0.0 || oldAmp != _amp || oldHover != _hover;
	}

	protected override void OnRender(DrawingContext dc)
	{
		double w = ActualWidth;
		double h = ActualHeight;
		if (w <= 2.0)
		{
			return;
		}
		dc.DrawRectangle(Brushes.Transparent, null, new Rect(0.0, 0.0, w, h));
		double cy = h / 2.0;
		double thick = 4.0 + _hover * 1.5;
		if (_wavePen == null || _wavePen.Brush != WaveBrush || Math.Abs(_wavePen.Thickness - thick) > 0.01)
		{
			_wavePen = new Pen(WaveBrush, thick) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
			_trackPen = new Pen(TrackBrush, thick) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
		}
		double px = Math.Clamp(_value / _maximum, 0.0, 1.0) * w;
		if (px + 8.0 < w)
		{
			dc.DrawLine(_trackPen!, new Point(px + 8.0, cy), new Point(w - thick / 2.0, cy));
		}
		if (px > 1.0)
		{
			StreamGeometry g = new StreamGeometry();
			using (StreamGeometryContext ctx = g.Open())
			{
				double amplitude = 3.6 * _amp;
				const double wavelength = 26.0;
				ctx.BeginFigure(new Point(thick / 2.0, cy), false, false);
				double end = Math.Max(thick / 2.0, px - 4.0);
				for (double x = thick / 2.0 + 2.0; x < end; x += 2.0)
				{
					double taper = Math.Min(1.0, Math.Min(x / 14.0, (end - x) / 14.0));
					ctx.LineTo(new Point(x, cy + amplitude * taper * Math.Sin(x / wavelength * Math.PI * 2.0 - _phase)), true, true);
				}
				ctx.LineTo(new Point(end, cy), true, true);
			}
			g.Freeze();
			dc.DrawGeometry(null, _wavePen, g);
		}
		double thumbW = 5.0 + _hover * 2.0;
		double thumbH = 16.0 + _hover * 4.0;
		dc.DrawRoundedRectangle(ThumbBrush, null, new Rect(Math.Clamp(px - thumbW / 2.0, 0.0, w - thumbW), cy - thumbH / 2.0, thumbW, thumbH), thumbW / 2.0, thumbW / 2.0);
	}
}

// «Живая капля» волны: органическая фигура, которая дышит и пульсирует под спектр музыки.
internal sealed class SpectrumBlob : FrameElement
{
	private IDisposable? _lease;

	public Brush Inner { get; set; } = MusicTheme.Accent;

	public Brush Outer { get; set; } = MusicTheme.Alpha(MusicTheme.Accent, 0.35);

	public Func<bool>? IsPlaying { get; set; }

	public SpectrumBlob()
	{
		IsHitTestVisible = false;
	}

	protected override void OnHook(bool on)
	{
		if (on)
		{
			_lease ??= Viz.Acquire();
		}
		else
		{
			_lease?.Dispose();
			_lease = null;
		}
	}

	protected override bool Tick(double dt)
	{
		Viz.Sample();
		return true;
	}

	protected override void OnRender(DrawingContext dc)
	{
		double size = Math.Min(ActualWidth, ActualHeight);
		if (size <= 4.0)
		{
			return;
		}
		double t = Time;
		bool playing = IsPlaying?.Invoke() ?? false;
		double calm = playing ? 1.0 : 0.45;
		Point c = new Point(ActualWidth / 2.0, ActualHeight / 2.0);
		dc.DrawGeometry(Outer, null, BlobShape(c, size * 0.47, t * 0.35, t, 0.30 * calm, 1.0));
		dc.DrawGeometry(Inner, null, BlobShape(c, size * 0.40, -t * 0.5 + 1.7, t, 0.22 * calm, 0.7));
	}

	private static Geometry BlobShape(Point c, double radius, double rotation, double t, double strength, double idle)
	{
		const int n = 120;
		double bass = Viz.Band(0.0, 0.12);
		StreamGeometry g = new StreamGeometry();
		using (StreamGeometryContext ctx = g.Open())
		{
			for (int i = 0; i < n; i++)
			{
				double a = Math.PI * 2.0 * i / n;
				double u = (1.0 - Math.Cos(a)) / 2.0;
				double level = Viz.Band(u * 0.75, u * 0.75 + 0.06);
				double r = radius * (0.86 + strength * level + 0.08 * bass + idle * (0.035 * Math.Sin(3.0 * a + t * 1.3) + 0.02 * Math.Sin(5.0 * a - t * 0.9)));
				Point p = new Point(c.X + r * Math.Cos(a + rotation), c.Y + r * Math.Sin(a + rotation));
				if (i == 0)
				{
					ctx.BeginFigure(p, true, true);
				}
				else
				{
					ctx.LineTo(p, false, true);
				}
			}
		}
		g.Freeze();
		return g;
	}
}

// Маленький эквалайзер из пяти столбиков рядом с названием трека.
internal sealed class MiniViz : FrameElement
{
	private readonly double[] _bars = new double[5];

	private IDisposable? _lease;

	public Brush Fill { get; set; } = MusicTheme.Accent;

	public Func<bool>? IsPlaying { get; set; }

	public MiniViz()
	{
		Width = 26.0;
		Height = 18.0;
		IsHitTestVisible = false;
	}

	protected override void OnHook(bool on)
	{
		if (on)
		{
			_lease ??= Viz.Acquire();
		}
		else
		{
			_lease?.Dispose();
			_lease = null;
		}
	}

	protected override bool Tick(double dt)
	{
		Viz.Sample();
		bool playing = IsPlaying?.Invoke() ?? false;
		double t = Time;
		bool changed = false;
		for (int i = 0; i < _bars.Length; i++)
		{
			double target;
			if (!playing)
			{
				target = 0.12;
			}
			else if (Viz.Active)
			{
				target = 0.15 + 0.85 * Math.Min(1.0, Viz.Band(i * 0.12, i * 0.12 + 0.12) * 1.6);
			}
			else
			{
				target = 0.35 + 0.3 * Math.Sin(t * (5.0 + i * 1.3) + i);
			}
			double next = _bars[i] + (target - _bars[i]) * Math.Min(1.0, dt * 14.0);
			if (Math.Abs(next - _bars[i]) > 0.002)
			{
				changed = true;
			}
			_bars[i] = next;
		}
		return changed;
	}

	protected override void OnRender(DrawingContext dc)
	{
		double w = ActualWidth;
		double h = ActualHeight;
		double bw = w / (_bars.Length * 1.6);
		for (int i = 0; i < _bars.Length; i++)
		{
			double bh = Math.Max(bw, h * _bars[i]);
			dc.DrawRoundedRectangle(Fill, null, new Rect(i * bw * 1.6, h - bh, bw, bh), bw / 2.0, bw / 2.0);
		}
	}
}
