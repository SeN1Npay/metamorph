using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Reminders;

namespace Metamorph.App.Reminders;

// Ctrl+Alt+R: быстрое напоминание строкой вверху экрана (как Spotlight): написал — Enter — готово.
internal sealed class QuickReminderWindow : Window
{
	private static QuickReminderWindow? _instance;

	private readonly TextBox _input = new TextBox();
	private readonly TextBlock _preview = new TextBlock();
	private readonly Border _card;
	private bool _closing;

	static QuickReminderWindow()
	{
		Loc.AddEnglish(("Быстрое напоминание", "Quick reminder"),
			("Например: «через 20 мин чай» · «в 18:30 тренировка» · «завтра в 9 врач»  —  Enter, Esc", "For example: «in 20 min tea» · «at 18:30 workout» · «tomorrow at 9 doctor»  —  Enter, Esc"),
			("Допишите время: «через 10 мин», «в 18:00», «завтра в 9»…", "Add a time: «in 10 min», «at 18:00», «tomorrow at 9»…"),
			("✓ Напомню ", "✓ I'll remind you "), ("Создать", "Create"), ("Напоминание", "Reminder"), ("Создать напоминание (Enter)", "Create reminder (Enter)"), ("Закрыть (Esc)", "Close (Esc)"));
	}

	public static void ShowSingle()
	{
		ReminderService.Start();
		if (_instance != null)
		{
			_instance.Activate();
			return;
		}
		_instance = new QuickReminderWindow();
		_instance.Closed += delegate
		{
			_instance = null;
		};
		_instance.Show();
		_instance.Activate();
	}

	private QuickReminderWindow()
	{
		ReminderTheme.Apply(Resources);
		Title = Loc.T("Быстрое напоминание");
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		Topmost = true;
		Width = 640.0;
		SizeToContent = SizeToContent.Height;
		Foreground = ReminderTheme.Fg;
		Rect area = SystemParameters.WorkArea;
		Left = area.Left + (area.Width - Width) / 2.0;
		Top = ScreenBands.TopInset(includeIsland: true) + 12.0;
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		TextBlock icon = new TextBlock { Text = "⏰", FontSize = 28.0, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0.0, 0.0, 14.0, 0.0) };
		grid.Children.Add(icon);
		StackPanel stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		_input.Background = Brushes.Transparent;
		_input.Foreground = ReminderTheme.Fg;
		_input.CaretBrush = ReminderTheme.Accent;
		_input.BorderThickness = new Thickness(0.0);
		_input.FontSize = 19.0;
		_input.Padding = new Thickness(0.0);
		_input.TextChanged += delegate
		{
			UpdatePreview();
		};
		stack.Children.Add(_input);
		_preview.Foreground = ReminderTheme.Muted;
		_preview.FontSize = 12.5;
		_preview.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
		_preview.TextWrapping = TextWrapping.Wrap;
		stack.Children.Add(_preview);
		Grid.SetColumn(stack, 1);
		grid.Children.Add(stack);
		StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12.0, 0.0, -6.0, 0.0) };
		Button create = ReminderTheme.Btn("Создать", Submit, accent: true, tip: "Создать напоминание (Enter)");
		create.Margin = new Thickness(0.0, 0.0, 4.0, 0.0);
		actions.Children.Add(create);
		Button close = ReminderTheme.Btn("✕", SoftClose, transparent: true, tip: "Закрыть (Esc)");
		close.Padding = new Thickness(8.0, 2.0, 8.0, 2.0);
		actions.Children.Add(close);
		Grid.SetColumn(actions, 2);
		grid.Children.Add(actions);
		_card = new Border
		{
			Margin = new Thickness(14.0),
			CornerRadius = new CornerRadius(26.0),
			Background = ReminderTheme.Alpha(ReminderTheme.Surface, 0.97),
			BorderBrush = ReminderTheme.Alpha(ReminderTheme.Accent, 0.6),
			BorderThickness = new Thickness(1.4),
			Padding = new Thickness(20.0, 14.0, 20.0, 14.0),
			Effect = new DropShadowEffect { BlurRadius = 24.0, ShadowDepth = 3.0, Opacity = 0.45, Color = Colors.Black },
			Child = grid,
			RenderTransformOrigin = new Point(0.5, 0.0),
			RenderTransform = new ScaleTransform(0.94, 0.94),
			Opacity = 0.0
		};
		Content = _card;
		UpdatePreview();
		Loaded += delegate
		{
			Motion.SpringIn(_card);
			UiSounds.Pop();
			_input.Focus();
			Keyboard.Focus(_input);
		};
		Deactivated += delegate
		{
			// Начатый текст не теряем при случайном клике мимо — закрыть можно ✕ или Esc.
			if (_input.Text.Trim().Length == 0)
			{
				SoftClose();
			}
		};
		PreviewKeyDown += (_, e) =>
		{
			if (e.Key == Key.Escape)
			{
				SoftClose();
				e.Handled = true;
			}
			else if (e.Key == Key.Return)
			{
				Submit();
				e.Handled = true;
			}
		};
	}

	private void UpdatePreview()
	{
		string input = _input.Text.Trim();
		if (input.Length == 0)
		{
			_preview.Foreground = ReminderTheme.Muted;
			_preview.Text = Loc.T("Например: «через 20 мин чай» · «в 18:30 тренировка» · «завтра в 9 врач»  —  Enter, Esc");
			return;
		}
		if (ReminderLogic.TryParse(input, DateTime.Now, out DateTime due, out string text))
		{
			_preview.Foreground = ReminderTheme.Accent;
			_preview.Text = "→ " + ReminderLogic.Describe(due, DateTime.Now) + " · «" + (text.Length > 0 ? text : Loc.T("Напоминание")) + "»";
		}
		else
		{
			_preview.Foreground = ReminderTheme.Muted;
			_preview.Text = Loc.T("Допишите время: «через 10 мин», «в 18:00», «завтра в 9»…");
		}
	}

	private void Submit()
	{
		if (_closing || !_input.IsEnabled)
		{
			return;
		}
		if (!ReminderLogic.TryParse(_input.Text, DateTime.Now, out DateTime due, out string text))
		{
			Motion.Shake(_card);
			UpdatePreview();
			return;
		}
		Reminder r = ReminderService.Add(text, due, ReminderRepeat.None, "⏰");
		UiSounds.Success();
		_preview.Foreground = ReminderTheme.Accent;
		_preview.Text = Loc.T("✓ Напомню ") + ReminderLogic.Describe(r.DueAt, DateTime.Now) + ": «" + r.Text + "»";
		_input.IsEnabled = false;
		Motion.Pop(_preview, 1.06);
		DispatcherTimer close = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800.0) };
		close.Tick += delegate
		{
			close.Stop();
			SoftClose();
		};
		close.Start();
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
