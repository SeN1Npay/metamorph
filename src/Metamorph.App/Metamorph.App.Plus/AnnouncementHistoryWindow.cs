using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Metamorph.App.Reminders;
using Metamorph.Core.Localization;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// Ctrl+Alt+H: история СОБСТВЕННЫХ уведомлений Metamorph (как у Острова) в стиле dunst/mako — только то, что показывал
// сам Metamorph через SessionController.Announce(...). Никакого перехвата системных тостов Windows или других программ.
internal sealed class AnnouncementHistoryWindow : Window
{
	private static AnnouncementHistoryWindow? _instance;

	private readonly StackPanel _list = new StackPanel();

	static AnnouncementHistoryWindow()
	{
		Loc.AddEnglish(("История уведомлений", "Announcement history"), ("🔔  История уведомлений", "🔔  Announcement history"),
			("Закрыть (Esc)", "Close (Esc)"), ("Пока пусто — здесь появятся уведомления Metamorph.", "Nothing yet — Metamorph's own announcements will show up here."));
	}

	public static void ShowSingle()
	{
		if (_instance != null)
		{
			_instance.Activate();
			return;
		}
		_instance = new AnnouncementHistoryWindow();
		_instance.Closed += delegate
		{
			_instance = null;
		};
		_instance.Show();
		_instance.Activate();
	}

	private AnnouncementHistoryWindow()
	{
		ReminderTheme.Apply(Resources);
		Title = Loc.T("История уведомлений");
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		Topmost = true;
		Width = 420.0;
		Height = 520.0;
		Foreground = ReminderTheme.Fg;
		FontSize = 13.0;
		Rect area = SystemParameters.WorkArea;
		Height = Math.Min(Height, Math.Max(280.0, area.Height - 40.0));
		Left = area.Left + area.Width - Width - 24.0;
		Top = area.Top + (area.Height - Height) / 3.0;
		Content = Build();
		AnnouncementLog.Changed += Refresh;
		Closed += delegate
		{
			AnnouncementLog.Changed -= Refresh;
		};
		Loaded += delegate
		{
			Refresh();
		};
		PreviewKeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				Close();
				e.Handled = true;
			}
		};
	}

	private UIElement Build()
	{
		DockPanel dock = new DockPanel();
		DockPanel head = new DockPanel { Margin = new Thickness(0.0, 0.0, 0.0, 10.0) };
		Button close = ReminderTheme.Btn("✕", Close, transparent: true, tip: "Закрыть (Esc)");
		DockPanel.SetDock(close, System.Windows.Controls.Dock.Right);
		head.Children.Add(close);
		head.Children.Add(new TextBlock { Text = Loc.T("🔔  История уведомлений"), FontSize = 16.0, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
		DockPanel.SetDock(head, System.Windows.Controls.Dock.Top);
		dock.Children.Add(head);
		ScrollViewer scroll = new ScrollViewer { Content = _list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
		dock.Children.Add(scroll);
		Border card = new Border
		{
			Margin = new Thickness(14.0),
			CornerRadius = new CornerRadius(20.0),
			Background = ReminderTheme.Alpha(ReminderTheme.Surface, 0.97),
			BorderBrush = ReminderTheme.Alpha(ReminderTheme.Accent, 0.5),
			BorderThickness = new Thickness(1.2),
			Padding = new Thickness(16.0),
			Effect = new DropShadowEffect { BlurRadius = 20.0, ShadowDepth = 3.0, Opacity = 0.4, Color = Colors.Black },
			Child = dock
		};
		return card;
	}

	private void Refresh()
	{
		_list.Children.Clear();
		var items = AnnouncementLog.Snapshot();
		if (items.Count == 0)
		{
			_list.Children.Add(new TextBlock { Text = Loc.T("Пока пусто — здесь появятся уведомления Metamorph."), Foreground = ReminderTheme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4.0) });
			return;
		}
		foreach (var entry in items)
		{
			_list.Children.Add(Row(entry.When, entry.Glyph, entry.Label, entry.Value));
		}
	}

	private UIElement Row(DateTime when, string glyph, string label, string value)
	{
		Grid g = new Grid { Margin = new Thickness(0.0, 3.0, 0.0, 3.0) };
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		TextBlock glyphText = new TextBlock { Text = glyph, FontSize = 16.0, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0.0, 0.0, 8.0, 0.0) };
		g.Children.Add(glyphText);
		StackPanel body = new StackPanel();
		body.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
		if (value.Length > 0)
		{
			body.Children.Add(new TextBlock { Text = value, Foreground = ReminderTheme.Muted, FontSize = 12.0, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0.0, 1.0, 0.0, 0.0) });
		}
		Grid.SetColumn(body, 1);
		g.Children.Add(body);
		TextBlock time = new TextBlock { Text = when.ToString("HH:mm"), Foreground = ReminderTheme.Muted, FontSize = 11.0, VerticalAlignment = VerticalAlignment.Top };
		Grid.SetColumn(time, 2);
		g.Children.Add(time);
		return new Border { CornerRadius = new CornerRadius(10.0), Background = ReminderTheme.Alpha(ReminderTheme.Bg, 0.35), Padding = new Thickness(8.0, 6.0, 8.0, 6.0), Margin = new Thickness(0.0, 0.0, 0.0, 4.0), Child = g };
	}
}
