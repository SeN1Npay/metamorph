using System;
using System.Windows;
using Metamorph.Core.Services;

namespace Metamorph.App.Music;

// Один плеер на приложение; окно и мини-плеер можно закрывать — музыка продолжит играть.
internal static class MusicHub
{
	private static MusicPlayer? _player;

	private static MusicWindow? _window;

	private static MiniPlayerWindow? _mini;

	private static bool _exitHooked;

	public static bool IsStarted => _player != null;

	public static bool IsMiniOpen => _mini != null;

	public static MusicPlayer Player
	{
		get
		{
			if (_player == null)
			{
				_player = new MusicPlayer();
				if (!_exitHooked && Application.Current != null)
				{
					_exitHooked = true;
					Application.Current.Exit += delegate
					{
						Shutdown();
					};
				}
			}
			return _player;
		}
	}

	public static void Show()
	{
		try
		{
			if (_window == null)
			{
				Open(null);
			}
			MusicWindow window = _window!;
			window.Show();
			if (window.WindowState == WindowState.Minimized)
			{
				window.WindowState = WindowState.Normal;
			}
			window.Activate();
		}
		catch (Exception ex)
		{
			Log.Error("Окно «Музыка»", ex);
			MessageBox.Show(ex.Message, "Metamorph — Музыка", MessageBoxButton.OK, MessageBoxImage.Exclamation);
		}
	}

	private static void Open(Rect? bounds)
	{
		MusicWindow window = new MusicWindow(Player);
		if (bounds.HasValue)
		{
			window.WindowStartupLocation = WindowStartupLocation.Manual;
			window.Left = bounds.Value.Left;
			window.Top = bounds.Value.Top;
			window.Width = bounds.Value.Width;
			window.Height = bounds.Value.Height;
		}
		window.Closed += delegate
		{
			if (_window == window)
			{
				_window = null;
			}
		};
		_window = window;
	}

	// Пересобрать окно после смены оформления (цвета, плотность, масштаб) на том же месте.
	public static void Restyle()
	{
		MusicWindow? old = _window;
		if (old == null)
		{
			return;
		}
		Rect bounds = old.WindowState == WindowState.Normal ? new Rect(old.Left, old.Top, old.ActualWidth, old.ActualHeight) : old.RestoreBounds;
		bool maximized = old.WindowState == WindowState.Maximized;
		_window = null;
		old.Close();
		Open(bounds);
		if (maximized)
		{
			_window!.WindowState = WindowState.Maximized;
		}
		Show();
		if (_mini != null)
		{
			_mini.Close();
			ToggleMini();
		}
	}

	public static void ToggleMini()
	{
		try
		{
			if (_mini != null)
			{
				_mini.Close();
				return;
			}
			MiniPlayerWindow mini = new MiniPlayerWindow(Player);
			mini.Closed += delegate
			{
				if (_mini == mini)
				{
					_mini = null;
				}
			};
			_mini = mini;
			mini.Show();
		}
		catch (Exception ex)
		{
			Log.Error("Мини-плеер", ex);
		}
	}

	public static void TogglePlay()
	{
		if (_player != null)
		{
			_player.TogglePlay();
		}
		else
		{
			Show();
		}
	}

	public static void Shutdown()
	{
		try
		{
			_mini?.Close();
			_window?.Close();
		}
		catch
		{
		}
		_mini = null;
		_window = null;
		_player?.Dispose();
		_player = null;
	}
}
