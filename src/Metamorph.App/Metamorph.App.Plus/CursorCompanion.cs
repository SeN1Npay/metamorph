using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Native;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// Прозрачный, некликабельный оверлей на весь виртуальный экран: короткий след искр возле системного курсора.
// Не трогает файлы курсора Windows и не мешает кликам — WS_EX_TRANSPARENT пропускает их насквозь.
internal sealed class CursorCompanion : Window
{
	// Живёт доли секунды и угасает — лёгкий штрих у курсора, а не рендер-луп с физикой.
	private sealed class Spark
	{
		public Ellipse Shape = null!;

		public double Vx;

		public double Vy;

		public double Life;

		public double MaxLife;
	}

	// Ограничение живых искр, чтобы не нагружать Canvas на слабых ПК.
	private const int MaxSparks = 40;

	private readonly Canvas _canvas = new Canvas();

	private readonly DispatcherTimer _timer = new DispatcherTimer(DispatcherPriority.Render)
	{
		Interval = TimeSpan.FromMilliseconds(32.0)
	};

	private readonly List<Spark> _sparks = new List<Spark>();

	private readonly Random _rnd = new Random();

	private double _lastCursorX = double.NaN;

	private double _lastCursorY = double.NaN;

	private DateTime _lastTick = DateTime.UtcNow;

	public Color Accent { get; set; } = Color.FromRgb(203, 166, 247);

	public CursorCompanion()
	{
		Title = "Metamorph Cursor Companion";
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		ShowActivated = false;
		Topmost = true;
		IsHitTestVisible = false;
		Focusable = false;
		Left = SystemParameters.VirtualScreenLeft;
		Top = SystemParameters.VirtualScreenTop;
		Width = SystemParameters.VirtualScreenWidth;
		Height = SystemParameters.VirtualScreenHeight;
		Content = _canvas;
		SourceInitialized += delegate
		{
			nint hwnd = new WindowInteropHelper(this).Handle;
			WindowEffects.MakeToolWindow(hwnd, noActivate: true);
			// Мышь всегда проходит насквозь — это декоративный оверлей, не часть интерфейса.
			NativeMethods.SetWindowLong(hwnd, -20, NativeMethods.GetWindowLong(hwnd, -20) | Win32.WS_EX_TRANSPARENT);
		};
		_timer.Tick += delegate
		{
			Tick();
		};
	}

	public void Start()
	{
		_lastTick = DateTime.UtcNow;
		Show();
		_timer.Start();
	}

	public void StopAndClose()
	{
		_timer.Stop();
		Close();
	}

	private void Tick()
	{
		DateTime now = DateTime.UtcNow;
		double dt = Math.Min(0.1, (now - _lastTick).TotalSeconds);
		_lastTick = now;
		try
		{
			if (Win32.GetCursorPos(out Win32.POINT pt))
			{
				double scale = Display.Scale;
				double x = (double)pt.X / scale - Left;
				double y = (double)pt.Y / scale - Top;
				if (double.IsNaN(_lastCursorX))
				{
					_lastCursorX = x;
					_lastCursorY = y;
				}
				else
				{
					double dx = x - _lastCursorX;
					double dy = y - _lastCursorY;
					// Искры появляются, только когда курсор реально движется — неподвижный курсор не мигает вечно.
					if (Math.Sqrt(dx * dx + dy * dy) > 1.5 && _sparks.Count < MaxSparks)
					{
						SpawnSpark(x, y);
					}
					_lastCursorX = x;
					_lastCursorY = y;
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Курсор-компаньон: " + ex.Message);
		}
		StepSparks(dt);
	}

	private void SpawnSpark(double x, double y)
	{
		double angle = _rnd.NextDouble() * Math.PI * 2.0;
		double speed = 10.0 + _rnd.NextDouble() * 24.0;
		double size = 2.5 + _rnd.NextDouble() * 2.5;
		Ellipse shape = new Ellipse
		{
			Width = size,
			Height = size,
			Fill = new SolidColorBrush(Accent)
		};
		Canvas.SetLeft(shape, x - size / 2.0);
		Canvas.SetTop(shape, y - size / 2.0);
		_canvas.Children.Add(shape);
		_sparks.Add(new Spark
		{
			Shape = shape,
			Vx = Math.Cos(angle) * speed,
			Vy = Math.Sin(angle) * speed,
			Life = 0.0,
			MaxLife = 0.35 + _rnd.NextDouble() * 0.25
		});
	}

	private void StepSparks(double dt)
	{
		for (int i = _sparks.Count - 1; i >= 0; i--)
		{
			Spark s = _sparks[i];
			s.Life += dt;
			if (s.Life >= s.MaxLife)
			{
				_canvas.Children.Remove(s.Shape);
				_sparks.RemoveAt(i);
				continue;
			}
			double left = Canvas.GetLeft(s.Shape) + s.Vx * dt;
			double top = Canvas.GetTop(s.Shape) + s.Vy * dt;
			Canvas.SetLeft(s.Shape, left);
			Canvas.SetTop(s.Shape, top);
			s.Shape.Opacity = Math.Max(0.0, 1.0 - s.Life / s.MaxLife);
		}
	}
}
