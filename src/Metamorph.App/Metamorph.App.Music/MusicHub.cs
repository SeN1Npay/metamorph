using System;
using System.Windows;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Music;

// Один плеер на приложение; окно и мини-плеер можно закрывать — музыка продолжает играть.
internal static class MusicHub
{
	private static MusicPlayer? _player;

	private static MusicWindow? _window;

	private static MiniPlayerWindow? _mini;

	private static bool _exitHooked;

	// Частые Restyle() подряд (например, при перетаскивании ползунка масштаба/скругления) схлопываются
	// в одну пересборку окна — таймер перезапускается при каждом новом вызове.
	private static DispatcherTimer? _restyleTimer;

	public static bool IsStarted => _player != null;

	public static bool IsMiniOpen => _mini != null;

	public static MusicPlayer Player
	{
		get
		{
			if (_player == null)
			{
				_player = new MusicPlayer();
				CoverAccent.Attach(_player);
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
			MetaDialog.Show(ex.Message, "Metamorph — Музыка", MessageBoxButton.OK, MessageBoxImage.Exclamation);
		}
	}

	// Клик по имени исполнителя (плеер, мини-плеер, очередь, полный экран, вкладка «Музыка»):
	// открыть окно «Музыка» и перейти к исполнителю. Воспроизведение не трогается.
	public static void ShowArtist(MusicTrack track, ArtistRef artist)
	{
		try
		{
			Show();
			_window?.OpenArtist(track, artist);
		}
		catch (Exception ex)
		{
			Log.Error("Окно «Музыка» — переход к исполнителю", ex);
		}
	}

	// Клик по названию альбома в подписи трека или в нижней панели: окно «Музыка» → страница альбома.
	public static void ShowAlbum(MusicTrack track)
	{
		try
		{
			Show();
			_window?.OpenAlbum(track);
		}
		catch (Exception ex)
		{
			Log.Error("Окно «Музыка» — переход к альбому", ex);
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

	// Перестроить окно после смены оформления (цвета, плотность, масштаб) на том же месте, без мигания:
	// новое окно создаётся и показывается ДО закрытия старого, а раздел/прокрутка/панель — восстанавливаются.
	// Частые вызовы подряд (перетаскивание слайдера) схлопываются в одну пересборку через debounce ~250 мс.
	public static void Restyle()
	{
		if (_window == null)
		{
			return;
		}
		if (_restyleTimer == null)
		{
			_restyleTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250.0) };
			_restyleTimer.Tick += delegate
			{
				_restyleTimer!.Stop();
				DoRestyle();
			};
		}
		_restyleTimer.Stop();
		_restyleTimer.Start();
	}

	private static void DoRestyle()
	{
		MusicWindow? old = _window;
		if (old == null)
		{
			return;
		}
		try
		{
			MusicWindow.ViewState state = old.CaptureState();
			Rect bounds = old.WindowState == WindowState.Normal ? new Rect(old.Left, old.Top, old.ActualWidth, old.ActualHeight) : old.RestoreBounds;
			bool maximized = old.WindowState == WindowState.Maximized;
			Open(bounds);
			MusicWindow created = _window!;
			if (maximized)
			{
				created.WindowState = WindowState.Maximized;
			}
			created.ContentRendered += OnCreatedRendered;
			Show();
			RestyleMini();
			old.Close();

			void OnCreatedRendered(object? sender, EventArgs e)
			{
				created.ContentRendered -= OnCreatedRendered;
				created.Dispatcher.BeginInvoke(new Action(() => created.RestoreState(state)), DispatcherPriority.ContextIdle);
			}
		}
		catch (Exception ex)
		{
			Log.Error("Окно «Музыка» — смена оформления", ex);
		}
	}

	// Мини-плеер зависит от той же темы (цвет, скругление), поэтому пересоздаётся вместе с окном;
	// позицию переносим напрямую (без промежуточного чтения/записи настроек), новый — создаём до закрытия старого.
	private static void RestyleMini()
	{
		MiniPlayerWindow? oldMini = _mini;
		if (oldMini == null)
		{
			return;
		}
		try
		{
			Player.Settings.MiniLeft = oldMini.Left;
			Player.Settings.MiniTop = oldMini.Top;
			MiniPlayerWindow newMini = new MiniPlayerWindow(Player);
			newMini.Closed += delegate
			{
				if (_mini == newMini)
				{
					_mini = null;
				}
			};
			_mini = newMini;
			newMini.Show();
			oldMini.Close();
		}
		catch (Exception ex)
		{
			Log.Error("Мини-плеер — смена оформления", ex);
		}
	}

	// Режим экономии включился или выключился: окно с авророй или визуализатором пересобирается
	// (аврора и столбики не создаются в режиме экономии). Обычное окно без них не трогаем.
	public static void OnPowerSaverChanged()
	{
		MusicPlayer? player = _player;
		if (_window == null || player == null)
		{
			return;
		}
		if (player.Settings.BackdropStyle >= 2 || player.Settings.Visualizer)
		{
			Restyle();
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
			_restyleTimer?.Stop();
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
