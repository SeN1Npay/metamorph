using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Metamorph.App.Views;
using Metamorph.Core.Dock;
using Metamorph.Core.Localization;
using Metamorph.Core.Models;
using Metamorph.Core.Native;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// Приветствие при первом запуске: имя, тема и где искать функции. Показывается один раз (UserProfile.WelcomeDone)
// и только пока в профиле нет имени. Поверх полноэкранного окна (в том числе развёрнутого браузера) не появляется:
// ждёт до получаса, потом откладывает до следующего запуска.
internal sealed class WelcomeWindow : Window
{
	private const int MaxWaits = 90;

	private static WelcomeWindow? _open;

	private static DispatcherTimer? _wait;

	private static bool _registered;

	private readonly App _app;

	private readonly TextBox _name;

	private readonly ComboBox _theme;

	private readonly List<ThemeProfile> _themes;

	private bool _finished;

	public static bool Needed()
	{
		try
		{
			return UserProfileStore.NeedsWelcome(App.Current.UserProfiles.Load());
		}
		catch (Exception ex)
		{
			Log.Warn("Приветствие: " + ex.Message);
			return false;
		}
	}

	public static void ShowWhenFree(App app)
	{
		if (_open != null || _wait != null || !Needed())
		{
			return;
		}
		if (!ForegroundIsFullscreen())
		{
			Open(app);
			return;
		}
		int waits = 0;
		_wait = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20.0) };
		_wait.Tick += delegate
		{
			if (_open != null || !Needed())
			{
				StopWaiting();
			}
			else if (ForegroundIsFullscreen())
			{
				if (++waits >= MaxWaits)
				{
					StopWaiting();
				}
			}
			else
			{
				StopWaiting();
				Open(app);
			}
		};
		_wait.Start();
	}

	private static void StopWaiting()
	{
		_wait?.Stop();
		_wait = null;
	}

	private static bool ForegroundIsFullscreen()
	{
		try
		{
			nint foreground = Win32.GetForegroundWindow();
			return foreground != IntPtr.Zero && WindowActions.IsFullscreen(foreground);
		}
		catch
		{
			return false;
		}
	}

	private static void Open(App app)
	{
		try
		{
			_open = new WelcomeWindow(app);
			_open.Closed += delegate
			{
				_open = null;
			};
			_open.Show();
			_open.Activate();
		}
		catch (Exception ex)
		{
			_open = null;
			Log.Error("Приветствие", ex);
		}
	}

	private WelcomeWindow(App app)
	{
		_app = app;
		RegisterEnglish();
		Title = Loc.T("Добро пожаловать в Metamorph");
		Width = 560.0;
		SizeToContent = SizeToContent.Height;
		ResizeMode = ResizeMode.NoResize;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		ShowInTaskbar = true;
		SetResourceReference(BackgroundProperty, "BaseBrush");
		SetResourceReference(ForegroundProperty, "TextBrush");
		_themes = LoadThemes(app);
		StackPanel root = new StackPanel { Margin = new Thickness(22.0, 18.0, 22.0, 18.0) };
		TextBlock title = new TextBlock { Text = Loc.T("Добро пожаловать в Metamorph"), FontSize = 24.0, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
		title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		root.Children.Add(title);
		root.Children.Add(Ui.Hint("Пара вопросов — и можно пользоваться. Всё это потом меняется в «Настройках»."));
		_name = Ui.TextBox("", 240.0);
		System.Windows.Automation.AutomationProperties.SetName(_name, Loc.T("Имя"));
		root.Children.Add(Ui.Row("Как к вам обращаться", _name));
		_theme = new ComboBox { Width = 240.0 };
		System.Windows.Automation.AutomationProperties.SetName(_theme, Loc.T("Тема"));
		_theme.Items.Add(Loc.T("Оставить как есть"));
		foreach (ThemeProfile t in _themes)
		{
			_theme.Items.Add(string.IsNullOrWhiteSpace(t.Name) ? t.Id : t.Name);
		}
		_theme.SelectedIndex = 0;
		root.Children.Add(Ui.Row("Тема", _theme));
		root.Children.Add(Ui.Header("Где что искать"));
		root.Children.Add(Ui.Hint("F1 — все горячие клавиши."));
		root.Children.Add(Ui.Hint("Alt+Space — лаунчер: приложения, команды Metamorph и поиск по разделам настроек."));
		root.Children.Add(Ui.Hint("Кнопка «?» на каждой вкладке — короткая справка по ней."));
		WrapPanel buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0.0, 16.0, 0.0, 0.0) };
		buttons.Children.Add(Ui.Button("Пропустить", Close));
		buttons.Children.Add(Ui.Button("Готово", Finish, primary: true));
		root.Children.Add(buttons);
		Content = root;
		PreviewKeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				e.Handled = true;
				Close();
			}
			else if (e.Key == Key.Return && !_theme.IsDropDownOpen)
			{
				e.Handled = true;
				Finish();
			}
		};
		Loaded += delegate
		{
			_name.Focus();
		};
		// Закрытие любым способом (крестик, Esc, «Пропустить») — тоже ответ: больше не показываем.
		Closed += delegate
		{
			MarkDone(null);
		};
	}

	private static List<ThemeProfile> LoadThemes(App app)
	{
		try
		{
			return app.Services.Profiles.LoadAll().OrderBy((ThemeProfile t) => t.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
		}
		catch (Exception ex)
		{
			Log.Warn("Приветствие: темы не загружены — " + ex.Message);
			return new List<ThemeProfile>();
		}
	}

	private void Finish()
	{
		if (_finished)
		{
			return;
		}
		int index = _theme.SelectedIndex;
		ThemeProfile? theme = (index > 0 && index <= _themes.Count) ? _themes[index - 1] : null;
		MarkDone(_name.Text.Trim());
		Close();
		if (theme != null)
		{
			_ = ApplyAsync(theme);
		}
		else
		{
			_app.CheckAchievements();
		}
	}

	private async Task ApplyAsync(ThemeProfile theme)
	{
		try
		{
			// ApplyThemeAsync сам записывает историю тем и проверяет достижения.
			await _app.ApplyThemeAsync(theme);
		}
		catch (Exception ex)
		{
			Log.Error("Приветствие: тема", ex);
		}
	}

	private void MarkDone(string? name)
	{
		if (_finished)
		{
			return;
		}
		_finished = true;
		try
		{
			UserProfile p = _app.UserProfiles.Load();
			if (!string.IsNullOrWhiteSpace(name))
			{
				p.Name = name;
			}
			p.WelcomeDone = true;
			_app.UserProfiles.Save(p);
		}
		catch (Exception ex)
		{
			Log.Warn("Приветствие: " + ex.Message);
		}
	}

	private static void RegisterEnglish()
	{
		if (_registered)
		{
			return;
		}
		_registered = true;
		Loc.AddEnglish(("Добро пожаловать в Metamorph", "Welcome to Metamorph"), ("Пара вопросов — и можно пользоваться. Всё это потом меняется в «Настройках».", "A couple of questions and you are ready. You can change all of this later in Settings."), ("Оставить как есть", "Keep as is"), ("Где что искать", "Where to find things"), ("F1 — все горячие клавиши.", "F1 shows all hotkeys."), ("Alt+Space — лаунчер: приложения, команды Metamorph и поиск по разделам настроек.", "Alt+Space opens the launcher: apps, Metamorph commands and search across settings sections."), ("Кнопка «?» на каждой вкладке — короткая справка по ней.", "The \"?\" button on every tab shows a short help for it."));
	}
}
