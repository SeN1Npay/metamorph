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
			WrapPanel themeActions = new WrapPanel { Margin = new Thickness(0.0, 8.0, 0.0, 0.0) };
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

	private static TextBlock Text(string text, double size, bool bold = false)
	{
		TextBlock t = new TextBlock { Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
		t.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		return t;
	}
}