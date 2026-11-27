using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Metamorph.App.Infrastructure;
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

	public ReminderTicker()
	{
		ReminderTheme.Apply(Resources);
		Title = "Ближайшее напоминание";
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
		content.Children.Add(_text);
		content.Children.Add(_short);
		_pill = new Border
		{
			Margin = new Thickness(4.0),
			CornerRadius = new CornerRadius(15.0),
			Background = ReminderTheme.Alpha(ReminderTheme.Surface, 0.93),
			BorderBrush = ReminderTheme.Alpha(ReminderTheme.Accent, 0.5),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(12.0, 5.0, 12.0, 6.0),
			Cursor = Cursors.Hand,
			ToolTip = "Напоминания — нажмите, чтобы открыть список",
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
		Content = _pill;
		SizeChanged += delegate
		{
			Place();
		};
	}

	private void ApplyLayout()
	{
		bool side = _place == "Side";
		bool compact = side && !_hover;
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
			return Math.Max(1, (int)Math.Ceiling(left.TotalMinutes)) + "м";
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
		if (hide)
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
