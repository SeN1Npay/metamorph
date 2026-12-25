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
/// Главный экран: сцена в цветах активной темы. Панель, остров и док лежат на своих местах и включаются кликом.
/// Ничего нового не делает — собирает в одном месте то, что уже есть в программе.
/// </summary>
internal sealed class HomeView : UserControl
{
	private readonly App _app;

	private readonly Grid _root = new Grid();

	private readonly StageDrift _drift = new StageDrift();

	private readonly Metamorph.App.Mascot.MascotCanvas _meta = new Metamorph.App.Mascot.MascotCanvas { Width = 300.0, Height = 380.0 };

	private readonly Metamorph.Core.Mascot.MascotAnimator _anim = new Metamorph.Core.Mascot.MascotAnimator();

	private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

	private readonly System.Windows.Threading.DispatcherTimer _frame = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(33.0) };

	private double _last;

	private Metamorph.Core.Mascot.MascotColors? _colors;

	private readonly List<Action> _fits = new List<Action>();

	private readonly List<(FrameworkElement Item, Func<bool> State)> _states = new List<(FrameworkElement, Func<bool>)>();

	private readonly System.Windows.Threading.DispatcherTimer _sync = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600.0) };

	public HomeView(App app)
	{
		_app = app;
		Content = _root;
		_root.SizeChanged += delegate
		{
			_fits.ForEach(fit => fit());
		};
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
		_frame.Tick += delegate
		{
			Frame();
		};
		IsVisibleChanged += delegate
		{
			if (IsVisible)
			{
				Build();
				_sync.Start();
				_frame.Start();
			}
			else
			{
				_sync.Stop();
				_frame.Stop();
			}
		};
	}

	private void Build()
	{
		try
		{
			_root.Children.Clear();
			_states.Clear();
			_fits.Clear();
			UserProfile profile = _app.UserProfiles.Load();
			ThemeProfile? active = _app.Session.Active;
			_colors = Metamorph.Core.Mascot.MascotColors.From(_app.Services.Settings.Current.Mascot, active?.Palette);
			_drift.ThemeId = active?.Id ?? "";
			_root.Children.Add(_drift);
			_root.Children.Add(MetaOnStage());
			_root.Children.Add(Poster(profile, active));
			_root.Children.Add(BarOnStage());
			_root.Children.Add(IslandOnStage());
			_root.Children.Add(DockOnStage(active));
			_root.Children.Add(Corner(profile));
			SyncStates();
			Frame();
		}
		catch (Exception ex)
		{
			Log.Error("Главный экран", ex);
		}
	}

	// Мета стоит на земле, следит за курсором. Клик зовёт её на рабочий стол или убирает.
	private UIElement MetaOnStage()
	{
		if (_meta.Parent is Border old)
		{
			old.Child = null;
		}
		Border spot = new Border { Child = _meta, Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Focusable = true };
		void Place()
		{
			// Масштаб от высоты сцены, ноги на линии земли.
			double k = Math.Clamp(_root.ActualHeight / 640.0, 0.8, 1.5);
			spot.LayoutTransform = new ScaleTransform(k, k);
			spot.Margin = new Thickness(Math.Max(0.0, _root.ActualWidth * 0.73 - 150.0 * k), Math.Max(0.0, _root.ActualHeight * 0.80 - 366.0 * k), 0.0, 0.0);
		}
		_fits.Add(Place);
		Place();
		Act(spot, "Мета-тян", null, () => _app.IsMascotVisible, () =>
		{
			_anim.Play(Metamorph.Core.Mascot.MascotClip.Wave, restart: true);
			_app.ToggleMascot();
		});
		_states.RemoveAt(_states.Count - 1);
		return spot;
	}

	private void Frame()
	{
		if (_colors == null)
		{
			return;
		}
		double now = _clock.Elapsed.TotalSeconds;
		double dt = Math.Clamp(now - _last, 0.0, 0.1);
		_last = now;
		if (_anim.Clip != 0 && _anim.ClipTime > 2.6)
		{
			_anim.Play(Metamorph.Core.Mascot.MascotClip.Idle);
		}
		Point at = System.Windows.Input.Mouse.GetPosition(_meta);
		_anim.LookX = Math.Clamp((at.X - 150.0) / 320.0, -1.0, 1.0);
		_anim.LookY = Math.Clamp((at.Y - 120.0) / 320.0, -1.0, 1.0);
		_meta.SetShadow(new Point(150.0, 366.0), 150.0, 1.0);
		_meta.SetItems(Metamorph.Core.Mascot.MascotRig.Render(_anim.Update(dt), _colors, Metamorph.Core.Mascot.Affine.Scale(1.8, 1.8).Then(Metamorph.Core.Mascot.Affine.Translate(150.0, 366.0))));
	}

	// Афиша: имя темы во всю левую половину, под ним действия.
	private UIElement Poster(UserProfile profile, ThemeProfile? active)
	{
		StackPanel box = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(36.0, 0.0, 0.0, 104.0) };
		Grid.SetColumn(box, 0);
		string hello = UserProfileStore.Greeting(profile.Name, DateTime.Now);
		box.Children.Add(Text(hello, 16.0));
		TextBlock name = Text(active?.Name ?? Loc.T("Исходный вид Windows"), 96.0);
		name.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
		name.TextWrapping = TextWrapping.NoWrap;
		Viewbox fit = new Viewbox { Child = name, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left, MaxHeight = 118.0, Margin = new Thickness(-4.0, 0.0, 0.0, 2.0) };
		box.Children.Add(fit);
		TextBlock about = Text(active == null ? Loc.T("Тема не применена — сейчас исходный вид Windows") : active.Description ?? "", 14.5);
		about.MaxWidth = 440.0;
		about.HorizontalAlignment = HorizontalAlignment.Left;
		about.Margin = new Thickness(0.0, 0.0, 0.0, 18.0);
		box.Children.Add(about);
		WrapPanel actions = new WrapPanel();
		actions.Children.Add(Ui.Button("Выбрать тему", () => _app.ShowMainSection("themes"), primary: true));
		actions.Children.Add(Ui.Button("Удиви меня", () => _app.RunHotkeyAction(HotkeyActions.SurpriseTheme)));
		actions.Children.Add(Ui.Button("Вернуть предыдущую", () => _ = _app.ApplyPreviousThemeAsync()));
		box.Children.Add(actions);
		void Fit()
		{
			box.Width = Math.Max(300.0, _root.ActualWidth * 0.52 - 36.0);
		}
		box.HorizontalAlignment = HorizontalAlignment.Left;
		_fits.Add(Fit);
		Fit();
		return box;
	}

	// Панель, остров и док лежат на сцене там же, где на рабочем столе. Клик включает и выключает настоящие.
	private UIElement BarOnStage()
	{
		DockPanel line = new DockPanel { LastChildFill = false, VerticalAlignment = VerticalAlignment.Center };
		StackPanel desks = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0.0, 0.0, 14.0, 0.0) };
		for (int i = 0; i < 4; i++)
		{
			desks.Children.Add(Dot(i == 0 ? "AccentBrush" : "SubTextBrush", i == 0 ? 24.0 : 9.0, 9.0));
		}
		line.Children.Add(desks);
		line.Children.Add(Text(Loc.T("Панель"), 13.0, bold: true));
		TextBlock key = Text(Keys(HotkeyActions.ToggleBar), 12.0);
		DockPanel.SetDock(key, System.Windows.Controls.Dock.Right);
		line.Children.Add(key);
		CutBorder bar = Thing(line, 11.0);
		bar.Margin = new Thickness(36.0, 4.0, 36.0, 0.0);
		bar.Padding = new Thickness(16.0, 0.0, 16.0, 0.0);
		bar.Height = 34.0;
		bar.VerticalAlignment = VerticalAlignment.Top;
		Act(bar, "Панель", HotkeyActions.ToggleBar, () => _app.Session.IsBarVisible, () => _app.RunHotkeyAction(HotkeyActions.ToggleBar));
		return bar;
	}

	private UIElement IslandOnStage()
	{
		StackPanel line = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		line.Children.Add(Dot("AccentBrush", 14.0, 14.0));
		TextBlock label = Text(Loc.T("Остров"), 13.0, bold: true);
		label.Foreground = Brushes.White;
		line.Children.Add(label);
		CutBorder island = Thing(line, 20.0);
		island.Background = Brushes.Black;
		island.Shape = CutShape.Slant;
		island.Height = 36.0;
		island.Padding = new Thickness(14.0, 0.0, 20.0, 0.0);
		island.Margin = new Thickness(0.0, 48.0, 0.0, 0.0);
		island.HorizontalAlignment = HorizontalAlignment.Center;
		island.VerticalAlignment = VerticalAlignment.Top;
		Act(island, "Остров", null, () => _app.Session.Active?.Island?.Enabled == true, () => _app.ShowMainSection("themes"));
		island.ToolTip = Loc.T("Остров настраивается в теме. Открыть список тем");
		return island;
	}

	private UIElement DockOnStage(ThemeProfile? active)
	{
		StackPanel line = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		Palette? p = active?.Palette;
		if (p != null)
		{
			foreach (string hex in new[] { p.Accent, p.Accent2, p.Green, p.Yellow, p.Red, p.Foreground })
			{
				line.Children.Add(new CutBorder { Width = 34.0, Height = 34.0, Cut = 8.0, Margin = new Thickness(0.0, 0.0, 8.0, 0.0), Background = BrushFactory.Solid(hex) });
			}
		}
		StackPanel texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6.0, 0.0, 4.0, 0.0) };
		texts.Children.Add(Text(Loc.T("Док"), 13.0, bold: true));
		texts.Children.Add(Text(Keys(HotkeyActions.ToggleDock), 11.5));
		line.Children.Add(texts);
		CutBorder dock = Thing(line, 16.0);
		dock.Height = 58.0;
		dock.Padding = new Thickness(12.0, 0.0, 12.0, 0.0);
		dock.Margin = new Thickness(0.0, 0.0, 0.0, 18.0);
		dock.HorizontalAlignment = HorizontalAlignment.Center;
		dock.VerticalAlignment = VerticalAlignment.Bottom;
		Act(dock, "Док", HotkeyActions.ToggleDock, () => _app.Session.IsDockVisible, () => _app.RunHotkeyAction(HotkeyActions.ToggleDock));
		return dock;
	}

	// Правый нижний угол: режимы и достижения.
	private UIElement Corner(UserProfile profile)
	{
		Grid box = new Grid { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(36.0, 0.0, 36.0, 24.0) };
		StackPanel stars = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
		stars.Children.Add(Text(Loc.F("Достижения: {0} из {1}", AchievementBook.Count(profile), AchievementBook.All.Count), 12.5));
		StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0.0, 7.0, 0.0, 0.0) };
		foreach (AchievementInfo a in AchievementBook.All.OrderByDescending(x => AchievementBook.Has(profile, x.Id)))
		{
			bool has = AchievementBook.Has(profile, a.Id);
			FrameworkElement dot = Dot(has ? "AccentBrush" : "CardHoverBrush", 15.0, 15.0);
			dot.ToolTip = Loc.T(a.Title) + ": " + Loc.T(a.Description) + (has ? "" : Loc.T(" — ещё не получено"));
			AutomationPropertiesHelper(dot, Loc.T(a.Title) + ": " + Loc.T(a.Description));
			dots.Children.Add(dot);
		}
		stars.Children.Add(dots);
		box.Children.Add(stars);
		StackPanel modes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
		void Mode(string glyph, string title, string action, Func<bool> state)
		{
			TextBlock icon = Text(glyph, 17.0);
			icon.FontFamily = new FontFamily("Segoe MDL2 Assets");
			icon.HorizontalAlignment = HorizontalAlignment.Center;
			icon.VerticalAlignment = VerticalAlignment.Center;
			CutBorder round = Thing(icon, 22.0);
			round.Shape = CutShape.Slant;
			round.Width = 44.0;
			round.Height = 44.0;
			round.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
			Act(round, title, action, state, () => _app.RunHotkeyAction(action));
			modes.Children.Add(round);
		}
		Mode("\uE769", "Пауза обоев", HotkeyActions.PauseWallpaper, () => _app.Session.IsWallpaperPaused);
		Mode("\uE708", "Не беспокоить", HotkeyActions.DoNotDisturb, () => Metamorph.App.Plus.DoNotDisturbService.Active);
		Mode("\uE74F", "Тишина", HotkeyActions.QuietMode, () => Metamorph.App.Plus.QuietModeService.Active);
		box.Children.Add(modes);
		return box;
	}

	private static CutBorder Thing(UIElement child, double soft)
	{
		CutBorder b = new CutBorder { Child = child, Cut = soft, Cursor = System.Windows.Input.Cursors.Hand, Focusable = true, FocusVisualStyle = null, BorderThickness = new Thickness(2.0), BorderBrush = Brushes.Transparent };
		b.SetResourceReference(Border.BackgroundProperty, "PanelBrush");
		return b;
	}

	private static FrameworkElement Dot(string brush, double w, double h)
	{
		CutBorder d = new CutBorder { Shape = CutShape.Slant, Width = w, Height = h, Margin = new Thickness(0.0, 0.0, 6.0, 0.0), VerticalAlignment = VerticalAlignment.Center };
		d.SetResourceReference(Border.BackgroundProperty, brush);
		return d;
	}

	private string Keys(string action) => _app.Services.Settings.Current.Hotkeys.TryGetValue(action, out string? k) ? k ?? "" : "";

	private void Act(FrameworkElement item, string title, string? action, Func<bool> state, Action flip)
	{
		string keys = action == null ? "" : Keys(action);
		item.ToolTip = Loc.T(title) + (keys.Length > 0 ? "  " + keys : "");
		AutomationPropertiesHelper(item, Loc.T(title));
		void Go()
		{
			flip();
			Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(SyncStates));
		}
		item.MouseLeftButtonUp += delegate
		{
			Go();
		};
		item.KeyDown += delegate(object _, System.Windows.Input.KeyEventArgs e)
		{
			if (e.Key == System.Windows.Input.Key.Space || e.Key == System.Windows.Input.Key.Enter)
			{
				Go();
				e.Handled = true;
			}
		};
		if (item is CutBorder b)
		{
			void Edge() => b.SetResourceReference(Border.BorderBrushProperty, b.IsKeyboardFocused ? "TextBrush" : b.IsMouseOver ? "AccentBrush" : "LineBrush");
			b.MouseEnter += delegate { Edge(); };
			b.MouseLeave += delegate { Edge(); };
			b.IsKeyboardFocusedChanged += delegate { Edge(); };
			Edge();
		}
		_states.Add((item, state));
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

	// Включённое на сцене плотное, выключенное остаётся тенью на своём месте.
	private void SyncStates()
	{
		foreach ((FrameworkElement item, Func<bool> state) in _states)
		{
			bool on = Safe(state);
			double to = on ? 1.0 : 0.42;
			if (item.Tag is not bool was || was != on)
			{
				item.Tag = on;
				item.Opacity = to;
				System.Windows.Automation.AutomationProperties.SetItemStatus(item, on ? "вкл" : "выкл");
			}
		}
	}

	private static void AutomationPropertiesHelper(UIElement e, string name)
	{
		System.Windows.Automation.AutomationProperties.SetName(e, name);
	}

	private static TextBlock Text(string text, double size, bool bold = false)
	{
		TextBlock t = new TextBlock { Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
		t.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		return t;
	}
}