using System;
using System.Collections;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using Metamorph.App.Music;
using Metamorph.App.Reminders;
using Metamorph.Core.Localization;
using Metamorph.Core.Services;

namespace Metamorph.App.Infrastructure;

// Добавляет в главное окно вкладки «🎵 Музыка» и «⏰ Напоминания» и кнопки в нижнюю строку,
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
			int at = Math.Min(1, tabs.Items.Count);
			tabs.Items.Insert(at, music);
			tabs.Items.Insert(at + 1, reminders);
			tabs.Items.Insert(at + 2, new TabItem
			{
				Header = "✅ " + Loc.T("Задачи"),
				Content = new Metamorph.App.Plus.TasksPanel()
			});
			AddFooterButtons(main, tabs, music, reminders);
		}
		catch (Exception ex)
		{
			Log.Error("Главное окно: вкладки «Музыка» и «Напоминания»", ex);
		}
	}

	// Кнопки «🎵 Плеер» и «⏰ Напоминания» рядом с «Папка тем» в нижней строке окна.
	private static void AddFooterButtons(MainWindow main, TabControl tabs, TabItem music, TabItem reminders)
	{
		Button? anchor = FindButton(main, Loc.T("Папка тем")) ?? FindButton(main, "Папка тем");
		if (anchor?.Parent is not Panel panel)
		{
			return;
		}
		int index = panel.Children.IndexOf(anchor);
		panel.Children.Insert(index, Copy(anchor, "⏰ " + Loc.T("Напоминания"), delegate
		{
			tabs.SelectedItem = reminders;
		}));
		panel.Children.Insert(index, Copy(anchor, "🎵 " + Loc.T("Плеер"), MusicHub.Show));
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
