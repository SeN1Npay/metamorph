using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Metamorph.App.Infrastructure;
using Metamorph.App.Reminders;
using Metamorph.Core.Localization;
using Metamorph.Core.Reminders;

namespace Metamorph.App.Plus;

// Пилюля фокуса под панелью: «🍅 Фокус · 18:23» с тонкой полоской прогресса, кнопки «дальше» и «стоп».
internal sealed class FocusPill : Window
{
	private readonly TextBlock _text = new TextBlock();
	private readonly Border _fill = new Border();
	private readonly Grid _track = new Grid();
	private readonly Border _card;

	static FocusPill()
	{
		Loc.AddEnglish(("Фокус", "Focus"), ("Дальше (фокус ⇄ перерыв)", "Next (focus ⇄ break)"), ("Остановить фокус", "Stop focus"),
			("Скрыть плашку (таймер продолжит работу)", "Hide the pill (the timer keeps running)"), ("Скрыть плашку", "Hide the pill"),
			("Фокус «Помодоро» — ПКМ: скрыть плашку; настройки во вкладке «✅ Задачи»", "Pomodoro focus — right-click to hide; settings in the «✅ Tasks» tab"),
			("☕ Перерыв · ", "☕ Break · "), ("🍅 Фокус · ", "🍅 Focus · "));
	}

	public FocusPill()
	{
		ReminderTheme.Apply(Resources);
		Title = Loc.T("Фокус");
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		ShowActivated = false;
		Topmost = true;
		SizeToContent = SizeToContent.WidthAndHeight;
		_text.Foreground = ReminderTheme.Fg;
		_text.FontSize = 13.0;
		_text.FontWeight = FontWeights.SemiBold;
		_text.VerticalAlignment = VerticalAlignment.Center;
		Typography.SetNumeralAlignment(_text, FontNumeralAlignment.Tabular);
		StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
		row.Children.Add(_text);
		row.Children.Add(Small("⏭", FocusService.Skip, "Дальше (фокус ⇄ перерыв)"));
		row.Children.Add(Small("—", Close, "Скрыть плашку (таймер продолжит работу)"));
		row.Children.Add(Small("✕", FocusService.Stop, "Остановить фокус"));
		_track.Height = 3.0;
		_track.Margin = new Thickness(2.0, 5.0, 2.0, 0.0);
		_track.Children.Add(new Border { CornerRadius = new CornerRadius(1.5), Background = ReminderTheme.Alpha(ReminderTheme.Muted, 0.35) });
		_fill.CornerRadius = new CornerRadius(1.5);
		_fill.Background = ReminderTheme.Accent;
		_fill.HorizontalAlignment = HorizontalAlignment.Left;
		_track.Children.Add(_fill);
		StackPanel stack = new StackPanel();
		stack.Children.Add(row);
		stack.Children.Add(_track);
		_card = new Border
		{
			Margin = new Thickness(4.0),
			CornerRadius = new CornerRadius(16.0),
			Background = ReminderTheme.Alpha(ReminderTheme.Surface, 0.94),
			BorderBrush = ReminderTheme.Alpha(ReminderTheme.Accent, 0.55),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(12.0, 5.0, 6.0, 7.0),
			Child = stack,
			Opacity = 0.0,
			RenderTransform = new TranslateTransform(0.0, -10.0),
			Cursor = Cursors.Hand,
			ToolTip = Loc.T("Фокус «Помодоро» — ПКМ: скрыть плашку; настройки во вкладке «✅ Задачи»")
		};
		ContextMenu menu = new ContextMenu();
		menu.Items.Add(MenuItemOf("Скрыть плашку", Close));
		menu.Items.Add(MenuItemOf("Дальше (фокус ⇄ перерыв)", FocusService.Skip));
		menu.Items.Add(new Separator());
		menu.Items.Add(MenuItemOf("Остановить фокус", FocusService.Stop));
		_card.ContextMenu = menu;
		Content = _card;
		SizeChanged += delegate
		{
			Place();
		};
		Loaded += delegate
		{
			Place();
			Motion.RiseIn(_card);
		};
	}

	private static Button Small(string text, Action click, string tip)
	{
		Button b = ReminderTheme.Btn(text, click, transparent: true, tip: tip);
		b.Padding = new Thickness(7.0, 1.0, 7.0, 1.0);
		b.Margin = new Thickness(6.0, 0.0, 0.0, 0.0);
		return b;
	}

	private static MenuItem MenuItemOf(string header, Action click)
	{
		MenuItem item = new MenuItem { Header = Loc.T(header) };
		item.Click += delegate
		{
			click();
		};
		return item;
	}

	private void Place()
	{
		Rect area = SystemParameters.WorkArea;
		Left = area.Left + (area.Width - ActualWidth) / 2.0 + 240.0;
		Top = ScreenBands.TopInset(includeIsland: false) + 6.0;
	}

	public void Update()
	{
		_text.Text = (FocusService.InBreak ? Loc.T("☕ Перерыв · ") : Loc.T("🍅 Фокус · ")) + FocusPlan.Clock(FocusService.Left);
		_fill.Background = FocusService.InBreak ? ReminderTheme.Alpha(ReminderTheme.Fg, 0.6) : ReminderTheme.Accent;
		_fill.Width = Math.Max(0.0, _track.ActualWidth * FocusService.Progress);
	}
}
