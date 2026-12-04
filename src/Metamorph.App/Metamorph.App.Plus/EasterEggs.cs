using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Native;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// Konami-код и пара других секретных мелочей: наблюдает за клавиатурой (никогда не перехватывает её) и,
// когда опознаёт секретную последовательность, показывает короткий весёлый визуальный сюрприз.
internal static class EasterEggs
{
	private static LowLevelKeyboardHook? _hook;

	private static SecretSequenceMatcher? _matcher;

	private static readonly int[] Konami = { 0x26, 0x26, 0x28, 0x28, 0x25, 0x27, 0x25, 0x27, 0x42, 0x41 };

	// M,E,T,A
	private static readonly int[] MetaWord = { 0x4D, 0x45, 0x54, 0x41 };

	public static void Start()
	{
		if (_hook != null)
		{
			return;
		}
		_matcher = new SecretSequenceMatcher();
		_matcher.Register("konami", Konami);
		_matcher.Register("meta", MetaWord);
		try
		{
			_hook = new LowLevelKeyboardHook();
			_hook.KeyDown += OnKeyDown;
		}
		catch (Exception ex)
		{
			Log.Warn("Пасхалки: не удалось поставить хук клавиатуры — " + ex.Message);
		}
	}

	public static void Stop()
	{
		if (_hook != null)
		{
			_hook.KeyDown -= OnKeyDown;
			_hook.Dispose();
			_hook = null;
		}
	}

	private static void OnKeyDown(int vkCode)
	{
		string? secret = _matcher?.Push(vkCode);
		if (secret == null)
		{
			return;
		}
		// Диспетчер UI-потока может быть другим, чем у хука (хук стоит в потоке, создавшем его) — на всякий случай оборачиваем.
		Application? app = Application.Current;
		if (app == null)
		{
			return;
		}
		app.Dispatcher.BeginInvoke(new Action(() =>
		{
			if (secret == "konami")
			{
				ShowConfetti();
				App.Current?.CheckAchievements(Metamorph.Core.Services.AchievementBook.Konami);
			}
			else if (secret == "meta")
			{
				App.Current?.MascotBrain?.Say("META!", 3.0);
			}
		}));
	}

	// Короткая вспышка конфетти — прозрачное, не перехватывающее клики окно поверх всего, закрывается само.
	private static void ShowConfetti()
	{
		try
		{
			Random rnd = new Random();
			Canvas canvas = new Canvas();
			Window window = new Window
			{
				WindowStyle = WindowStyle.None,
				AllowsTransparency = true,
				Background = Brushes.Transparent,
				ShowInTaskbar = false,
				ShowActivated = false,
				Topmost = true,
				ResizeMode = ResizeMode.NoResize,
				IsHitTestVisible = false,
				Left = SystemParameters.VirtualScreenLeft,
				Top = SystemParameters.VirtualScreenTop,
				Width = SystemParameters.VirtualScreenWidth,
				Height = SystemParameters.VirtualScreenHeight,
				Content = canvas
			};
			window.SourceInitialized += delegate
			{
				nint hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
				WindowEffects.MakeToolWindow(hwnd, noActivate: true);
				// Мышь всегда проходит насквозь — это декоративный оверлей, не часть интерфейса.
				NativeMethods.SetWindowLong(hwnd, -20, NativeMethods.GetWindowLong(hwnd, -20) | Win32.WS_EX_TRANSPARENT);
			};
			Color[] palette = { Colors.Gold, Colors.HotPink, Colors.MediumPurple, Colors.LightSkyBlue, Colors.LimeGreen };
			for (int i = 0; i < 80; i++)
			{
				Ellipse dot = new Ellipse
				{
					Width = 6.0 + rnd.NextDouble() * 6.0,
					Height = 6.0 + rnd.NextDouble() * 6.0,
					Fill = new SolidColorBrush(palette[rnd.Next(palette.Length)])
				};
				double startX = window.Width * rnd.NextDouble();
				double endY = window.Height * (0.5 + rnd.NextDouble() * 0.5);
				Canvas.SetLeft(dot, startX);
				Canvas.SetTop(dot, -20.0);
				canvas.Children.Add(dot);
				DoubleAnimation fall = new DoubleAnimation(-20.0, endY, TimeSpan.FromSeconds(1.2 + rnd.NextDouble() * 0.8))
				{
					EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
				};
				DoubleAnimation fade = new DoubleAnimation(1.0, 0.0, TimeSpan.FromSeconds(0.6)) { BeginTime = TimeSpan.FromSeconds(1.0) };
				dot.BeginAnimation(Canvas.TopProperty, fall);
				dot.BeginAnimation(UIElement.OpacityProperty, fade);
			}
			window.Show();
			DispatcherTimer closeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
			closeTimer.Tick += delegate
			{
				closeTimer.Stop();
				window.Close();
			};
			closeTimer.Start();
		}
		catch (Exception ex)
		{
			Log.Warn("Пасхалка «Konami»: " + ex.Message);
		}
	}
}
