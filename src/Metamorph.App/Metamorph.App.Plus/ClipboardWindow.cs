using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Metamorph.App.Infrastructure;
using Metamorph.App.Reminders;
using Metamorph.Core.Localization;
using Metamorph.Core.Native;

namespace Metamorph.App.Plus;

// Ctrl+Alt+V: плавающая панель истории буфера с поиском. Enter — вставить, ★ — закрепить, Esc — закрыть.
internal sealed class ClipboardWindow : Window
{
	private static ClipboardWindow? _instance;

	private readonly TextBox _search = new TextBox();
	private readonly ListBox _list = new ListBox();
	private readonly nint _target;
	private bool _closing;

	static ClipboardWindow()
	{
		Loc.AddEnglish(("История буфера", "Clipboard history"), ("📋  История буфера", "📋  Clipboard history"), ("Очистить", "Clear"),
			("Закреплённые останутся", "Pinned items are kept"), ("Закрыть (Esc)", "Close (Esc)"),
			("Enter — вставить · ↑↓ — выбор · Ctrl+P — закрепить · Del — удалить · Esc — закрыть", "Enter — paste · ↑↓ — select · Ctrl+P — pin · Del — delete · Esc — close"),
			("Пока пусто — скопируйте что-нибудь (Ctrl+C).", "Nothing yet — copy something (Ctrl+C)."),
			("История буфера выключена — включите во вкладке «Музыка» → Metamorph Плюс.", "Clipboard history is off — turn it on in the «Music» tab → Metamorph Plus."),
			("★ закреплено · ", "★ pinned · "), (" симв.", " chars"), ("Закрепить", "Pin"), ("Открепить", "Unpin"), ("Удалить запись", "Delete entry"));
	}

	public static void ShowSingle()
	{
		if (_instance != null)
		{
			_instance.Activate();
			return;
		}
		_instance = new ClipboardWindow(Win32.GetForegroundWindow());
		_instance.Closed += delegate
		{
			_instance = null;
		};
		_instance.Show();
		_instance.Activate();
	}

	private ClipboardWindow(nint target)
	{
		_target = target;
		ReminderTheme.Apply(Resources);
		Title = Loc.T("История буфера");
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		Topmost = true;
		Width = 580.0;
		Height = 540.0;
		Foreground = ReminderTheme.Fg;
		FontSize = 13.0;
		Rect area = SystemParameters.WorkArea;
		Height = Math.Min(Height, Math.Max(320.0, area.Height - 40.0));
		Left = area.Left + (area.Width - Width) / 2.0;
		Top = Math.Max(ScreenBands.TopInset(includeIsland: true) + 10.0, area.Top + (area.Height - Height) / 3.0);
		Content = Build();
		ClipboardHistory.Changed += Refresh;
		Closed += delegate
		{
			ClipboardHistory.Changed -= Refresh;
		};
		Deactivated += delegate
		{
			// С введённым поиском не теряем историю при случайном клике мимо — закрыть можно ✕ или Esc.
			if (_search.Text.Length == 0)
			{
				SoftClose();
			}
		};
		Loaded += delegate
		{
			Refresh();
			_search.Focus();
			UiSounds.Pop();
		};
		PreviewKeyDown += OnKey;
	}

	private UIElement Build()
	{
		DockPanel dock = new DockPanel();
		DockPanel head = new DockPanel { Margin = new Thickness(0.0, 0.0, 0.0, 10.0) };
		Button clear = ReminderTheme.Btn("Очистить", ClipboardHistory.ClearUnpinned, transparent: true, tip: "Закреплённые останутся");
		Button close = ReminderTheme.Btn("✕", SoftClose, transparent: true, tip: "Закрыть (Esc)");
		close.Margin = new Thickness(4.0, 0.0, 0.0, 0.0);
		DockPanel.SetDock(close, System.Windows.Controls.Dock.Right);
		head.Children.Add(close);
		DockPanel.SetDock(clear, System.Windows.Controls.Dock.Right);
		head.Children.Add(clear);
		head.Children.Add(new TextBlock { Text = Loc.T("📋  История буфера"), FontSize = 18.0, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
		DockPanel.SetDock(head, System.Windows.Controls.Dock.Top);
		dock.Children.Add(head);
		_search.Background = ReminderTheme.Alpha(ReminderTheme.Bg, 0.6);
		_search.Foreground = ReminderTheme.Fg;
		_search.CaretBrush = ReminderTheme.Fg;
		_search.BorderThickness = new Thickness(0.0);
		_search.Padding = new Thickness(12.0, 8.0, 12.0, 8.0);
		_search.FontSize = 14.0;
		_search.TextChanged += delegate
		{
			Refresh();
		};
		DockPanel.SetDock(_search, System.Windows.Controls.Dock.Top);
		dock.Children.Add(_search);
		TextBlock hint = new TextBlock { Text = Loc.T("Enter — вставить · ↑↓ — выбор · Ctrl+P — закрепить · Del — удалить · Esc — закрыть"), TextWrapping = TextWrapping.Wrap, Foreground = ReminderTheme.Muted, FontSize = 11.0, Margin = new Thickness(2.0, 8.0, 0.0, 0.0) };
		DockPanel.SetDock(hint, System.Windows.Controls.Dock.Bottom);
		dock.Children.Add(hint);
		_list.Background = Brushes.Transparent;
		_list.BorderThickness = new Thickness(0.0);
		_list.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		_list.HorizontalContentAlignment = HorizontalAlignment.Stretch;
		ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
		_list.MouseDoubleClick += delegate
		{
			PasteSelected();
		};
		dock.Children.Add(_list);
		Border card = new Border
		{
			Margin = new Thickness(14.0),
			CornerRadius = new CornerRadius(24.0),
			Background = ReminderTheme.Alpha(ReminderTheme.Surface, 0.97),
			BorderBrush = ReminderTheme.Alpha(ReminderTheme.Accent, 0.5),
			BorderThickness = new Thickness(1.2),
			Padding = new Thickness(16.0),
			Effect = new DropShadowEffect { BlurRadius = 22.0, ShadowDepth = 3.0, Opacity = 0.45, Color = Colors.Black },
			Child = dock,
			RenderTransformOrigin = new Point(0.5, 0.0),
			RenderTransform = new ScaleTransform(0.96, 0.96),
			Opacity = 0.0
		};
		Loaded += delegate
		{
			Motion.SpringIn(card);
		};
		return card;
	}

	private void Refresh()
	{
		string q = _search.Text.Trim();
		int selected = Math.Max(0, _list.SelectedIndex);
		_list.Items.Clear();
		foreach (ClipEntry entry in ClipboardHistory.Items.OrderByDescending(e => e.Pinned).Where(e => q.Length == 0 || e.Text.Contains(q, StringComparison.CurrentCultureIgnoreCase)))
		{
			_list.Items.Add(Row(entry));
		}
		if (_list.Items.Count == 0)
		{
			_list.Items.Add(new TextBlock { Text = ClipboardHistory.Enabled ? Loc.T("Пока пусто — скопируйте что-нибудь (Ctrl+C).") : Loc.T("История буфера выключена — включите во вкладке «Музыка» → Metamorph Плюс."), Foreground = ReminderTheme.Muted, Margin = new Thickness(6.0), TextWrapping = TextWrapping.Wrap });
			return;
		}
		_list.SelectedIndex = Math.Min(selected, _list.Items.Count - 1);
	}

	private UIElement Row(ClipEntry entry)
	{
		Grid g = new Grid { Tag = entry, Margin = new Thickness(0.0, 2.0, 0.0, 2.0) };
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		StackPanel text = new StackPanel();
		string preview = entry.Text.Replace("\r", "").Replace("\n", " ↵ ").Trim();
		text.Children.Add(new TextBlock { Text = preview.Length > 220 ? preview.Substring(0, 220) + "…" : preview, TextWrapping = TextWrapping.Wrap, MaxHeight = 40.0, TextTrimming = TextTrimming.CharacterEllipsis });
		text.Children.Add(new TextBlock { Text = (entry.Pinned ? Loc.T("★ закреплено · ") : "") + entry.At.ToString("HH:mm") + " · " + entry.Text.Length + Loc.T(" симв."), Foreground = entry.Pinned ? ReminderTheme.Accent : ReminderTheme.Muted, FontSize = 11.0, Margin = new Thickness(0.0, 2.0, 0.0, 0.0) });
		Grid.SetColumn(text, 0);
		g.Children.Add(text);
		StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		buttons.Children.Add(Small(entry.Pinned ? "★" : "☆", () => ClipboardHistory.TogglePin(entry), entry.Pinned ? "Открепить" : "Закрепить"));
		buttons.Children.Add(Small("🗑", () => ClipboardHistory.Remove(entry), "Удалить запись"));
		Grid.SetColumn(buttons, 1);
		g.Children.Add(buttons);
		return g;
	}

	private static Button Small(string text, Action click, string tip)
	{
		Button b = ReminderTheme.Btn(text, click, transparent: true, tip: tip);
		b.Padding = new Thickness(8.0, 3.0, 8.0, 3.0);
		return b;
	}

	private ClipEntry? Selected => (_list.SelectedItem as FrameworkElement)?.Tag as ClipEntry;

	private void OnKey(object sender, KeyEventArgs e)
	{
		switch (e.Key)
		{
		case Key.Escape:
			SoftClose();
			e.Handled = true;
			break;
		case Key.Return:
			PasteSelected();
			e.Handled = true;
			break;
		case Key.Down:
			_list.SelectedIndex = Math.Min(_list.Items.Count - 1, _list.SelectedIndex + 1);
			_list.ScrollIntoView(_list.SelectedItem);
			e.Handled = true;
			break;
		case Key.Up:
			_list.SelectedIndex = Math.Max(0, _list.SelectedIndex - 1);
			_list.ScrollIntoView(_list.SelectedItem);
			e.Handled = true;
			break;
		case Key.Delete:
			if (Selected is ClipEntry del && Keyboard.FocusedElement != _search)
			{
				ClipboardHistory.Remove(del);
				e.Handled = true;
			}
			break;
		case Key.P:
			if (Keyboard.Modifiers == ModifierKeys.Control && Selected is ClipEntry pin)
			{
				ClipboardHistory.TogglePin(pin);
				e.Handled = true;
			}
			break;
		}
	}

	private void PasteSelected()
	{
		if (Selected is not ClipEntry entry)
		{
			return;
		}
		_closing = true;
		Close();
		ClipboardHistory.PasteInto(entry, _target);
	}

	private void SoftClose()
	{
		if (_closing)
		{
			return;
		}
		_closing = true;
		Close();
	}
}
