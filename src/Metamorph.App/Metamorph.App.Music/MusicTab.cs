using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Metamorph.App.Infrastructure;
using Metamorph.App.Reminders;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Music;

// Вкладка «🎵 Музыка» в главном окне: только музыка — что играет, управление, мини-плеер, полный экран
// и «Недавно играло». Напоминания, игры, буфер, рабочий стол и настройки «Metamorph Плюс» живут в своих разделах.
internal sealed class MusicTab : Border
{
	private readonly App _app;
	private readonly Image _cover = new Image { Stretch = Stretch.UniformToFill };
	private readonly TextBlock _title = new TextBlock();
	private readonly TextBlock _artist = new TextBlock();
	private readonly TextBlock _next = new TextBlock();
	private readonly StackPanel _recent = new StackPanel();
	private readonly Button _play;
	private MusicPlayer? _player;
	private static bool _registered;

	// openReminders больше не нужен (плитки напоминаний во вкладке нет), параметр оставлен ради совместимости.
	public MusicTab(App app, Action openReminders)
	{
		_app = app;
		RegisterEnglish();
		ReminderTheme.Load();
		Padding = new Thickness(22.0, 16.0, 22.0, 16.0);
		TextElement.SetForeground(this, ReminderTheme.Fg);
		_play = Round("\uE768", () => _player?.TogglePlay(), 54.0, Loc.T("Пауза / продолжить"));
		Child = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = Build()
		};
		Loaded += delegate
		{
			Attach();
		};
		Unloaded += delegate
		{
			Detach();
		};
	}

	private UIElement Build()
	{
		StackPanel sp = new StackPanel { Margin = new Thickness(0.0, 0.0, 14.0, 12.0) };
		sp.Children.Add(Muted(Loc.T("Что играет сейчас и быстрый доступ к плееру Яндекс Музыки и музыке с компьютера. Настройки плеера — в самом плеере (⚙)."), 4.0));
		Grid card = new Grid();
		card.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		card.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		card.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		Grid coverGrid = new Grid();
		coverGrid.Children.Add(new TextBlock { Text = "♪", FontSize = 44.0, Foreground = ReminderTheme.Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
		coverGrid.Children.Add(_cover);
		Border cover = new Border
		{
			Width = 190.0,
			Height = 190.0,
			Background = ReminderTheme.Surface,
			Clip = CoverShapes.Get(CoverShape.Cookie, 190.0),
			Child = coverGrid,
			Cursor = Cursors.Hand,
			ToolTip = Loc.T("Открыть плеер")
		};
		cover.MouseLeftButtonUp += delegate
		{
			MusicHub.Show();
		};
		Grid.SetColumn(cover, 0);
		card.Children.Add(cover);
		StackPanel middle = new StackPanel { Margin = new Thickness(20.0, 0.0, 16.0, 0.0), VerticalAlignment = VerticalAlignment.Center };
		_title.FontSize = 30.0;
		_title.FontFamily = Surfaces.Display;
		_title.TextTrimming = TextTrimming.CharacterEllipsis;
		_artist.FontSize = 14.0;
		_artist.Opacity = 0.85;
		_artist.TextTrimming = TextTrimming.CharacterEllipsis;
		_next.Opacity = 0.7;
		_next.FontSize = 12.0;
		_next.TextTrimming = TextTrimming.CharacterEllipsis;
		_next.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
		middle.Children.Add(_title);
		middle.Children.Add(_artist);
		middle.Children.Add(_next);
		StackPanel controls = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-4.0, 10.0, 0.0, 0.0) };
		controls.Children.Add(Round("\uE892", () => Run(() => _player?.PreviousAsync() ?? Task.CompletedTask), 42.0, Loc.T("Предыдущий трек")));
		controls.Children.Add(_play);
		controls.Children.Add(Round("\uE893", () => Run(() => _player?.NextAsync(userSkip: true) ?? Task.CompletedTask), 42.0, Loc.T("Следующий трек")));
		middle.Children.Add(controls);
		Grid.SetColumn(middle, 1);
		card.Children.Add(middle);
		StackPanel actions = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		actions.Children.Add(ActionButton("🎵  " + Loc.T("Открыть плеер"), MusicHub.Show, accent: true));
		actions.Children.Add(ActionButton("🌊  " + Loc.T("Моя волна"), StartWave));
		actions.Children.Add(ActionButton("⧉  " + Loc.T("Мини-плеер"), MusicHub.ToggleMini));
		actions.Children.Add(ActionButton("⛶  " + Loc.T("На весь экран"), () => NowPlayingWindow.Toggle(idle: false)));
		Grid.SetColumn(actions, 2);
		card.Children.Add(actions);
		// Та же сцена, что в плеере: обложка над холмами, Мета танцует рядом.
		card.Margin = new Thickness(24.0, 20.0, 20.0, 24.0);
		MusicStage land = new MusicStage(ReminderTheme.Accent, ReminderTheme.Accent) { Ground = 226.0 };
		StageMeta meta = new StageMeta(() => _player?.IsPlaying == true) { Width = 190.0, Height = 226.0, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0.0, 0.0, 218.0, 0.0) };
		Grid stage = new Grid { Height = 236.0, Margin = new Thickness(0.0, 14.0, 0.0, 16.0) };
		stage.SizeChanged += delegate
		{
			stage.Clip = new RectangleGeometry(new Rect(0.0, 0.0, stage.ActualWidth, stage.ActualHeight), 24.0, 24.0);
		};
		stage.Children.Add(land);
		stage.Children.Add(meta);
		stage.Children.Add(card);
		sp.Children.Add(stage);
		sp.Children.Add(Muted(Loc.T("Клавиши: Ctrl+Alt+Пробел — пауза, Ctrl+Alt+←/→ — треки, Ctrl+Alt+M — мини-плеер, Ctrl+Alt+F — весь экран."), 0.0));
		sp.Children.Add(new TextBlock { Text = Loc.T("Недавно играло"), FontSize = 19.0, FontFamily = Surfaces.Display, Margin = new Thickness(0.0, 18.0, 0.0, 12.0) });
		sp.Children.Add(_recent);
		return sp;
	}

	private void Attach()
	{
		try
		{
			_player = MusicHub.Player;
			_player.TrackChanged -= Update;
			_player.StateChanged -= Update;
			_player.TrackChanged += Update;
			_player.StateChanged += Update;
		}
		catch (Exception ex)
		{
			Log.Error("Вкладка «Музыка»", ex);
		}
		Update();
		RefreshRecent();
	}

	private void Detach()
	{
		if (_player != null)
		{
			_player.TrackChanged -= Update;
			_player.StateChanged -= Update;
		}
	}

	private void Update()
	{
		MusicTrack? t = _player?.Current;
		_title.Text = t?.FullTitle ?? Loc.T("Ничего не играет");
		ArtistLinks.Fill(_artist, t, t?.ArtistText ?? (_player?.Yandex == null ? Loc.T("Откройте плеер и войдите в Яндекс Музыку") : Loc.T("Запустите «Мою волну» или выберите трек")), ReminderTheme.Accent);
		_cover.Source = CoverCache.Get(t?.Cover(200), 248);
		_play.Content = new TextBlock { Text = _player != null && _player.IsPlaying ? "\uE769" : "\uE768", FontFamily = new FontFamily("Segoe MDL2 Assets") };
		string next = "";
		if (_player != null)
		{
			foreach (int index in _player.Queue.UpcomingIndices(2).Skip(1))
			{
				MusicTrack n = _player.Queue.Items[index];
				next = Loc.T("Дальше: ") + n.ArtistText + " — " + n.FullTitle;
			}
		}
		_next.Text = next;
	}

	private void RefreshRecent()
	{
		_recent.Children.Clear();
		if (_player == null)
		{
			return;
		}
		List<MusicTrack> list = _player.Stats.History.Take(8).Select(r => r.ToTrack()).ToList();
		if (list.Count == 0)
		{
			_recent.Children.Add(Muted(Loc.T("Пока пусто — включите что-нибудь в плеере."), 0.0));
			return;
		}
		WrapPanel wrap = new WrapPanel();
		for (int i = 0; i < list.Count; i++)
		{
			int index = i;
			MusicTrack t = list[i];
			DockPanel row = new DockPanel { Width = 300.0, Margin = new Thickness(0.0, 0.0, 12.0, 10.0), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = Loc.T("Играть") };
			Border c = new Border
			{
				Width = 46.0,
				Height = 46.0,
				Background = ReminderTheme.Surface,
				Clip = CoverShapes.Get(CoverShape.Squircle, 46.0),
				Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
				Child = new Image { Source = CoverCache.Get(t.Cover(100), 92), Stretch = Stretch.UniformToFill }
			};
			DockPanel.SetDock(c, System.Windows.Controls.Dock.Left);
			row.Children.Add(c);
			StackPanel text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
			text.Children.Add(new TextBlock { Text = t.FullTitle, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
			// Клик по имени ведёт к исполнителю и гасит событие, поэтому строка не включает трек.
			TextBlock artist = new TextBlock { Foreground = ReminderTheme.Muted, FontSize = 12.0, TextTrimming = TextTrimming.CharacterEllipsis };
			ArtistLinks.Fill(artist, t, t.ArtistText, ReminderTheme.Accent);
			text.Children.Add(artist);
			row.Children.Add(text);
			row.MouseLeftButtonUp += delegate
			{
				Run(() => _player?.PlayListAsync(list, index, "Недавно играло") ?? Task.CompletedTask);
			};
			wrap.Children.Add(row);
		}
		_recent.Children.Add(wrap);
	}

	private void StartWave()
	{
		Run(async () =>
		{
			MusicPlayer player = MusicHub.Player;
			if (player.Yandex == null)
			{
				MusicHub.Show();
				return;
			}
			await player.StartWaveAsync();
		});
	}

	private async void Run(Func<Task> work)
	{
		try
		{
			await work();
		}
		catch (Exception ex)
		{
			Log.Warn("Вкладка «Музыка»: " + ex.Message);
			_next.Text = ex.Message;
		}
	}

	private static Button Round(string text, Action click, double size, string? tip = null)
	{
		object face = text[0] >= '\uE000' ? new TextBlock { Text = text, FontFamily = new FontFamily("Segoe MDL2 Assets") } : text;
		Button b = new Button { Content = face, Width = size, Height = size, Padding = new Thickness(0.0), FontSize = size > 50.0 ? 20.0 : 15.0, Margin = new Thickness(4.0, 0.0, 4.0, 0.0), ToolTip = tip };
		b.Click += delegate
		{
			click();
		};
		return b;
	}

	private static Button ActionButton(string text, Action click, bool accent = false)
	{
		Button b = new Button { Content = Metamorph.App.Music.Components.MusicButton.Glyph(text), MinWidth = 190.0, Margin = new Thickness(0.0, 3.0, 0.0, 3.0), Padding = new Thickness(14.0, 7.0, 14.0, 7.0), HorizontalContentAlignment = HorizontalAlignment.Left };
		if (accent)
		{
			b.Background = ReminderTheme.Accent;
			b.Foreground = ReminderTheme.OnAccent;
			b.FontWeight = FontWeights.SemiBold;
		}
		b.Click += delegate
		{
			click();
		};
		return b;
	}

	private static TextBlock Muted(string text, double top)
	{
		return new TextBlock { Text = text, Foreground = ReminderTheme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0.0, top, 0.0, 4.0) };
	}

	private static void RegisterEnglish()
	{
		if (_registered)
		{
			return;
		}
		_registered = true;
		Loc.AddEnglish(
			("Музыка", "Music"),
			("Что играет сейчас и быстрый доступ к плееру Яндекс Музыки и музыке с компьютера. Настройки плеера — в самом плеере (⚙).", "What's playing now and quick access to the Yandex Music player and music from your PC. Player settings are inside the player (⚙)."),
			("Открыть плеер", "Open player"),
			("Моя волна", "My Wave"),
			("Мини-плеер", "Mini player"),
			("На весь экран", "Full screen"),
			("Пауза / продолжить", "Pause / resume"),
			("Предыдущий трек", "Previous track"),
			("Следующий трек", "Next track"),
			("Клавиши: Ctrl+Alt+Пробел — пауза, Ctrl+Alt+←/→ — треки, Ctrl+Alt+M — мини-плеер, Ctrl+Alt+F — весь экран.", "Keys: Ctrl+Alt+Space — pause, Ctrl+Alt+←/→ — tracks, Ctrl+Alt+M — mini player, Ctrl+Alt+F — full screen."),
			("Недавно играло", "Recently played"),
			("Ничего не играет", "Nothing playing"),
			("Откройте плеер и войдите в Яндекс Музыку", "Open the player and sign in to Yandex Music"),
			("Запустите «Мою волну» или выберите трек", "Start My Wave or pick a track"),
			("Дальше: ", "Up next: "),
			("Пока пусто — включите что-нибудь в плеере.", "Nothing yet — play something in the player."),
			("Играть", "Play"));
	}
}
