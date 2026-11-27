using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.App.Music;
using Metamorph.App.Reminders;
using Metamorph.App.Views;
using Metamorph.Core.Localization;
using Metamorph.Core.Reminders;

namespace Metamorph.App.Plus;

// Вкладка «✅ Задачи»: фокус-помодоро с музыкой, список дел (срок → напоминание) и цветные заметки-стикеры.
internal sealed class TasksPanel : Border
{
	private static readonly string[] NoteColors = { "#F9E2AF", "#A6E3A1", "#89B4FA", "#F5C2E7", "#CBA6F7" };

	private readonly TextBlock _clock = new TextBlock();
	private readonly TextBlock _state = new TextBlock();
	private readonly TextBlock _stats = new TextBlock();
	private readonly Border _fill = new Border();
	private readonly Grid _track = new Grid();
	private readonly Button _start;
	private readonly TextBox _input = new TextBox();
	private readonly TextBlock _hint = new TextBlock();
	private readonly StackPanel _tasks = new StackPanel();
	private readonly WrapPanel _notes = new WrapPanel();
	private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.0) };
	private readonly Random _rnd = new Random();
	private int _noteCount = -1;
	private bool _showDone;
	private static bool _locReady;

	// Английские подписи вкладки — регистрируются один раз при первом создании панели.
	private static void EnsureLoc()
	{
		if (_locReady)
		{
			return;
		}
		_locReady = true;
		Loc.AddEnglish(
			("▶  Начать фокус", "▶  Start focus"),
			("■  Остановить", "■  Stop"),
			("⏭  Дальше", "⏭  Next"),
			("Фокус ⇄ перерыв сразу", "Switch focus ⇄ break now"),
			("Фокус", "Focus"),
			("Перерыв", "Break"),
			("{0} мин", "{0} min"),
			("🎵  Включать музыку в фокусе («Моя волна» или текущая очередь)", "🎵  Play music during focus (\"My Wave\" or the current queue)"),
			("⏸  Ставить музыку на паузу в перерыве", "⏸  Pause music during breaks"),
			("Ctrl+Alt+P — включить/выключить из любой программы · «Мета, фокус на 45 минут»", "Ctrl+Alt+P — toggle from any app · \"Meta, focus for 45 minutes\""),
			("🍅  Фокус «Помодоро + музыка»", "🍅  Focus: Pomodoro + music"),
			("Готовы? Музыка включится сама 🎧", "Ready? Music will start by itself 🎧"),
			("☕ Перерыв — разомнись", "☕ Break — stretch a bit"),
			("🍅 Фокус — не отвлекайся", "🍅 Focus — stay on task"),
			("Сегодня: {0} 🍅 · всего в фокусе: {1} ч", "Today: {0} 🍅 · total focus: {1} h"),
			("✅  Задачи", "✅  Tasks"),
			("＋  Добавить", "＋  Add"),
			("→ «{0}» · срок {1} (напомню)", "→ \"{0}\" · due {1} (I'll remind you)"),
			("Можно со сроком: «сдать отчёт завтра в 10», «купить хлеб через час». Или скажите Мете: «добавь задачу …»", "You can add a due time: \"send the report tomorrow at 10\", \"buy bread in an hour\". Or tell Meta: \"add a task …\""),
			("Пока пусто — добавьте первую задачу ✨", "Nothing here yet — add your first task ✨"),
			("Выполнено ({0})", "Done ({0})"),
			("Очистить", "Clear"),
			("Удалить выполненные задачи ({0})? Это действие нельзя отменить.", "Delete completed tasks ({0})? This cannot be undone."),
			("⚠ просрочено · ", "⚠ overdue · "),
			("Важное — наверх", "Important — to the top"),
			("Удалить", "Delete"),
			("Удалить задачу «{0}»?", "Delete task \"{0}\"?"),
			("Новая заметка этого цвета", "New note in this color"),
			("📝  Заметки", "📝  Notes"),
			("＋  Новая заметка", "＋  New note"),
			("🎙  Голосом", "🎙  By voice"),
			("Голосовая заметка (Ctrl+Alt+N). Со сроком — станет задачей", "Voice note (Ctrl+Alt+N). With a due time it becomes a task"),
			("Или скажите Мете: «запиши код от домофона 1234»", "Or tell Meta: \"note the intercom code 1234\""),
			("Закрепить сверху", "Pin to top"),
			("Удалить заметку? Её текст будет потерян.", "Delete this note? Its text will be lost."));
	}

	public TasksPanel()
	{
		EnsureLoc();
		ReminderTheme.Apply(Resources);
		Background = Brushes.Transparent;
		TextElement.SetForeground(this, ReminderTheme.Fg);
		_start = ReminderTheme.Btn(Loc.T("▶  Начать фокус"), FocusService.Toggle, accent: true);
		Grid grid = new Grid { Margin = new Thickness(18.0, 14.0, 18.0, 14.0) };
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3.0, GridUnitType.Star) });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22.0) });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.0, GridUnitType.Star) });
		StackPanel left = new StackPanel();
		left.Children.Add(BuildFocus());
		left.Children.Add(BuildTasks());
		grid.Children.Add(left);
		UIElement right = BuildNotes();
		Grid.SetColumn(right, 2);
		grid.Children.Add(right);
		Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = grid };
		_timer.Tick += delegate
		{
			UpdateFocus();
		};
		Loaded += delegate
		{
			Productivity.Changed += OnChanged;
			FocusService.Changed += UpdateFocus;
			_timer.Start();
			OnChanged();
			UpdateFocus();
		};
		Unloaded += delegate
		{
			Productivity.Changed -= OnChanged;
			FocusService.Changed -= UpdateFocus;
			_timer.Stop();
		};
	}

	private static TextBlock Header(string text)
	{
		return new TextBlock { Text = Loc.T(text), FontSize = 17.0, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0.0, 0.0, 0.0, 2.0) };
	}

	private static UIElement Wave()
	{
		System.Windows.Shapes.Path wave = CoverShapes.Squiggle(46.0, ReminderTheme.Accent);
		wave.Margin = new Thickness(1.0, 0.0, 0.0, 10.0);
		return wave;
	}

	private static Border Card(UIElement child)
	{
		return new Border
		{
			CornerRadius = new CornerRadius(22.0),
			Background = ReminderTheme.Alpha(ReminderTheme.Surface, 0.75),
			BorderBrush = ReminderTheme.Alpha(ReminderTheme.Accent, 0.25),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(18.0, 14.0, 18.0, 16.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 16.0),
			Child = child
		};
	}

	// ---------- фокус ----------

	private UIElement BuildFocus()
	{
		ProductivityData data = Productivity.Data;
		StackPanel sp = new StackPanel();
		sp.Children.Add(Header("🍅  Фокус «Помодоро + музыка»"));
		sp.Children.Add(Wave());
		Grid top = new Grid();
		top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		_clock.FontSize = 46.0;
		_clock.FontWeight = FontWeights.Bold;
		Typography.SetNumeralAlignment(_clock, FontNumeralAlignment.Tabular);
		top.Children.Add(_clock);
		StackPanel info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18.0, 0.0, 0.0, 0.0) };
		_state.FontSize = 14.0;
		_state.FontWeight = FontWeights.SemiBold;
		_stats.Foreground = ReminderTheme.Muted;
		_stats.FontSize = 12.0;
		_stats.Margin = new Thickness(0.0, 3.0, 0.0, 0.0);
		info.Children.Add(_state);
		info.Children.Add(_stats);
		Grid.SetColumn(info, 1);
		top.Children.Add(info);
		sp.Children.Add(top);
		_track.Height = 6.0;
		_track.Margin = new Thickness(0.0, 8.0, 0.0, 12.0);
		_track.Children.Add(new Border { CornerRadius = new CornerRadius(3.0), Background = ReminderTheme.Alpha(ReminderTheme.Muted, 0.3) });
		_fill.CornerRadius = new CornerRadius(3.0);
		_fill.HorizontalAlignment = HorizontalAlignment.Left;
		_fill.Background = ReminderTheme.Accent;
		_track.Children.Add(_fill);
		sp.Children.Add(_track);
		WrapPanel buttons = new WrapPanel();
		_start.Padding = new Thickness(16.0, 8.0, 16.0, 8.0);
		_start.Margin = new Thickness(0.0, 0.0, 8.0, 8.0);
		buttons.Children.Add(_start);
		Button skip = ReminderTheme.Btn(Loc.T("⏭  Дальше"), FocusService.Skip, tip: Loc.T("Фокус ⇄ перерыв сразу"));
		skip.Padding = new Thickness(14.0, 8.0, 14.0, 8.0);
		skip.Margin = new Thickness(0.0, 0.0, 8.0, 8.0);
		buttons.Children.Add(skip);
		buttons.Children.Add(Pick("Фокус", new[] { 15, 25, 30, 45, 50, 60, 90 }, data.FocusMinutes, v => data.FocusMinutes = v));
		buttons.Children.Add(Pick("Перерыв", new[] { 3, 5, 10, 15 }, data.BreakMinutes, v => data.BreakMinutes = v));
		sp.Children.Add(buttons);
		sp.Children.Add(Check("🎵  Включать музыку в фокусе («Моя волна» или текущая очередь)", data.FocusMusic, v => data.FocusMusic = v));
		sp.Children.Add(Check("⏸  Ставить музыку на паузу в перерыве", data.FocusPauseMusicOnBreak, v => data.FocusPauseMusicOnBreak = v));
		sp.Children.Add(new TextBlock { Text = Loc.T("Ctrl+Alt+P — включить/выключить из любой программы · «Мета, фокус на 45 минут»"), Foreground = ReminderTheme.Muted, FontSize = 11.0, Margin = new Thickness(0.0, 6.0, 0.0, 0.0), TextWrapping = TextWrapping.Wrap });
		return Card(sp);
	}

	private static UIElement Pick(string label, int[] values, int current, Action<int> apply)
	{
		StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4.0, 0.0, 10.0, 8.0) };
		row.Children.Add(new TextBlock { Text = Loc.T(label) + ":", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0.0, 0.0, 6.0, 0.0) });
		ComboBox combo = new ComboBox { Width = 88.0 };
		foreach (int v in values)
		{
			combo.Items.Add(Loc.F("{0} мин", v));
		}
		combo.SelectedIndex = Math.Max(0, Array.IndexOf(values, current));
		combo.SelectionChanged += delegate
		{
			if (combo.SelectedIndex >= 0)
			{
				apply(values[combo.SelectedIndex]);
				Productivity.Save();
			}
		};
		row.Children.Add(combo);
		return row;
	}

	private static CheckBox Check(string text, bool value, Action<bool> apply)
	{
		CheckBox box = new CheckBox { Content = new TextBlock { Text = Loc.T(text), TextWrapping = TextWrapping.Wrap }, IsChecked = value, Foreground = ReminderTheme.Fg, Margin = new Thickness(0.0, 3.0, 0.0, 3.0) };
		box.Click += delegate
		{
			apply(box.IsChecked == true);
			Productivity.Save();
			UiSounds.Click();
		};
		return box;
	}

	private void UpdateFocus()
	{
		ProductivityData data = Productivity.Data;
		_clock.Text = FocusPlan.Clock(FocusService.Left);
		_state.Text = !FocusService.Running ? Loc.T("Готовы? Музыка включится сама 🎧") : (FocusService.InBreak ? Loc.T("☕ Перерыв — разомнись") : Loc.T("🍅 Фокус — не отвлекайся"));
		_stats.Text = Loc.F("Сегодня: {0} 🍅 · всего в фокусе: {1} ч", data.FocusDay.Date == DateTime.Today ? data.FocusSessionsToday : 0, Math.Round(data.FocusTotalMinutes / 60.0, 1));
		_start.Content = FocusService.Running ? Loc.T("■  Остановить") : Loc.T("▶  Начать фокус");
		_fill.Background = FocusService.InBreak ? ReminderTheme.Alpha(ReminderTheme.Fg, 0.55) : ReminderTheme.Accent;
		_fill.Width = Math.Max(0.0, _track.ActualWidth * FocusService.Progress);
	}

	// ---------- задачи ----------

	private UIElement BuildTasks()
	{
		StackPanel sp = new StackPanel();
		sp.Children.Add(Header("✅  Задачи"));
		sp.Children.Add(Wave());
		Grid input = new Grid();
		input.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		input.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		_input.Background = ReminderTheme.Alpha(ReminderTheme.Bg, 0.55);
		_input.Foreground = ReminderTheme.Fg;
		_input.CaretBrush = ReminderTheme.Accent;
		_input.BorderThickness = new Thickness(0.0);
		_input.Padding = new Thickness(12.0, 8.0, 12.0, 8.0);
		_input.FontSize = 14.0;
		_input.KeyDown += (_, e) =>
		{
			if (e.Key == Key.Return)
			{
				Add();
				e.Handled = true;
			}
		};
		_input.TextChanged += delegate
		{
			Hint();
		};
		input.Children.Add(_input);
		Button add = ReminderTheme.Btn(Loc.T("＋  Добавить"), Add, accent: true);
		add.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		add.Padding = new Thickness(14.0, 6.0, 14.0, 6.0);
		Grid.SetColumn(add, 1);
		input.Children.Add(add);
		sp.Children.Add(input);
		_hint.Foreground = ReminderTheme.Muted;
		_hint.FontSize = 11.5;
		_hint.Margin = new Thickness(2.0, 6.0, 0.0, 8.0);
		sp.Children.Add(_hint);
		Hint();
		sp.Children.Add(_tasks);
		return Card(sp);
	}

	private void Hint()
	{
		string text = _input.Text.Trim();
		if (text.Length > 0 && ReminderLogic.TryParseFree(text, DateTime.Now, out DateTime due, out string title) && title.Length > 0)
		{
			_hint.Foreground = ReminderTheme.Accent;
			_hint.Text = Loc.F("→ «{0}» · срок {1} (напомню)", title, ReminderLogic.Describe(due, DateTime.Now));
		}
		else
		{
			_hint.Foreground = ReminderTheme.Muted;
			_hint.Text = Loc.T("Можно со сроком: «сдать отчёт завтра в 10», «купить хлеб через час». Или скажите Мете: «добавь задачу …»");
		}
	}

	private void Add()
	{
		string text = _input.Text.Trim();
		if (text.Length == 0)
		{
			Motion.Shake(_input);
			return;
		}
		Productivity.AddTask(text);
		_input.Clear();
		UiSounds.Success();
	}

	private void OnChanged()
	{
		RebuildTasks();
		if (Productivity.Data.Notes.Count != _noteCount)
		{
			RebuildNotes();
		}
		UpdateFocus();
	}

	private void RebuildTasks()
	{
		_tasks.Children.Clear();
		List<TaskItem> all = Productivity.Data.Tasks;
		List<TaskItem> open = all.Where(t => !t.Done).OrderByDescending(t => t.Starred).ThenBy(t => t.Due ?? DateTime.MaxValue).ThenByDescending(t => t.CreatedAt).ToList();
		List<TaskItem> done = all.Where(t => t.Done).OrderByDescending(t => t.DoneAt).ToList();
		if (open.Count == 0)
		{
			_tasks.Children.Add(new TextBlock { Text = Loc.T("Пока пусто — добавьте первую задачу ✨"), Foreground = ReminderTheme.Muted, Margin = new Thickness(2.0, 4.0, 0.0, 6.0) });
		}
		foreach (TaskItem task in open)
		{
			_tasks.Children.Add(Row(task));
		}
		if (done.Count == 0)
		{
			return;
		}
		StackPanel footer = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0.0, 10.0, 0.0, 4.0) };
		footer.Children.Add(ReminderTheme.Btn((_showDone ? "▾ " : "▸ ") + Loc.F("Выполнено ({0})", done.Count), delegate
		{
			_showDone = !_showDone;
			RebuildTasks();
		}, transparent: true));
		int doneCount = done.Count;
		footer.Children.Add(ReminderTheme.Btn(Loc.T("Очистить"), delegate
		{
			if (Ui.Confirm(this, Loc.F("Удалить выполненные задачи ({0})? Это действие нельзя отменить.", doneCount)))
			{
				Productivity.ClearDone();
			}
		}, transparent: true));
		_tasks.Children.Add(footer);
		if (_showDone)
		{
			foreach (TaskItem task in done.Take(50))
			{
				_tasks.Children.Add(Row(task));
			}
		}
	}

	private UIElement Row(TaskItem task)
	{
		Grid g = new Grid { Margin = new Thickness(0.0, 2.0, 0.0, 2.0) };
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		CheckBox box = new CheckBox { IsChecked = task.Done, VerticalAlignment = VerticalAlignment.Center, Foreground = ReminderTheme.Fg };
		StackPanel text = new StackPanel();
		TextBlock title = new TextBlock { Text = task.Title, FontSize = 14.0, TextWrapping = TextWrapping.Wrap, Opacity = task.Done ? 0.5 : 1.0 };
		if (task.Done)
		{
			title.TextDecorations = TextDecorations.Strikethrough;
		}
		text.Children.Add(title);
		if (task.Due.HasValue && !task.Done)
		{
			bool late = task.Due.Value < DateTime.Now;
			text.Children.Add(new TextBlock { Text = (late ? Loc.T("⚠ просрочено · ") : "⏰ ") + task.Due.Value.ToString("d MMM, HH:mm"), FontSize = 11.0, Foreground = late ? Brushes.IndianRed : ReminderTheme.Muted });
		}
		box.Content = text;
		box.Click += delegate
		{
			if (box.IsChecked == true)
			{
				Motion.Pop(box, 1.06);
			}
			Productivity.Toggle(task);
		};
		g.Children.Add(box);
		StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		Button star = ReminderTheme.Btn(task.Starred ? "★" : "☆", () => Productivity.Star(task), transparent: true, tip: Loc.T("Важное — наверх"));
		star.Foreground = task.Starred ? ReminderTheme.Accent : ReminderTheme.Muted;
		star.MinWidth = 30.0;
		star.MinHeight = 30.0;
		actions.Children.Add(star);
		Button remove = ReminderTheme.Btn("✕", delegate
		{
			if (Ui.Confirm(this, Loc.F("Удалить задачу «{0}»?", task.Title)))
			{
				Productivity.Remove(task);
			}
		}, transparent: true, tip: Loc.T("Удалить"));
		remove.MinWidth = 30.0;
		remove.MinHeight = 30.0;
		actions.Children.Add(remove);
		Grid.SetColumn(actions, 1);
		g.Children.Add(actions);
		return new Border { CornerRadius = new CornerRadius(12.0), Padding = new Thickness(8.0, 4.0, 4.0, 4.0), Background = ReminderTheme.Alpha(ReminderTheme.Bg, task.Done ? 0.15 : 0.35), Margin = new Thickness(0.0, 0.0, 0.0, 4.0), Child = g };
	}

	// ---------- заметки ----------

	private UIElement BuildNotes()
	{
		StackPanel sp = new StackPanel();
		DockPanel head = new DockPanel();
		StackPanel colors = new StackPanel { Orientation = Orientation.Horizontal };
		foreach (string hex in NoteColors)
		{
			Color c = (Color)ColorConverter.ConvertFromString(hex);
			Border dot = new Border { Width = 20.0, Height = 20.0, CornerRadius = new CornerRadius(10.0), Background = new SolidColorBrush(c), Margin = new Thickness(4.0, 0.0, 0.0, 0.0), Cursor = Cursors.Hand, ToolTip = Loc.T("Новая заметка этого цвета"), Focusable = true };
			string color = hex;
			dot.MouseLeftButtonUp += delegate
			{
				NewNote(color);
			};
			dot.KeyDown += (_, e) =>
			{
				if (e.Key == Key.Return || e.Key == Key.Space)
				{
					NewNote(color);
					e.Handled = true;
				}
			};
			colors.Children.Add(dot);
		}
		DockPanel.SetDock(colors, System.Windows.Controls.Dock.Right);
		head.Children.Add(colors);
		head.Children.Add(Header("📝  Заметки"));
		sp.Children.Add(head);
		sp.Children.Add(Wave());
		Button add = ReminderTheme.Btn(Loc.T("＋  Новая заметка"), () => NewNote(NoteColors[_rnd.Next(NoteColors.Length)]), accent: true);
		add.HorizontalAlignment = HorizontalAlignment.Left;
		add.Padding = new Thickness(14.0, 6.0, 14.0, 6.0);
		add.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		Button voice = ReminderTheme.Btn(Loc.T("🎙  Голосом"), VoiceNote.Start, tip: Loc.T("Голосовая заметка (Ctrl+Alt+N). Со сроком — станет задачей"));
		voice.Padding = new Thickness(14.0, 6.0, 14.0, 6.0);
		StackPanel addRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0.0, 0.0, 0.0, 12.0) };
		addRow.Children.Add(add);
		addRow.Children.Add(voice);
		sp.Children.Add(addRow);
		sp.Children.Add(_notes);
		sp.Children.Add(new TextBlock { Text = Loc.T("Или скажите Мете: «запиши код от домофона 1234»"), Foreground = ReminderTheme.Muted, FontSize = 11.0, Margin = new Thickness(0.0, 6.0, 0.0, 0.0), TextWrapping = TextWrapping.Wrap });
		return sp;
	}

	private void NewNote(string color)
	{
		Productivity.AddNote("", color);
		UiSounds.Pop();
		if (_notes.Children.Count > 0 && _notes.Children[0] is FrameworkElement first && first.Tag is TextBox box)
		{
			Dispatcher.BeginInvoke(new Action(() => box.Focus()), DispatcherPriority.Input);
		}
	}

	private void RebuildNotes()
	{
		_noteCount = Productivity.Data.Notes.Count;
		_notes.Children.Clear();
		foreach (NoteItem note in Productivity.Data.Notes.OrderByDescending(n => n.Pinned))
		{
			_notes.Children.Add(Sticky(note));
		}
	}

	private FrameworkElement Sticky(NoteItem note)
	{
		Color c;
		try
		{
			c = (Color)ColorConverter.ConvertFromString(note.Color);
		}
		catch (FormatException)
		{
			c = Color.FromRgb(249, 226, 175);
		}
		SolidColorBrush ink = new SolidColorBrush(Color.FromRgb(30, 30, 46));
		TextBox box = new TextBox
		{
			Text = note.Text,
			AcceptsReturn = true,
			TextWrapping = TextWrapping.Wrap,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			Foreground = ink,
			CaretBrush = ink,
			FontSize = 13.5,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
		};
		box.LostFocus += delegate
		{
			Productivity.UpdateNote(note, box.Text);
		};
		DockPanel dock = new DockPanel();
		StackPanel tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
		Button pin = new Button { Content = note.Pinned ? "📌" : "📍", Background = Brushes.Transparent, BorderThickness = new Thickness(0.0), Foreground = ink, Padding = new Thickness(4.0, 0.0, 4.0, 0.0), MinWidth = 30.0, MinHeight = 30.0, ToolTip = Loc.T("Закрепить сверху") };
		pin.Click += delegate
		{
			Productivity.UpdateNote(note, box.Text);
			note.Pinned = !note.Pinned;
			Productivity.Save();
			RebuildNotes();
		};
		Button del = new Button { Content = "✕", Background = Brushes.Transparent, BorderThickness = new Thickness(0.0), Foreground = ink, Padding = new Thickness(4.0, 0.0, 4.0, 0.0), MinWidth = 30.0, MinHeight = 30.0, ToolTip = Loc.T("Удалить") };
		del.Click += delegate
		{
			// Пустую заметку удаляем сразу, заметку с текстом — только после подтверждения.
			if (box.Text.Trim().Length == 0 || Ui.Confirm(this, Loc.T("Удалить заметку? Её текст будет потерян.")))
			{
				Productivity.RemoveNote(note);
			}
		};
		tools.Children.Add(new TextBlock { Text = note.UpdatedAt.ToString("d MMM"), Foreground = new SolidColorBrush(Color.FromArgb(150, 30, 30, 46)), FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0.0, 0.0, 6.0, 0.0) });
		tools.Children.Add(pin);
		tools.Children.Add(del);
		DockPanel.SetDock(tools, System.Windows.Controls.Dock.Top);
		dock.Children.Add(tools);
		dock.Children.Add(box);
		double angle = (_rnd.NextDouble() - 0.5) * 3.0;
		RotateTransform rotate = new RotateTransform(angle);
		Border card = new Border
		{
			Width = 210.0,
			Height = 150.0,
			Margin = new Thickness(0.0, 0.0, 12.0, 12.0),
			Padding = new Thickness(12.0, 6.0, 8.0, 10.0),
			CornerRadius = new CornerRadius(18.0, 18.0, 18.0, 4.0),
			Background = new SolidColorBrush(Color.FromArgb(235, c.R, c.G, c.B)),
			Effect = new DropShadowEffect { BlurRadius = 12.0, ShadowDepth = 2.0, Opacity = 0.3, Color = Colors.Black },
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = rotate,
			Child = dock,
			Tag = box
		};
		card.MouseEnter += delegate
		{
			rotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0.0, new Duration(TimeSpan.FromMilliseconds(220.0))) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut } });
		};
		card.MouseLeave += delegate
		{
			rotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(angle, new Duration(TimeSpan.FromMilliseconds(320.0))));
		};
		return card;
	}
}
