using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Metamorph.App.Views;
using Metamorph.Core.Localization;
using Metamorph.Core.Models;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// Единое окно со списком ВСЕХ горячих клавиш Metamorph: настраиваемые из «Настроек» (HotkeyActions/Dictionary<string,string>
// Hotkeys в AppSettings), фиксированные «Ctrl+Alt+…» из Metamorph Плюс (PlusService.FixedHotkeys) и клавиши плеера Яндекс
// Музыки (фиксированы в коде плеера — см. MusicWindow.cs/MusicWindow.Pages.cs). Открывается из «Настроек» и из трея.
internal static class HotkeysSheet
{
	private static Window? _open;

	private static bool _stringsRegistered;

	// Клавиши плеера зафиксированы в обработчике MusicWindow.OnPreviewKey и описаны текстом в MusicWindow.Pages.cs
	// («Горячие клавиши»). Этот список только для отображения — ничего не регистрирует и не перехватывает.
	private static readonly (string Keys, string Action)[] PlayerHotkeys =
	{
		("Пробел", "Пауза/продолжить"),
		("Ctrl+→ / Ctrl+←", "Следующий / предыдущий трек"),
		("Ctrl+↑ / Ctrl+↓", "Громкость"),
		("Ctrl+L", "Нравится треку"),
		("Ctrl+F", "Поиск"),
		("Ctrl+M", "Мини-плеер"),
		("[ и ]", "Скорость воспроизведения"),
		("F5", "Обновить"),
		("Backspace", "Назад")
	};

	static HotkeysSheet()
	{
		RegisterStrings();
	}

	private static void RegisterStrings()
	{
		if (_stringsRegistered)
		{
			return;
		}
		_stringsRegistered = true;
		Loc.AddEnglish(
			("Горячие клавиши — Metamorph", "Hotkeys — Metamorph"),
			("Закрыть", "Close"),
			("Esc — закрыть", "Esc — close"),
			("Настраиваемые сочетания можно изменить в «Настройках» → «Горячие клавиши». Остальные ниже фиксированы.", "Customizable shortcuts can be changed in \"Settings\" → \"Hotkeys\". The rest below are fixed."),
			("(занято другой программой)", "(taken by another program)"),
			("(не задано)", "(not set)"),
			("Сочетание", "Shortcut"),
			("Действие", "Action"),
			("Окна и тайлинг", "Windows and tiling"),
			("Темы и обои", "Themes and wallpaper"),
			("Лаунчер, окно и помощник", "Launcher, window and assistant"),
			("Рабочий стол и игры", "Desktop and games"),
			("Metamorph Плюс", "Metamorph Plus"),
			("Плеер (Музыка)", "Player (Music)"),
			("Пробел", "Space"),
			("Пауза/продолжить", "Play/pause"),
			("Ctrl+→ / Ctrl+←", "Ctrl+→ / Ctrl+←"),
			("Следующий / предыдущий трек", "Next / previous track"),
			("Ctrl+↑ / Ctrl+↓", "Ctrl+↑ / Ctrl+↓"),
			("Громкость", "Volume"),
			("Нравится треку", "Like the track"),
			("Поиск", "Search"),
			("Мини-плеер", "Mini player"),
			("[ и ]", "[ and ]"),
			("Скорость воспроизведения", "Playback speed"),
			("Обновить", "Refresh"),
			("Назад", "Back"));
	}

	// Одно окно на всё приложение: повторный вызов поднимает уже открытое.
	public static void ShowWindow(App app)
	{
		if (_open != null)
		{
			_open.Activate();
			return;
		}
		Window window = Build(app);
		_open = window;
		window.Closed += delegate
		{
			_open = null;
		};
		window.Show();
		window.Activate();
	}

	private static Window Build(App app)
	{
		RegisterStrings();
		Window window = new Window
		{
			Title = Loc.T("Горячие клавиши — Metamorph"),
			Width = 640.0,
			Height = 720.0,
			MinWidth = 420.0,
			MinHeight = 360.0,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			Background = Ui.Res("BaseBrush"),
			Foreground = Ui.Res("TextBrush"),
			ShowInTaskbar = true
		};
		Rect work = SystemParameters.WorkArea;
		window.MaxWidth = Math.Max(420.0, work.Width - 20.0);
		window.MaxHeight = Math.Max(360.0, work.Height - 20.0);
		window.Width = Math.Min(window.Width, window.MaxWidth);
		window.Height = Math.Min(window.Height, window.MaxHeight);

		ScrollViewer scroll = new ScrollViewer
		{
			Content = Ui.Card(BuildPanel(app)),
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Margin = new Thickness(16.0, 16.0, 16.0, 8.0)
		};

		Button close = Ui.Button("Закрыть", window.Close, primary: true);
		TextBlock hint = Ui.Hint("Esc — закрыть");
		hint.Margin = new Thickness(0.0);
		hint.VerticalAlignment = VerticalAlignment.Center;
		DockPanel footer = new DockPanel
		{
			Margin = new Thickness(16.0, 0.0, 16.0, 14.0),
			LastChildFill = false
		};
		DockPanel.SetDock(close, System.Windows.Controls.Dock.Right);
		footer.Children.Add(close);
		footer.Children.Add(hint);
		DockPanel.SetDock(footer, System.Windows.Controls.Dock.Bottom);

		DockPanel root = new DockPanel();
		root.Children.Add(footer);
		root.Children.Add(scroll);
		window.Content = root;

		window.PreviewKeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				window.Close();
				e.Handled = true;
			}
		};
		return window;
	}

	// Собирает саму таблицу (без окна) — пригодится, если понадобится встроить список куда-то ещё.
	public static UIElement BuildPanel(App app)
	{
		RegisterStrings();
		StackPanel root = new StackPanel();
		root.Children.Add(Ui.Hint("Настраиваемые сочетания можно изменить в «Настройках» → «Горячие клавиши». Остальные ниже фиксированы."));

		AppSettings settings;
		try
		{
			settings = app.Services.Settings.Load();
		}
		catch
		{
			settings = new AppSettings();
		}
		IReadOnlyList<string> failures = app.HotkeyFailures;

		AddConfigurableGroup(root, "Окна и тайлинг", new[]
		{
			HotkeyActions.ToggleDock, HotkeyActions.ToggleBar, HotkeyActions.SnapLeft, HotkeyActions.SnapRight,
			HotkeyActions.SnapUp, HotkeyActions.SnapDown, HotkeyActions.Maximize, HotkeyActions.Center,
			HotkeyActions.TileAll, HotkeyActions.ShowIsland
		}, settings, failures);

		AddConfigurableGroup(root, "Темы и обои", new[]
		{
			HotkeyActions.NextTheme, HotkeyActions.DayNight, HotkeyActions.NextWallpaper, HotkeyActions.PauseWallpaper,
			HotkeyActions.SurpriseTheme
		}, settings, failures);

		AddConfigurableGroup(root, "Лаунчер, окно и помощник", new[]
		{
			HotkeyActions.Launcher, HotkeyActions.ShowMain, HotkeyActions.Assistant
		}, settings, failures);

		AddConfigurableGroup(root, "Рабочий стол и игры", new[]
		{
			HotkeyActions.EditDesktop, HotkeyActions.Games, HotkeyActions.MagnifierLoupe
		}, settings, failures);

		AddFixedGroup(root, "Metamorph Плюс", PlusService.FixedHotkeys, PlusService.FailedHotkeys);

		AddFixedGroup(root, "Плеер (Музыка)", PlayerHotkeys, Array.Empty<string>());

		return root;
	}

	// Группа настраиваемых сочетаний: читает текущее значение из settings.Hotkeys и подсвечивает отказы регистрации
	// (app.HotkeyFailures — формат "ключ: причина", см. HotkeyManager.Apply).
	private static void AddConfigurableGroup(StackPanel root, string title, IReadOnlyList<string> actionKeys, AppSettings settings, IReadOnlyList<string> failures)
	{
		List<(string Keys, string Action, bool Failed)> rows = new List<(string, string, bool)>();
		foreach (string key in actionKeys)
		{
			string gesture;
			if (!settings.Hotkeys.TryGetValue(key, out gesture) || string.IsNullOrWhiteSpace(gesture))
			{
				gesture = Loc.T("(не задано)");
			}
			bool failed = failures.Any((string f) => f.StartsWith(key + ":", StringComparison.OrdinalIgnoreCase));
			string action = SettingsView.ActionNames.TryGetValue(key, out string name) ? name : key;
			rows.Add((gesture, action, failed));
		}
		AddGroup(root, title, rows);
	}

	private static void AddFixedGroup(StackPanel root, string title, IReadOnlyList<(string Keys, string Action)> items, IReadOnlyList<string> failed)
	{
		List<(string Keys, string Action, bool Failed)> rows = new List<(string, string, bool)>();
		foreach ((string keys, string action) in items)
		{
			bool isFailed = failed.Any((string f) => string.Equals(f, keys, StringComparison.OrdinalIgnoreCase));
			rows.Add((keys, action, isFailed));
		}
		AddGroup(root, title, rows);
	}

	private static void AddGroup(StackPanel root, string title, List<(string Keys, string Action, bool Failed)> rows)
	{
		root.Children.Add(Ui.Header(title));
		Grid grid = new Grid { Margin = new Thickness(0.0, 0.0, 0.0, 10.0) };
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240.0) });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		int row = 0;
		foreach ((string keys, string action, bool failedFlag) in rows)
		{
			grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
			TextBlock keysText = new TextBlock
			{
				Text = keys,
				FontFamily = new FontFamily("Consolas"),
				Margin = new Thickness(0.0, 2.0, 12.0, 2.0),
				TextWrapping = TextWrapping.Wrap
			};
			TextBlock actionText = new TextBlock
			{
				Text = Loc.T(action) + (failedFlag ? "  " + Loc.T("(занято другой программой)") : ""),
				Margin = new Thickness(0.0, 2.0, 0.0, 2.0),
				TextWrapping = TextWrapping.Wrap,
				Foreground = failedFlag ? Ui.Res("DangerBrush") : Ui.Res("TextBrush")
			};
			Grid.SetRow(keysText, row);
			Grid.SetColumn(keysText, 0);
			Grid.SetRow(actionText, row);
			Grid.SetColumn(actionText, 1);
			grid.Children.Add(keysText);
			grid.Children.Add(actionText);
			row++;
		}
		root.Children.Add(grid);
	}
}
