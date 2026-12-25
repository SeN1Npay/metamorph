using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Models;
using Metamorph.Core.Services;

namespace Metamorph.App.Views;

/// <summary>Сцена главного окна: небо, светило и рельеф в цветах активной темы. Если у темы обои картинкой, сценой становятся они.</summary>
internal sealed class StageBackdrop : FrameworkElement
{
	/// <summary>Где на сцене «земля» (доля высоты): на ней стоит Мета.</summary>
	public const double Ground = 0.80;

	private static readonly HashSet<string> Cities = new HashSet<string> { "cyberpunk", "synthwave-84", "matrix", "tokyo-night", "one-dark", "dracula" };

	/// <summary>Высота видимой сцены. На «Сцене» это всё окно, в разделах полоса над листом с содержимым.</summary>
	public static readonly DependencyProperty HorizonProperty = DependencyProperty.Register(nameof(Horizon), typeof(double), typeof(StageBackdrop),
		new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

	public double Horizon
	{
		get => (double)GetValue(HorizonProperty);
		set => SetValue(HorizonProperty, value);
	}

	/// <summary>Сцена съезжает вверх или разворачивается на всё окно.</summary>
	public void MoveTo(double horizon)
	{
		double from = Horizon > 1.0 ? Horizon : ActualHeight;
		double to = horizon > 1.0 ? horizon : ActualHeight;
		if (Motion.Reduced || from < 1.0 || Math.Abs(from - to) < 1.0)
		{
			BeginAnimation(HorizonProperty, null);
			Horizon = horizon;
			return;
		}
		Horizon = horizon;
		BeginAnimation(HorizonProperty, new System.Windows.Media.Animation.DoubleAnimation(from, to, new Duration(TimeSpan.FromMilliseconds(420.0)))
		{
			EasingFunction = new System.Windows.Media.Animation.QuarticEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut },
			FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop
		});
	}

	/// <summary>Где по ширине стоит светило.</summary>
	public double Sun { get; set; } = 0.73;

	private Palette? _palette;

	private string _id = "";

	private Brush? _picture;

	public void Show(ThemeProfile? theme)
	{
		_palette = theme?.Palette;
		_id = theme?.Id ?? "";
		_picture = null;
		if (theme != null)
		{
			try
			{
				_picture = BrushFactory.Wallpaper(theme, App.Current.Services.Profiles.ResolveWallpaperPath(theme)) as ImageBrush;
			}
			catch (Exception ex)
			{
				Log.Warn("Сцена: обои — " + ex.Message);
			}
		}
		InvalidateVisual();
		Reveal.Wipe(this, 900.0);
	}

	protected override void OnRender(DrawingContext dc)
	{
		double w = ActualWidth;
		double h = ActualHeight;
		if (w < 2.0 || h < 2.0)
		{
			return;
		}
		Color back = Res("BaseBrush", Color.FromRgb(31, 26, 36));
		Color accent = ThemeWindowColors.Parse(_palette?.Accent, Res("AccentBrush", Colors.HotPink));
		Color second = ThemeWindowColors.Parse(_palette?.Accent2, accent);
		Color warm = ThemeWindowColors.Parse(_palette?.Yellow, accent);
		Rect all = new Rect(0.0, 0.0, w, h);
		if (_picture != null)
		{
			dc.DrawRectangle(_picture, null, all);
			LinearGradientBrush veil = new LinearGradientBrush { StartPoint = new Point(0.0, 0.0), EndPoint = new Point(0.0, 1.0) };
			veil.GradientStops.Add(new GradientStop(Alpha(back, 215), 0.0));
			veil.GradientStops.Add(new GradientStop(Alpha(back, (byte)(Horizon > 1.0 ? 150 : 60)), 0.28));
			veil.GradientStops.Add(new GradientStop(Alpha(back, 235), 0.78));
			dc.DrawRectangle(veil, null, all);
			return;
		}
		if (Horizon > 1.0)
		{
			h = Math.Min(h, Horizon);
		}
		dc.DrawRectangle(new LinearGradientBrush(back, ThemeWindowColors.Mix(back, accent, 0.42), 90.0), null, new Rect(0.0, 0.0, w, h));
		// Светило за спиной Меты.
		Point moon = new Point(w * Sun, h * 0.44);
		double r = Math.Min(w * 0.21, h * 0.31);
		dc.DrawEllipse(Fill(ThemeWindowColors.Mix(back, second, 0.30)), null, moon, r * 1.22, r * 1.22);
		dc.DrawEllipse(Fill(ThemeWindowColors.Mix(accent, warm, back.R + back.G + back.B > 420 ? 0.92 : 0.55)), null, moon, r, r);
		if (Cities.Contains(_id))
		{
			City(dc, w, h, ThemeWindowColors.Mix(back, second, 0.34), 0.60, 0.17, 3);
			City(dc, w, h, ThemeWindowColors.Mix(back, accent, 0.18), 0.70, 0.13, 8);
		}
		else
		{
			Hill(dc, w, h, ThemeWindowColors.Mix(back, second, 0.40), 0.62, 0.075, 0.4, 1.25);
			Hill(dc, w, h, ThemeWindowColors.Mix(back, accent, 0.26), 0.71, 0.055, 2.3, 1.7);
		}
		Hill(dc, w, h, ThemeWindowColors.Mix(back, accent, 0.07), Ground - 0.02, 0.012, 3.6, 0.9);
	}

	private static void Hill(DrawingContext dc, double w, double h, Color c, double y, double amp, double phase, double waves)
	{
		StreamGeometry g = new StreamGeometry();
		using (StreamGeometryContext s = g.Open())
		{
			s.BeginFigure(new Point(0.0, h), true, true);
			for (int i = 0; i <= 64; i++)
			{
				double t = i / 64.0;
				double v = Math.Sin(phase + t * waves * Math.PI * 2.0) + 0.35 * Math.Sin(phase * 2.0 + t * waves * 11.0);
				s.LineTo(new Point(w * t, h * (y + amp * v)), false, true);
			}
			s.LineTo(new Point(w, h), false, true);
		}
		g.Freeze();
		dc.DrawGeometry(Fill(c), null, g);
	}

	private static void City(DrawingContext dc, double w, double h, Color c, double y, double amp, int seed)
	{
		Random rnd = new Random(seed);
		Brush b = Fill(c);
		for (double x = -10.0; x < w;)
		{
			double width = 34.0 + rnd.NextDouble() * 62.0;
			double top = h * (y - amp * rnd.NextDouble());
			dc.DrawRectangle(b, null, new Rect(x, top, width + 1.0, h - top));
			x += width;
		}
	}

	private Color Res(string key, Color fallback) => TryFindResource(key) is SolidColorBrush b ? b.Color : fallback;

	private static Color Alpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

	private static Brush Fill(Color c)
	{
		SolidColorBrush b = new SolidColorBrush(c);
		b.Freeze();
		return b;
	}
}

/// <summary>Лепестки, снег или строки кода, которые медленно падают по сцене. Живут, только пока сцена на виду.</summary>
internal sealed class StageDrift : FrameworkElement
{
	private readonly DispatcherTimer _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(40.0) };

	private readonly double[,] _seed = new double[26, 4];

	private double _time;

	public string ThemeId { get; set; } = "";

	public StageDrift()
	{
		IsHitTestVisible = false;
		Random rnd = new Random(11);
		for (int i = 0; i < _seed.GetLength(0); i++)
		{
			for (int k = 0; k < 4; k++)
			{
				_seed[i, k] = rnd.NextDouble();
			}
		}
		_timer.Tick += delegate
		{
			if (Window.GetWindow(this)?.IsActive == true)
			{
				_time += 0.04;
				InvalidateVisual();
			}
		};
		IsVisibleChanged += delegate
		{
			_timer.IsEnabled = IsVisible && !Motion.Reduced;
		};
	}

	protected override void OnRender(DrawingContext dc)
	{
		double w = ActualWidth;
		double h = ActualHeight;
		Brush a = TryFindResource("AccentBrush") as Brush ?? Brushes.Pink;
		Brush b = TryFindResource("TextBrush") as Brush ?? Brushes.White;
		bool snow = ThemeId is "nord" or "deep-space" or "aurora";
		bool code = ThemeId == "matrix";
		for (int i = 0; i < _seed.GetLength(0); i++)
		{
			double speed = 0.018 + 0.03 * _seed[i, 2];
			double y = ((_seed[i, 1] + _time * speed) % 1.0) * (h + 40.0) - 20.0;
			double x = _seed[i, 0] * w + (code ? 0.0 : Math.Sin(_time * 0.5 + i) * 26.0 - y * 0.12);
			double size = 3.0 + 5.0 * _seed[i, 3];
			// Над афишей ничего не летает: текст должен читаться.
			if (x < w * 0.52 && y > h * 0.42)
			{
				continue;
			}
			dc.PushOpacity(0.35 + 0.5 * _seed[i, 2]);
			if (code)
			{
				dc.DrawRoundedRectangle(a, null, new Rect(x, y, 2.5, size * 5.0), 1.2, 1.2);
			}
			else if (snow)
			{
				dc.DrawEllipse(b, null, new Point(x, y), size * 0.45, size * 0.45);
			}
			else
			{
				dc.PushTransform(new RotateTransform(_time * 40.0 * (0.4 + _seed[i, 3]) + i * 40.0, x, y));
				dc.DrawEllipse(i % 3 == 0 ? b : a, null, new Point(x, y), size, size * 0.5);
				dc.Pop();
			}
			dc.Pop();
		}
	}
}
