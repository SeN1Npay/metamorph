using System;
using System.Collections;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using Metamorph.App.Music;
using Metamorph.App.Reminders;
using Metamorph.Core.Localization;
using Metamorph.Core.Services;

namespace Metamorph.App.Infrastructure;

// Добавляет в главное окно вкладки «🎵 Музыка», «⏰ Напоминания» и «✅ Задачи» и наводит порядок во вкладках,
// не трогая разметку MainWindow (окно достраивается при каждом открытии).
internal static class MainWindowExtras
{
	private static readonly ConditionalWeakTable<MainWindow, object> Extended = new ConditionalWeakTable<MainWindow, object>();

	private static bool _installed;

	public static void Install()
	{
		if (_installed)
		{
			return;
		}
		_installed = true;
		EventManager.RegisterClassHandler(typeof(MainWindow), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnLoaded));
		if (Application.Current == null)
		{
			return;
		}
		foreach (Window window in Application.Current.Windows)
		{
			if (window is MainWindow main && main.IsLoaded)
			{
				Extend(main);
			}
		}
	}

	private static void OnLoaded(object sender, RoutedEventArgs e)
	{
		if (sender is MainWindow main && ReferenceEquals(e.OriginalSource, main))
		{
			Extend(main);
		}
	}

	private static void Extend(MainWindow main)
	{
		if (Extended.TryGetValue(main, out _))
		{
			return;
		}
		Extended.Add(main, new object());
		try
		{
			TabControl tabs = main.Tabs;
			TabItem? themesTab = tabs.Items.Count > 0 ? tabs.Items[0] as TabItem : null;
			TabItem reminders = new TabItem
			{
				Header = "⏰ " + Loc.T("Напоминания"),
				Content = new ReminderPanel(focusOnLoad: false)
			};
			TabItem music = new TabItem
			{
				Header = "🎵 " + Loc.T("Музыка")
			};
			music.Content = new MusicTab(App.Current, delegate
			{
				tabs.SelectedItem = reminders;
			});
			TabItem tasks = new TabItem
			{
				Header = "✅ " + Loc.T("Задачи"),
				Content = new Metamorph.App.Plus.TasksPanel()
			};
			// Порядок вкладок: сначала оформление (Темы, Обои, Редактор, Галерея, Мета-тян),
			// потом «полезное» (Музыка, Напоминания, Задачи) и в самом конце — Настройки.
			if (main.GalleryTab != null && main.EditorTab != null && tabs.Items.Contains(main.GalleryTab) && tabs.Items.Contains(main.EditorTab))
			{
				tabs.Items.Remove(main.GalleryTab);
				tabs.Items.Insert(tabs.Items.IndexOf(main.EditorTab) + 1, main.GalleryTab);
			}
			int at = main.SettingsTab != null && tabs.Items.Contains(main.SettingsTab) ? tabs.Items.IndexOf(main.SettingsTab) : tabs.Items.Count;
			tabs.Items.Insert(at, music);
			tabs.Items.Insert(at + 1, reminders);
			tabs.Items.Insert(at + 2, tasks);
			ScopeThemeButtons(main, tabs, themesTab);
			// Значки Segoe MDL2 вместо эмодзи в заголовках вкладок; Uid — id раздела для поиска и главного экрана.
			Metamorph.App.Views.IconHeader.Apply(themesTab, "themes", "\uE790", Loc.T("Темы"));
			Metamorph.App.Views.IconHeader.Apply(main.WallpaperTab, "wallpaper", "\uEB9F", Loc.T("Обои"));
			Metamorph.App.Views.IconHeader.Apply(main.MascotTab, "mascot", "\uE77B", Loc.T("Мета-тян"));
			Metamorph.App.Views.IconHeader.Apply(main.EditorTab, "editor", "\uE70F", Loc.T("Редактор"));
			Metamorph.App.Views.IconHeader.Apply(main.GalleryTab, "gallery", "\uE719", Loc.T("Галерея"));
			Metamorph.App.Views.IconHeader.Apply(music, "music", "\uE8D6", Loc.T("Музыка"));
			Metamorph.App.Views.IconHeader.Apply(reminders, "reminders", "\uE823", Loc.T("Напоминания"));
			Metamorph.App.Views.IconHeader.Apply(tasks, "tasks", "\uE73A", Loc.T("Задачи"));
			Metamorph.App.Views.IconHeader.Apply(main.CleanerTab, "cleaner", "\uE74D", "MetaCleaner");
			Metamorph.App.Views.IconHeader.Apply(main.GuardTab, "guard", "\uE83D", "Защита");
			Metamorph.App.Views.IconHeader.Apply(main.SettingsTab, "settings", "\uE713", Loc.T("Настройки"));
			// Главный экран — первая вкладка.
			TabItem home = new TabItem { Content = new Metamorph.App.Views.HomeView(App.Current) };
			Metamorph.App.Views.IconHeader.Apply(home, "home", "\uE80F", Loc.T("Главная"));
			tabs.Items.Insert(0, home);
			// Вкладки сверху в один ряд: компактные заголовки (значок + текст), чтобы 11 вкладок не переносились во второй ряд.
			// Вкладки сверху в один ряд: свой компактный шаблон заголовка (старый шаблон давал вкладкам ширину ~200 px
			// и переносил их во второй ряд). Выбранная вкладка — подчёркивание цветом акцента темы.
			ControlTemplate compact = CompactTabTemplate();
			foreach (TabItem ti in tabs.Items.OfType<TabItem>())
			{
				if (compact != null)
				{
					ti.Template = compact;
				}
				ti.Padding = new Thickness(9.0, 6.0, 9.0, 6.0);
				ti.FontSize = 12.5;
				ti.MinWidth = 0.0;
				ti.Cursor = System.Windows.Input.Cursors.Hand;
			}
			tabs.SelectedItem = home;
			Metamorph.App.Views.SectionHelp.Attach(home, "home");			Metamorph.App.Views.SectionHelp.Attach(themesTab, "themes");
			Metamorph.App.Views.SectionHelp.Attach(main.WallpaperTab, "wallpaper");
			Metamorph.App.Views.SectionHelp.Attach(main.MascotTab, "mascot");
			Metamorph.App.Views.SectionHelp.Attach(main.EditorTab, "editor");
			Metamorph.App.Views.SectionHelp.Attach(main.GalleryTab, "gallery");
			Metamorph.App.Views.SectionHelp.Attach(music, "music");
			Metamorph.App.Views.SectionHelp.Attach(reminders, "reminders");
			Metamorph.App.Views.SectionHelp.Attach(tasks, "tasks");
			Metamorph.App.Views.SectionHelp.Attach(main.CleanerTab, "cleaner");
			Metamorph.App.Views.SectionHelp.Attach(main.SettingsTab, "settings");
		}
		catch (Exception ex)
		{
			Log.Error("Главное окно: вкладки «Музыка» и «Напоминания»", ex);
		}
	}

	// «Папка тем» и «Обновить список» нужны только на вкладке «Темы» — на остальных их прячем.
	// (Раньше сюда же добавлялись кнопки «🎵 Плеер» и «⏰ Напоминания», дублировавшие вкладки, — убраны.)
	private static ControlTemplate? CompactTabTemplate()
	{
		try
		{
			const string xaml = "<ControlTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" TargetType=\"TabItem\">"
				+ "<Border x:Name=\"Bd\" Padding=\"{TemplateBinding Padding}\" Margin=\"0,0,2,0\" CornerRadius=\"6,6,0,0\" Background=\"Transparent\" BorderThickness=\"0,0,0,2\" BorderBrush=\"Transparent\">"
				+ "<ContentPresenter x:Name=\"Cp\" ContentSource=\"Header\" VerticalAlignment=\"Center\" HorizontalAlignment=\"Center\" RecognizesAccessKey=\"True\" TextElement.Foreground=\"{DynamicResource SubTextBrush}\"/>"
				+ "</Border><ControlTemplate.Triggers>"
				+ "<Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter TargetName=\"Bd\" Property=\"Background\" Value=\"{DynamicResource PanelBrush}\"/></Trigger>"
				+ "<Trigger Property=\"IsSelected\" Value=\"True\"><Setter TargetName=\"Bd\" Property=\"BorderBrush\" Value=\"{DynamicResource AccentBrush}\"/><Setter TargetName=\"Bd\" Property=\"Background\" Value=\"{DynamicResource CardBrush}\"/><Setter TargetName=\"Cp\" Property=\"TextElement.Foreground\" Value=\"{DynamicResource TextBrush}\"/></Trigger>"
				+ "</ControlTemplate.Triggers></ControlTemplate>";
			return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
		}
		catch (Exception ex)
		{
			Log.Warn("Вкладки: компактный шаблон не загрузился — " + ex.Message);
			return null;
		}
	}
	private static void ScopeThemeButtons(MainWindow main, TabControl tabs, TabItem? themesTab)
	{
		if (themesTab == null)
		{
			return;
		}
		Button? folder = FindButton(main, Loc.T("Папка тем")) ?? FindButton(main, "Папка тем");
		Button? reload = FindButton(main, Loc.T("Обновить список")) ?? FindButton(main, "Обновить список");
		void Sync()
		{
			Visibility visibility = tabs.SelectedItem == themesTab ? Visibility.Visible : Visibility.Collapsed;
			if (folder != null)
			{
				folder.Visibility = visibility;
			}
			if (reload != null)
			{
				reload.Visibility = visibility;
			}
		}
		tabs.SelectionChanged += delegate(object sender, SelectionChangedEventArgs args)
		{
			if (ReferenceEquals(args.OriginalSource, tabs))
			{
				Sync();
			}
		};
		Sync();
	}

	private static Button Copy(Button sample, string text, Action click)
	{
		Button b = new Button
		{
			Content = text,
			Style = sample.Style,
			Margin = sample.Margin,
			Padding = sample.Padding,
			MinWidth = sample.MinWidth,
			VerticalAlignment = sample.VerticalAlignment
		};
		b.Click += delegate
		{
			try
			{
				click();
			}
			catch (Exception ex)
			{
				Log.Error("Главное окно: " + text, ex);
			}
		};
		return b;
	}

	private static Button? FindButton(DependencyObject root, string text)
	{
		foreach (object child in LogicalTreeHelper.GetChildren(root))
		{
			if (child is Button b && (b.Content as string ?? (b.Content as TextBlock)?.Text)?.Trim() == text)
			{
				return b;
			}
			if (child is DependencyObject d)
			{
				Button? found = FindButton(d, text);
				if (found != null)
				{
					return found;
				}
			}
		}
		return null;
	}
}
