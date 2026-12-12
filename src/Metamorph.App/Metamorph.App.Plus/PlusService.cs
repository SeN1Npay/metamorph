using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.App.Music;
using Metamorph.App.Reminders;
using Metamorph.Core.Dock;
using Metamorph.Core.Music;
using Metamorph.Core.Localization;
using Metamorph.Core.Native;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

internal sealed class PlusSettings
{
	public bool Hotkeys { get; set; } = true;
	public bool UiSounds { get; set; } = true;
	/// <summary>История буфера обмена. По умолчанию выключена: в буфер попадают пароли и личные данные.</summary>
	public bool ClipboardHistory { get; set; }
	public bool ClipboardPersist { get; set; }
	public bool IdleScreen { get; set; } = true;
	public int IdleMinutes { get; set; } = 5;
	public bool Discord { get; set; }
	public string DiscordClientId { get; set; } = "";
	public string WhatsNew { get; set; } = "";
	public bool TimeThemes { get; set; }
	public string DayTheme { get; set; } = "";
	public string EveningTheme { get; set; } = "";
	public string NightTheme { get; set; } = "";
	public int DayHour { get; set; } = 7;
	public int EveningHour { get; set; } = 18;
	public int NightHour { get; set; } = 23;
	public bool WallpaperAccent { get; set; }
	public string FontFamily { get; set; } = "";
	public bool MetaVibe { get; set; } = true;
	public bool AmbientGlow { get; set; }
	public bool DesktopCard { get; set; }
	public double? CardLeft { get; set; }
	public double? CardTop { get; set; }
}

// «Metamorph Плюс»: горячие клавиши, звуки интерфейса, история буфера, экран покоя, Discord, резервная копия,
// окно «Что нового». Запускается из TrayIcon вместе с приложением.
internal static class PlusService
{
	public const string Version = "plus-2026-11d";

	private static PlusSettings _settings = new PlusSettings();

	private static DispatcherTimer? _timer;

	private static DiscordPresence? _discord;

	private static bool _started;

	private static int _ticks;

	public static PlusSettings Settings => _settings;

	public static string HotkeyProblems => FailedHotkeys.Count == 0 ? "" : Loc.F("Заняты другими программами: {0}", string.Join(", ", FailedHotkeys));

	// Список незарегистрированных сочетаний (заняты другой программой) — те же имена, что регистрирует общий HotkeyManager.
	// Явный каст к IReadOnlyList<string> — иначе "??" не компилируется (List<string> и string[] не приводятся друг к другу напрямую).
	public static IReadOnlyList<string> FailedHotkeys
	{
		get
		{
			IReadOnlyList<string>? all = (System.Windows.Application.Current as App)?.HotkeyFailures;
			List<string> list = new List<string>();
			if (all == null)
			{
				return list;
			}
			foreach (string f in all)
			{
				int colon = f.IndexOf(':');
				if (colon > 0 && Metamorph.Core.Services.HotkeyActions.IsPlus(f.Substring(0, colon).Trim()))
				{
					list.Add(f);
				}
			}
			return list;
		}
	}

	// Устарело: клавиши Плюс теперь настраиваются (HotkeyActions.Plus, settings.hotkeys). Список ниже — только справка о значениях по умолчанию. Должен совпадать с регистрацией в ApplyHotkeys() ниже —
	// при изменении набора клавиш там правьте и этот список.
	public static readonly IReadOnlyList<(string Keys, string Action)> FixedHotkeys = new (string Keys, string Action)[]
	{
		("Ctrl+Alt+Пробел", "Музыка: пауза/продолжить"),
		("Ctrl+Alt+→", "Музыка: следующий трек"),
		("Ctrl+Alt+←", "Музыка: предыдущий трек"),
		("Ctrl+Alt+L", "Музыка: лайк треку"),
		("Ctrl+Alt+M", "Музыка: мини-плеер"),
		("Ctrl+Alt+F", "Музыка: полноэкранный режим (сейчас играет)"),
		("Ctrl+Alt+R", "Быстрое напоминание"),
		("Ctrl+Alt+V", "История буфера обмена"),
		("Ctrl+Alt+P", "Фокус (помодоро)"),
		("Ctrl+Alt+N", "Голосовая заметка"),
		("Ctrl+Alt+H", "История уведомлений"),
		("Ctrl+Alt+Q", "Не беспокоить (панель + док + карточки)"),
		("Ctrl+Alt+S", "Тишина (пауза обоев + тихие звуки)")
	};

	private static bool _hotkeyStringsRegistered;

	private static void RegisterHotkeyStrings()
	{
		if (_hotkeyStringsRegistered)
		{
			return;
		}
		_hotkeyStringsRegistered = true;
		Loc.AddEnglish(
			("Заняты другими программами: {0}", "Already taken by other programs: {0}"),
			("Музыка: пауза/продолжить", "Music: play/pause"),
			("Музыка: следующий трек", "Music: next track"),
			("Музыка: предыдущий трек", "Music: previous track"),
			("Музыка: лайк треку", "Music: like track"),
			("Музыка: мини-плеер", "Music: mini player"),
			("Музыка: полноэкранный режим (сейчас играет)", "Music: full-screen now playing"),
			("Быстрое напоминание", "Quick reminder"),
			("История буфера обмена", "Clipboard history"),
			("Фокус (помодоро)", "Focus (pomodoro)"),
			("Голосовая заметка", "Voice note"),
			("История уведомлений", "Announcement history"),
			("Не беспокоить (панель + док + карточки)", "Do not disturb (bar + dock + cards)"),
			("Тишина (пауза обоев + тихие звуки)", "Quiet mode (pause wallpaper + mute sounds)"));
	}

	private static string FilePath => Path.Combine(MusicSettingsStore.Root, "plus.json");

	public static void Start()
	{
		if (_started)
		{
			return;
		}
		_started = true;
		RegisterHotkeyStrings();
		_settings = MusicSettingsStore.Read<PlusSettings>(FilePath) ?? new PlusSettings();
		Apply();
		try
		{
			MetaCommands.Register();
		}
		catch (Exception ex)
		{
			Log.Error("Команды Меты", ex);
		}
		try
		{
			CursorCompanionService.Start();
		}
		catch (Exception ex)
		{
			Log.Error("Курсор-компаньон", ex);
		}
		try
		{
			DyslexiaFontService.Start();
		}
		catch (Exception ex)
		{
			Log.Error("Шрифт для дислексии", ex);
		}
		try
		{
			EasterEggs.Start();
		}
		catch (Exception ex)
		{
			Log.Error("Пасхалки", ex);
		}
		try
		{
			MorningBriefing.Start();
		}
		catch (Exception ex)
		{
			Log.Error("Утренний брифинг", ex);
		}
		try
		{
			SceneService.Start();
		}
		catch (Exception ex)
		{
			Log.Error("Сцены", ex);
		}
		_timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2.0) };
		_timer.Tick += delegate
		{
			Tick();
		};
		_timer.Start();
		if (_settings.WhatsNew != Version)
		{
			DispatcherTimer once = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6.0) };
			once.Tick += delegate
			{
				once.Stop();
				// Новому пользователю вместо «Что нового» показывается приветствие — два окна сразу не нужны.
				if (WelcomeWindow.Needed())
				{
					MarkWhatsNewSeen();
					return;
				}
				ShowWhatsNew();
			};
			once.Start();
		}
		if (Application.Current != null)
		{
			Application.Current.Exit += delegate
			{
				_discord?.Dispose();
				CursorCompanionService.Stop();
				EasterEggs.Stop();
				SceneService.Stop();
				ClipboardHistory.SetEnabled(false, _settings.ClipboardPersist);
			};
		}
	}

	public static void Save()
	{
		MusicSettingsStore.Write(FilePath, _settings);
		Apply();
	}

	private static void Apply()
	{
		// В «Тишине» звуки выключены — сохранение настроек Плюс не должно их включать обратно.
		UiSounds.Enabled = _settings.UiSounds && !QuietModeService.Active;
		ThemeFontService.Apply(_settings.FontFamily);
		ApplyHotkeys();
		MetaVibe.Enabled = _settings.MetaVibe;
		try
		{
			AmbientGlow.Sync(_settings.AmbientGlow);
			DesktopCard.Sync(_settings.DesktopCard);
		}
		catch (Exception ex)
		{
			Log.Error("Плюс: подсветка/карточка", ex);
		}
		try
		{
			ClipboardHistory.SetEnabled(_settings.ClipboardHistory, _settings.ClipboardPersist);
		}
		catch (Exception ex)
		{
			Log.Error("История буфера", ex);
		}
		if (!_settings.Discord || _settings.DiscordClientId.Trim().Length == 0)
		{
			_discord?.Dispose();
			_discord = null;
		}
		else if (_discord == null || _discord.ClientId != _settings.DiscordClientId.Trim())
		{
			_discord?.Dispose();
			_discord = new DiscordPresence(_settings.DiscordClientId.Trim());
		}
	}

	// Клавиши Плюс регистрирует общий HotkeyManager приложения (см. HotkeyActions.Plus): конфликты видны и настраиваются в одном месте.
	private static void ApplyHotkeys()
	{
		try
		{
			System.Windows.Application.Current?.Dispatcher.InvokeAsync(delegate
			{
				(System.Windows.Application.Current as App)?.ReapplyHotkeys();
			});
		}
		catch (Exception ex)
		{
			Log.Error("Глобальные горячие клавиши", ex);
		}
	}

	private static readonly Dictionary<string, Action> PlusHotkeyActions = new Dictionary<string, Action>(StringComparer.OrdinalIgnoreCase)
	{
		["musicPlayPause"] = MusicHub.TogglePlay,
		["musicNext"] = () => Music(p => p.NextAsync(userSkip: true)),
		["musicPrevious"] = () => Music(p => p.PreviousAsync()),
		["musicLike"] = () => Music(p => p.Current == null ? Task.CompletedTask : p.ToggleLikeAsync(p.Current)),
		["musicMini"] = MusicHub.ToggleMini,
		["nowPlaying"] = () => NowPlayingWindow.Toggle(idle: false),
		["quickReminder"] = QuickReminderWindow.ShowSingle,
		["clipboardHistory"] = ClipboardWindow.ShowSingle,
		["focus"] = FocusService.Toggle,
		["voiceNote"] = VoiceNote.Start,
		["notificationHistory"] = AnnouncementHistoryWindow.ShowSingle,
		["doNotDisturb"] = DoNotDisturbService.Toggle,
		["quietMode"] = QuietModeService.Toggle
	};

	// Вызывается из App.OnHotkey: true — действие относится к Плюс и обработано.
	public static bool TryHandleHotkey(string action)
	{
		if (!PlusHotkeyActions.TryGetValue(action, out Action? handler))
		{
			return false;
		}
		handler();
		return true;
	}
	private static async void Music(Func<MusicPlayer, Task> action)
	{
		try
		{
			if (!MusicHub.IsStarted)
			{
				MusicHub.Show();
				return;
			}
			await action(MusicHub.Player);
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка (горячая клавиша): " + ex.Message);
		}
	}

	private static void Tick()
	{
		try
		{
			MetaVibe.Tick();
			MorningBriefing.Tick();
			CursorCompanionService.Tick();
			SceneService.Tick();
			if (++_ticks % 15 == 1)
			{
				PlusLook.Tick(_settings);
			}
			if (!MusicHub.IsStarted)
			{
				_discord?.Update(null, false, TimeSpan.Zero, TimeSpan.Zero);
				return;
			}
			MusicPlayer player = MusicHub.Player;
			_discord?.Update(player.Current, player.IsPlaying, player.Position, player.Duration);
			if (_settings.IdleScreen && player.IsPlaying && !NowPlayingWindow.IsOpen && Win32.IdleSeconds() > Math.Max(1, _settings.IdleMinutes) * 60.0)
			{
				nint foreground = Win32.GetForegroundWindow();
				if (foreground == IntPtr.Zero || !WindowActions.IsFullscreen(foreground))
				{
					NowPlayingWindow.Toggle(idle: true);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Плюс: " + ex.Message);
		}
	}

	private static void MarkWhatsNewSeen()
	{
		try
		{
			_settings.WhatsNew = Version;
			MusicSettingsStore.Write(FilePath, _settings);
		}
		catch (Exception ex)
		{
			Log.Warn("Что нового: " + ex.Message);
		}
	}

	public static void ShowWhatsNew()
	{
		try
		{
			WhatsNewWindow.ShowSingle();
			_settings.WhatsNew = Version;
			MusicSettingsStore.Write(FilePath, _settings);
		}
		catch (Exception ex)
		{
			Log.Error("Что нового", ex);
		}
	}

	// ---------- резервная копия ----------

	public static void ExportBackup()
	{
		PlusDialogStrings.Ensure();
		Microsoft.Win32.SaveFileDialog dialog = new Microsoft.Win32.SaveFileDialog
		{
			Title = "Сохранить резервную копию Metamorph",
			FileName = "metamorph-backup-" + DateTime.Now.ToString("yyyy-MM-dd") + ".zip",
			Filter = "Архив ZIP|*.zip"
		};
		if (dialog.ShowDialog() != true)
		{
			return;
		}
		try
		{
			ReminderService.SaveOptions();
			if (MusicHub.IsStarted)
			{
				MusicHub.Player.SaveSettings();
				MusicHub.Player.SaveStats();
			}
			string root = MusicSettingsStore.Root;
			if (File.Exists(dialog.FileName))
			{
				File.Delete(dialog.FileName);
			}
			using ZipArchive zip = ZipFile.Open(dialog.FileName, ZipArchiveMode.Create);
			int count = 0;
			foreach (string file in Directory.GetFiles(root, "*.json"))
			{
				zip.CreateEntryFromFile(file, Path.GetFileName(file));
				count++;
			}
			string themes = Path.Combine(root, "themes");
			if (Directory.Exists(themes))
			{
				foreach (string file in Directory.GetFiles(themes, "*", SearchOption.AllDirectories).Where(f => new FileInfo(f).Length < 64L * 1024 * 1024))
				{
					zip.CreateEntryFromFile(file, "themes/" + Path.GetRelativePath(themes, file).Replace('\\', '/'));
					count++;
				}
			}
			UiSounds.Success();
			MetaDialog.Show(Loc.F("Резервная копия сохранена (файлов: {0}).\nВнутри настройки, темы, док, напоминания и настройки музыки. Токен Яндекса зашифрован для этого ПК — на другом придётся войти заново.", count), "Metamorph", MessageBoxButton.OK, MessageBoxImage.Information);
		}
		catch (Exception ex)
		{
			MetaDialog.Show(Loc.T("Не удалось сохранить: ") + ex.Message, "Metamorph", MessageBoxButton.OK, MessageBoxImage.Warning);
		}
	}

	public static void ImportBackup()
	{
		PlusDialogStrings.Ensure();
		Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
		{
			Title = "Восстановить из резервной копии",
			Filter = "Архив ZIP|*.zip"
		};
		if (dialog.ShowDialog() != true)
		{
			return;
		}
		if (MetaDialog.Show(Loc.T("Текущие настройки будут заменены файлами из архива. Продолжить?"), "Metamorph", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
		{
			return;
		}
		try
		{
			// Корень с завершающим разделителем: иначе запись «../Metamorph2/x» проходит проверку StartsWith (zip slip).
			string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(MusicSettingsStore.Root)) + Path.DirectorySeparatorChar;
			using ZipArchive zip = ZipFile.OpenRead(dialog.FileName);
			foreach (ZipArchiveEntry entry in zip.Entries)
			{
				if (entry.Name.Length == 0)
				{
					continue;
				}
				string target = Path.GetFullPath(Path.Combine(root, entry.FullName));
				if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				Directory.CreateDirectory(Path.GetDirectoryName(target)!);
				entry.ExtractToFile(target, overwrite: true);
			}
			MetaDialog.Show(Loc.T("Готово. Перезапустите Metamorph, чтобы применить восстановленные настройки."), "Metamorph", MessageBoxButton.OK, MessageBoxImage.Information);
		}
		catch (Exception ex)
		{
			MetaDialog.Show(Loc.T("Не удалось восстановить: ") + ex.Message, "Metamorph", MessageBoxButton.OK, MessageBoxImage.Warning);
		}
	}
}
