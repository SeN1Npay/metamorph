using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Metamorph.App.Music;
using Metamorph.App.Reminders;
using Metamorph.Core.Music;
using Metamorph.Core.Dock;
using Metamorph.Core.Native;
using Metamorph.App.Infrastructure;

namespace Metamorph.App.Plus;

// Подсветка краёв экрана под музыку (как Ambilight): мягкое свечение цвета обложки пульсирует под бас.
// Окна прозрачны для мыши, прячутся в полноэкранных играх/видео и когда музыка не играет.
//
// Производительность: раньше это было одно прозрачное окно на весь экран, которое перерисовывалось ~60 раз в секунду —
// для окна с прозрачностью Windows каждый кадр заново передаёт всю картинку 1920×1080 (~30 % видеокарты под музыку).
// Теперь — 4 узких окна по краям (в ~8 раз меньше пикселей), не чаще 30 кадров/с, кадр пропускается, если яркость
// почти не изменилась, а без музыки окна скрыты и покадровая обработка полностью остановлена.
internal sealed class AmbientGlow : Window
{
	private const int GwlExStyle = -20;

	private const double EdgeSize = 46.0;

	private const long FrameMs = 33L;

	private static readonly List<AmbientGlow> _windows = new List<AmbientGlow>();

	private static readonly List<LinearGradientBrush> _brushes = new List<LinearGradientBrush>();

	private static IDisposable? _spectrum;

	private static DispatcherTimer? _idleTimer;

	private static bool _rendering;

	private static string? _key;

	private static double _level;

	private static double _applied = -1.0;

	private static long _lastCheck;

	private static long _lastFrame;

	private static bool _hiddenForFullscreen;

	private readonly Rectangle _edge;

	[DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
	private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

	[DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
	private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

	public static void Sync(bool on)
	{
		if (on && _windows.Count == 0)
		{
			Start();
		}
		else if (!on && _windows.Count > 0)
		{
			Stop();
		}
	}

	private static void Start()
	{
		double w = SystemParameters.PrimaryScreenWidth;
		double h = SystemParameters.PrimaryScreenHeight;
		Color c = ReminderTheme.Accent.Color;
		_windows.Add(new AmbientGlow(0.0, 0.0, w, EdgeSize, new Point(0.5, 0.0), new Point(0.5, 1.0), c));
		_windows.Add(new AmbientGlow(0.0, h - EdgeSize, w, EdgeSize, new Point(0.5, 1.0), new Point(0.5, 0.0), c));
		_windows.Add(new AmbientGlow(0.0, 0.0, EdgeSize, h, new Point(0.0, 0.5), new Point(1.0, 0.5), c));
		_windows.Add(new AmbientGlow(w - EdgeSize, 0.0, EdgeSize, h, new Point(1.0, 0.5), new Point(0.0, 0.5), c));
		_level = 0.0;
		_applied = -1.0;
		_key = null;
		_lastCheck = 0L;
		_lastFrame = 0L;
		foreach (AmbientGlow window in _windows)
		{
			window.Show();
		}
		Apply(0.0);
		_spectrum = Viz.Acquire();
		_idleTimer = new DispatcherTimer(DispatcherPriority.Background)
		{
			Interval = TimeSpan.FromSeconds(1.0)
		};
		_idleTimer.Tick += delegate
		{
			if (!_rendering && MusicHub.IsStarted && MusicHub.Player.IsPlaying)
			{
				StartRendering();
			}
		};
		_idleTimer.Start();
		StartRendering();
	}

	private static void Stop()
	{
		StopRendering();
		_idleTimer?.Stop();
		_idleTimer = null;
		_spectrum?.Dispose();
		_spectrum = null;
		foreach (AmbientGlow window in _windows)
		{
			window.Close();
		}
		_windows.Clear();
		_brushes.Clear();
	}

	private static void StartRendering()
	{
		if (!_rendering)
		{
			_rendering = true;
			CompositionTarget.Rendering += OnFrame;
		}
	}

	private static void StopRendering()
	{
		if (_rendering)
		{
			_rendering = false;
			CompositionTarget.Rendering -= OnFrame;
		}
	}

	private AmbientGlow(double left, double top, double width, double height, Point from, Point to, Color c)
	{
		Title = "Metamorph — подсветка";
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		ShowActivated = false;
		Topmost = true;
		Focusable = false;
		IsHitTestVisible = false;
		Left = left;
		Top = top;
		Width = width;
		Height = height;
		LinearGradientBrush brush = new LinearGradientBrush
		{
			StartPoint = from,
			EndPoint = to
		};
		brush.GradientStops.Add(new GradientStop(c, 0.0));
		brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1.0));
		_brushes.Add(brush);
		_edge = new Rectangle
		{
			Fill = brush,
			IsHitTestVisible = false,
			Opacity = 0.0
		};
		Content = _edge;
		SourceInitialized += delegate
		{
			IntPtr hwnd = new WindowInteropHelper(this).Handle;
			long ex = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
			ex |= 0x20L | 0x80000L | 0x80L | 0x08000000L;
			SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(ex));
		};
	}

	private static void Recolor(Color c)
	{
		foreach (LinearGradientBrush brush in _brushes)
		{
			if (!brush.IsFrozen)
			{
				brush.GradientStops[0].Color = c;
				brush.GradientStops[1].Color = Color.FromArgb(0, c.R, c.G, c.B);
			}
		}
	}

	private static void Apply(double level)
	{
		_applied = level;
		bool show = level > 0.0;
		foreach (AmbientGlow window in _windows)
		{
			window._edge.Opacity = level;
			if (show && !window.IsVisible)
			{
				window.Show();
			}
			else if (!show && window.IsVisible)
			{
				window.Hide();
			}
		}
	}

	private static void OnFrame(object? sender, EventArgs e)
	{
		long now = Environment.TickCount64;
		if (now - _lastFrame < FrameMs)
		{
			return;
		}
		_lastFrame = now;
		bool playing = MusicHub.IsStarted && MusicHub.Player.IsPlaying;
		if (now - _lastCheck > 1000)
		{
			_lastCheck = now;
			nint fg = Win32.GetForegroundWindow();
			_hiddenForFullscreen = fg != IntPtr.Zero && WindowActions.IsFullscreen(fg);
			MusicTrack? track = MusicHub.IsStarted ? MusicHub.Player.Current : null;
			if (track != null && track.Key != _key)
			{
				_key = track.Key;
				ColorTools.FromCover(CoverCache.Get(track.Cover(50), 24), c => Recolor(ColorTools.Vivid(c, dark: true)));
			}
		}
		double target = 0.0;
		if (playing && !_hiddenForFullscreen)
		{
			Viz.Sample();
			double bass = Viz.Band(0.0, 0.12);
			target = Viz.Active ? 0.12 + Math.Min(1.0, bass * 1.4) * 0.6 : 0.2;
		}
		// Коэффициенты сглаживания пересчитаны под 30 кадров/с (раньше 0.35/0.08 на 60 кадров/с).
		_level += (target - _level) * (target > _level ? 0.58 : 0.15);
		if (target == 0.0 && _level < 0.004)
		{
			_level = 0.0;
			if (_applied != 0.0)
			{
				Apply(0.0);
			}
			// Светить нечего — останавливаем покадровую обработку; таймер раз в секунду разбудит, когда музыка заиграет.
			StopRendering();
			return;
		}
		if (Math.Abs(_level - _applied) >= 0.004)
		{
			Apply(_level);
		}
	}
}
