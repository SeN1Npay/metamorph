using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.App.Music;
using Metamorph.App.Reminders;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;
using Metamorph.Core.Reminders;

namespace Metamorph.App.Plus;

// Карточка на рабочем столе (под окнами): сейчас играет + управление, ближайшие напоминания,
// задачи и фокус. Перетаскивается мышью, позиция запоминается.
internal sealed class DesktopCard : Window
{
	private static DesktopCard? _instance;

	private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.0) };
	private readonly Image _cover = new Image { Stretch = Stretch.UniformToFill };
	private readonly TextBlock _title = new TextBlock();
	private readonly TextBlock _artist = new TextBlock();
	private readonly TextBlock _play = new TextBlock();
	private readonly Border _fill = new Border();
	private readonly Grid _track = new Grid();
	private readonly StackPanel _agenda = new StackPanel();
	private string? _key;
	private bool _dragging;

	[DllImport("user32.dll")]
	private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

	static DesktopCard()
	{
		Loc.AddEnglish(("Metamorph — карточка", "Metamorph — card"), ("Открыть плеер", "Open player"), ("Предыдущий", "Previous"),
			("Играть/Пауза", "Play/Pause"), ("Следующий", "Next"), ("Ничего не играет", "Nothing playing"),
			("Нажмите на обложку, чтобы открыть плеер", "Click the cover to open the player"), ("☕ Перерыв ", "☕ Break "), ("🍅 Фокус ", "🍅 Focus "),
			("✨  На сегодня всё свободно", "✨  Nothing planned for today"), ("Скрыть карточку", "Hide card"), ("Сбросить позицию", "Reset position"),
			("Открыть Metamorph", "Open Metamorph"), ("Перетащите, чтобы переместить · ПКМ — меню", "Drag to move · right-click for menu"));
	}

	public static void Sync(bool on)
	{
		if (on && _instance == null)
		{
			_instance = new DesktopCard();
			_instance.Show();
		}
		else if (!on && _instance != null)
		{
			_instance.Close();
			_instance = null;
		}
	}

	private DesktopCard()
	{
		ReminderTheme.Apply(Resources);
		Title = Loc.T("Metamorph — карточка");
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		ShowActivated = false;
		Topmost = false;
		Width = 340.0;
		SizeToContent = SizeToContent.Height;
		Foreground = ReminderTheme.Fg;
		PlusSettings s = PlusService.Settings;
		Rect area = SystemParameters.WorkArea;
		Left = s.CardLeft ?? area.Right - Width - 40.0;
		Top = s.CardTop ?? area.Top + 140.0;
		Content = Build();
		_timer.Tick += delegate
		{
			Refresh();
			SendToBack();
		};
		Loaded += delegate
		{
			Refresh();
			SendToBack();
			_timer.Start();
		};
		Activated += delegate
		{
			SendToBack();
		};
		Closed += delegate
		{
			_timer.Stop();
		};
	}

	private void SendToBack()
	{
		if (_dragging)
		{
			return;
		}
		IntPtr hwnd = new WindowInteropHelper(this).Handle;
		if (hwnd != IntPtr.Zero)
		{
			SetWindowPos(hwnd, new IntPtr(1), 0, 0, 0, 0, 0x0001u | 0x0002u | 0x0010u);
		}
	}

	private UIElement Build()
	{
		StackPanel sp = new StackPanel();
		Grid now = new Grid();
		now.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		now.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		Border art = new Border
		{
			Width = 72.0,
			Height = 72.0,
			Background = ReminderTheme.Alpha(ReminderTheme.Bg, 0.6),
			Clip = CoverShapes.Get(CoverShape.Cookie, 72.0),
			Child = _cover,
			Cursor = Cursors.Hand,
			ToolTip = Loc.T("Открыть плеер")
		};
		art.MouseLeftButtonUp += delegate
		{
			MusicHub.Show();
		};
		now.Children.Add(art);
		StackPanel info = new StackPanel { Margin = new Thickness(14.0, 2.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Center };
		_title.FontSize = 15.0;
		_title.FontWeight = FontWeights.SemiBold;
		_title.TextTrimming = TextTrimming.CharacterEllipsis;
		_artist.Foreground = ReminderTheme.Muted;
		_artist.FontSize = 12.0;
		_artist.TextTrimming = TextTrimming.CharacterEllipsis;
		info.Children.Add(_title);
		info.Children.Add(_artist);
		_track.Height = 3.0;
		_track.Margin = new Thickness(0.0, 8.0, 0.0, 6.0);
		_track.Children.Add(new Border { CornerRadius = new CornerRadius(1.5), Background = ReminderTheme.Alpha(ReminderTheme.Muted, 0.35) });
		_fill.CornerRadius = new CornerRadius(1.5);
		_fill.HorizontalAlignment = HorizontalAlignment.Left;
		_fill.Background = ReminderTheme.Accent;
		_track.Children.Add(_fill);
		info.Children.Add(_track);
		StackPanel controls = new StackPanel { Orientation = Orientation.Horizontal };
		controls.Children.Add(Small("⏮", () => Music(p => p.PreviousAsync()), "Предыдущий"));
		_play.Text = "▶";
		Button play = Small("", delegate
		{
			if (MusicHub.IsStarted)
			{
				MusicHub.Player.TogglePlay();
			}
			else
			{
				MusicHub.Show();
			}
		}, "Играть/Пауза");
		play.Content = _play;
		controls.Children.Add(play);
		controls.Children.Add(Small("⏭", () => Music(p => p.NextAsync(userSkip: true)), "Следующий"));
		info.Children.Add(controls);
		Grid.SetColumn(info, 1);
		now.Children.Add(info);
		sp.Children.Add(now);
		System.Windows.Shapes.Path wave = CoverShapes.Squiggle(60.0, ReminderTheme.Accent);
		wave.Margin = new Thickness(0.0, 12.0, 0.0, 8.0);
		sp.Children.Add(wave);
		sp.Children.Add(_agenda);
		Border card = new Border
		{
			Margin = new Thickness(12.0),
			Padding = new Thickness(16.0, 14.0, 16.0, 14.0),
			CornerRadius = new CornerRadius(26.0),
			Background = ReminderTheme.Alpha(ReminderTheme.Surface, 0.82),
			BorderBrush = ReminderTheme.Alpha(ReminderTheme.Accent, 0.35),
			BorderThickness = new Thickness(1.0),
			Effect = new DropShadowEffect { BlurRadius = 18.0, ShadowDepth = 2.0, Opacity = 0.35, Color = Colors.Black },
			Child = sp,
			ToolTip = Loc.T("Перетащите, чтобы переместить · ПКМ — меню")
		};
		ContextMenu menu = new ContextMenu();
		menu.Items.Add(MenuItemOf("Открыть Metamorph", delegate
		{
			App.Current.ShowMainWindow();
		}));
		menu.Items.Add(MenuItemOf("Сбросить позицию", ResetPosition));
		menu.Items.Add(new Separator());
		menu.Items.Add(MenuItemOf("Скрыть карточку", delegate
		{
			PlusService.Settings.DesktopCard = false;
			PlusService.Save();
		}));
		card.ContextMenu = menu;
		card.MouseLeftButtonDown += (_, e) =>
		{
			if (e.OriginalSource is Image)
			{
				return;
			}
			try
			{
				_dragging = true;
				DragMove();
				PlusService.Settings.CardLeft = Left;
				PlusService.Settings.CardTop = Top;
				PlusService.Save();
			}
			catch (InvalidOperationException)
			{
			}
			finally
			{
				_dragging = false;
			}
		};
		return card;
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

	private void ResetPosition()
	{
		PlusService.Settings.CardLeft = null;
		PlusService.Settings.CardTop = null;
		PlusService.Save();
		Rect area = SystemParameters.WorkArea;
		Left = area.Right - Width - 40.0;
		Top = area.Top + 140.0;
	}

	private static Button Small(string text, Action click, string? tip = null)
	{
		Button b = ReminderTheme.Btn(text, click, transparent: true, tip: tip);
		b.Padding = new Thickness(10.0, 2.0, 10.0, 2.0);
		b.FontSize = 15.0;
		return b;
	}

	private static async void Music(Func<MusicPlayer, System.Threading.Tasks.Task> action)
	{
		try
		{
			if (MusicHub.IsStarted)
			{
				await action(MusicHub.Player);
			}
		}
		catch (Exception)
		{
		}
	}

	private void Refresh()
	{
		MusicTrack? track = MusicHub.IsStarted ? MusicHub.Player.Current : null;
		_title.Text = track?.FullTitle ?? Loc.T("Ничего не играет");
		// Имена — ссылки; их нажатие гасится, поэтому карточка не начинает перетаскиваться.
		ArtistLinks.Fill(_artist, track, track?.ArtistText ?? Loc.T("Нажмите на обложку, чтобы открыть плеер"), ReminderTheme.Accent);
		if ((track?.Key ?? "") != _key)
		{
			_key = track?.Key ?? "";
			_cover.Source = CoverCache.Get(track?.Cover(200), 144);
		}
		bool playing = MusicHub.IsStarted && MusicHub.Player.IsPlaying;
		_play.Text = playing ? "⏸" : "▶";
		double k = MusicHub.IsStarted && MusicHub.Player.Duration.TotalSeconds > 0.0 ? Math.Clamp(MusicHub.Player.Position.TotalSeconds / MusicHub.Player.Duration.TotalSeconds, 0.0, 1.0) : 0.0;
		_fill.Width = Math.Max(0.0, _track.ActualWidth * k);
		_agenda.Children.Clear();
		if (FocusService.Running)
		{
			_agenda.Children.Add(Line((FocusService.InBreak ? Loc.T("☕ Перерыв ") : Loc.T("🍅 Фокус ")) + FocusPlan.Clock(FocusService.Left), ReminderTheme.Accent));
		}
		foreach (Reminder r in ReminderService.Upcoming.Take(3))
		{
			_agenda.Children.Add(Line(r.Icon + "  " + ReminderLogic.Describe(r.DueAt, DateTime.Now) + " · " + r.Text, ReminderTheme.Fg));
		}
		int open = Productivity.Data.Tasks.Count(t => !t.Done);
		if (open > 0)
		{
			TaskItem first = Productivity.Data.Tasks.Where(t => !t.Done).OrderByDescending(t => t.Starred).First();
			_agenda.Children.Add(Line("✅  " + first.Title + (open > 1 ? "  +" + (open - 1) : ""), ReminderTheme.Muted));
		}
		if (_agenda.Children.Count == 0)
		{
			_agenda.Children.Add(Line(Loc.T("✨  На сегодня всё свободно"), ReminderTheme.Muted));
		}
	}

	private static TextBlock Line(string text, Brush brush)
	{
		return new TextBlock { Text = text, Foreground = brush, FontSize = 12.5, Margin = new Thickness(0.0, 2.0, 0.0, 2.0), TextTrimming = TextTrimming.CharacterEllipsis };
	}
}
