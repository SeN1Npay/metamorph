using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.App.Mascot;
using Metamorph.Core.Mascot;

namespace Metamorph.App.Music;

/// <summary>Земля и холмы под обложкой. Кисти живые: цвет трека меняется сам, перерисовка не нужна.</summary>
internal sealed class MusicStage : FrameworkElement
{
	private readonly SolidColorBrush _near;

	private readonly SolidColorBrush _far;

	private double _ground = 300.0;

	public MusicStage(SolidColorBrush near, SolidColorBrush far)
	{
		_near = near;
		_far = far;
		IsHitTestVisible = false;
	}

	/// <summary>Где кончается сцена и начинается управление.</summary>
	public double Ground
	{
		get => _ground;
		set
		{
			_ground = value;
			InvalidateVisual();
		}
	}

	protected override void OnRender(DrawingContext dc)
	{
		double w = ActualWidth;
		double h = ActualHeight;
		if (w < 2.0 || h < 2.0)
		{
			return;
		}
		dc.PushOpacity(0.20);
		dc.DrawRectangle(_near, null, new Rect(0.0, 0.0, w, h));
		dc.Pop();
		Hill(dc, _far, 0.34, w, h, _ground - 74.0, 20.0, 0.5, 1.0);
		Hill(dc, MusicTheme.Bg, 0.45, w, h, _ground - 38.0, 12.0, 2.4, 1.4);
		Hill(dc, _near, 0.22, w, h, _ground - 38.0, 12.0, 2.4, 1.4);
		Hill(dc, MusicTheme.Bg, 0.80, w, h, _ground - 10.0, 4.0, 4.0, 0.9);
	}

	private static void Hill(DrawingContext dc, Brush brush, double opacity, double w, double h, double y, double amp, double phase, double waves)
	{
		StreamGeometry g = new StreamGeometry();
		using (StreamGeometryContext s = g.Open())
		{
			s.BeginFigure(new Point(0.0, h), true, true);
			for (int i = 0; i <= 40; i++)
			{
				double t = i / 40.0;
				s.LineTo(new Point(w * t, y + amp * Math.Sin(phase + t * waves * Math.PI * 2.0)), false, true);
			}
			s.LineTo(new Point(w, h), false, true);
		}
		g.Freeze();
		dc.PushOpacity(opacity);
		dc.DrawGeometry(brush, null, g);
		dc.Pop();
	}
}

/// <summary>Мета перед обложкой: играет музыка — танцует, тишина — ждёт. Таймер живёт, только пока её видно.</summary>
internal sealed class StageMeta : FrameworkElement
{
	private readonly MascotCanvas _canvas = new MascotCanvas { IsHitTestVisible = false };

	private readonly MascotAnimator _anim = new MascotAnimator(9);

	private readonly DispatcherTimer _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(36.0) };

	private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

	private readonly Func<bool> _playing;

	private readonly MascotColors _colors;

	private double _last;

	public StageMeta(Func<bool> playing)
	{
		_playing = playing;
		_colors = MascotColors.From(App.Current.Services.Settings.Current.Mascot, App.Current.Session.Active?.Palette);
		IsHitTestVisible = false;
		AddVisualChild(_canvas);
		_timer.Tick += delegate
		{
			if (Window.GetWindow(this)?.WindowState != WindowState.Minimized && !PowerSaver.Active)
			{
				Frame();
			}
		};
		IsVisibleChanged += delegate
		{
			_timer.IsEnabled = IsVisible && !Motion.Reduced;
			Frame();
		};
		Unloaded += delegate
		{
			_timer.Stop();
		};
		SizeChanged += delegate
		{
			Frame();
		};
	}

	protected override int VisualChildrenCount => 1;

	protected override Visual GetVisualChild(int index) => _canvas;

	protected override Size ArrangeOverride(Size finalSize)
	{
		_canvas.Arrange(new Rect(finalSize));
		return finalSize;
	}

	private void Frame()
	{
		if (ActualWidth < 2.0 || !IsVisible)
		{
			return;
		}
		double now = _clock.Elapsed.TotalSeconds;
		double dt = Math.Clamp(now - _last, 0.0, 0.1);
		_last = now;
		MascotClip want = _playing() ? MascotClip.Dance : MascotClip.Idle;
		if (_anim.Clip != want)
		{
			_anim.Play(want);
		}
		_anim.Bass = 0.5 + 0.4 * Math.Max(0.0, Math.Sin(now * 7.5));
		double k = Math.Clamp(ActualHeight / 460.0, 0.55, 1.0);
		Point feet = new Point(ActualWidth * 0.80, ActualHeight - 2.0);
		_canvas.SetShadow(feet, 84.0 * k, 1.0);
		_canvas.SetItems(MascotRig.Render(_anim.Update(dt), _colors, Affine.Scale(k, k).Then(Affine.Translate(feet.X, feet.Y))));
	}
}
