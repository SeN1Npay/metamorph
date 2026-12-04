using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Metamorph.App.Views;
using Metamorph.Core.Cleaner;
using Metamorph.Core.Localization;
using Metamorph.Core.Mascot;
using Metamorph.Core.Services;

namespace Metamorph.App.Cleaner;

// Вкладка MetaCleaner: сводка (сколько можно освободить, диск, история), плитки категорий с подробностями,
// поиск больших файлов, автозагрузка и инструменты Windows.
// Правило безопасности прежнее: сам MetaCleaner чистит только известные временные папки и кэши.
// Личные файлы (большие файлы в Загрузках, Документах и т.д.) — только по кнопке и только в корзину.
internal sealed class CleanerView : UserControl
{
	private const int DetailsLimit = 12;

	private static readonly long[] LargeThresholds = { 100L << 20, 500L << 20, 1L << 30 };

	private readonly App _app;
	private readonly Action<string, bool> _status;
	private readonly AppPaths _paths;
	private readonly CleanerSettings _settings;
	private List<CleanupItem> _items = new List<CleanupItem>();
	private readonly HashSet<CleanupCategory> _expanded = new HashSet<CleanupCategory>();
	private readonly WrapPanel _tiles = new WrapPanel();
	private readonly TextBlock _freeable = new TextBlock { FontSize = 34.0, FontWeight = FontWeights.Bold };
	private readonly TextBlock _freeableNote = new TextBlock { TextWrapping = TextWrapping.Wrap };
	private readonly TextBlock _diskText = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0.0, 12.0, 0.0, 4.0) };
	private readonly ProgressBar _diskBar = new ProgressBar { Height = 8.0, Minimum = 0.0, Maximum = 100.0 };
	private readonly TextBlock _historyText = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0.0, 8.0, 0.0, 0.0), FontSize = 12.0 };
	private readonly TextBlock _browserHint = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0.0, 8.0, 0.0, 0.0), FontSize = 12.0, Visibility = Visibility.Collapsed };
	private readonly TextBlock _progressText = new TextBlock { FontSize = 12.0, Margin = new Thickness(0.0, 8.0, 0.0, 2.0) };
	private readonly ProgressBar _progress = new ProgressBar { Height = 4.0, IsIndeterminate = true, Visibility = Visibility.Collapsed };
	private readonly Button _cleanButton;
	private readonly Button _rescanButton;
	private readonly StackPanel _largeList = new StackPanel();
	private readonly ComboBox _largeThreshold = new ComboBox { Width = 120.0, Margin = new Thickness(0.0, 0.0, 8.0, 8.0) };
	private readonly Button _largeButton;
	private readonly StackPanel _startupList = new StackPanel();
	private readonly TextBlock _startupSummary = new TextBlock { Margin = new Thickness(0.0, 0.0, 0.0, 6.0) };
	private readonly TextBox _startupSearch;
	private List<StartupEntry> _startupEntries = new List<StartupEntry>();
	private bool _busy;
	private bool _scanned;
	private CancellationTokenSource? _largeCts;

	static CleanerView()
	{
		Loc.AddEnglish(
			("Сам чистит только известные временные папки и кэши. Личные файлы — только по вашей кнопке и только в корзину.", "Cleans only known temp folders and caches on its own. Personal files only by your click and only to the recycle bin."),
			("Можно освободить", "Can be freed"), ("Сканирую…", "Scanning…"), ("Сканирую: {0}…", "Scanning: {0}…"),
			("Мусора не найдено — всё чисто.", "No junk found — all clean."),
			("Выбрано объектов: {0}, категорий: {1}", "Selected items: {0}, categories: {1}"),
			("Очистить", "Clean"), ("Пересканировать", "Rescan"), ("Что чистим", "What to clean"),
			("Диск {0} занято {1} из {2}, свободно {3}", "Drive {0}: {1} of {2} used, {3} free"),
			("Очистка ещё не запускалась.", "No cleanup yet."),
			("Последняя очистка: {0} — {1}", "Last cleanup: {0} — {1}"),
			("всего освобождено {0} за {1} раз(а)", "{0} freed in total over {1} run(s)"),
			("Открыты: {0} — их кэш очистится частично. Для полной очистки закройте их.", "Open now: {0} — their cache will be cleaned only partly. Close them for a full cleanup."),
			("выключено", "off"), ("Скрыть", "Hide"), ("Подробнее ({0})", "Details ({0})"), ("и ещё {0}", "and {0} more"),
			("Удалить выбранный мусор ({0})? Это необратимо.", "Delete the selected junk ({0})? This cannot be undone."),
			("Идёт очистка…", "Cleaning…"), ("Готово: освобождено {0}", "Done: freed {0}"), ("Ничего не выбрано", "Nothing selected"),
			("Убрала {0} мусора!", "Cleaned up {0} of junk!"),
			("Большие файлы", "Large files"),
			("Ищет большие файлы в Загрузках, на рабочем столе, в Документах, Видео, Музыке и Изображениях. Сам ничего не удаляет: только по кнопке «В корзину», и файл можно вернуть из корзины.", "Finds large files in Downloads, Desktop, Documents, Videos, Music and Pictures. Deletes nothing on its own: only via \"To recycle bin\", and the file can be restored."),
			("от {0}", "from {0}"), ("Найти большие файлы", "Find large files"), ("Остановить", "Stop"), ("Ищу…", "Searching…"),
			("Поиск остановлен.", "Search stopped."), ("Файлов больше {0} не найдено.", "No files larger than {0}."),
			("Найдено: {0}, вместе {1}", "Found: {0}, {1} in total"), ("Показать", "Show"), ("В корзину", "To recycle bin"),
			("Переместить в корзину «{0}» ({1})?", "Move \"{0}\" ({1}) to the recycle bin?"),
			("В корзине: {0}", "In the recycle bin: {0}"), ("Не удалось переместить в корзину: {0}", "Could not move to the recycle bin: {0}"),
			("Автозагрузка", "Startup"), ("Запускаются с Windows: {0} из {1}", "Start with Windows: {0} of {1}"),
			("Отключённая программа не удаляется: команда запуска сохраняется, и её можно включить обратно.", "A disabled program is not removed: its start command is kept and can be turned back on."),
			("Включена", "Enabled"), ("Отключена", "Disabled"), ("Отключить", "Disable"), ("Включить", "Enable"),
			("Папка автозагрузки", "Startup folder"), ("Реестр (HKCU)", "Registry (HKCU)"),
			("Других программ в автозагрузке не найдено.", "No other startup programs found."),
			("Ничего не найдено по запросу «{0}».", "Nothing matches \"{0}\"."), ("Поиск по названию программы…", "Search by program name…"),
			("Инструменты", "Tools"), ("Очистить корзину", "Empty recycle bin"), ("Сбросить DNS-кэш", "Flush DNS cache"),
			("Обрезать старые логи Metamorph", "Trim old Metamorph logs"), ("Очистка диска Windows", "Windows Disk Cleanup"),
			("Память устройства", "Storage settings"),
			("«Очистка диска» и «Память устройства» — встроенные средства Windows: они умеют удалять файлы обновлений с правами администратора.", "Disk Cleanup and Storage settings are built into Windows: they can remove update files with administrator rights."),
			("Корзина очищена.", "Recycle bin emptied."), ("DNS-кэш сброшен.", "DNS cache flushed."),
			("Старые логи обрезаны: {0}", "Old logs trimmed: {0}"),
			("Корзина будет очищена безвозвратно. Продолжить?", "The recycle bin will be emptied permanently. Continue?"),
			("Не удалось открыть: {0}", "Could not open: {0}"),
			("Временные файлы", "Temp files"), ("Временные файлы Windows", "Windows temp files"), ("Корзина", "Recycle bin"),
			("Кэш браузеров", "Browser cache"), ("Старые логи Metamorph", "Old Metamorph logs"), ("Кэш шейдеров", "Shader cache"),
			("Отчёты об ошибках", "Error reports"), ("Кэш приложений", "App cache"), ("Эскизы Проводника", "Explorer thumbnails"),
			("Временная папка вашей учётной записи: остатки установщиков и программ.", "Your account's temp folder: leftovers of installers and programs."),
			("Общая временная папка Windows. Без прав администратора часть файлов пропускается.", "The shared Windows temp folder. Without admin rights some files are skipped."),
			("Удалённые файлы, которые ещё можно восстановить.", "Deleted files that can still be restored."),
			("Chrome, Edge, Яндекс Браузер, Opera, Brave, Vivaldi и Firefox, все профили. Пароли, история и вкладки не трогаются.", "Chrome, Edge, Yandex Browser, Opera, Brave, Vivaldi and Firefox, all profiles. Passwords, history and tabs are not touched."),
			("Старые журналы Metamorph больше 1 МБ. Текущий журнал остаётся.", "Old Metamorph logs over 1 MB. The current log stays."),
			("Кэш шейдеров DirectX и видеокарты (NVIDIA, AMD, Intel). Игры соберут его заново при запуске.", "DirectX and GPU shader cache (NVIDIA, AMD, Intel). Games rebuild it on launch."),
			("Отчёты об ошибках Windows и аварийные дампы программ.", "Windows error reports and program crash dumps."),
			("Кэш Discord, Steam, Spotify и VS Code. Аккаунты и настройки остаются.", "Discord, Steam, Spotify and VS Code cache. Accounts and settings stay."),
			("Эскизы картинок в Проводнике. Пересоздаются сами, но первое время папки с фото открываются медленнее.", "Explorer picture thumbnails. They are rebuilt automatically, but photo folders open slower at first."));
	}

	public CleanerView(App app, Action<string, bool> status)
	{
		_app = app;
		_status = status;
		_paths = app.Services.Paths;
		_settings = CleanerSettingsStore.Load();
		_freeable.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
		foreach (TextBlock t in new TextBlock[] { _freeableNote, _diskText, _historyText, _progressText, _startupSummary })
		{
			t.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
		}
		_browserHint.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		_cleanButton = Ui.Button("Очистить", OnCleanClick, primary: true);
		_cleanButton.MinWidth = 160.0;
		_cleanButton.FontSize = 15.0;
		_rescanButton = Ui.Button("Пересканировать", delegate
		{
			_ = RescanCleanupAsync();
		});
		_rescanButton.MinWidth = 160.0;
		_largeButton = Ui.Button("Найти большие файлы", delegate
		{
			_ = FindLargeFilesAsync();
		});
		foreach (long threshold in LargeThresholds)
		{
			_largeThreshold.Items.Add(Loc.F("от {0}", CleanupScanner.FormatSize(threshold)));
		}
		_largeThreshold.SelectedIndex = 1;
		_startupSearch = Ui.TextBox("");
		_startupSearch.ToolTip = Loc.T("Поиск по названию программы…");
		_startupSearch.TextChanged += delegate
		{
			RenderStartupList();
		};
		StackPanel root = new StackPanel { Margin = new Thickness(18.0, 14.0, 18.0, 14.0) };
		root.Children.Add(Ui.Header("MetaCleaner"));
		root.Children.Add(Ui.Hint("Сам чистит только известные временные папки и кэши. Личные файлы — только по вашей кнопке и только в корзину."));
		root.Children.Add(BuildSummary());
		root.Children.Add(Ui.Header("Что чистим"));
		root.Children.Add(_tiles);
		root.Children.Add(Ui.Header("Большие файлы"));
		root.Children.Add(BuildLargeFiles());
		root.Children.Add(Ui.Header("Автозагрузка"));
		root.Children.Add(BuildStartup());
		root.Children.Add(Ui.Header("Инструменты"));
		root.Children.Add(BuildTools());
		Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
		UpdateDisk();
		UpdateHistory();
		RenderTiles();
		RescanStartup();
		// Сканирование тяжёлое (кэши браузеров — десятки тысяч файлов): только когда вкладку открыли, и в фоне.
		IsVisibleChanged += delegate
		{
			if (IsVisible)
			{
				UpdateDisk();
				if (!_scanned && !_busy)
				{
					_ = RescanCleanupAsync();
				}
			}
		};
	}

	// Для вкладки «Защита»: общий объект настроек, чтобы отключение автозагрузки там не терялось здесь.
	internal CleanerSettings Settings => _settings;

	internal void RefreshStartup()
	{
		RescanStartup();
	}

	public void Refresh()
	{
		if (!_busy)
		{
			_ = RescanCleanupAsync();
		}
		RescanStartup();
	}

	// ---------- сводка

	private UIElement BuildSummary()
	{
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		StackPanel left = new StackPanel();
		TextBlock caption = new TextBlock { Text = Loc.T("Можно освободить"), FontSize = 13.0 };
		caption.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
		left.Children.Add(caption);
		left.Children.Add(_freeable);
		left.Children.Add(_freeableNote);
		left.Children.Add(_diskText);
		left.Children.Add(_diskBar);
		left.Children.Add(_historyText);
		left.Children.Add(_browserHint);
		left.Children.Add(_progressText);
		left.Children.Add(_progress);
		Grid.SetColumn(left, 0);
		grid.Children.Add(left);
		StackPanel right = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(20.0, 20.0, 0.0, 0.0) };
		right.Children.Add(_cleanButton);
		right.Children.Add(_rescanButton);
		Grid.SetColumn(right, 1);
		grid.Children.Add(right);
		return Ui.Card(grid);
	}

	private void UpdateSummary()
	{
		List<CleanupItem> selected = _items.Where(i => i.Selected).ToList();
		long bytes = CleanupScanner.SelectedBytes(selected);
		_freeable.Text = _scanned ? CleanupScanner.FormatSize(bytes) : "…";
		if (!_scanned)
		{
			_freeableNote.Text = Loc.T("Сканирую…");
		}
		else if (bytes == 0)
		{
			_freeableNote.Text = Loc.T("Мусора не найдено — всё чисто.");
		}
		else
		{
			_freeableNote.Text = Loc.F("Выбрано объектов: {0}, категорий: {1}", selected.Count, selected.Select(i => i.Category).Distinct().Count());
		}
		_cleanButton.IsEnabled = !_busy && bytes > 0;
		_rescanButton.IsEnabled = !_busy;
		List<string> browsers = _settings.BrowserCache ? CleanupService.RunningBrowsers() : new List<string>();
		_browserHint.Text = browsers.Count == 0 ? "" : Loc.F("Открыты: {0} — их кэш очистится частично. Для полной очистки закройте их.", string.Join(", ", browsers));
		_browserHint.Visibility = browsers.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
	}

	private void UpdateDisk()
	{
		try
		{
			string root = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
			DriveInfo drive = new DriveInfo(root);
			long total = drive.TotalSize;
			long free = drive.AvailableFreeSpace;
			_diskBar.Value = CleanupScanner.UsedFraction(total, free) * 100.0;
			_diskText.Text = Loc.F("Диск {0} занято {1} из {2}, свободно {3}", root.TrimEnd('\\'), CleanupScanner.FormatSize(total - free), CleanupScanner.FormatSize(total), CleanupScanner.FormatSize(free));
		}
		catch (Exception ex)
		{
			_diskText.Text = "";
			Log.Warn("MetaCleaner: диск — " + ex.Message);
		}
	}

	private void UpdateHistory()
	{
		if (string.IsNullOrEmpty(_settings.LastCleanupUtc) || !DateTime.TryParse(_settings.LastCleanupUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime last))
		{
			_historyText.Text = Loc.T("Очистка ещё не запускалась.");
			return;
		}
		string text = Loc.F("Последняя очистка: {0} — {1}", last.ToLocalTime().ToString("g", Loc.Culture), CleanupScanner.FormatSize(_settings.LastFreedBytes));
		if (_settings.CleanupCount > 0)
		{
			text = text + " · " + Loc.F("всего освобождено {0} за {1} раз(а)", CleanupScanner.FormatSize(_settings.TotalFreedBytes), _settings.CleanupCount);
		}
		_historyText.Text = text;
	}

	private void SetBusy(bool busy, string text)
	{
		_busy = busy;
		_progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
		_progressText.Text = text;
		UpdateSummary();
	}

	// ---------- плитки категорий

	private void RenderTiles()
	{
		_tiles.Children.Clear();
		foreach (CleanupCategory category in Enum.GetValues<CleanupCategory>())
		{
			_tiles.Children.Add(Tile(category));
		}
		UpdateSummary();
	}

	private UIElement Tile(CleanupCategory category)
	{
		bool enabled = CleanupScanner.IsEnabled(_settings, category);
		List<CleanupItem> items = _items.Where(i => i.Category == category).ToList();
		long size = CleanupScanner.SelectedBytes(items);
		StackPanel body = new StackPanel();
		DockPanel top = new DockPanel { LastChildFill = true };
		CheckBox box = new CheckBox { IsChecked = enabled, VerticalAlignment = VerticalAlignment.Center, IsEnabled = !_busy };
		System.Windows.Automation.AutomationProperties.SetName(box, Loc.T(CleanupScanner.CategoryLabel(category)));
		box.Checked += delegate
		{
			SetCategoryEnabled(category, true);
		};
		box.Unchecked += delegate
		{
			SetCategoryEnabled(category, false);
		};
		DockPanel.SetDock(box, System.Windows.Controls.Dock.Right);
		top.Children.Add(box);
		TextBlock icon = new TextBlock { Text = Glyph(category), FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 20.0, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0.0, 0.0, 10.0, 0.0) };
		icon.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
		DockPanel.SetDock(icon, System.Windows.Controls.Dock.Left);
		top.Children.Add(icon);
		TextBlock title = new TextBlock { Text = Loc.T(CleanupScanner.CategoryLabel(category)), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
		title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		top.Children.Add(title);
		body.Children.Add(top);
		string sizeLabel = !enabled ? Loc.T("выключено") : (!_scanned ? "…" : CleanupScanner.FormatSize(size));
		TextBlock sizeText = new TextBlock { Text = sizeLabel, FontSize = 20.0, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0.0, 6.0, 0.0, 2.0) };
		sizeText.SetResourceReference(TextBlock.ForegroundProperty, enabled ? "TextBrush" : "SubTextBrush");
		body.Children.Add(sizeText);
		TextBlock desc = new TextBlock { Text = Loc.T(CleanupScanner.CategoryDescription(category)), FontSize = 11.5, TextWrapping = TextWrapping.Wrap };
		desc.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
		body.Children.Add(desc);
		if (enabled && items.Count > 0 && category != CleanupCategory.RecycleBin)
		{
			bool open = _expanded.Contains(category);
			Button more = Ui.Button(open ? Loc.T("Скрыть") : Loc.F("Подробнее ({0})", items.Count), delegate
			{
				if (!_expanded.Remove(category))
				{
					_expanded.Add(category);
				}
				RenderTiles();
			});
			more.HorizontalAlignment = HorizontalAlignment.Left;
			more.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
			more.IsEnabled = !_busy;
			body.Children.Add(more);
			if (open)
			{
				body.Children.Add(Details(items));
			}
		}
		Border tile = Ui.Card(body);
		tile.Width = 264.0;
		tile.Margin = new Thickness(0.0, 0.0, 10.0, 10.0);
		tile.VerticalAlignment = VerticalAlignment.Top;
		tile.Opacity = enabled ? 1.0 : 0.6;
		return tile;
	}

	private UIElement Details(List<CleanupItem> items)
	{
		StackPanel list = new StackPanel { Margin = new Thickness(0.0, 6.0, 0.0, 0.0) };
		foreach (CleanupItem item in CleanupScanner.Largest(items, DetailsLimit))
		{
			CleanupItem current = item;
			CheckBox check = new CheckBox { IsChecked = current.Selected, IsEnabled = !_busy, Margin = new Thickness(0.0, 2.0, 0.0, 2.0), ToolTip = current.Path };
			TextBlock text = new TextBlock { Text = ShortName(current.Path) + " · " + CleanupScanner.FormatSize(current.SizeBytes), FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 200.0 };
			text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
			check.Content = text;
			check.Checked += delegate
			{
				current.Selected = true;
				RenderTiles();
			};
			check.Unchecked += delegate
			{
				current.Selected = false;
				RenderTiles();
			};
			list.Children.Add(check);
		}
		if (items.Count > DetailsLimit)
		{
			list.Children.Add(SubText(Loc.F("и ещё {0}", items.Count - DetailsLimit)));
		}
		return list;
	}

	private static string ShortName(string path)
	{
		string[] parts = path.TrimEnd('\\').Split('\\');
		return parts.Length >= 2 ? parts[parts.Length - 2] + "\\" + parts[parts.Length - 1] : path;
	}

	private static string Glyph(CleanupCategory category)
	{
		return category switch
		{
			CleanupCategory.TempFiles => "\uE823",
			CleanupCategory.WindowsTemp => "\uE770",
			CleanupCategory.RecycleBin => "\uE74D",
			CleanupCategory.BrowserCache => "\uE774",
			CleanupCategory.MetamorphLogs => "\uE8A5",
			CleanupCategory.ShaderCache => "\uE7FC",
			CleanupCategory.ErrorReports => "\uE7BA",
			CleanupCategory.AppCache => "\uE71D",
			CleanupCategory.ThumbnailCache => "\uE91B",
			_ => "\uE74D"
		};
	}

	private TextBlock SubText(string text)
	{
		TextBlock t = new TextBlock { Text = text, FontSize = 12.0, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0.0, 2.0, 0.0, 2.0) };
		t.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
		return t;
	}

	private void SetCategoryEnabled(CleanupCategory category, bool enabled)
	{
		if (CleanupScanner.IsEnabled(_settings, category) == enabled)
		{
			return;
		}
		CleanupScanner.SetEnabled(_settings, category, enabled);
		CleanerSettingsStore.Save(_settings);
		if (enabled)
		{
			_ = RescanCategoryAsync(category);
		}
		else
		{
			_items = _items.Where(i => i.Category != category).ToList();
			RenderTiles();
		}
	}

	private async Task RescanCleanupAsync()
	{
		if (_busy)
		{
			return;
		}
		SetBusy(busy: true, Loc.T("Сканирую…"));
		RenderTiles();
		try
		{
			List<CleanupCategory> categories = CleanupScanner.EnabledCategories(_settings);
			Progress<CleanupCategory> progress = new Progress<CleanupCategory>(delegate(CleanupCategory c)
			{
				_progressText.Text = Loc.F("Сканирую: {0}…", Loc.T(CleanupScanner.CategoryLabel(c)));
			});
			_items = await Task.Run(() => CleanupService.Scan(_paths, categories, progress));
			_scanned = true;
		}
		catch (Exception ex)
		{
			Log.Error("MetaCleaner: сканирование", ex);
			_status(ex.Message, true);
		}
		finally
		{
			SetBusy(busy: false, "");
			UpdateDisk();
			RenderTiles();
		}
	}

	private async Task RescanCategoryAsync(CleanupCategory category)
	{
		if (_busy)
		{
			return;
		}
		SetBusy(busy: true, Loc.F("Сканирую: {0}…", Loc.T(CleanupScanner.CategoryLabel(category))));
		RenderTiles();
		try
		{
			List<CleanupItem> found = await Task.Run(() => CleanupService.ScanCategory(_paths, category));
			_items = _items.Where(i => i.Category != category).Concat(found).ToList();
		}
		catch (Exception ex)
		{
			Log.Error("MetaCleaner: сканирование", ex);
		}
		finally
		{
			SetBusy(busy: false, "");
			RenderTiles();
		}
	}

	private async void OnCleanClick()
	{
		if (_busy)
		{
			return;
		}
		List<CleanupItem> selected = _items.Where(i => i.Selected).ToList();
		if (selected.Count == 0)
		{
			_status(Loc.T("Ничего не выбрано"), true);
			return;
		}
		string sizeLabel = CleanupScanner.FormatSize(CleanupScanner.SelectedBytes(selected));
		if (!Ui.Confirm(this, Loc.F("Удалить выбранный мусор ({0})? Это необратимо.", sizeLabel)))
		{
			return;
		}
		SetBusy(busy: true, Loc.T("Идёт очистка…"));
		RenderTiles();
		_status(Loc.T("Идёт очистка…"), false);
		MascotCostumeService.Current = MascotCostume.Cleaner;
		try
		{
			long freed = await Task.Run(() => CleanupService.Clean(selected));
			_settings.LastCleanupUtc = DateTime.UtcNow.ToString("o");
			_settings.LastFreedBytes = freed;
			_settings.TotalFreedBytes += freed;
			_settings.CleanupCount++;
			CleanerSettingsStore.Save(_settings);
			_status(Loc.F("Готово: освобождено {0}", CleanupScanner.FormatSize(freed)), false);
			if (freed > 0)
			{
				_app.MascotSay(Loc.F("Убрала {0} мусора!", CleanupScanner.FormatSize(freed)));
				_app.CheckAchievements(AchievementBook.Cleaner);
			}
		}
		catch (Exception ex)
		{
			Log.Error("MetaCleaner: очистка", ex);
			_status(ex.Message, true);
		}
		finally
		{
			MascotCostumeService.Current = MascotCostume.None;
			SetBusy(busy: false, "");
			UpdateHistory();
		}
		await RescanCleanupAsync();
	}

	// ---------- большие файлы

	private UIElement BuildLargeFiles()
	{
		StackPanel box = new StackPanel();
		box.Children.Add(Ui.Hint("Ищет большие файлы в Загрузках, на рабочем столе, в Документах, Видео, Музыке и Изображениях. Сам ничего не удаляет: только по кнопке «В корзину», и файл можно вернуть из корзины."));
		WrapPanel row = new WrapPanel { Margin = new Thickness(0.0, 8.0, 0.0, 4.0) };
		row.Children.Add(_largeThreshold);
		row.Children.Add(_largeButton);
		box.Children.Add(row);
		box.Children.Add(_largeList);
		return Ui.Card(box);
	}

	private async Task FindLargeFilesAsync()
	{
		if (_largeCts != null)
		{
			_largeCts.Cancel();
			return;
		}
		long min = LargeThresholds[Math.Clamp(_largeThreshold.SelectedIndex, 0, LargeThresholds.Length - 1)];
		CancellationTokenSource cts = new CancellationTokenSource();
		_largeCts = cts;
		_largeButton.Content = Loc.T("Остановить");
		_largeList.Children.Clear();
		_largeList.Children.Add(SubText(Loc.T("Ищу…")));
		try
		{
			List<CleanupService.LargeFile> files = await Task.Run(() => CleanupService.FindLargeFiles(min, 25, cts.Token));
			RenderLargeFiles(files, min);
		}
		catch (OperationCanceledException)
		{
			_largeList.Children.Clear();
			_largeList.Children.Add(SubText(Loc.T("Поиск остановлен.")));
		}
		catch (Exception ex)
		{
			Log.Error("MetaCleaner: большие файлы", ex);
			_largeList.Children.Clear();
			_largeList.Children.Add(SubText(ex.Message));
		}
		finally
		{
			cts.Dispose();
			_largeCts = null;
			_largeButton.Content = Loc.T("Найти большие файлы");
		}
	}

	private void RenderLargeFiles(List<CleanupService.LargeFile> files, long min)
	{
		_largeList.Children.Clear();
		if (files.Count == 0)
		{
			_largeList.Children.Add(SubText(Loc.F("Файлов больше {0} не найдено.", CleanupScanner.FormatSize(min))));
			return;
		}
		_largeList.Children.Add(SubText(Loc.F("Найдено: {0}, вместе {1}", files.Count, CleanupScanner.FormatSize(files.Sum(f => f.SizeBytes)))));
		foreach (CleanupService.LargeFile file in files)
		{
			_largeList.Children.Add(LargeRow(file));
		}
	}

	private UIElement LargeRow(CleanupService.LargeFile file)
	{
		DockPanel row = new DockPanel { Margin = new Thickness(0.0, 4.0, 0.0, 4.0), LastChildFill = true };
		string name = Path.GetFileName(file.Path);
		StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		buttons.Children.Add(Ui.Button("Показать", delegate
		{
			CleanupService.ShowInExplorer(file.Path);
		}));
		buttons.Children.Add(Ui.Button("В корзину", delegate
		{
			if (!Ui.Confirm(this, Loc.F("Переместить в корзину «{0}» ({1})?", name, CleanupScanner.FormatSize(file.SizeBytes))))
			{
				return;
			}
			if (RecycleBinNative.SendToRecycleBin(file.Path))
			{
				_largeList.Children.Remove(row);
				_status(Loc.F("В корзине: {0}", name), false);
				UpdateDisk();
				if (_settings.RecycleBin)
				{
					_ = RescanCategoryAsync(CleanupCategory.RecycleBin);
				}
			}
			else
			{
				_status(Loc.F("Не удалось переместить в корзину: {0}", name), true);
			}
		}));
		DockPanel.SetDock(buttons, System.Windows.Controls.Dock.Right);
		row.Children.Add(buttons);
		TextBlock size = new TextBlock { Text = CleanupScanner.FormatSize(file.SizeBytes), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10.0, 0.0, 10.0, 0.0), MinWidth = 70.0, TextAlignment = TextAlignment.Right };
		size.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		DockPanel.SetDock(size, System.Windows.Controls.Dock.Right);
		row.Children.Add(size);
		StackPanel text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, ToolTip = file.Path };
		TextBlock title = new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis };
		title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		text.Children.Add(title);
		TextBlock where = new TextBlock { Text = (Path.GetDirectoryName(file.Path) ?? "") + " · " + file.Modified.ToString("d", Loc.Culture), FontSize = 11.0, TextTrimming = TextTrimming.CharacterEllipsis };
		where.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
		text.Children.Add(where);
		row.Children.Add(text);
		return row;
	}

	// ---------- автозагрузка

	private UIElement BuildStartup()
	{
		StackPanel box = new StackPanel();
		box.Children.Add(_startupSummary);
		_startupSearch.Margin = new Thickness(0.0, 0.0, 0.0, 8.0);
		box.Children.Add(_startupSearch);
		box.Children.Add(_startupList);
		box.Children.Add(Ui.Hint("Отключённая программа не удаляется: команда запуска сохраняется, и её можно включить обратно."));
		return Ui.Card(box);
	}

	// Автозагрузка может легко разрасти до десятков записей — сканируем один раз в RescanStartup,
	// а фильтрация по тексту поиска (RenderStartupList) не трогает диск/реестр повторно.
	private void RescanStartup()
	{
		try
		{
			_startupEntries = StartupItemsService.List(_paths, _settings);
		}
		catch (Exception ex)
		{
			Log.Warn("MetaCleaner: автозагрузка — " + ex.Message);
			_startupEntries = new List<StartupEntry>();
		}
		_startupSummary.Text = _startupEntries.Count == 0 ? "" : Loc.F("Запускаются с Windows: {0} из {1}", _startupEntries.Count(e => e.Enabled), _startupEntries.Count);
		RenderStartupList();
	}

	private void RenderStartupList()
	{
		_startupList.Children.Clear();
		string query = _startupSearch.Text.Trim();
		List<StartupEntry> filtered = (query.Length == 0) ? _startupEntries : _startupEntries.Where(e => (e.DisplayName ?? e.Name).Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToList();
		if (_startupEntries.Count == 0)
		{
			_startupList.Children.Add(SubText(Loc.T("Других программ в автозагрузке не найдено.")));
			return;
		}
		if (filtered.Count == 0)
		{
			_startupList.Children.Add(SubText(Loc.F("Ничего не найдено по запросу «{0}».", query)));
			return;
		}
		foreach (StartupEntry entry in filtered)
		{
			_startupList.Children.Add(StartupRow(entry));
		}
	}

	private UIElement StartupRow(StartupEntry entry)
	{
		DockPanel row = new DockPanel { Margin = new Thickness(0.0, 3.0, 0.0, 3.0), LastChildFill = true };
		Button toggle = Ui.Button(entry.Enabled ? "Отключить" : "Включить", delegate
		{
			StartupItemsService.SetEnabled(_paths, _settings, entry, !entry.Enabled);
			CleanerSettingsStore.Save(_settings);
			RescanStartup();
		});
		DockPanel.SetDock(toggle, System.Windows.Controls.Dock.Right);
		row.Children.Add(toggle);
		TextBlock dot = new TextBlock { Text = "\uE73E", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 14.0, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0.0, 0.0, 10.0, 0.0), Opacity = entry.Enabled ? 1.0 : 0.25 };
		dot.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
		DockPanel.SetDock(dot, System.Windows.Controls.Dock.Left);
		row.Children.Add(dot);
		StackPanel text = new StackPanel { ToolTip = entry.Command };
		TextBlock title = new TextBlock { Text = entry.DisplayName ?? entry.Name, TextTrimming = TextTrimming.CharacterEllipsis };
		title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		text.Children.Add(title);
		string sourceLabel = (entry.Source == StartupSource.HkcuRun) ? Loc.T("Реестр (HKCU)") : Loc.T("Папка автозагрузки");
		TextBlock sub = new TextBlock { Text = (entry.Enabled ? Loc.T("Включена") : Loc.T("Отключена")) + " · " + sourceLabel, FontSize = 11.0 };
		sub.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
		text.Children.Add(sub);
		row.Children.Add(text);
		return row;
	}

	// ---------- инструменты

	private UIElement BuildTools()
	{
		WrapPanel panel = new WrapPanel();
		panel.Children.Add(Ui.Button("Очистить корзину", OnEmptyRecycleBinClick));
		panel.Children.Add(Ui.Button("Сбросить DNS-кэш", OnFlushDnsClick));
		panel.Children.Add(Ui.Button("Обрезать старые логи Metamorph", OnTrimLogsClick));
		panel.Children.Add(Ui.Button("Очистка диска Windows", delegate
		{
			Open("cleanmgr.exe");
		}));
		panel.Children.Add(Ui.Button("Память устройства", delegate
		{
			Open("ms-settings:storagesense");
		}));
		panel.Children.Add(Ui.Button("Папка автозагрузки", delegate
		{
			Open(Environment.GetFolderPath(Environment.SpecialFolder.Startup));
		}));
		StackPanel box = new StackPanel();
		box.Children.Add(panel);
		box.Children.Add(Ui.Hint("«Очистка диска» и «Память устройства» — встроенные средства Windows: они умеют удалять файлы обновлений с правами администратора."));
		return Ui.Card(box);
	}

	private void Open(string target)
	{
		if (!CleanupService.Launch(target, null))
		{
			_status(Loc.F("Не удалось открыть: {0}", target), true);
		}
	}

	private void OnEmptyRecycleBinClick()
	{
		if (!Ui.Confirm(this, Loc.T("Корзина будет очищена безвозвратно. Продолжить?")))
		{
			return;
		}
		Shell32Native.EmptyRecycleBin();
		_status(Loc.T("Корзина очищена."), false);
		UpdateDisk();
		_items = _items.Where(i => i.Category != CleanupCategory.RecycleBin).ToList();
		RenderTiles();
	}

	private async void OnFlushDnsClick()
	{
		await Task.Run(CleanupService.FlushDnsCache);
		_status(Loc.T("DNS-кэш сброшен."), false);
	}

	private void OnTrimLogsClick()
	{
		List<CleanupItem> logItems = CleanupService.ScanCategory(_paths, CleanupCategory.MetamorphLogs);
		long freed = CleanupService.Clean(logItems);
		_status(Loc.F("Старые логи обрезаны: {0}", CleanupScanner.FormatSize(freed)), false);
		_items = _items.Where(i => i.Category != CleanupCategory.MetamorphLogs).ToList();
		RenderTiles();
	}
}
