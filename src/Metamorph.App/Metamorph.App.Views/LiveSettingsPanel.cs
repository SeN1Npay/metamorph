using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Metamorph.App.Infrastructure;
using Metamorph.App.Music;
using Metamorph.Core.Localization;
using Metamorph.Core.Services;

namespace Metamorph.App.Views;

/// <summary>
/// Разделы «Настроек» версий 1.9–2.0: режим экономии, музыка на рабочем столе (тема из обложки, караоке),
/// перенос сетапа (.mmsetup). Галочки сохраняются сразу — как «Metamorph Плюс», без кнопки «Сохранить настройки».
/// </summary>
internal static class LiveSettingsPanel
{
	private static bool _strings;

	private static void EnsureStrings()
	{
		if (_strings)
		{
			return;
		}
		_strings = true;
		Loc.AddEnglish(
			("Режим экономии", "Power saver"),
			("Режим экономии: {0}", "Power saver: {0}"),
			("Сообщить о сбое…", "Report a crash…"),
			("Авто — при работе от батареи", "Auto — when on battery"),
			("Всегда включён", "Always on"),
			("Выключен", "Off"),
			("Режим", "Mode"),
			("Когда режим включён, замирают эффекты рабочего стола, живые обои, GIF и анимации карточек, останавливается захват звука для визуализаторов (панель, остров, «Музыка»), окно «Музыка» рисует фон без авроры, тема из обложки не перекрашивает панель.", "When power saver is on, desktop effects, live wallpapers, GIFs and card animations pause, audio capture for visualizers (bar, island, Music) stops, the Music window drops the aurora background, and cover colours stop recolouring the bar."),
			("Сейчас: {0}", "Now: {0}"),
			("включён вручную", "on (manual)"),
			("выключен", "off"),
			("работа от батареи", "on battery"),
			("питание от сети", "plugged in"),
			("авто: включён — {0}", "auto: on — {0}"),
			("авто: выключен — {0}", "auto: off — {0}"),
			("Музыка на рабочем столе", "Music on the desktop"),
			("Тема из обложки", "Theme from the cover"),
			("Акцент панели и острова плавно перетекает в цвет обложки текущего трека встроенного плеера. Меняется только при смене трека; в режиме экономии выключено.", "The bar and island accent smoothly takes the colour of the current track's cover (built-in player). Changes only when the track changes; off in power saver."),
			("…и рамки окон", "…and window borders"),
			("Вместе с темой из обложки перекрашивать рамки и заголовки окон Windows (DWM). При выключении возвращается цвет темы.", "Also recolour Windows window borders and title bars (DWM). The theme colour comes back when you turn it off."),
			("Строка караоке на острове", "Karaoke line on the island"),
			("Текущая строка синхронного текста песни вместо названия трека в компактном острове. Обновляется только при смене строки.", "The current line of synced lyrics instead of the track title in the compact island. Updates only when the line changes."),
			("Перенос сетапа", "Move your setup"),
			("Один файл .mmsetup: свои темы, текущая тема, док, карточки, полки, «Мои обои», настройки Metamorph и плеера. Токены и ключи (Яндекс, Telegram, языковая модель) не попадают в файл, а при импорте остаются ваши.", "One .mmsetup file: your themes, the current theme, dock, cards, shelves, “My wallpapers”, Metamorph and player settings. Tokens and keys (Yandex, Telegram, language model) never go into the file and stay yours on import."),
			("Вместе с файлами «Моих обоев» (до 200 МБ на файл)", "Include “My wallpapers” files (up to 200 MB each)"),
			("Экспорт сетапа…", "Export setup…"),
			("Импорт сетапа…", "Import setup…"),
			("Сетап Metamorph", "Metamorph setup"),
			("Сетап сохранён: {0} (файлов: {1})", "Setup saved: {0} ({1} files)"),
			("Пропущено: {0}", "Skipped: {0}"),
			("Не удалось сохранить сетап: ", "Could not save the setup: "),
			("Импортировать сетап «{0}»? Текущие темы, док, карточки и настройки будут заменены (копия прежних файлов сохранится в папке backup). Metamorph перезапустится.", "Import setup “{0}”? Your current themes, dock, cards and settings will be replaced (a copy of the old files is kept in the backup folder). Metamorph will restart."),
			("Не удалось импортировать сетап: ", "Could not import the setup: "),
			("Мониторы", "Monitors"),
			("Панель на всех мониторах", "Bar on every monitor"),
			("Показывать панель на каждом мониторе, даже если тема просит только основной.", "Show the bar on every monitor even if the theme asks for the primary one only."),
			("Свои обои на каждом мониторе", "Own wallpaper on each monitor"),
			("Статичная картинка для каждого монитора поверх обоев темы. Живые обои (видео, GIF) рисуются поверх и этим не меняются; слайд-шоу темы при смене слайда снова ставит общие обои.", "A still picture for each monitor on top of the theme wallpaper. Live wallpapers (video, GIF) are drawn on top and are not affected; a theme slideshow puts the common wallpaper back on the next slide."),
			("Монитор {0}", "Monitor {0}"),
			("основной", "primary"),
			("не выбрано — обои темы", "not set — theme wallpaper"),
			("Выбрать…", "Choose…"),
			("Сбросить", "Reset"),
			("Картинки", "Images"));
	}

	public static UIElement Build(App app, AppSettings s, Action<string, bool> status)
	{
		EnsureStrings();
		StackPanel root = new StackPanel();
		BuildPowerSaver(root, app, s);
		BuildMusicDesktop(root, app, s);
		BuildSetup(root, app, status);
		BuildMonitors(root, app, s);
		return root;
	}

	// Сохранить изменение сразу: и в копии вкладки (её пишет «Сохранить настройки»), и в текущих настройках приложения.
	internal static void SaveLive(App app, AppSettings s, Action<LiveSettings> change)
	{
		change(s.Live);
		try
		{
			AppSettings current = app.Services.Settings.Load();
			change(current.Live);
			app.Services.Settings.Save(current);
		}
		catch (Exception ex)
		{
			Log.Error("Настройки: сохранение", ex);
		}
	}

	private static void BuildPowerSaver(Panel root, App app, AppSettings s)
	{
		root.Children.Add(Ui.Header("Режим экономии"));
		root.Children.Add(Ui.Hint("Когда режим включён, замирают эффекты рабочего стола, живые обои, GIF и анимации карточек, останавливается захват звука для визуализаторов (панель, остров, «Музыка»), окно «Музыка» рисует фон без авроры, тема из обложки не перекрашивает панель."));
		string[] modes = { PowerSaverPolicy.Auto, PowerSaverPolicy.On, PowerSaverPolicy.Off };
		ComboBox combo = new ComboBox { Width = 280.0, HorizontalAlignment = HorizontalAlignment.Left };
		combo.Items.Add(Loc.T("Авто — при работе от батареи"));
		combo.Items.Add(Loc.T("Всегда включён"));
		combo.Items.Add(Loc.T("Выключен"));
		combo.SelectedIndex = Math.Max(0, Array.IndexOf(modes, PowerSaverPolicy.Normalize(s.Live.PowerSaver)));
		TextBlock state = Ui.Hint("");
		void ShowState() => state.Text = Loc.F("Сейчас: {0}", PowerSaver.Describe());
		combo.SelectionChanged += delegate
		{
			if (combo.SelectedIndex < 0)
			{
				return;
			}
			string mode = modes[combo.SelectedIndex];
			SaveLive(app, s, live => live.PowerSaver = mode);
			PowerSaver.SetMode(mode);
			ShowState();
		};
		// Подписка живёт, пока раздел на экране: вкладка пересобирается при сохранении.
		Action changed = () => state.Dispatcher.BeginInvoke(new Action(ShowState));
		state.Loaded += delegate
		{
			PowerSaver.Changed -= changed;
			PowerSaver.Changed += changed;
		};
		state.Unloaded += delegate
		{
			PowerSaver.Changed -= changed;
		};
		ShowState();
		root.Children.Add(Ui.Row("Режим", combo));
		root.Children.Add(state);
	}

	private static void BuildMusicDesktop(Panel root, App app, AppSettings s)
	{
		root.Children.Add(Ui.Header("Музыка на рабочем столе"));
		root.Children.Add(Ui.SettingRow("Тема из обложки", "Акцент панели и острова плавно перетекает в цвет обложки текущего трека встроенного плеера. Меняется только при смене трека; в режиме экономии выключено.", s.Live.CoverTheme, on =>
		{
			SaveLive(app, s, live => live.CoverTheme = on);
			if (!on)
			{
				CoverAccent.Reset();
			}
			// Панели и острова получают живую (или обычную) кисть при создании — пересоздаём только их.
			app.Session?.RebuildBarsAndIslands();
		}));
		root.Children.Add(Ui.SettingRow("…и рамки окон", "Вместе с темой из обложки перекрашивать рамки и заголовки окон Windows (DWM). При выключении возвращается цвет темы.", s.Live.CoverThemeBorders, on =>
		{
			SaveLive(app, s, live => live.CoverThemeBorders = on);
			CoverAccent.Reapply();
		}));
		root.Children.Add(Ui.SettingRow("Строка караоке на острове", "Текущая строка синхронного текста песни вместо названия трека в компактном острове. Обновляется только при смене строки.", s.Live.IslandKaraoke, on =>
		{
			SaveLive(app, s, live => live.IslandKaraoke = on);
		}));
	}

	private static void BuildSetup(Panel root, App app, Action<string, bool> status)
	{
		root.Children.Add(Ui.Header("Перенос сетапа"));
		root.Children.Add(Ui.Hint("Один файл .mmsetup: свои темы, текущая тема, док, карточки, полки, «Мои обои», настройки Metamorph и плеера. Токены и ключи (Яндекс, Telegram, языковая модель) не попадают в файл, а при импорте остаются ваши."));
		CheckBox withFiles = new CheckBox { Content = Ui.WrapText("Вместе с файлами «Моих обоев» (до 200 МБ на файл)"), Margin = new Thickness(0.0, 2.0, 0.0, 6.0) };
		root.Children.Add(withFiles);
		WrapPanel buttons = new WrapPanel();
		buttons.Children.Add(Ui.Button("Экспорт сетапа…", () => Export(app, withFiles.IsChecked == true, status)));
		buttons.Children.Add(Ui.Button("Импорт сетапа…", () => Import(app, status, root)));
		root.Children.Add(buttons);
	}

	// 2.0, B3 (урезанный): панель на всех мониторах и своя картинка на каждом мониторе, без отдельных тем.
	private static void BuildMonitors(Panel root, App app, AppSettings s)
	{
		root.Children.Add(Ui.Header("Мониторы"));
		root.Children.Add(Ui.SettingRow("Панель на всех мониторах", "Показывать панель на каждом мониторе, даже если тема просит только основной.", s.Live.BarAllMonitors, on =>
		{
			SaveLive(app, s, live => live.BarAllMonitors = on);
			app.Session?.RebuildBarsAndIslands();
		}));
		root.Children.Add(Ui.SettingRow("Свои обои на каждом мониторе", "Статичная картинка для каждого монитора поверх обоев темы. Живые обои (видео, GIF) рисуются поверх и этим не меняются; слайд-шоу темы при смене слайда снова ставит общие обои.", s.Live.WallpaperPerMonitor, on =>
		{
			SaveLive(app, s, live => live.WallpaperPerMonitor = on);
			if (on)
			{
				app.Session?.ReapplyMonitorWallpapers();
			}
			else
			{
				RestoreThemeWallpaper(app);
			}
		}));
		int n = 1;
		foreach (Display display in Display.All())
		{
			Display d = display;
			string label = Loc.F("Монитор {0}", n++) + " · " + d.Bounds.Width + "×" + d.Bounds.Height + (d.Primary ? " · " + Loc.T("основной") : "");
			TextBlock path = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0.0, 0.0, 8.0, 0.0) };
			path.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
			void ShowPath()
			{
				string? current = null;
				foreach (System.Collections.Generic.KeyValuePair<string, string> kv in s.Live.MonitorWallpapers)
				{
					if (string.Equals(kv.Key, d.Name, StringComparison.OrdinalIgnoreCase))
					{
						current = kv.Value;
					}
				}
				path.Text = string.IsNullOrWhiteSpace(current) ? Loc.T("не выбрано — обои темы") : current;
				path.ToolTip = current;
			}
			ShowPath();
			DockPanel row = new DockPanel { LastChildFill = true };
			StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal };
			buttons.Children.Add(Ui.Button("Выбрать…", delegate
			{
				Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
				{
					Filter = Loc.T("Картинки") + "|*.jpg;*.jpeg;*.png;*.bmp;*.webp;*.jfif"
				};
				if (dialog.ShowDialog() != true)
				{
					return;
				}
				string file = dialog.FileName;
				SaveLive(app, s, live => SetMonitor(live, d.Name, file));
				ShowPath();
				if (s.Live.WallpaperPerMonitor)
				{
					app.Session?.ReapplyMonitorWallpapers();
				}
			}));
			buttons.Children.Add(Ui.Button("Сбросить", delegate
			{
				SaveLive(app, s, live => SetMonitor(live, d.Name, null));
				ShowPath();
				if (s.Live.WallpaperPerMonitor)
				{
					RestoreThemeWallpaper(app);
				}
			}));
			DockPanel.SetDock(buttons, System.Windows.Controls.Dock.Right);
			row.Children.Add(buttons);
			row.Children.Add(path);
			root.Children.Add(Ui.Row(label, row));
		}
	}

	private static void SetMonitor(LiveSettings live, string name, string? file)
	{
		string? existing = null;
		foreach (string key in live.MonitorWallpapers.Keys)
		{
			if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
			{
				existing = key;
			}
		}
		if (existing != null)
		{
			live.MonitorWallpapers.Remove(existing);
		}
		if (!string.IsNullOrWhiteSpace(file))
		{
			live.MonitorWallpapers[name] = file;
		}
	}

	// Вернуть обои темы на все мониторы (общие), затем — оставшиеся свои картинки, если режим включён.
	private static void RestoreThemeWallpaper(App app)
	{
		SessionController? session = app.Session;
		Metamorph.Core.Models.ThemeProfile? active = session?.Active;
		if (session == null || active == null)
		{
			return;
		}
		Metamorph.Core.Models.ThemeProfile effective = session.EffectiveWallpaper(active);
		Task.Run(() => app.Services.Engine.ApplyWallpaper(effective)).ContinueWith(_ =>
		{
			app.Dispatcher.BeginInvoke(new Action(() => app.Session?.ReapplyMonitorWallpapers()));
		}, TaskScheduler.Default);
	}

	private static void Export(App app, bool withFiles, Action<string, bool> status)
	{
		Microsoft.Win32.SaveFileDialog dialog = new Microsoft.Win32.SaveFileDialog
		{
			Filter = Loc.T("Сетап Metamorph") + "|*" + SetupPackage.Extension,
			FileName = "Metamorph-" + DateTime.Now.ToString("yyyy-MM-dd") + SetupPackage.Extension,
			AddExtension = true,
			DefaultExt = SetupPackage.Extension
		};
		if (dialog.ShowDialog() != true)
		{
			return;
		}
		try
		{
			// Свежие настройки плеера на диск, чтобы в сетап попало то, что сейчас на экране.
			if (MusicHub.IsStarted)
			{
				MusicHub.Player.SaveSettings();
			}
			SetupPackage.Result result = SetupPackage.Export(app.Services.Paths.Root, dialog.FileName, withFiles, App.VersionText);
			string text = Loc.F("Сетап сохранён: {0} (файлов: {1})", dialog.FileName, result.Files);
			if (result.Skipped.Count > 0)
			{
				text += " · " + Loc.F("Пропущено: {0}", string.Join(", ", result.Skipped));
			}
			status(text, false);
			Log.Info("Сетап экспортирован: " + dialog.FileName + " (" + result.Files + ")");
		}
		catch (Exception ex)
		{
			Log.Error("Экспорт сетапа", ex);
			status(Loc.T("Не удалось сохранить сетап: ") + ex.Message, true);
		}
	}

	// Импорт откладывается до перезапуска: плеер, док и карточки при выходе записали бы свои старые настройки поверх.
	private static void Import(App app, Action<string, bool> status, DependencyObject owner)
	{
		Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog
		{
			Filter = Loc.T("Сетап Metamorph") + "|*" + SetupPackage.Extension
		};
		if (dialog.ShowDialog() != true)
		{
			return;
		}
		if (!Ui.Confirm(owner, Loc.F("Импортировать сетап «{0}»? Текущие темы, док, карточки и настройки будут заменены (копия прежних файлов сохранится в папке backup). Metamorph перезапустится.", Path.GetFileName(dialog.FileName))))
		{
			return;
		}
		try
		{
			SetupPackage.Stage(app.Services.Paths.Root, dialog.FileName);
			Log.Info("Сетап поставлен на импорт при перезапуске: " + dialog.FileName);
			Restart(app);
		}
		catch (Exception ex)
		{
			Log.Error("Импорт сетапа", ex);
			status(Loc.T("Не удалось импортировать сетап: ") + ex.Message, true);
		}
	}

	// Перезапуск: новый экземпляр стартует через пару секунд, когда этот уже освободит мьютекс единственного экземпляра.
	private static void Restart(App app)
	{
		string? exe = Environment.ProcessPath;
		if (exe != null)
		{
			Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & start \"\" \"" + exe + "\"")
			{
				UseShellExecute = false,
				CreateNoWindow = true,
				WindowStyle = ProcessWindowStyle.Hidden
			})?.Dispose();
		}
		app.ExitApp();
	}
}
