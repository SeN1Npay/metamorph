using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Native;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// Экранная лупа: небольшое увеличенное окно у курсора. Проще и надёжнее Magnification API —
// просто берём кусок экрана через GDI (Graphics.CopyFromScreen) и увеличиваем его в обычном Image.
// Окно кликбезопасно (WS_EX_TRANSPARENT) и смещено от курсора, чтобы не закрывать увеличиваемую область.
internal sealed class MagnifierLoupe : Window
{
	// Размер захватываемой области экрана в физических пикселях (до масштабирования).
	private const int CaptureSize = 140;

	// Во сколько раз увеличивается захваченный фрагмент.
	private const double Zoom = 2.5;

	// Смещение окна от курсора в DIP, чтобы лупа не перекрывала то, что увеличивает.
	private const double Offset = 28.0;

	private static MagnifierLoupe? _instance;

	private readonly System.Windows.Controls.Image _image = new System.Windows.Controls.Image
	{
		Stretch = Stretch.Fill,
		SnapsToDevicePixels = true
	};

	private readonly DispatcherTimer _timer = new DispatcherTimer(DispatcherPriority.Render)
	{
		Interval = TimeSpan.FromMilliseconds(60.0)
	};

	public static bool IsOpen => _instance != null;

	private MagnifierLoupe()
	{
		Title = "Metamorph Loupe";
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = System.Windows.Media.Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		ShowActivated = false;
		Topmost = true;
		Focusable = false;
		IsHitTestVisible = false;
		double side = CaptureSize * Zoom / Display.Scale;
		Width = side;
		Height = side;
		Border border = new Border
		{
			BorderBrush = System.Windows.Media.Brushes.White,
			BorderThickness = new Thickness(2.0),
			CornerRadius = new CornerRadius(side / 2.0),
			ClipToBounds = true,
			Child = _image
		};
		Content = border;
		SourceInitialized += delegate
		{
			nint hwnd = new WindowInteropHelper(this).Handle;
			// Тот же набор флагов, что у AmbientGlow: слоистое, кликбезопасное, инструментальное, без активации окно.
			long ex = NativeMethods.GetWindowLong(hwnd, -20);
			ex |= 0x20L | 0x80000L | 0x80L | 0x08000000L;
			NativeMethods.SetWindowLong(hwnd, -20, ex);
		};
		_timer.Tick += delegate
		{
			Tick();
		};
	}

	public static void Toggle()
	{
		if (_instance != null)
		{
			Close_();
		}
		else
		{
			_instance = new MagnifierLoupe();
			_instance._timer.Start();
			_instance.Show();
		}
	}

	private static void Close_()
	{
		MagnifierLoupe? instance = _instance;
		_instance = null;
		if (instance != null)
		{
			instance._timer.Stop();
			instance.Close();
		}
	}

	private void Tick()
	{
		try
		{
			if (!Win32.GetCursorPos(out Win32.POINT pt))
			{
				return;
			}
			double scale = Display.Scale;
			Left = pt.X / scale + Offset;
			Top = pt.Y / scale + Offset;
			_image.Source = Capture(pt.X, pt.Y);
		}
		catch (Exception ex)
		{
			Log.Warn("Лупа: " + ex.Message);
			Close_();
		}
	}

	// Захватывает квадрат экрана вокруг точки (в физических пикселях) и кодирует в WPF BitmapSource через PNG —
	// надёжнее, чем держать и переносить GDI-хэндл HBITMAP между слоями.
	private static BitmapSource? Capture(int cx, int cy)
	{
		int x = cx - CaptureSize / 2;
		int y = cy - CaptureSize / 2;
		using Bitmap bitmap = new Bitmap(CaptureSize, CaptureSize, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
		using (Graphics g = Graphics.FromImage(bitmap))
		{
			g.CopyFromScreen(x, y, 0, 0, new System.Drawing.Size(CaptureSize, CaptureSize), CopyPixelOperation.SourceCopy);
		}
		using MemoryStream stream = new MemoryStream();
		bitmap.Save(stream, ImageFormat.Png);
		stream.Position = 0L;
		BitmapImage image = new BitmapImage();
		image.BeginInit();
		image.CacheOption = BitmapCacheOption.OnLoad;
		image.StreamSource = stream;
		image.EndInit();
		image.Freeze();
		return image;
	}
}
