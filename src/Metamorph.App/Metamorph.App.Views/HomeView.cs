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

	private readonly StackPanel _root = new StackPanel { Margin = new Thickness(18.0, 14.0, 18.0, 14.0) };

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
		IsVisibleChanged += delegate
		{
			if (IsVisible)
			{
				Build();
			}
		};
	}

	private void Build()
	{
		try
		{
			_root.Children.Clear();
			UserProfile profile = _app.UserProfiles.Load();
			_root.Children.Add(Greeting(profile));

			ThemeProfile? active = _app.Session.Active;
			_root.Children.Add(Ui.Header("Сейчас"));
			StackPanel themeBox = new StackPanel();
			themeBox.Children.Add(Text(active != null ? Loc.F("Тема: {0}", active.Name) : Loc.T("Тема не применена — сейчас исходный вид Windows"), 15.0, bold: true));
			if (!string.IsNullOrWhiteSpace(active?.Description))
			{
				themeBox.Children.Add(Ui.Hint(active!.Description));
			}
			if (active != null)
			{
				themeBox.Children.Add(Preview(active));
			}			WrapPanel themeActions = new WrapPanel { Margin = new Thickness(0.0, 8.0, 0.0, 0.0) };
			themeActions.Children.Add(Ui.Button("Выбрать тему", () => _app.ShowMainSection("themes"), primary: true));
			themeActions.Children.Add(Ui.Button("Следующая", () => _app.RunHotkeyAction(HotkeyActions.NextTheme)));
			themeActions.Children.Add(Ui.Button("Удиви меня", () => _app.RunHotkeyAction(HotkeyActions.SurpriseTheme)));
			themeActions.Children.Add(Ui.Button("Вернуть предыдущую", () => _ = _app.ApplyPreviousThemeAsync()));
			themeActions.Children.Add(Ui.Button("Вернуть исходный вид Windows", delegate
			{
				if (Ui.Confirm(this, Loc.T("Вернуть цвета, обои и панель задач к состоянию до первого применения темы Metamorph?")))
				{
					_ = _app.RestoreOriginalAsync();
				}
			}));
			themeBox.Children.Add(themeActions);
			_root.Children.Add(Ui.Card(themeBox));

			_root.Children.Add(Ui.Header("Достижения"));
			_root.Children.Add(AchievementsCard(profile));

			_root.Children.Add(Ui.Header("Быстро"));
			WrapPanel quick = new WrapPanel();
			quick.Children.Add(Ui.Button("Не беспокоить", () => _app.RunHotkeyAction(HotkeyActions.DoNotDisturb)));
			quick.Children.Add(Ui.Button("Тишина", () => _app.RunHotkeyAction(HotkeyActions.QuietMode)));
			quick.Children.Add(Ui.Button("Панель", () => _app.RunHotkeyAction(HotkeyActions.ToggleBar)));
			quick.Children.Add(Ui.Button("Док", () => _app.RunHotkeyAction(HotkeyActions.ToggleDock)));
			quick.Children.Add(Ui.Button("Мета-тян", _app.ToggleMascot));
			quick.Children.Add(Ui.Button("Пауза обоев", () => _app.RunHotkeyAction(HotkeyActions.PauseWallpaper)));
			quick.Children.Add(Ui.Button("Музыка", () => _app.RunHotkeyAction(HotkeyActions.MusicPlayPause)));
			quick.Children.Add(Ui.Button("Все горячие клавиши (F1)", () => Metamorph.App.Plus.HotkeysSheet.ShowWindow(_app)));
			_root.Children.Add(Ui.Card(quick));
			_root.Children.Add(Ui.Hint("Alt+Space — лаунчер: поиск приложений, команд Metamorph и разделов настроек."));
		}
		catch (Exception ex)
		{
			Log.Error("Главный экран", ex);
		}
	}

	private UIElement Greeting(UserProfile profile)
	{
		Border avatar = new Border { Width = 54.0, Height = 54.0, CornerRadius = new CornerRadius(27.0), Margin = new Thickness(0.0, 0.0, 14.0, 0.0) };
		avatar.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
		avatar.Child = new TextBlock
		{
			Text = UserProfileStore.Initials(profile.Name.Length > 0 ? profile.Name : "M"),
			FontSize = 22.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brushes.White,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		StackPanel texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		texts.Children.Add(Text(UserProfileStore.Greeting(profile.Name, DateTime.Now), 22.0, bold: true));
		if (profile.Name.Length == 0)
		{
			Button set = Ui.Button("Как к вам обращаться?", () => _app.ShowMainSection("settings"));
			set.HorizontalAlignment = HorizontalAlignment.Left;
			set.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
			texts.Children.Add(set);
		}
		else
		{
			texts.Children.Add(Ui.Hint(Loc.T("Metamorph ") + App.VersionText));
		}
		DockPanel row = new DockPanel { Margin = new Thickness(0.0, 0.0, 0.0, 10.0) };
		row.Children.Add(avatar);
		row.Children.Add(texts);
		return row;
	}

	/// <summary>
	/// Векторное превью рабочего стола в цветах темы: обои (или фон палитры), панель сверху, остров, окно и док.
	/// Рисуется из палитры и настроек темы, без скриншотов.
	/// </summary>
	private UIElement Preview(ThemeProfile theme)
	{
		const double W = 320.0, H = 180.0;
		Palette p = theme.Palette ?? new Palette();
		Color bg = Metamorph.App.Infrastructure.ThemeWindowColors.Parse(p.Background, Color.FromRgb(30, 30, 46));
		Color surface = Metamorph.App.Infrastructure.ThemeWindowColors.Parse(p.Surface, Color.FromRgb(49, 50, 68));
		Color fg = Metamorph.App.Infrastructure.ThemeWindowColors.Parse(p.Foreground, Colors.Gainsboro);
		Color accent = Metamorph.App.Infrastructure.ThemeWindowColors.Parse(p.Accent, Colors.MediumPurple);
		Color accent2 = Metamorph.App.Infrastructure.ThemeWindowColors.Parse(p.Accent2, Colors.SteelBlue);
		Canvas c = new Canvas { Width = W, Height = H, ClipToBounds = true, Background = new SolidColorBrush(bg) };
		try
		{
			string? wp = _app.Services.Profiles.ResolveWallpaperPath(theme);
			if (wp != null && System.IO.File.Exists(wp) && System.Text.RegularExpressions.Regex.IsMatch(wp, @"\.(jpe?g|png|bmp)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
			{
				System.Windows.Media.Imaging.BitmapImage img = new System.Windows.Media.Imaging.BitmapImage();
				img.BeginInit();
				img.UriSource = new Uri(wp);
				img.DecodePixelWidth = 480;
				img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
				img.EndInit();
				img.Freeze();
				c.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill };
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Превью: обои — " + ex.Message);
		}
		Add(c, new Border { Width = W, Height = 11.0, Background = new SolidColorBrush(Color.FromArgb(230, surface.R, surface.G, surface.B)) }, 0.0, 0.0);
		Add(c, new Border { Width = 18.0, Height = 5.0, CornerRadius = new CornerRadius(2.5), Background = new SolidColorBrush(accent) }, 6.0, 3.0);
		Add(c, new Border { Width = 34.0, Height = 5.0, CornerRadius = new CornerRadius(2.5), Background = new SolidColorBrush(fg) { Opacity = 0.7 } }, W - 42.0, 3.0);
		Add(c, new Border { Width = 70.0, Height = 14.0, CornerRadius = new CornerRadius(7.0), Background = Brushes.Black }, (W - 70.0) / 2.0, 14.0);
		Border window = new Border { Width = 150.0, Height = 86.0, CornerRadius = new CornerRadius(6.0), Background = new SolidColorBrush(Color.FromArgb(235, bg.R, bg.G, bg.B)), BorderBrush = new SolidColorBrush(accent), BorderThickness = new Thickness(1.0) };
		StackPanel lines = new StackPanel { Margin = new Thickness(10.0, 10.0, 10.0, 0.0) };
		foreach (double w in new[] { 90.0, 120.0, 70.0, 100.0 })
		{
			lines.Children.Add(new Border { Width = w, Height = 5.0, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(2.5), Margin = new Thickness(0.0, 0.0, 0.0, 8.0), Background = new SolidColorBrush(fg) { Opacity = 0.55 } });
		}
		window.Child = lines;
		Add(c, window, 40.0, 40.0);
		StackPanel dock = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8.0, 5.0, 8.0, 5.0) };
		Color[] icons = { accent, accent2, fg, accent, accent2 };
		foreach (Color ic in icons)
		{
			dock.Children.Add(new Border { Width = 14.0, Height = 14.0, CornerRadius = new CornerRadius(4.0), Margin = new Thickness(3.0, 0.0, 3.0, 0.0), Background = new SolidColorBrush(ic) });
		}
		Border dockBox = new Border { CornerRadius = new CornerRadius(9.0), Background = new SolidColorBrush(Color.FromArgb(215, surface.R, surface.G, surface.B)), Child = dock };
		dockBox.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		Add(c, dockBox, (W - dockBox.DesiredSize.Width) / 2.0, H - dockBox.DesiredSize.Height - 6.0);
		return new Border { Child = c, CornerRadius = new CornerRadius(8.0), Margin = new Thickness(0.0, 8.0, 0.0, 4.0), HorizontalAlignment = HorizontalAlignment.Left, ClipToBounds = true, ToolTip = Loc.T("Превью темы: панель, остров, окно и док в её цветах") };
	}

	/// <summary>Карточка достижений: счётчик и «фишки» — полученные в цвете акцента, остальные приглушены.</summary>
	private static UIElement AchievementsCard(UserProfile profile)
	{
		StackPanel box = new StackPanel();
		box.Children.Add(Text(Loc.F("Достижения: {0} из {1}", AchievementBook.Count(profile), AchievementBook.All.Count), 15.0, bold: true));
		WrapPanel chips = new WrapPanel { Margin = new Thickness(0.0, 8.0, 0.0, 0.0) };
		foreach (AchievementInfo a in AchievementBook.All)
		{
			bool has = AchievementBook.Has(profile, a.Id);
			Border chip = new Border
			{
				CornerRadius = new CornerRadius(11.0),
				Padding = new Thickness(10.0, 4.0, 10.0, 4.0),
				Margin = new Thickness(0.0, 0.0, 6.0, 6.0),
				Opacity = has ? 1.0 : 0.5,
				ToolTip = Loc.T(a.Description) + (has ? "" : Loc.T(" — ещё не получено"))
			};
			chip.SetResourceReference(Border.BackgroundProperty, has ? "AccentBrush" : "PanelBrush");
			TextBlock t = new TextBlock { Text = Loc.T(a.Title), FontSize = 12.0 };
			if (has)
			{
				t.Foreground = Brushes.White;
			}
			else
			{
				t.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
			}
			chip.Child = t;
			AutomationPropertiesHelper(chip, Loc.T(a.Title) + ": " + Loc.T(a.Description));
			chips.Children.Add(chip);
		}
		box.Children.Add(chips);
		return Ui.Card(box);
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