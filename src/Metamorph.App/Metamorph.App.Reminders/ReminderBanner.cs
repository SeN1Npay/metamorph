using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Reminders;

namespace Metamorph.App.Reminders;

// Баннер вверху по центру экрана: выезжает сверху, не крадёт фокус, висит до «Готово» или «Отложить».
// Несколько баннеров встают стопкой.
internal sealed class ReminderBanner : Window
{
	private const double BannerHeight = 140.0;

	private int _slot;

	private bool _closing;

	public Reminder Reminder { get; }

	private double TargetTop => Metamorph.App.Infrastructure.ScreenBands.TopInset(includeIsland: true) + 8.0 + _slot * (BannerHeight - 10.0);

	static ReminderBanner()
	{
		Loc.AddEnglish(("Напоминание", "Reminder"), ("Пропущенное напоминание · ", "Missed reminder · "), ("Напоминание · ", "Reminder · "),
			("✓  Готово", "✓  Done"), ("+5 мин", "+5 min"), ("+15 мин", "+15 min"), ("+1 час", "+1 hour"),
			("Отметить выполненным", "Mark as done"), ("Отложить на 5 минут", "Snooze for 5 minutes"), ("Отложить на 15 минут", "Snooze for 15 minutes"),
			("Отложить на 1 час", "Snooze for 1 hour"), ("Скрыть — напомнить через 15 мин (Esc)", "Hide — remind again in 15 min (Esc)"));
	}

	public ReminderBanner(Reminder reminder, DateTime when, bool missed, int slot)
	{
		Reminder = reminder;
		_slot = slot;
		ReminderTheme.Apply(Resources);
		Title = Loc.T("Напоминание");
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		ShowActivated = false;
		Topmost = true;
		Foreground = ReminderTheme.Fg;
		FontSize = 13.0;
		UseLayoutRounding = true;
		Width = 580.0;
		Height = BannerHeight;
		Rect area = SystemParameters.WorkArea;
		Left = area.Left + (area.Width - Width) / 2.0;
		Top = TargetTop - 40.0;
		Opacity = 0.0;
		Content = Build(when, missed);
		// Esc (когда баннер получил фокус кликом) — то же, что ✕: спрятать и напомнить позже, а не «выполнено».
		PreviewKeyDown += (_, e) =>
		{
			if (e.Key == System.Windows.Input.Key.Escape)
			{
				HideForLater();
				e.Handled = true;
			}
		};
		Loaded += delegate
		{
			Duration time = new Duration(TimeSpan.FromMilliseconds(380.0));
			BeginAnimation(TopProperty, new DoubleAnimation(TargetTop, time) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 } });
			BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, new Duration(TimeSpan.FromMilliseconds(260.0))));
		};
	}

	private UIElement Build(DateTime when, bool missed)
	{
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		Border icon = new CutBorder
		{
			Width = 76.0,
			Height = 50.0,
			Shape = CutShape.Slant,
			Cut = 18.0,
			Background = ReminderTheme.Alpha(ReminderTheme.Accent, 0.22),
			VerticalAlignment = VerticalAlignment.Top,
			Child = new TextBlock
			{
				Text = Reminder.Icon,
				FontSize = 26.0,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			}
		};
		Grid.SetColumn(icon, 0);
		grid.Children.Add(icon);
		StackPanel middle = new StackPanel { Margin = new Thickness(14.0, 0.0, 8.0, 0.0) };
		string repeat = ReminderLogic.RepeatLabel(Reminder.Repeat);
		middle.Children.Add(new TextBlock
		{
			Text = (missed ? Loc.T("Пропущенное напоминание · ") : Loc.T("Напоминание · ")) + when.ToString("HH:mm") + (repeat.Length > 0 ? " · " + repeat : ""),
			Foreground = missed ? ReminderTheme.Accent : ReminderTheme.Muted,
			FontSize = 12.0
		});
		middle.Children.Add(new TextBlock
		{
			Text = Reminder.Text,
			FontSize = 18.0,
			FontWeight = FontWeights.SemiBold,
			TextWrapping = TextWrapping.Wrap,
			TextTrimming = TextTrimming.CharacterEllipsis,
			MaxHeight = 50.0,
			Margin = new Thickness(0.0, 2.0, 0.0, 8.0)
		});
		StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal };
		buttons.Children.Add(Spaced(ReminderTheme.Btn("✓  Готово", () => ReminderService.Acknowledge(Reminder), accent: true, tip: "Отметить выполненным")));
		buttons.Children.Add(Spaced(ReminderTheme.Btn("+5 мин", () => ReminderService.Snooze(Reminder, TimeSpan.FromMinutes(5.0)), tip: "Отложить на 5 минут")));
		buttons.Children.Add(Spaced(ReminderTheme.Btn("+15 мин", () => ReminderService.Snooze(Reminder, TimeSpan.FromMinutes(15.0)), tip: "Отложить на 15 минут")));
		buttons.Children.Add(Spaced(ReminderTheme.Btn("+1 час", () => ReminderService.Snooze(Reminder, TimeSpan.FromHours(1.0)), tip: "Отложить на 1 час")));
		middle.Children.Add(buttons);
		Grid.SetColumn(middle, 1);
		grid.Children.Add(middle);
		Button close = ReminderTheme.Btn("✕", HideForLater, transparent: true, tip: "Скрыть — напомнить через 15 мин (Esc)");
		close.VerticalAlignment = VerticalAlignment.Top;
		close.Padding = new Thickness(8.0, 2.0, 8.0, 2.0);
		Grid.SetColumn(close, 2);
		grid.Children.Add(close);
		return new CutBorder
		{
			Margin = new Thickness(12.0, 6.0, 12.0, 14.0),
			Cut = 18.0,
			Background = ReminderTheme.Alpha(ReminderTheme.Surface, 0.97),
			BorderBrush = ReminderTheme.Alpha(ReminderTheme.Accent, 0.65),
			BorderThickness = new Thickness(1.5),
			Padding = new Thickness(16.0, 12.0, 12.0, 12.0),
			Effect = new DropShadowEffect { BlurRadius = 18.0, ShadowDepth = 3.0, Opacity = 0.45, Color = Colors.Black },
			Child = grid
		};
	}

	// ✕ / Esc: убрать баннер, не теряя напоминание — откладываем на 15 минут.
	private void HideForLater()
	{
		if (!_closing)
		{
			ReminderService.Snooze(Reminder, TimeSpan.FromMinutes(15.0));
		}
	}

	private static Button Spaced(Button b)
	{
		b.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		return b;
	}

	public void MoveTo(int slot)
	{
		if (_closing)
		{
			return;
		}
		_slot = slot;
		BeginAnimation(TopProperty, new DoubleAnimation(TargetTop, new Duration(TimeSpan.FromMilliseconds(260.0))) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
	}

	public void Dismiss()
	{
		if (_closing)
		{
			return;
		}
		_closing = true;
		Duration time = new Duration(TimeSpan.FromMilliseconds(220.0));
		DoubleAnimation fade = new DoubleAnimation(0.0, time);
		fade.Completed += delegate
		{
			Close();
		};
		BeginAnimation(TopProperty, new DoubleAnimation(Top - 24.0, time));
		BeginAnimation(OpacityProperty, fade);
	}
}
