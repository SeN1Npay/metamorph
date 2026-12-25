using System.Collections.Generic;
using System.Linq;
using Metamorph.App.Infrastructure;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Metamorph.Core.Localization;
using Metamorph.Core.Models;
using Metamorph.Core.Services;

namespace Metamorph.App.Views;

/// <summary>
/// Главный экран: приветствие с аватаром, текущая тема, быстрые действия и переключатели.
/// Ничего нового не делает — собирает в одном месте то, что уже есть в программе.
/// </summary>
internal sealed class HomeView : UserControl
{
	private readonly App _app;

	private readonly StackPanel _root = new StackPanel { Margin = new Thickness(30.0, 20.0, 28.0, 14.0) };

	public HomeView(App app)
	{
		_app = app;
		Content = new ScrollViewer { Content = _root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
		Build();
		_app.ActiveThemeChanged += delegate
		{
			Dispatcher.BeginInvoke(new Action(Build));
		};
		_app.AchievementsChanged += delegate
		{
			Dispatcher.BeginInvoke(new Action(Build));
		};
		_sync.Tick += delegate
		{
			SyncStates();
		};
		IsVisibleChanged += delegate
		{
			if (IsVisible)
			{
				Build();
				_sync.Start();
			}
			else
			{
				_sync.Stop();
			}
		};
	}

	private string? _shown;

	private readonly List<(ToggleSwitch Switch, Func<bool> State)> _states = new List<(ToggleSwitch, Func<bool>)>();

	private readonly System.Windows.Threading.DispatcherTimer _sync = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600.0) };

	private void Build()
	{
		try
		{
			_root.Children.Clear();
			_states.Clear();
			UserProfile profile = _app.UserProfiles.Load();
			ThemeProfile? active = _app.Session.Active;
			_root.Children.Add(Greeting(profile));
			Grid stage = new Grid();
			stage.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.62, GridUnitType.Star), MaxWidth = 860.0 });
			stage.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star), MinWidth = 270.0, MaxWidth = 440.0 });
			UIElement right = Console();
			Grid.SetColumn(right, 1);
			stage.Children.Add(Stage(active));
			stage.Children.Add(right);
			_root.Children.Add(stage);
			_root.Children.Add(Achievements(profile));
		}
		catch (Exception ex)
		{
			Log.Error("Главный экран", ex);
		}
	}

	// Активная тема: имя крупно, под ним живая миниатюра рабочего стола в её настоящих цветах.
	private UIElement Stage(ThemeProfile? active)
	{
		StackPanel box = new StackPanel { Margin = new Thickness(0.0, 0.0, 34.0, 0.0) };
		TextBlock name = Text(active?.Name ?? Loc.T("Исходный вид Windows"), 54.0, bold: true);
		name.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
		name.FontStretch = FontStretches.SemiCondensed;
		name.LineHeight = 54.0;
		name.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
		name.Margin = new Thickness(-3.0, 0.0, 0.0, 6.0);
		box.Children.Add(name);
		TextBlock about = Text(active == null ? Loc.T("Тема не применена — сейчас исходный вид Windows") : active.Description ?? "", 13.5);
		about.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
		about.MaxWidth = 520.0;
		about.HorizontalAlignment = HorizontalAlignment.Left;
		box.Children.Add(about);
		if (active != null)
		{
			Viewbox view = new Viewbox { Child = Preview(active), Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0.0, 16.0, 0.0, 0.0) };
			box.Children.Add(view);
			if (_shown != active.Id)
			{
				_shown = active.Id;
				view.Loaded += delegate
				{
					Reveal.Wipe(view, 560.0);
				};
			}
		}
		WrapPanel actions = new WrapPanel { Margin = new Thickness(0.0, 16.0, 0.0, 0.0) };
		actions.Children.Add(Ui.Button("Выбрать тему", () => _app.ShowMainSection("themes"), primary: true));
		actions.Children.Add(Ui.Button("Следующая", () => _app.RunHotkeyAction(HotkeyActions.NextTheme)));
		actions.Children.Add(Ui.Button("Удиви меня", () => _app.RunHotkeyAction(HotkeyActions.SurpriseTheme)));
		actions.Children.Add(Ui.Button("Вернуть предыдущую", () => _ = _app.ApplyPreviousThemeAsync()));
		box.Children.Add(actions);
		return box;
	}

	// Пульт: что сейчас включено на рабочем столе. Переключатель показывает настоящее состояние, рядом клавиши.
	private UIElement Console()
	{
		Dictionary<string, string> keys = _app.Services.Settings.Current.Hotkeys.ToDictionary(k => k.Key, k => k.Value);
		StackPanel box = new StackPanel();
		void Add(string title, string? action, Func<bool> state, Action flip)
		{
			ToggleSwitch sw = new ToggleSwitch(Safe(state));
			sw.Toggled += delegate
			{
				flip();
			};
			_states.Add((sw, state));
			AutomationPropertiesHelper(sw, Loc.T(title));
			DockPanel row = new DockPanel { Height = 45.0 };
			DockPanel.SetDock(sw, System.Windows.Controls.Dock.Right);
			row.Children.Add(sw);
			StackPanel texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
			texts.Children.Add(Text(Loc.T(title), 14.0));
			if (action != null && keys.TryGetValue(action, out string? gesture) && !string.IsNullOrWhiteSpace(gesture))
			{
				TextBlock k = Text(gesture, 11.5);
				k.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
				texts.Children.Add(k);
			}
			row.Children.Add(texts);
			if (box.Children.Count > 0)
			{
				Border line = new Border { Height = 1.0 };
				line.SetResourceReference(Border.BackgroundProperty, "LineBrush");
				box.Children.Add(line);
			}
			box.Children.Add(row);
		}
		Add("Панель", HotkeyActions.ToggleBar, () => _app.Session.IsBarVisible, () => _app.RunHotkeyAction(HotkeyActions.ToggleBar));
		Add("Док", HotkeyActions.ToggleDock, () => _app.Session.IsDockVisible, () => _app.RunHotkeyAction(HotkeyActions.ToggleDock));
		Add("Мета-тян", null, () => _app.IsMascotVisible, _app.ToggleMascot);
		Add("Пауза обоев", HotkeyActions.PauseWallpaper, () => _app.Session.IsWallpaperPaused, () => _app.RunHotkeyAction(HotkeyActions.PauseWallpaper));
		Add("Не беспокоить", HotkeyActions.DoNotDisturb, () => Metamorph.App.Plus.DoNotDisturbService.Active, () => _app.RunHotkeyAction(HotkeyActions.DoNotDisturb));
		Add("Тишина", HotkeyActions.QuietMode, () => Metamorph.App.Plus.QuietModeService.Active, () => _app.RunHotkeyAction(HotkeyActions.QuietMode));
		WrapPanel more = new WrapPanel { Margin = new Thickness(0.0, 14.0, 0.0, 0.0) };
		more.Children.Add(Ui.Button("Музыка", () => _app.RunHotkeyAction(HotkeyActions.MusicPlayPause)));
		more.Children.Add(Ui.Button("Все горячие клавиши (F1)", () => Metamorph.App.Plus.HotkeysSheet.ShowWindow(_app)));
		box.Children.Add(more);
		Border card = Ui.Card(box);
		card.VerticalAlignment = VerticalAlignment.Top;
		card.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		return card;
	}

	private static bool Safe(Func<bool> state)
	{
		try
		{
			return state();
		}
		catch
		{
			return false;
		}
	}

	private void SyncStates()
	{
		foreach ((ToggleSwitch sw, Func<bool> state) in _states)
		{
			bool now = Safe(state);
			if (sw.IsOn != now)
			{
				sw.IsOn = now;
			}
		}
	}

	private UIElement Greeting(UserProfile profile)
	{
		DockPanel row = new DockPanel { Margin = new Thickness(0.0, 0.0, 44.0, 10.0), LastChildFill = false };
		TextBlock hello = Text(UserProfileStore.Greeting(profile.Name, DateTime.Now), 15.0);
		hello.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
		hello.VerticalAlignment = VerticalAlignment.Center;
		row.Children.Add(hello);
		if (profile.Name.Length == 0)
		{
			Button set = Ui.Button("Как к вам обращаться?", () => _app.ShowMainSection("settings"));
			set.Margin = new Thickness(14.0, 0.0, 0.0, 0.0);
			row.Children.Add(set);
		}
		TextBlock version = Text(App.VersionText, 12.0);
		version.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
		version.VerticalAlignment = VerticalAlignment.Center;
		DockPanel.SetDock(version, System.Windows.Controls.Dock.Right);
		row.Children.Add(version);
		return row;
	}

	private UIElement Preview(ThemeProfile theme)
	{
		string? wp = null;
		try
		{
			wp = _app.Services.Profiles.ResolveWallpaperPath(theme);
		}
		catch (Exception ex)
		{
			Log.Warn("Превью: обои — " + ex.Message);
		}
		FrameworkElement preview = ThemePreview.Build(theme, wp, 560.0);
		return preview;
	}

	/// <summary>Карточка достижений: счётчик и «фишки» — полученные в цвете акцента, остальные приглушены.</summary>
	private static UIElement Achievements(UserProfile profile)
	{
		StackPanel box = new StackPanel { Margin = new Thickness(0.0, 26.0, 0.0, 8.0) };
		TextBlock head = Ui.Header("Достижения");
		head.Text = Loc.F("Достижения: {0} из {1}", AchievementBook.Count(profile), AchievementBook.All.Count);
		head.Margin = new Thickness(0.0, 0.0, 0.0, 10.0);
		box.Children.Add(head);
		WrapPanel chips = new WrapPanel();
		foreach (AchievementInfo a in AchievementBook.All.OrderByDescending(x => AchievementBook.Has(profile, x.Id)))
		{
			bool has = AchievementBook.Has(profile, a.Id);
			CutBorder chip = new CutBorder
			{
				Shape = CutShape.Slant,
				Cut = 11.0,
				Padding = new Thickness(20.0, 6.0, 20.0, 7.0),
				Margin = new Thickness(0.0, 0.0, -4.0, 7.0),
				BorderThickness = new Thickness(1.0),
				ToolTip = Loc.T(a.Description) + (has ? "" : Loc.T(" — ещё не получено"))
			};
			chip.SetResourceReference(Border.BorderBrushProperty, has ? "AccentBrush" : "BorderBrush");
			if (has)
			{
				chip.SetResourceReference(Border.BackgroundProperty, "AccentSoftBrush");
			}
			TextBlock t = Text(Loc.T(a.Title), 12.5);
			if (!has)
			{
				t.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
			}
			chip.Child = t;
			AutomationPropertiesHelper(chip, Loc.T(a.Title) + ": " + Loc.T(a.Description));
			chips.Children.Add(chip);
		}
		box.Children.Add(chips);
		return box;
	}

	private static void AutomationPropertiesHelper(UIElement e, string name)
	{
		System.Windows.Automation.AutomationProperties.SetName(e, name);
	}

	private static void Add(Canvas c, UIElement e, double x, double y)
	{
		Canvas.SetLeft(e, x);
		Canvas.SetTop(e, y);
		c.Children.Add(e);
	}
	private static TextBlock Text(string text, double size, bool bold = false)
	{
		TextBlock t = new TextBlock { Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
		t.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		return t;
	}
}