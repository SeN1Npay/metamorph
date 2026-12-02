using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.App.Reminders;
using Metamorph.Core.Cleaner;
using Metamorph.Core.Localization;
using Metamorph.Core.Mascot;
using Metamorph.Core.Services;
using Metamorph.App.Views;

namespace Metamorph.App.Cleaner;

// Окно MetaCleaner: три раздела — очистка мусора по категориям, управление автозагрузкой
// других программ, быстрые действия оптимизации. На время самой очистки у Меты включается
// костюм уборщицы (MascotCostumeService) — чисто декоративно, выключается в finally.
internal sealed class CleanerWindow : Window
{
	private static CleanerWindow? _instance;

	private readonly AppPaths _paths;
	private CleanerSettings _settings;
	private List<CleanupItem> _items = new List<CleanupItem>();
	private readonly StackPanel _cleanupList = new StackPanel();
	private readonly StackPanel _startupList = new StackPanel();
	private readonly TextBlock _totalText = new TextBlock { Margin = new Thickness(0.0, 8.0, 0.0, 8.0) };
	private readonly TextBlock _statusText = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0.0, 6.0, 0.0, 0.0) };
	private readonly Button _cleanButton;
	private bool _busy;

	static CleanerWindow()
	{
		Loc.AddEnglish(
			("MetaCleaner", "MetaCleaner"),
			("🧹  MetaCleaner", "🧹  MetaCleaner"),
			("Очистка", "Cleanup"), ("Автозагрузка", "Startup"), ("Оптимизация", "Optimize"),
			("Найдено: {0}", "Found: {0}"), ("Очистить выбранное", "Clean selected"), ("Идёт очистка…", "Cleaning…"),
			("Готово: освобождено {0}", "Done: freed {0}"), ("Ничего не выбрано", "Nothing selected"),
			("Нечего чистить — всё чисто!", "Nothing to clean — all clear!"),
			("Удалить выбранный мусор ({0})? Это необратимо.", "Delete the selected junk ({0})? This cannot be undone."),
			("Включена", "Enabled"), ("Отключена", "Disabled"), ("Отключить", "Disable"), ("Включить", "Enable"),
			("Папка автозагрузки", "Startup folder"), ("Реестр (HKCU)", "Registry (HKCU)"),
			("Других программ в автозагрузке не найдено.", "No other startup programs found."),
			("Временные файлы", "Temp files"), ("Временные файлы Windows", "Windows temp files"),
			("Корзина", "Recycle bin"), ("Кэш браузеров", "Browser cache"), ("Старые логи Metamorph", "Old Metamorph logs"),
			("Очистить корзину", "Empty recycle bin"), ("Сбросить DNS-кэш", "Flush DNS cache"),
			("Обрезать старые логи Metamorph", "Trim old Metamorph logs"),
			("Корзина очищена.", "Recycle bin emptied."), ("DNS-кэш сброшен.", "DNS cache flushed."),
			("Старые логи обрезаны: {0}", "Old logs trimmed: {0}"),
			("Закрыть (Esc)", "Close (Esc)"),
			("Корзина будет очищена безвозвратно. Продолжить?", "The recycle bin will be emptied permanently. Continue?"),
			("Чистит только известные временные папки и кэш — документы, рабочий стол и загрузки не трогает.", "Only touches known temp/cache folders — never documents, desktop, or downloads."));
	}

	public static void ShowSingle(AppPaths paths)
	{
		if (_instance != null)
		{
			_instance.Activate();
			return;
		}
		_instance = new CleanerWindow(paths);
		_instance.Closed += delegate
		{
			_instance = null;
		};
		_instance.Show();
		_instance.Activate();
	}

	private CleanerWindow(AppPaths paths)
	{
		_paths = paths;
		_settings = CleanerSettingsStore.Load();
		ReminderTheme.Apply(Resources);
		Title = Loc.T("MetaCleaner");
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		Topmost = true;
		Width = 580.0;
		Height = 640.0;
		Foreground = ReminderTheme.Fg;
		FontSize = 13.0;
		Rect area = SystemParameters.WorkArea;
		Height = Math.Min(Height, Math.Max(360.0, area.Height - 40.0));
		Left = area.Left + (area.Width - Width) / 2.0;
		Top = Math.Max(ScreenBands.TopInset(includeIsland: true) + 10.0, area.Top + (area.Height - Height) / 4.0);
		_cleanButton = ReminderTheme.Btn("Очистить выбранное", OnCleanClick, accent: true);
		Content = Build();
		Loaded += delegate
		{
			Refresh();
			UiSounds.Pop();
		};
		PreviewKeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				Close();
				e.Handled = true;
			}
		};
	}

	private UIElement Build()
	{
		StackPanel root = new StackPanel();
		DockPanel head = new DockPanel { Margin = new Thickness(0.0, 0.0, 0.0, 10.0) };
		Button close = ReminderTheme.Btn("✕", Close, transparent: true, tip: "Закрыть (Esc)");
		DockPanel.SetDock(close, System.Windows.Controls.Dock.Right);
		head.Children.Add(close);
		head.Children.Add(new TextBlock { Text = Loc.T("🧹  MetaCleaner"), FontSize = 18.0, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
		root.Children.Add(head);
		root.Children.Add(new TextBlock { Text = Loc.T("Чистит только известные временные папки и кэш — документы, рабочий стол и загрузки не трогает."), Foreground = ReminderTheme.Muted, FontSize = 11.0, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0.0, 0.0, 0.0, 10.0) });
		Expander cleanupSection = Section("Очистка", BuildCleanupSection(), expanded: true);
		Expander startupSection = Section("Автозагрузка", BuildStartupSection());
		Expander optimizeSection = Section("Оптимизация", BuildOptimizeSection());
		ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
		StackPanel body = new StackPanel();
		body.Children.Add(cleanupSection);
		body.Children.Add(startupSection);
		body.Children.Add(optimizeSection);
		body.Children.Add(_statusText);
		scroll.Content = body;
		root.Children.Add(scroll);
		Border card = new Border
		{
			Margin = new Thickness(14.0),
			CornerRadius = new CornerRadius(22.0),
			Background = ReminderTheme.Alpha(ReminderTheme.Surface, 0.97),
			BorderBrush = ReminderTheme.Alpha(ReminderTheme.Accent, 0.5),
			BorderThickness = new Thickness(1.2),
			Padding = new Thickness(18.0),
			Effect = new DropShadowEffect { BlurRadius = 22.0, ShadowDepth = 3.0, Opacity = 0.45, Color = Colors.Black },
			Child = root,
			RenderTransformOrigin = new Point(0.5, 0.0),
			RenderTransform = new ScaleTransform(0.96, 0.96),
			Opacity = 0.0
		};
		Loaded += delegate
		{
			Motion.SpringIn(card);
		};
		return card;
	}

	private Expander Section(string header, UIElement content, bool expanded = false)
	{
		return new Expander
		{
			Header = new TextBlock { Text = Loc.T(header), FontWeight = FontWeights.SemiBold, FontSize = 14.0 },
			Content = content,
			IsExpanded = expanded,
			Foreground = ReminderTheme.Fg,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
		};
	}

	private UIElement BuildCleanupSection()
	{
		StackPanel panel = new StackPanel { Margin = new Thickness(0.0, 6.0, 0.0, 0.0) };
		panel.Children.Add(_cleanupList);
		panel.Children.Add(_totalText);
		_cleanButton.HorizontalAlignment = HorizontalAlignment.Left;
		panel.Children.Add(_cleanButton);
		return panel;
	}

	private UIElement BuildStartupSection()
	{
		StackPanel panel = new StackPanel { Margin = new Thickness(0.0, 6.0, 0.0, 0.0) };
		panel.Children.Add(_startupList);
		return panel;
	}

	private UIElement BuildOptimizeSection()
	{
		StackPanel panel = new StackPanel { Margin = new Thickness(0.0, 6.0, 0.0, 0.0), Orientation = Orientation.Horizontal };
		panel.Children.Add(ReminderTheme.Btn("Очистить корзину", OnEmptyRecycleBinClick));
		panel.Children.Add(ReminderTheme.Btn("Сбросить DNS-кэш", OnFlushDnsClick));
		panel.Children.Add(ReminderTheme.Btn("Обрезать старые логи Metamorph", OnTrimLogsClick));
		return panel;
	}

	private void Refresh()
	{
		RescanCleanup();
		RefreshStartup();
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
		TextBlock size = new TextBlock { Text = CleanupScanner.FormatSize(sizeBytes), Foreground = ReminderTheme.Muted, VerticalAlignment = VerticalAlignment.Center };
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

	private void RefreshStartup()
	{
		_startupList.Children.Clear();
		List<StartupEntry> entries = StartupItemsService.List(_paths, _settings);
		if (entries.Count == 0)
		{
			_startupList.Children.Add(new TextBlock { Text = Loc.T("Других программ в автозагрузке не найдено."), Foreground = ReminderTheme.Muted, TextWrapping = TextWrapping.Wrap });
			return;
		}
		foreach (StartupEntry entry in entries)
		{
			_startupList.Children.Add(StartupRow(entry));
		}
	}

	private UIElement StartupRow(StartupEntry entry)
	{
		DockPanel row = new DockPanel { Margin = new Thickness(0.0, 3.0, 0.0, 3.0), LastChildFill = true };
		Button toggle = ReminderTheme.Btn(entry.Enabled ? "Отключить" : "Включить", delegate
		{
			StartupItemsService.SetEnabled(_paths, _settings, entry, !entry.Enabled);
			CleanerSettingsStore.Save(_settings);
			RefreshStartup();
		}, transparent: !entry.Enabled);
		DockPanel.SetDock(toggle, System.Windows.Controls.Dock.Right);
		row.Children.Add(toggle);
		StackPanel text = new StackPanel();
		text.Children.Add(new TextBlock { Text = entry.DisplayName ?? entry.Name, TextTrimming = TextTrimming.CharacterEllipsis });
		string sourceLabel = entry.Source == StartupSource.HkcuRun ? Loc.T("Реестр (HKCU)") : Loc.T("Папка автозагрузки");
		text.Children.Add(new TextBlock { Text = (entry.Enabled ? Loc.T("Включена") : Loc.T("Отключена")) + " · " + sourceLabel, Foreground = ReminderTheme.Muted, FontSize = 11.0 });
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
			_statusText.Text = Loc.T("Ничего не выбрано");
			return;
		}
		string sizeLabel = CleanupScanner.FormatSize(CleanupScanner.SelectedBytes(selected));
		if (!Ui.Confirm(this, Loc.F("Удалить выбранный мусор ({0})? Это необратимо.", sizeLabel)))
		{
			return;
		}
		_busy = true;
		_cleanButton.IsEnabled = false;
		_statusText.Text = Loc.T("Идёт очистка…");
		MascotCostumeService.Current = MascotCostume.Cleaner;
		try
		{
			long freed = await System.Threading.Tasks.Task.Run(() => CleanupService.Clean(selected));
			_settings.LastCleanupUtc = DateTime.UtcNow.ToString("o");
			_settings.LastFreedBytes = freed;
			CleanerSettingsStore.Save(_settings);
			_statusText.Text = Loc.F("Готово: освобождено {0}", CleanupScanner.FormatSize(freed));
			RescanCleanup();
		}
		catch (Exception ex)
		{
			Log.Error("MetaCleaner: очистка", ex);
			_statusText.Text = ex.Message;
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
		_statusText.Text = Loc.T("Корзина очищена.");
		RescanCleanup();
	}

	private void OnFlushDnsClick()
	{
		CleanupService.FlushDnsCache();
		_statusText.Text = Loc.T("DNS-кэш сброшен.");
	}

	private void OnTrimLogsClick()
	{
		List<CleanupItem> logItems = CleanupService.Scan(_paths, new CleanerSettings { TempFiles = false, WindowsTemp = false, RecycleBin = false, BrowserCache = false, MetamorphLogs = true });
		long freed = CleanupService.Clean(logItems);
		_statusText.Text = Loc.F("Старые логи обрезаны: {0}", CleanupScanner.FormatSize(freed));
		RescanCleanup();
	}
}
