using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Metamorph.App.Music;
using Metamorph.App.Reminders;
using Metamorph.Core.Music;
using Metamorph.Core.Dock;
using Metamorph.Core.Native;
using Metamorph.App.Infrastructure;

namespace Metamorph.App.Plus;

// Подсветка краёв экрана под музыку (как Ambilight): мягкое свечение цвета обложки пульсирует под бас.
// Окно прозрачно для мыши, прячется в полноэкранных играх/видео и когда музыка не играет.
internal sealed class AmbientGlow : Window
{
	private const int GwlExStyle = -20;

	private static AmbientGlow? _instance;

	private readonly SolidColorBrush _color = new SolidColorBrush(ReminderTheme.Accent.Color);
	private readonly Grid _edges = new Grid { IsHitTestVisible = false };
	private IDisposable? _spectrum;
	private string? _key;
	private double _level;
	private long _lastCheck;
	private bool _hiddenForFullscreen;

	[DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
	private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

	[DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
	private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

	public static void Sync(bool on)
	{
		if (on && _instance == null)
		{
			_instance = new AmbientGlow();
			_instance.Show();
		}
		else if (!on && _instance != null)
		{
			_instance.Close();
			_instance = null;
		}
	}

	private AmbientGlow()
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
		Left = 0.0;
		Top = 0.0;
		Width = SystemParameters.PrimaryScreenWidth;
		Height = SystemParameters.PrimaryScreenHeight;
		double size = 46.0;
		AddEdge(new Rectangle { Height = size, VerticalAlignment = VerticalAlignment.Top }, new Point(0.5, 0.0), new Point(0.5, 1.0));
		AddEdge(new Rectangle { Height = size, VerticalAlignment = VerticalAlignment.Bottom }, new Point(0.5, 1.0), new Point(0.5, 0.0));
		AddEdge(new Rectangle { Width = size, HorizontalAlignment = HorizontalAlignment.Left }, new Point(0.0, 0.5), new Point(1.0, 0.5));
		AddEdge(new Rectangle { Width = size, HorizontalAlignment = HorizontalAlignment.Right }, new Point(1.0, 0.5), new Point(0.0, 0.5));
		_edges.Opacity = 0.0;
		Content = _edges;
		SourceInitialized += delegate
		{
			IntPtr hwnd = new WindowInteropHelper(this).Handle;
			long ex = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
			ex |= 0x20L | 0x80000L | 0x80L | 0x08000000L;
			SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(ex));
		};
		Loaded += delegate
		{
			_spectrum = Viz.Acquire();
			CompositionTarget.Rendering += OnFrame;
		};
		Closed += delegate
		{
			CompositionTarget.Rendering -= OnFrame;
			_spectrum?.Dispose();
		};
	}

	private void AddEdge(Rectangle edge, Point from, Point to)
	{
		LinearGradientBrush brush = new LinearGradientBrush { StartPoint = from, EndPoint = to };
		GradientStop strong = new GradientStop(_color.Color, 0.0);
		GradientStop clear = new GradientStop(Color.FromArgb(0, _color.Color.R, _color.Color.G, _color.Color.B), 1.0);
		brush.GradientStops.Add(strong);
		brush.GradientStops.Add(clear);
		edge.Fill = brush;
		edge.Tag = brush;
		_edges.Children.Add(edge);
	}

	private void Recolor(Color c)
	{
		foreach (UIElement child in _edges.Children)
		{
			if (child is Rectangle { Tag: LinearGradientBrush brush } && !brush.IsFrozen)
			{
				brush.GradientStops[0].Color = c;
				brush.GradientStops[1].Color = Color.FromArgb(0, c.R, c.G, c.B);
			}
		}
	}

	private void OnFrame(object? sender, EventArgs e)
	{
		long now = Environment.TickCount64;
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
		_level += (target - _level) * (target > _level ? 0.35 : 0.08);
		_edges.Opacity = _level;
	}
}
