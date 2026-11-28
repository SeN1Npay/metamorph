using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Metamorph.App.Views;
using Metamorph.Core.Localization;
using Metamorph.Core.Reminders;

namespace Metamorph.App.Reminders;

// Список и создание напоминаний. Используется и в отдельном окне, и во вкладке главного окна Metamorph.
// Оформление — общие ресурсы приложения (Metamorph.App.Views.Ui), как у остальных вкладок.
internal sealed class ReminderPanel : Border
{
	private static readonly string[] Icons = { "⏰", "💊", "📞", "💧", "🍳", "🏃", "📚", "💼", "🎮", "🎂", "🛒", "❤" };

	private readonly TextBox _input = new TextBox();
	private readonly TextBlock _preview = new TextBlock();
	private readonly ComboBox _repeat = new ComboBox();
	private readonly WrapPanel _icons = new WrapPanel();
	private readonly StackPanel _list = new StackPanel();
	private readonly DispatcherTimer _refresh = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20.0) };
	private string _icon = "⏰";

	private readonly bool _focus;
	private readonly CheckBox _alarm = new CheckBox { Content = Loc.T("🎵  Будильник: включить «Мою волну» и плавно прибавить громкость"), Margin = new Thickness(0.0, 0.0, 0.0, 10.0) };

	private static bool _strings;

	static ReminderPanel()
	{
		EnsureStrings();
	}

	internal static void EnsureStrings()
	{
		if (_strings)
		{
			return;
		}
		_strings = true;
		Loc.AddEnglish(("🎵  Будильник: включить «Мою волну» и плавно прибавить громкость", "🎵  Alarm: start «My Wave» and gently raise the volume"),
			("⏰  Напоминания", "⏰  Reminders"),
			("Срабатывают баннером вверху экрана, на острове и у Меты — даже если это окно закрыто. Пишите как удобно: «через 20 мин чай», «в 18:30 тренировка», «завтра в 9 позвонить врачу».", "They pop up as a banner at the top of the screen, on the island and with Meta — even if this window is closed. Write it any way you like: «in 20 min tea», «at 18:30 workout», «tomorrow at 9 call the doctor»."),
			("Добавить", "Add"), ("Напишите, что и когда напомнить, и нажмите Enter.", "Type what and when to remind you, then press Enter."),
			("Или выберите время кнопкой (текст возьмётся из поля):", "Or pick a time with a button (the text is taken from the field):"),
			("5 мин", "5 min"), ("15 мин", "15 min"), ("30 мин", "30 min"), ("1 час", "1 hour"), ("3 часа", "3 hours"),
			("Вечером в 20:00", "Tonight at 20:00"), ("Завтра в 9:00", "Tomorrow at 9:00"),
			("Один раз", "Once"), ("Каждый день", "Every day"), ("По будням", "Weekdays"), ("Каждую неделю", "Every week"), ("Повтор", "Repeat"),
			("Дополнительно", "Extra"), ("Параметры", "Options"),
			("Ближайшее в углу экрана", "Next one in the screen corner"), ("Звук", "Sound"), ("Мета-тян напоминает", "Meta-chan reminds"),
			("Telegram, если меня нет за ПК", "Telegram if I'm away from the PC"),
			("Справа сверху, под панелью", "Top right, under the bar"), ("Язычок у правого края", "Tab at the right edge"), ("Справа снизу, над доком", "Bottom right, above the dock"),
			("Только на острове", "Island only"), ("Не показывать", "Don't show"), ("Ближайшее:", "Next one:"), ("Предупредить на острове:", "Warn on the island:"),
			("нет", "no"), ("за 1 мин", "1 min before"), ("за 5 мин", "5 min before"), ("за 10 мин", "10 min before"), ("за 15 мин", "15 min before"), ("за 30 мин", "30 min before"),
			("Значок", "Icon"), ("Напоминание", "Reminder"),
			("Время не распознано — допишите «через 10 мин» / «в 18:00» или нажмите кнопку с временем.", "Time not recognized — add «in 10 min» / «at 18:00» or press a time button."),
			("✓ Готово: «", "✓ Done: «"), ("Сработали", "Fired"), ("Скоро", "Upcoming"), ("Пока пусто — добавьте первое напоминание выше.", "Nothing yet — add your first reminder above."),
			("Очистить", "Clear"), ("Выполнено", "Done"), ("выполнено ", "done "), ("сработало ", "fired "), (" · 🎵 будильник", " · 🎵 alarm"),
			("+5 мин", "+5 min"), ("+15 мин", "+15 min"), ("+1 час", "+1 hour"),
			("Отложить на 5 минут", "Snooze for 5 minutes"), ("Отложить на 15 минут", "Snooze for 15 minutes"), ("Отложить на 1 час", "Snooze for 1 hour"),
			("Удалить", "Delete"), ("Metamorph — Напоминания", "Metamorph — Reminders"),
			("Удалить выполненные напоминания ({0})? Это действие нельзя отменить.", "Delete completed reminders ({0})? This cannot be undone."));
	}

	public ReminderPanel(bool focusOnLoad)
	{
		_focus = focusOnLoad;
		ReminderService.Start();
		ReminderTheme.Load();
		Background = Ui.Res("PanelBrush");
		CornerRadius = new CornerRadius(14.0);
		Padding = new Thickness(20.0);
		Child = Build();
		_refresh.Tick += delegate
		{
			Rebuild();
		};
		Loaded += delegate
		{
			ReminderService.Changed -= Rebuild;
			ReminderService.Changed += Rebuild;
			Rebuild();
			_refresh.Start();
			if (_focus)
			{
				_input.Focus();
			}
		};
		Unloaded += delegate
		{
			_refresh.Stop();
			ReminderService.Changed -= Rebuild;
		};
	}

	private UIElement Build()
	{
		DockPanel root = new DockPanel();
		StackPanel top = new StackPanel();
		top.Children.Add(Ui.Header("⏰  Напоминания"));
		top.Children.Add(Ui.Hint("Срабатывают баннером вверху экрана, на острове и у Меты — даже если это окно закрыто. Пишите как удобно: «через 20 мин чай», «в 18:30 тренировка», «завтра в 9 позвонить врачу»."));
		DockPanel inputRow = new DockPanel { Margin = new Thickness(0.0, 10.0, 0.0, 4.0) };
		Button add = Ui.Button("Добавить", AddFromInput, primary: true);
		add.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		add.Padding = new Thickness(16.0, 8.0, 16.0, 8.0);
		DockPanel.SetDock(add, System.Windows.Controls.Dock.Right);
		inputRow.Children.Add(add);
		_input.Padding = new Thickness(12.0, 8.0, 12.0, 8.0);
		_input.FontSize = 14.0;
		_input.VerticalContentAlignment = VerticalAlignment.Center;
		_input.TextChanged += delegate
		{
			UpdatePreview();
		};
		_input.KeyDown += (_, e) =>
		{
			if (e.Key == Key.Return)
			{
				e.Handled = true;
				AddFromInput();
			}
		};
		inputRow.Children.Add(_input);
		top.Children.Add(inputRow);
		_preview.FontSize = 12.0;
		_preview.Foreground = Ui.Res("SubTextBrush");
		_preview.Margin = new Thickness(2.0, 0.0, 0.0, 8.0);
		_preview.Text = Loc.T("Напишите, что и когда напомнить, и нажмите Enter.");
		top.Children.Add(_preview);
		top.Children.Add(Muted("Или выберите время кнопкой (текст возьмётся из поля):", 0.0));
		WrapPanel quick = new WrapPanel { Margin = new Thickness(0.0, 4.0, 0.0, 6.0) };
		foreach ((string label, Func<DateTime> due) in new (string, Func<DateTime>)[]
		{
			("5 мин", () => DateTime.Now.AddMinutes(5.0)),
			("15 мин", () => DateTime.Now.AddMinutes(15.0)),
			("30 мин", () => DateTime.Now.AddMinutes(30.0)),
			("1 час", () => DateTime.Now.AddHours(1.0)),
			("3 часа", () => DateTime.Now.AddHours(3.0)),
			("Вечером в 20:00", () => NextAt(20)),
			("Завтра в 9:00", () => DateTime.Today.AddDays(1.0).AddHours(9.0))
		})
		{
			Func<DateTime> when = due;
			Button b = Ui.Button(label, () => AddQuick(when()));
			b.Margin = new Thickness(0.0, 0.0, 6.0, 6.0);
			quick.Children.Add(b);
		}
		top.Children.Add(quick);

		// Повтор, значок и будильник — реже нужны, прячем в сворачиваемый раздел, чтобы списку оставалось место.
		StackPanel more = new StackPanel();
		DockPanel options = new DockPanel { Margin = new Thickness(0.0, 0.0, 0.0, 10.0) };
		foreach (string item in new[] { "Один раз", "Каждый день", "По будням", "Каждую неделю" })
		{
			_repeat.Items.Add(Loc.T(item));
		}
		_repeat.SelectedIndex = 0;
		_repeat.Width = 170.0;
		_repeat.VerticalAlignment = VerticalAlignment.Center;
		_repeat.ToolTip = Loc.T("Повтор");
		DockPanel.SetDock(_repeat, System.Windows.Controls.Dock.Left);
		options.Children.Add(_repeat);
		_icons.Margin = new Thickness(12.0, 0.0, 0.0, 0.0);
		BuildIcons();
		options.Children.Add(_icons);
		more.Children.Add(options);
		more.Children.Add(_alarm);
		top.Children.Add(Ui.Section("Дополнительно", more, expanded: false));
		DockPanel.SetDock(top, System.Windows.Controls.Dock.Top);
		root.Children.Add(top);

		// Угол экрана, звук, Telegram, остров — настраиваются редко, тоже сворачиваем.
		WrapPanel settings = new WrapPanel();
		ReminderData data = ReminderService.Data;
		settings.Children.Add(Check("Ближайшее в углу экрана", data.ShowTicker, v => data.ShowTicker = v));
		settings.Children.Add(Check("Звук", data.Sound, v => data.Sound = v));
		settings.Children.Add(Check("Мета-тян напоминает", data.MetaSays, v => data.MetaSays = v));
		settings.Children.Add(Check("Telegram, если меня нет за ПК", data.Telegram, v => data.Telegram = v));
		string[] placeKeys = { "TopRight", "Side", "Bottom", "Island", "Hidden" };
		string[] placeLabels = { "Справа сверху, под панелью", "Язычок у правого края", "Справа снизу, над доком", "Только на острове", "Не показывать" };
		settings.Children.Add(Pick("Ближайшее:", placeLabels, Math.Max(0, Array.IndexOf(placeKeys, data.TickerPlace)), i => data.TickerPlace = placeKeys[i]));
		int[] warnValues = { 0, 1, 5, 10, 15, 30 };
		settings.Children.Add(Pick("Предупредить на острове:", new[] { "нет", "за 1 мин", "за 5 мин", "за 10 мин", "за 15 мин", "за 30 мин" }, Math.Max(0, Array.IndexOf(warnValues, data.WarnMinutes)), i => data.WarnMinutes = warnValues[i]));
		Expander settingsSection = Ui.Section("Параметры", settings, expanded: false);
		DockPanel.SetDock(settingsSection, System.Windows.Controls.Dock.Bottom);
		root.Children.Add(settingsSection);

		root.Children.Add(new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = _list
		});
		return root;
	}

	private static DateTime NextAt(int hour)
	{
		DateTime at = DateTime.Today.AddHours(hour);
		return at > DateTime.Now ? at : at.AddDays(1.0);
	}

	private void BuildIcons()
	{
		_icons.Children.Clear();
		foreach (string icon in Icons)
		{
			string value = icon;
			Button b = new Button
			{
				Content = value,
				Background = value == _icon ? Ui.Res("AccentBrush") : Brushes.Transparent,
				Padding = new Thickness(6.0, 3.0, 6.0, 3.0),
				Margin = new Thickness(0.0, 0.0, 2.0, 2.0),
				FontSize = 15.0,
				ToolTip = Loc.T("Значок")
			};
			b.Click += delegate
			{
				_icon = value;
				BuildIcons();
			};
			_icons.Children.Add(b);
		}
	}

	private ReminderRepeat SelectedRepeat => (ReminderRepeat)Math.Max(0, _repeat.SelectedIndex);

	private void UpdatePreview()
	{
		string input = _input.Text.Trim();
		if (input.Length == 0)
		{
			_preview.Foreground = Ui.Res("SubTextBrush");
			_preview.Text = Loc.T("Напишите, что и когда напомнить, и нажмите Enter.");
			return;
		}
		if (ReminderLogic.TryParse(input, DateTime.Now, out DateTime due, out string text))
		{
			_preview.Foreground = Ui.Res("AccentBrush");
			_preview.Text = "→ " + ReminderLogic.Describe(due, DateTime.Now) + " · «" + (text.Length > 0 ? text : Loc.T("Напоминание")) + "»";
		}
		else
		{
			_preview.Foreground = Ui.Res("SubTextBrush");
			_preview.Text = Loc.T("Время не распознано — допишите «через 10 мин» / «в 18:00» или нажмите кнопку с временем.");
		}
	}

	private void AddFromInput()
	{
		if (!ReminderLogic.TryParse(_input.Text, DateTime.Now, out DateTime due, out string text))
		{
			UpdatePreview();
			Metamorph.App.Infrastructure.Motion.Shake(_input);
			_input.Focus();
			return;
		}
		AddReminder(text, due);
	}

	private void AddQuick(DateTime due)
	{
		string input = _input.Text.Trim();
		string text = ReminderLogic.TryParse(input, DateTime.Now, out DateTime _, out string parsed) ? parsed : input;
		AddReminder(text, due);
	}

	private void AddReminder(string text, DateTime due)
	{
		Reminder r = ReminderService.Add(text, due, SelectedRepeat, _icon, _alarm.IsChecked == true ? "alarm" : "");
		_alarm.IsChecked = false;
		Metamorph.App.Infrastructure.UiSounds.Success();
		Metamorph.App.Infrastructure.Motion.Pop(_preview, 1.08);
		_input.Text = "";
		_preview.Foreground = Ui.Res("AccentBrush");
		_preview.Text = Loc.T("✓ Готово: «") + r.Text + "»" + " — " + ReminderLogic.Describe(r.DueAt, DateTime.Now);
		_input.Focus();
	}

	private void Rebuild()
	{
		_list.Children.Clear();
		DateTime now = DateTime.Now;
		IReadOnlyList<Reminder> fired = ReminderService.FiredItems;
		IReadOnlyList<Reminder> upcoming = ReminderService.Upcoming;
		IReadOnlyList<Reminder> done = ReminderService.Completed;
		if (fired.Count > 0)
		{
			_list.Children.Add(Header("Сработали"));
			foreach (Reminder r in fired)
			{
				_list.Children.Add(Row(r, now, "fired"));
			}
		}
		_list.Children.Add(Header("Скоро"));
		if (upcoming.Count == 0)
		{
			_list.Children.Add(Muted("Пока пусто — добавьте первое напоминание выше.", 2.0));
		}
		foreach (Reminder r in upcoming)
		{
			_list.Children.Add(Row(r, now, "upcoming"));
		}
		if (done.Count > 0)
		{
			DockPanel head = new DockPanel();
			int doneCount = done.Count;
			Button clear = Ui.Button("Очистить", delegate
			{
				if (Ui.Confirm(this, Loc.F("Удалить выполненные напоминания ({0})? Это действие нельзя отменить.", doneCount)))
				{
					ReminderService.ClearCompleted();
				}
			});
			clear.Margin = new Thickness(0.0, 14.0, 0.0, 4.0);
			DockPanel.SetDock(clear, System.Windows.Controls.Dock.Right);
			head.Children.Add(clear);
			head.Children.Add(Header("Выполнено"));
			_list.Children.Add(head);
			foreach (Reminder r in done)
			{
				_list.Children.Add(Row(r, now, "done"));
			}
		}
	}

	private UIElement Row(Reminder r, DateTime now, string kind)
	{
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		TextBlock icon = new TextBlock { Text = r.Icon, FontSize = 22.0, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0.0, 0.0, 12.0, 0.0) };
		Grid.SetColumn(icon, 0);
		grid.Children.Add(icon);
		StackPanel text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		TextBlock title = new TextBlock { Text = r.Text, FontSize = 14.0, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
		if (kind == "done")
		{
			title.TextDecorations = TextDecorations.Strikethrough;
			title.Opacity = 0.6;
		}
		text.Children.Add(title);
		string repeat = ReminderLogic.RepeatLabel(r.Repeat);
		string when = kind == "done" ? Loc.T("выполнено ") + (r.DoneAt ?? r.DueAt).ToString("d MMM, HH:mm") : (kind == "fired" ? Loc.T("сработало ") + r.DueAt.ToString("HH:mm") : ReminderLogic.Describe(r.DueAt, now));
		text.Children.Add(new TextBlock { Text = when + (r.Kind == "alarm" ? Loc.T(" · 🎵 будильник") : "") + (repeat.Length > 0 ? " · 🔁 " + repeat : ""), Foreground = kind == "fired" ? Ui.Res("AccentBrush") : Ui.Res("SubTextBrush"), FontSize = 12.0, Margin = new Thickness(0.0, 2.0, 0.0, 0.0) });
		Grid.SetColumn(text, 1);
		grid.Children.Add(text);
		StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		if (kind != "done")
		{
			buttons.Children.Add(Small("✓", () => ReminderService.Complete(r), "Выполнено"));
		}
		if (kind == "fired")
		{
			// Те же варианты отклады­вания, что и на баннере.
			buttons.Children.Add(Small("+5 мин", () => ReminderService.Snooze(r, TimeSpan.FromMinutes(5.0)), "Отложить на 5 минут"));
			buttons.Children.Add(Small("+15 мин", () => ReminderService.Snooze(r, TimeSpan.FromMinutes(15.0)), "Отложить на 15 минут"));
			buttons.Children.Add(Small("+1 час", () => ReminderService.Snooze(r, TimeSpan.FromHours(1.0)), "Отложить на 1 час"));
		}
		buttons.Children.Add(Small("🗑", () => ReminderService.Remove(r), "Удалить"));
		Grid.SetColumn(buttons, 2);
		grid.Children.Add(buttons);
		return new Border
		{
			CornerRadius = new CornerRadius(12.0),
			Background = Ui.Res("CardBrush"),
			Opacity = kind == "done" ? 0.55 : 1.0,
			BorderBrush = kind == "fired" ? Ui.Res("AccentBrush") : Brushes.Transparent,
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(14.0, 10.0, 10.0, 10.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0),
			Child = grid
		};
	}

	private static Button Small(string text, Action click, string tip)
	{
		Button b = new Button
		{
			Content = text,
			Padding = new Thickness(9.0, 4.0, 9.0, 4.0),
			Margin = new Thickness(2.0, 0.0, 0.0, 0.0),
			ToolTip = Loc.T(tip)
		};
		b.Click += delegate
		{
			click();
		};
		return b;
	}

	private static TextBlock Header(string text)
	{
		TextBlock header = Ui.Header(text);
		header.Margin = new Thickness(0.0, 14.0, 0.0, 8.0);
		return header;
	}

	private static TextBlock Muted(string text, double top)
	{
		return new TextBlock { Text = Loc.T(text), Foreground = Ui.Res("SubTextBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0.0, top, 0.0, 4.0), LineHeight = 19.0 };
	}

	private static UIElement Pick(string label, string[] items, int selected, Action<int> apply)
	{
		StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0.0, 4.0, 16.0, 4.0) };
		row.Children.Add(new TextBlock { Text = Loc.T(label), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0.0, 0.0, 8.0, 0.0) });
		ComboBox combo = new ComboBox { MinWidth = 200.0 };
		foreach (string item in items)
		{
			combo.Items.Add(Loc.T(item));
		}
		combo.SelectedIndex = selected;
		combo.SelectionChanged += delegate
		{
			if (combo.SelectedIndex >= 0)
			{
				apply(combo.SelectedIndex);
				ReminderService.SaveOptions();
			}
		};
		row.Children.Add(combo);
		return row;
	}

	private static CheckBox Check(string text, bool value, Action<bool> apply)
	{
		CheckBox box = new CheckBox { Content = Loc.T(text), IsChecked = value, Margin = new Thickness(0.0, 4.0, 16.0, 4.0) };
		box.Click += delegate
		{
			apply(box.IsChecked == true);
			ReminderService.SaveOptions();
		};
		return box;
	}

}

internal sealed class ReminderWindow : Window
{
	private static ReminderWindow? _instance;

	static ReminderWindow()
	{
		ReminderPanel.EnsureStrings();
	}

	public static void ShowSingle()
	{
		ReminderService.Start();
		if (_instance == null)
		{
			_instance = new ReminderWindow();
			_instance.Closed += delegate
			{
				_instance = null;
			};
		}
		_instance.Show();
		if (_instance.WindowState == WindowState.Minimized)
		{
			_instance.WindowState = WindowState.Normal;
		}
		_instance.Activate();
	}

	private ReminderWindow()
	{
		Title = Loc.T("Metamorph — Напоминания");
		Width = 620.0;
		Height = 760.0;
		MinWidth = 520.0;
		MinHeight = 520.0;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		Background = Ui.Res("BaseBrush");
		Foreground = Ui.Res("TextBrush");
		UseLayoutRounding = true;
		Content = new ReminderPanel(focusOnLoad: true);
		SourceInitialized += delegate
		{
			DarkTitleBar();
		};
		PreviewKeyDown += (_, e) =>
		{
			if (e.Key == Key.Escape)
			{
				Close();
			}
		};
	}

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

	private void DarkTitleBar()
	{
		if (!ReminderTheme.IsDark)
		{
			return;
		}
		try
		{
			IntPtr hwnd = new WindowInteropHelper(this).Handle;
			int on = 1;
			if (DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int)) != 0)
			{
				DwmSetWindowAttribute(hwnd, 19, ref on, sizeof(int));
			}
		}
		catch
		{
		}
	}
}
