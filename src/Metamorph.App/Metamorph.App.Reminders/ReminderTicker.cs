using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Reminders;

namespace Metamorph.App.Reminders;

// Ближайшее напоминание на экране. Место выбирается в настройках:
// TopRight — под панелью Metamorph (не перекрывает её), Bottom — над доком,
// Side — тонкий язычок у правого края, раскрывается при наведении.
internal sealed class ReminderTicker : Window
{
	private readonly TextBlock _text = new TextBlock();
	private readonly TextBlock _short = new TextBlock();
	private readonly Border _pill;
	private string _place = "TopRight";
	private bool _hover;
	private bool _shown;
	private readonly Button _close;
	private string? _nextKey;

	// «Скрыть до следующего напоминания»: ключ напоминания (Id + время), для которого полоска спрятана.
	private static string? _dismissedKey;

	static ReminderTicker()
	{
		Loc.AddEnglish(("Ближайшее напоминание", "Next reminder"), ("Напоминания — нажмите, чтобы открыть список", "Reminders — click to open the list"),
			("Скрыть до следующего напоминания", "Hide until the next reminder"), ("Открыть список напоминаний", "Open reminder list"),
			("Не показывать полоску (вернуть: Напоминания → «Ближайшее в углу экрана»)", "Don't show this strip (restore: Reminders → «Next one in the screen corner»)"),
			("Напоминания — нажмите, чтобы открыть список · ПКМ — скрыть", "Reminders — click to open the list · right-click to hide"), ("м", "m"));
	}

	public ReminderTicker()
	{
		ReminderTheme.Apply(Resources);
		Title = Loc.T("Ближайшее напоминание");
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		ShowActivated = false;
		Topmost = true;
		SizeToContent = SizeToContent.WidthAndHeight;
		FontSize = 12.5;
		UseLayoutRounding = true;
		_text.Foreground = ReminderTheme.Fg;
		_text.TextTrimming = TextTrimming.CharacterEllipsis;
		_text.MaxWidth = 380.0;
		_short.Foreground = ReminderTheme.Fg;
		_short.TextAlignment = TextAlignment.Center;
		_short.FontWeight = FontWeights.SemiBold;
		System.Windows.Documents.Typography.SetNumeralAlignment(_text, FontNumeralAlignment.Tabular);
		System.Windows.Documents.Typography.SetNumeralAlignment(_short, FontNumeralAlignment.Tabular);
		Grid content = new Grid();
		content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		content.Children.Add(_text);
		content.Children.Add(_short);
		_close = ReminderTheme.Btn("✕", DismissCurrent, transparent: true, tip: "Скрыть до следующего напоминания");
		_close.Padding = new Thickness(6.0, 0.0, 6.0, 0.0);
		_close.Margin = new Thickness(6.0, -2.0, -6.0, -2.0);
		_close.FontSize = 11.0;
		_close.Visibility = Visibility.Hidden;
		Grid.SetColumn(_close, 1);
		content.Children.Add(_close);
		_pill = new Border
		{
			Margin = new Thickness(4.0),
			CornerRadius = new CornerRadius(15.0),
			Background = ReminderTheme.Alpha(ReminderTheme.Surface, 0.93),
			BorderBrush = ReminderTheme.Alpha(ReminderTheme.Accent, 0.5),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(12.0, 5.0, 12.0, 6.0),
			Cursor = Cursors.Hand,
			ToolTip = Loc.T("Напоминания — нажмите, чтобы открыть список · ПКМ — скрыть"),
			Child = content,
			Opacity = 0.0,
			RenderTransform = new TranslateTransform(0.0, -10.0)
		};
		_pill.MouseLeftButtonUp += delegate
		{
			UiSounds.Click();
			ReminderWindow.ShowSingle();
		};
		_pill.MouseEnter += delegate
		{
			_hover = true;
			ApplyLayout();
		};
		_pill.MouseLeave += delegate
		{
			_hover = false;
			ApplyLayout();
		};
		ContextMenu menu = new ContextMenu();
		menu.Items.Add(MenuItemOf("Открыть список напоминаний", ReminderWindow.ShowSingle));
		menu.Items.Add(new Separator());
		menu.Items.Add(MenuItemOf("Скрыть до следующего напоминания", DismissCurrent));
		menu.Items.Add(MenuItemOf("Не показывать полоску (вернуть: Напоминания → «Ближайшее в углу экрана»)", delegate
		{
			ReminderService.Data.ShowTicker = false;
			ReminderService.SaveOptions();
		}));
		_pill.ContextMenu = menu;
		Content = _pill;
		SizeChanged += delegate
		{
			Place();
		};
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

	private void DismissCurrent()
	{
		_dismissedKey = _nextKey;
		if (IsVisible)
		{
			Hide();
		}
	}

	private void ApplyLayout()
	{
		bool side = _place == "Side";
		bool compact = side && !_hover;
		_close.Visibility = compact ? Visibility.Collapsed : (_hover ? Visibility.Visible : Visibility.Hidden);
		_short.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
		_text.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
		_pill.CornerRadius = side ? new CornerRadius(16.0, 0.0, 0.0, 16.0) : new CornerRadius(15.0);
		_pill.Margin = side ? new Thickness(4.0, 4.0, 0.0, 4.0) : new Thickness(4.0);
		_pill.Padding = compact ? new Thickness(9.0, 8.0, 8.0, 8.0) : new Thickness(12.0, 5.0, 12.0, 6.0);
		_pill.BorderThickness = side ? new Thickness(1.0, 1.0, 0.0, 1.0) : new Thickness(1.0);
	}

	private void Place()
	{
		Rect area = SystemParameters.WorkArea;
		switch (_place)
		{
		case "Side":
			Left = area.Right - ActualWidth;
			Top = area.Top + area.Height * 0.36;
			break;
		case "Bottom":
			Left = area.Right - ActualWidth - 12.0;
			Top = ScreenBands.BottomInset() - ActualHeight - 8.0;
			break;
		default:
			Left = area.Right - ActualWidth - 12.0;
			Top = ScreenBands.TopInset(includeIsland: false) + 6.0;
			break;
		}
	}

	private static string Compact(DateTime due, DateTime now)
	{
		TimeSpan left = due - now;
		if (left.TotalMinutes < 60.0)
		{
			return Math.Max(1, (int)Math.Ceiling(left.TotalMinutes)) + Loc.T("м");
		}
		return due.Date == now.Date ? due.ToString("HH:mm") : due.ToString("d.MM");
	}

	public void Update(Reminder next, int count, bool hide, string place)
	{
		DateTime now = DateTime.Now;
		if (place != _place)
		{
			_place = place;
			ApplyLayout();
		}
		string text = next.Text.Length > 42 ? next.Text.Substring(0, 40) + "…" : next.Text;
		_text.Text = next.Icon + "  " + ReminderLogic.Describe(next.DueAt, now) + " · " + text + (count > 1 ? "   +" + (count - 1) : "");
		_short.Text = next.Icon + "\n" + Compact(next.DueAt, now);
		_nextKey = next.Id + "|" + next.DueAt.Ticks;
		if (_dismissedKey != null && _dismissedKey != _nextKey)
		{
			_dismissedKey = null;
		}
		if (hide || _dismissedKey != null)
		{
			if (IsVisible)
			{
				Hide();
			}
			return;
		}
		if (!IsVisible)
		{
			Show();
		}
		Place();
		if (!_shown)
		{
			_shown = true;
			Motion.RiseIn(_pill);
		}
	}
}
