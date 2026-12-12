using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;

namespace Metamorph.App.Music;

// Правая панель: вкладки «Очередь» и «Текст». Синхронный текст подсвечивает текущую строку,
// плавно прокручивается и по клику на строку перематывает трек.
internal sealed partial class MusicWindow
{
	private const double DrawerWidth = 360.0;

	private readonly Border _drawer = new Border();
	private readonly ListBox _queueList = new ListBox();
	private readonly TextBlock _queueSource = new TextBlock();
	private readonly Grid _queueView = new Grid();
	private readonly Grid _lyricsView = new Grid();
	private readonly ScrollViewer _lyricsScroll = new ScrollViewer();
	private readonly StackPanel _lyricsPanel = new StackPanel();
	private readonly TextBlock _lyricsStatus = new TextBlock();
	private readonly List<TextBlock> _lyricsLines = new List<TextBlock>();
	private Button _tabQueue = new Button();
	private Button _tabLyrics = new Button();
	private MusicLyrics? _lyrics;
	private string? _lyricsTrackId;
	private int _lyricsIndex = -1;
	private DateTime _lyricsUserScroll;
	private string _drawerTab = "queue";

	private UIElement BuildDrawer()
	{
		_drawerTab = _cfg.DrawerTab == "lyrics" ? "lyrics" : "queue";
		DockPanel dock = new DockPanel();
		DockPanel head = new DockPanel { Margin = new Thickness(2.0, 0.0, 2.0, 12.0) };
		Button close = Btn("✕", () => ToggleDrawer(_drawerTab), transparent: true, tip: Loc.T("Скрыть панель"));
		close.Padding = new Thickness(10.0, 4.0, 10.0, 4.0);
		DockPanel.SetDock(close, System.Windows.Controls.Dock.Right);
		head.Children.Add(close);
		StackPanel tabs = new StackPanel { Orientation = Orientation.Horizontal };
		_tabQueue = Btn(Loc.T("☰  Очередь"), () => SetDrawerTab("queue"), transparent: true);
		_tabLyrics = Btn(Loc.T("📝  Текст"), () => SetDrawerTab("lyrics"), transparent: true);
		_tabQueue.Margin = new Thickness(0.0, 0.0, 6.0, 0.0);
		tabs.Children.Add(_tabQueue);
		tabs.Children.Add(_tabLyrics);
		head.Children.Add(tabs);
		DockPanel.SetDock(head, System.Windows.Controls.Dock.Top);
		dock.Children.Add(head);
		DockPanel queue = new DockPanel();
		_queueSource.Foreground = MusicTheme.Muted;
		_queueSource.FontSize = 12.0;
		_queueSource.TextTrimming = TextTrimming.CharacterEllipsis;
		_queueSource.Margin = new Thickness(8.0, 0.0, 8.0, 8.0);
		DockPanel.SetDock(_queueSource, System.Windows.Controls.Dock.Top);
		queue.Children.Add(_queueSource);
		UIElement queueTools = BuildQueueTools();
		DockPanel.SetDock(queueTools, System.Windows.Controls.Dock.Top);
		queue.Children.Add(queueTools);
		SetupList(_queueList);
		SetupQueueEditing();
		_queueList.MouseDoubleClick += (_, e) =>
		{
			// Двойной клик по имени исполнителя не переключает трек.
			if (ArtistLinks.IsLink(e.OriginalSource))
			{
				return;
			}
			RowVm? row = RowAt(_queueList, e);
			if (row != null && row.QueueIndex >= 0)
			{
				int index = row.QueueIndex;
				Run(() => _player.JumpToAsync(index));
			}
		};
		queue.Children.Add(_queueList);
		_queueView.Children.Add(queue);
		_lyricsPanel.Margin = new Thickness(10.0, 0.0, 12.0, 180.0);
		_lyricsScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		_lyricsScroll.Content = _lyricsPanel;
		_lyricsScroll.PreviewMouseWheel += delegate
		{
			_lyricsUserScroll = DateTime.UtcNow;
		};
		_lyricsStatus.Foreground = MusicTheme.Muted;
		_lyricsStatus.TextWrapping = TextWrapping.Wrap;
		_lyricsStatus.TextAlignment = TextAlignment.Center;
		_lyricsStatus.HorizontalAlignment = HorizontalAlignment.Center;
		_lyricsStatus.VerticalAlignment = VerticalAlignment.Center;
		_lyricsStatus.Margin = new Thickness(20.0);
		_lyricsView.Children.Add(_lyricsScroll);
		_lyricsView.Children.Add(_lyricsStatus);
		Grid content = new Grid();
		content.Children.Add(_queueView);
		content.Children.Add(_lyricsView);
		dock.Children.Add(content);
		_drawer.Width = DrawerWidth;
		_drawer.Background = MusicTheme.Alpha(MusicTheme.Side, PanelAlpha);
		_drawer.Padding = new Thickness(10.0, 16.0, 10.0, 8.0);
		_drawer.Child = dock;
		_drawer.Visibility = _cfg.QueueOpen ? Visibility.Visible : Visibility.Collapsed;
		ApplyDrawerTab();
		return _drawer;
	}

	private void ToggleDrawer(string tab)
	{
		bool open = _cfg.QueueOpen;
		if (open && _drawerTab == tab)
		{
			_cfg.QueueOpen = false;
			AnimateDrawer(open: false);
			UpdateDrawerButtons();
			return;
		}
		_drawerTab = tab;
		_cfg.DrawerTab = tab;
		if (!open)
		{
			_cfg.QueueOpen = true;
			AnimateDrawer(open: true);
		}
		ApplyDrawerTab();
	}

	private void SetDrawerTab(string tab)
	{
		_drawerTab = tab;
		_cfg.DrawerTab = tab;
		ApplyDrawerTab();
	}

	private void ApplyDrawerTab()
	{
		bool lyrics = _drawerTab == "lyrics";
		_queueView.Visibility = lyrics ? Visibility.Collapsed : Visibility.Visible;
		_lyricsView.Visibility = lyrics ? Visibility.Visible : Visibility.Collapsed;
		_tabQueue.Background = lyrics ? Brushes.Transparent : MusicTheme.Surface;
		_tabQueue.Foreground = lyrics ? MusicTheme.Fg : MusicTheme.Accent;
		_tabLyrics.Background = lyrics ? MusicTheme.Surface : Brushes.Transparent;
		_tabLyrics.Foreground = lyrics ? MusicTheme.Accent : MusicTheme.Fg;
		if (lyrics)
		{
			UpdateDrawerButtons();
			LoadLyrics();
		}
		else
		{
			RefreshQueue();
		}
	}

	private void UpdateDrawerButtons()
	{
		bool open = _cfg.QueueOpen;
		_queueButton.Foreground = open && _drawerTab == "queue" ? MusicTheme.Accent : MusicTheme.Fg;
		_lyricsButton.Foreground = open && _drawerTab == "lyrics" ? MusicTheme.Accent : MusicTheme.Fg;
	}

	private void AnimateDrawer(bool open)
	{
		Duration time = new Duration(TimeSpan.FromMilliseconds(open ? 240.0 : 190.0));
		if (open)
		{
			_drawer.Visibility = Visibility.Visible;
			_drawer.BeginAnimation(FrameworkElement.WidthProperty, new DoubleAnimation(0.0, DrawerWidth, time) { EasingFunction = EaseOut() });
			_drawer.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, time));
			return;
		}
		DoubleAnimation shrink = new DoubleAnimation(Math.Max(0.0, _drawer.ActualWidth), 0.0, time) { EasingFunction = EaseOut() };
		shrink.Completed += delegate
		{
			if (!_cfg.QueueOpen)
			{
				_drawer.Visibility = Visibility.Collapsed;
				_drawer.BeginAnimation(FrameworkElement.WidthProperty, null);
			}
		};
		_drawer.BeginAnimation(FrameworkElement.WidthProperty, shrink);
		_drawer.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, time));
	}

	// ---------- очередь ----------

	private void RefreshQueue()
	{
		UpdateDrawerButtons();
		PlayQueue q = _player.Queue;
		_queueSource.Text = q.Count == 0 ? Loc.T("Очередь пуста — включите трек, плейлист или волну") : (_player.SourceTitle.Length > 0 ? Loc.F("Из: {0} · ", _player.SourceTitle) : "") + MusicFormat.Tracks(q.Count);
		if (_drawer.Visibility != Visibility.Visible || _drawerTab != "queue")
		{
			return;
		}
		_queueList.ItemsSource = QueueRows(300);
	}

	// ---------- текст песни ----------

	private void OnLyricsTrackChanged()
	{
		if (_drawer.Visibility == Visibility.Visible && _drawerTab == "lyrics")
		{
			LoadLyrics();
		}
	}

	private void LoadLyrics()
	{
		MusicTrack? track = _player.Current;
		if (track == null)
		{
			_lyricsTrackId = null;
			ClearLyrics(Loc.T("Включите трек — здесь появится его текст."));
			return;
		}
		if (track.Id == _lyricsTrackId)
		{
			return;
		}
		if (_player.Yandex == null)
		{
			ClearLyrics(Loc.T("Войдите в Яндекс Музыку, чтобы видеть тексты."));
			return;
		}
		string id = track.Id;
		_lyricsTrackId = id;
		ClearLyrics(Loc.T("Загружаю текст…"));
		Run(async () =>
		{
			MusicLyrics? lyrics;
			try
			{
				lyrics = await _player.GetLyricsAsync(track);
			}
			catch (Exception ex)
			{
				if (_lyricsTrackId == id)
				{
					_lyricsTrackId = null;
					ClearLyrics(Loc.F("Текст не загрузился: {0}", ex.Message));
				}
				return;
			}
			if (_lyricsTrackId == id)
			{
				RenderLyrics(track, lyrics);
			}
		});
	}

	private void ClearLyrics(string message)
	{
		_lyrics = null;
		_lyricsIndex = -1;
		_lyricsLines.Clear();
		_lyricsPanel.Children.Clear();
		_lyricsStatus.Text = message;
		_lyricsStatus.Visibility = Visibility.Visible;
	}

	private void RenderLyrics(MusicTrack track, MusicLyrics? lyrics)
	{
		if (lyrics == null || lyrics.Lines.Count == 0)
		{
			ClearLyrics(Loc.T("Для этого трека нет текста в Яндекс Музыке."));
			return;
		}
		ClearLyrics("");
		_lyricsStatus.Visibility = Visibility.Collapsed;
		_lyrics = lyrics;
		_lyricsPanel.Children.Add(new TextBlock
		{
			Text = track.FullTitle,
			FontSize = 18.0,
			FontWeight = FontWeights.Bold,
			TextWrapping = TextWrapping.Wrap
		});
		TextBlock artists = new TextBlock
		{
			Foreground = MusicTheme.Muted,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 2.0, 0.0, 18.0)
		};
		string unsynced = lyrics.Synced ? "" : Loc.T("  ·  без синхронизации");
		ArtistLinks.Fill(artists, track, track.ArtistText + unsynced, MusicTheme.Accent, suffix: unsynced);
		_lyricsPanel.Children.Add(artists);
		foreach (LyricLine line in lyrics.Lines)
		{
			TextBlock block = new TextBlock
			{
				Text = line.Text.Length == 0 ? " " : line.Text,
				TextWrapping = TextWrapping.Wrap,
				FontSize = lyrics.Synced ? 20.0 : 15.0,
				FontWeight = lyrics.Synced ? FontWeights.SemiBold : FontWeights.Normal,
				Foreground = lyrics.Synced ? MusicTheme.Muted : MusicTheme.Fg,
				Opacity = lyrics.Synced ? 0.6 : 1.0,
				Margin = lyrics.Synced ? new Thickness(0.0, 7.0, 0.0, 7.0) : new Thickness(0.0, 2.0, 0.0, 2.0)
			};
			if (lyrics.Synced && line.Time.HasValue)
			{
				TimeSpan at = line.Time.Value;
				block.Cursor = Cursors.Hand;
				block.ToolTip = MusicFormat.Time(at);
				block.MouseLeftButtonUp += delegate
				{
					_player.Seek(at);
					_sampledPos = at;
					_sampledAt = DateTime.UtcNow;
					_lyricsUserScroll = DateTime.MinValue;
				};
			}
			_lyricsPanel.Children.Add(block);
			_lyricsLines.Add(block);
		}
		if (lyrics.Source.Length > 0)
		{
			_lyricsPanel.Children.Add(new TextBlock
			{
				Text = Loc.F("Авторы: {0}", lyrics.Source),
				Foreground = MusicTheme.Muted,
				FontSize = 11.0,
				TextWrapping = TextWrapping.Wrap,
				Margin = new Thickness(0.0, 22.0, 0.0, 0.0)
			});
		}
		_lyricsScroll.ScrollToTop();
		UpdateLyricsPosition(_player.Position);
	}

	private void UpdateLyricsPosition(TimeSpan position)
	{
		if (_lyrics == null || !_lyrics.Synced || _drawer.Visibility != Visibility.Visible || _drawerTab != "lyrics")
		{
			return;
		}
		int index = LyricsParser.IndexAt(_lyrics.Lines, position + TimeSpan.FromMilliseconds(300.0));
		if (index == _lyricsIndex)
		{
			return;
		}
		if (_lyricsIndex >= 0 && _lyricsIndex < _lyricsLines.Count)
		{
			TextBlock old = _lyricsLines[_lyricsIndex];
			old.Foreground = MusicTheme.Muted;
			old.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.6, FadeInTime));
		}
		_lyricsIndex = index;
		if (index < 0 || index >= _lyricsLines.Count)
		{
			return;
		}
		TextBlock current = _lyricsLines[index];
		current.Foreground = MusicTheme.Fg;
		current.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1.0, FadeInTime));
		if ((DateTime.UtcNow - _lyricsUserScroll).TotalSeconds < 4.0)
		{
			return;
		}
		try
		{
			Point at = current.TranslatePoint(new Point(0.0, 0.0), _lyricsPanel);
			AnimateScroll(_lyricsScroll, at.Y - _lyricsScroll.ViewportHeight * 0.35, horizontal: false, 450.0);
		}
		catch (InvalidOperationException)
		{
		}
	}
}
