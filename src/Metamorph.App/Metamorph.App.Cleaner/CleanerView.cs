using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Metamorph.App.Views;
using Metamorph.Core.Cleaner;
using Metamorph.Core.Localization;
using Metamorph.Core.Mascot;
using Metamorph.Core.Services;

namespace Metamorph.App.Cleaner;

// Вкладка MetaCleaner в главном окне Metamorph (рядом с «Обои», «Мета», «Редактор», «Настройки», «Галерея») —
// не всплывающее окно, чтобы для длинного списка автозагрузки было достаточно места и чтобы его было
// легко найти (отдельная вкладка, а не команда в палитре, которую нужно каждый раз искать).
// Стиль — как у соседних вкладок (SettingsView/GalleryView): Ui.Header/Ui.Hint/Ui.Card, обычные
// WPF-контролы без кастомных шаблонов (в отличие от всплывающих окон типа ClipboardWindow).
internal sealed class CleanerView : UserControl
{
	private readonly App _app;
	private readonly Action<string, bool> _status;
	private readonly AppPaths _paths;
	private CleanerSettings _settings;
	private List<CleanupItem> _items = new List<CleanupItem>();
	private readonly StackPanel _cleanupList = new StackPanel();
	private readonly StackPanel _startupList = new StackPanel();
	private readonly TextBlock _totalText = new TextBlock { Margin = new Thickness(0.0, 8.0, 0.0, 8.0) };
	private readonly TextBox _startupSearch;
	private readonly Button _cleanButton;
	private List<StartupEntry> _startupEntries = new List<StartupEntry>();
	private bool _busy;

	static CleanerView()
	{
		Loc.AddEnglish(
			("🧹 MetaCleaner", "🧹 MetaCleaner"),
			("Чистит только известные временные папки и кэш — документы, рабочий стол и загрузки не трогает.", "Only touches known temp/cache folders — never documents, desktop, or downloads."),
			("Очистка", "Cleanup"), ("Автозагрузка", "Startup"), ("Оптимизация", "Optimize"),
			("Найдено: {0}", "Found: {0}"), ("Очистить выбранное", "Clean selected"), ("Идёт очистка…", "Cleaning…"),
			("Готово: освобождено {0}", "Done: freed {0}"), ("Ничего не выбрано", "Nothing selected"),
			("Удалить выбранный мусор ({0})? Это необратимо.", "Delete the selected junk ({0})? This cannot be undone."),
			("Включена", "Enabled"), ("Отключена", "Disabled"), ("Отключить", "Disable"), ("Включить", "Enable"),
			("Папка автозагрузки", "Startup folder"), ("Реестр (HKCU)", "Registry (HKCU)"),
			("Других программ в автозагрузке не найдено.", "No other startup programs found."),
			("Ничего не найдено по запросу «{0}».", "Nothing matches \"{0}\"."),
			("Поиск по названию программы…", "Search by program name…"),
			("Временные файлы", "Temp files"), ("Временные файлы Windows", "Windows temp files"),
			("Корзина", "Recycle bin"), ("Кэш браузеров", "Browser cache"), ("Старые логи Metamorph", "Old Metamorph logs"),
			("Очистить корзину", "Empty recycle bin"), ("Сбросить DNS-кэш", "Flush DNS cache"),
			("Обрезать старые логи Metamorph", "Trim old Metamorph logs"),
			("Корзина очищена.", "Recycle bin emptied."), ("DNS-кэш сброшен.", "DNS cache flushed."),
			("Старые логи обрезаны: {0}", "Old logs trimmed: {0}"),
			("Корзина будет очищена безвозвратно. Продолжить?", "The recycle bin will be emptied permanently. Continue?"));
	}

	public CleanerView(App app, Action<string, bool> status)
	{
		_app = app;
		_status = status;
		_paths = app.Services.Paths;
		_settings = CleanerSettingsStore.Load();
		_startupSearch = Ui.TextBox("");
		_startupSearch.ToolTip = Loc.T("Поиск по названию программы…");
		_startupSearch.TextChanged += delegate
		{
			RenderStartupList();
		};
		_cleanButton = Ui.Button("Очистить выбранное", OnCleanClick, primary: true);
		StackPanel root = new StackPanel();
		root.Children.Add(Ui.Header("🧹 MetaCleaner"));
		root.Children.Add(Ui.Hint("Чистит только известные временные папки и кэш — документы, рабочий стол и загрузки не трогает."));
		root.Children.Add(Ui.Header("Очистка"));
		root.Children.Add(_cleanupList);
		root.Children.Add(_totalText);
		root.Children.Add(_cleanButton);
		root.Children.Add(Ui.Header("Автозагрузка"));
		_startupSearch.Margin = new Thickness(0.0, 0.0, 0.0, 8.0);
		root.Children.Add(_startupSearch);
		root.Children.Add(_startupList);
		root.Children.Add(Ui.Header("Оптимизация"));
		root.Children.Add(BuildOptimizeSection());
		base.Content = new ScrollViewer
		{
			Content = Ui.Card(root),
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		};
		Refresh();
	}

	private UIElement BuildOptimizeSection()
	{
		WrapPanel panel = new WrapPanel { Margin = new Thickness(0.0, 0.0, 0.0, 8.0) };
		panel.Children.Add(Ui.Button("Очистить корзину", OnEmptyRecycleBinClick));
		panel.Children.Add(Ui.Button("Сбросить DNS-кэш", OnFlushDnsClick));
		panel.Children.Add(Ui.Button("Обрезать старые логи Metamorph", OnTrimLogsClick));
		return panel;
	}

	public void Refresh()
	{
		RescanCleanup();
		RescanStartup();
	}

	private void RescanCleanup()
	{
		_items = CleanupService.Scan(_paths, _settings);
		_cleanupList.Children.Clear();
		foreach (CleanupCategory category in Enum.GetValues<CleanupCategory>())
		{
			long size = _items.Where(i => i.Category == category).Sum(i => i.SizeBytes);
			_cleanupList.Children.Add(CategoryRow(category, size));
		}
		UpdateTotal();
	}

	private UIElement CategoryRow(CleanupCategory category, long sizeBytes)
	{
		DockPanel row = new DockPanel { Margin = new Thickness(0.0, 2.0, 0.0, 2.0), LastChildFill = true };
		CheckBox box = new CheckBox { IsChecked = CleanupScanner.IsEnabled(_settings, category), VerticalAlignment = VerticalAlignment.Center };
		box.Checked += delegate
		{
			SetCategoryEnabled(category, true);
		};
		box.Unchecked += delegate
		{
			SetCategoryEnabled(category, false);
		};
		DockPanel.SetDock(box, System.Windows.Controls.Dock.Left);
		row.Children.Add(box);
		TextBlock size = new TextBlock { Text = CleanupScanner.FormatSize(sizeBytes), Foreground = Ui.Res("SubTextBrush"), VerticalAlignment = VerticalAlignment.Center };
		DockPanel.SetDock(size, System.Windows.Controls.Dock.Right);
		row.Children.Add(size);
		row.Children.Add(new TextBlock { Text = Loc.T(CleanupScanner.CategoryLabel(category)), Margin = new Thickness(8.0, 0.0, 8.0, 0.0), VerticalAlignment = VerticalAlignment.Center });
		return row;
	}

	private void SetCategoryEnabled(CleanupCategory category, bool enabled)
	{
		switch (category)
		{
		case CleanupCategory.TempFiles:
			_settings.TempFiles = enabled;
			break;
		case CleanupCategory.WindowsTemp:
			_settings.WindowsTemp = enabled;
			break;
		case CleanupCategory.RecycleBin:
			_settings.RecycleBin = enabled;
			break;
		case CleanupCategory.BrowserCache:
			_settings.BrowserCache = enabled;
			break;
		case CleanupCategory.MetamorphLogs:
			_settings.MetamorphLogs = enabled;
			break;
		}
		CleanerSettingsStore.Save(_settings);
		RescanCleanup();
	}

	private void UpdateTotal()
	{
		foreach (CleanupItem item in _items)
		{
			item.Selected = true;
		}
		long total = CleanupScanner.TotalBytes(_items);
		_totalText.Text = Loc.F("Найдено: {0}", CleanupScanner.FormatSize(total));
		_cleanButton.IsEnabled = !_busy && total > 0;
	}

	// Автозагрузка может легко разрасти до десятков записей — сканируем один раз в RescanStartup,
	// а фильтрация по тексту поиска (RenderStartupList) не трогает диск/реестр повторно.
	private void RescanStartup()
	{
		_startupEntries = StartupItemsService.List(_paths, _settings);
		RenderStartupList();
	}

	private void RenderStartupList()
	{
		_startupList.Children.Clear();
		string query = _startupSearch.Text.Trim();
		List<StartupEntry> filtered = (query.Length == 0 ? _startupEntries : _startupEntries.Where(e => (e.DisplayName ?? e.Name).Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToList());
		if (_startupEntries.Count == 0)
		{
			_startupList.Children.Add(new TextBlock { Text = Loc.T("Других программ в автозагрузке не найдено."), Foreground = Ui.Res("SubTextBrush"), TextWrapping = TextWrapping.Wrap });
			return;
		}
		if (filtered.Count == 0)
		{
			_startupList.Children.Add(new TextBlock { Text = Loc.F("Ничего не найдено по запросу «{0}».", query), Foreground = Ui.Res("SubTextBrush"), TextWrapping = TextWrapping.Wrap });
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
		StackPanel text = new StackPanel();
		text.Children.Add(new TextBlock { Text = entry.DisplayName ?? entry.Name, TextTrimming = TextTrimming.CharacterEllipsis });
		string sourceLabel = entry.Source == StartupSource.HkcuRun ? Loc.T("Реестр (HKCU)") : Loc.T("Папка автозагрузки");
		text.Children.Add(new TextBlock { Text = (entry.Enabled ? Loc.T("Включена") : Loc.T("Отключена")) + " · " + sourceLabel, Foreground = Ui.Res("SubTextBrush"), FontSize = 11.0 });
		row.Children.Add(text);
		return row;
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
		_busy = true;
		_cleanButton.IsEnabled = false;
		_status(Loc.T("Идёт очистка…"), false);
		MascotCostumeService.Current = MascotCostume.Cleaner;
		try
		{
			long freed = await System.Threading.Tasks.Task.Run(() => CleanupService.Clean(selected));
			_settings.LastCleanupUtc = DateTime.UtcNow.ToString("o");
			_settings.LastFreedBytes = freed;
			CleanerSettingsStore.Save(_settings);
			_status(Loc.F("Готово: освобождено {0}", CleanupScanner.FormatSize(freed)), false);
			RescanCleanup();
		}
		catch (Exception ex)
		{
			Log.Error("MetaCleaner: очистка", ex);
			_status(ex.Message, true);
		}
		finally
		{
			MascotCostumeService.Current = MascotCostume.None;
			_busy = false;
			_cleanButton.IsEnabled = true;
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
		RescanCleanup();
	}

	private void OnFlushDnsClick()
	{
		CleanupService.FlushDnsCache();
		_status(Loc.T("DNS-кэш сброшен."), false);
	}

	private void OnTrimLogsClick()
	{
		List<CleanupItem> logItems = CleanupService.Scan(_paths, new CleanerSettings { TempFiles = false, WindowsTemp = false, RecycleBin = false, BrowserCache = false, MetamorphLogs = true });
		long freed = CleanupService.Clean(logItems);
		_status(Loc.F("Старые логи обрезаны: {0}", CleanupScanner.FormatSize(freed)), false);
		RescanCleanup();
	}
}
