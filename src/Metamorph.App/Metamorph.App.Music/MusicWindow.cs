using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Music;

// Окно «Музыка»: полоса разделов | меню | содержимое | панель «Очередь / Текст», снизу — плеер.
// Части: MusicWindow.Bar.cs (плеер), .Home.cs (главная), .Drawer.cs (очередь и текст), .Pages.cs (настройки, вход, статистика).
internal sealed partial class MusicWindow : Window
{
	private enum Section
	{
		Home,
		Wave,
		Tracks,
		Albums,
		Artists,
		Playlists,
		LikedPlaylists,
		Local,
		History,
		Stats,
		Search,
		Settings,
		Login
	}

	private static bool s_reopenSettings;

	private readonly MusicPlayer _player;
	private readonly MusicSettings _cfg;
	private readonly DispatcherTimer _tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400.0) };
	private readonly DispatcherTimer _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7.0) };
	private readonly Dictionary<Section, Button> _nav = new Dictionary<Section, Button>();
	private readonly Dictionary<Section, Button> _rail = new Dictionary<Section, Button>();
	private readonly Dictionary<Button, object?> _navTips = new Dictionary<Button, object?>();
	private readonly Stack<Func<Task>> _back = new Stack<Func<Task>>();
	private Func<Task>? _currentView;
	private int _viewToken;
	private Section _section = Section.Home;
	private string _lastQuery = "";

	private readonly Grid _header = new Grid();
	private readonly Border _headerCover = new Border();
	private readonly TextBlock _headerTitle = new TextBlock();
	private readonly TextBlock _headerSub = new TextBlock();
	private readonly StackPanel _headerButtons = new StackPanel();
	private readonly StackPanel _filterBox = new StackPanel();
	private readonly TextBox _filter = new TextBox();
	private readonly Button _backButton;
	private readonly ListBox _list = new ListBox();
	private readonly TextBlock _status = new TextBlock();
	private readonly ScrollViewer _page = new ScrollViewer();
	private List<RowVm> _rows = new List<RowVm>();
	private IReadOnlyList<MusicTrack> _viewTracks = Array.Empty<MusicTrack>();
	private string _viewTitle = "";
	private readonly TextBlock _account = new TextBlock();

	private double PanelAlpha => _cfg.BackdropStyle != 0 ? 0.74 : 1.0;

	public MusicWindow(MusicPlayer player)
	{
		MusicStringsA.Ensure();
		MusicStringsB.Ensure();
		MusicStringsC.Ensure();
		_player = player;
		_cfg = player.Settings;
		MusicTheme.Load(_cfg);
		MusicTheme.Apply(Resources);
		Title = Loc.T("Metamorph — Музыка");
		Width = Math.Max(1100.0, _cfg.Width);
		Height = Math.Max(600.0, _cfg.Height);
		MinWidth = 1100.0;
		MinHeight = 600.0;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		Background = MusicTheme.Bg;
		Foreground = MusicTheme.Fg;
		FontSize = 13.0;
		UseLayoutRounding = true;
		_backButton = Btn(Loc.T("← Назад"), GoBack, transparent: true);
		Content = BuildRoot();
		_player.TrackChanged += OnTrackChanged;
		_player.StateChanged += OnStateChanged;
		_player.LoginChanged += OnLoginChanged;
		_player.LikesChanged += OnLikesChanged;
		_player.ErrorOccurred += Toast;
		_player.RateChanged += OnRateChanged;
		_player.SleepChanged += OnSleepChanged;
		_player.Queue.Changed += OnQueueChanged;
		_tick.Tick += delegate
		{
			UpdateProgress();
		};
		_toastTimer.Tick += delegate
		{
			_toastTimer.Stop();
			FadeOutToast();
		};
		SourceInitialized += delegate
		{
			DarkTitleBar();
		};
		// Одна строка в журнал при первой отрисовке: если окно снова останется пустым, по журналу будет видно, дошло ли до неё.
		ContentRendered += delegate
		{
			Log.Info("Музыка: окно отрисовано");
		};
		Loaded += delegate
		{
			OnLoaded();
		};
		Closed += delegate
		{
			OnClosed();
		};
		PreviewKeyDown += OnPreviewKey;
	}

	// ---------- каркас ----------

	private UIElement BuildRoot()
	{
		Grid root = new Grid();
		root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
		root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		AddBackdrop(root);
		Grid main = new Grid();
		main.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		main.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		main.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		Add(main, BuildRail(), 0);
		if (!_cfg.CompactNav)
		{
			Add(main, BuildSidebar(), 1);
		}
		Add(main, BuildContent(), 2);
		Add(main, BuildDrawer(), 3);
		root.Children.Add(main);
		UIElement bar = BuildPlayerBar();
		Grid.SetRow(bar, 1);
		root.Children.Add(bar);
		double scale = Math.Clamp(_cfg.UiScale, 0.8, 1.4);
		if (Math.Abs(scale - 1.0) > 0.01)
		{
			root.LayoutTransform = new ScaleTransform(scale, scale);
		}
		return root;
	}

	private UIElement BuildRail()
	{
		DockPanel dock = new DockPanel { LastChildFill = false };
		FrameworkElement logo = BuildLogo();
		logo.Margin = new Thickness(0.0, 0.0, 0.0, 18.0);
		logo.ToolTip = Loc.T("Metamorph Музыка");
		DockPanel.SetDock(logo, System.Windows.Controls.Dock.Top);
		dock.Children.Add(logo);
		foreach ((Section section, string glyph, string tip) in new (Section, string, string)[]
		{
			(Section.Home, "🏠", Loc.T("Главная")),
			(Section.Wave, "🌊", Loc.T("Моя волна")),
			(Section.Search, "🔍", Loc.T("Поиск (Ctrl+F)")),
			(Section.Tracks, "📚", Loc.T("Библиотека")),
			(Section.Local, "💽", Loc.T("Музыка на компьютере")),
			(Section.History, "🕘", Loc.T("История"))
		})
		{
			Button b = RailButton(glyph, tip, section);
			DockPanel.SetDock(b, System.Windows.Controls.Dock.Top);
			dock.Children.Add(b);
		}
		Button settings = RailButton("⚙", Loc.T("Настройки"), Section.Settings);
		Button stats = RailButton("📊", Loc.T("Статистика"), Section.Stats);
		DockPanel.SetDock(settings, System.Windows.Controls.Dock.Bottom);
		DockPanel.SetDock(stats, System.Windows.Controls.Dock.Bottom);
		dock.Children.Add(settings);
		dock.Children.Add(stats);
		return new Border
		{
			Width = 68.0,
			Background = MusicTheme.Alpha(MusicTheme.Rail, PanelAlpha),
			Padding = new Thickness(12.0, 16.0, 12.0, 12.0),
			Child = dock
		};
	}

	// Логотип «Музыки»: скруглённый квадрат с градиентом цвета темы и векторной двойной нотой
	// (раньше был символ «♪» из шрифта — в разных шрифтах он съезжал и выглядел криво).
	private FrameworkElement BuildLogo()
	{
		const double size = 44.0;
		Color accent = MusicTheme.Accent.Color;
		Color deep = Color.FromRgb((byte)(accent.R * 0.6), (byte)(accent.G * 0.6), (byte)(accent.B * 0.6));
		Color light = Color.FromRgb((byte)Math.Min(255, accent.R + (255 - accent.R) * 0.25), (byte)Math.Min(255, accent.G + (255 - accent.G) * 0.25), (byte)Math.Min(255, accent.B + (255 - accent.B) * 0.25));
		// Двойная нота в квадрате 24×24: перекладина, два штиля и две наклонные головки.
		GeometryGroup note = new GeometryGroup { FillRule = FillRule.Nonzero };
		note.Children.Add(Geometry.Parse("M9,4.2 L20,2 L20,5.2 L9,7.4 Z"));
		note.Children.Add(new RectangleGeometry(new Rect(9.0, 5.0, 1.7, 12.4)));
		note.Children.Add(new RectangleGeometry(new Rect(18.3, 3.0, 1.7, 12.2)));
		note.Children.Add(new EllipseGeometry(new Point(7.1, 17.4), 3.0, 2.3) { Transform = new RotateTransform(-22.0, 7.1, 17.4) });
		note.Children.Add(new EllipseGeometry(new Point(16.4, 15.2), 3.0, 2.3) { Transform = new RotateTransform(-22.0, 16.4, 15.2) });
		note.Freeze();
		Grid content = new Grid();
		// Блик сверху — чтобы плашка не была плоской.
		LinearGradientBrush shine = new LinearGradientBrush(Color.FromArgb(70, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90.0);
		shine.Freeze();
		content.Children.Add(new Border
		{
			Background = shine,
			Height = size * 0.5,
			VerticalAlignment = VerticalAlignment.Top
		});
		content.Children.Add(new System.Windows.Shapes.Path
		{
			Data = note,
			Fill = MusicTheme.OnAccent,
			Stretch = Stretch.Uniform,
			Width = 21.0,
			Height = 21.0,
			Margin = new Thickness(0.0, 1.0, 1.0, 0.0),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		});
		LinearGradientBrush fill = new LinearGradientBrush(light, deep, 45.0);
		fill.Freeze();
		Border plate = new Border
		{
			Width = size,
			Height = size,
			Background = fill,
			Clip = CoverShapes.Get(CoverShape.Squircle, size),
			Child = content
		};
		// Без свечения и без растрового кэша (CacheMode = BitmapCache): с ними в 1.7.7 окно «Музыка» могло
		// целиком оставаться чёрным. Плашка с градиентом и бликом — обычные векторные элементы, дешевле некуда.
		return new Grid
		{
			Width = size,
			Height = size,
			Children = { plate }
		};
	}

	private Button RailButton(string glyph, string tip, Section section)
	{
		Button b = Btn(glyph, () => Navigate(section), transparent: true, tip: tip);
		Square(b, 18.0);
		b.Width = 44.0;
		b.Height = 44.0;
		b.Margin = new Thickness(0.0, 2.0, 0.0, 2.0);
		_rail[section] = b;
		return b;
	}

	private UIElement BuildSidebar()
	{
		StackPanel panel = new StackPanel();
		panel.Children.Add(new TextBlock
		{
			Text = Loc.T("Яндекс Музыка"),
			FontSize = 18.0,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(10.0, 2.0, 0.0, 2.0)
		});
		_account.Foreground = MusicTheme.Muted;
		_account.FontSize = 12.0;
		_account.TextTrimming = TextTrimming.CharacterEllipsis;
		_account.Margin = new Thickness(10.0, 0.0, 0.0, 16.0);
		panel.Children.Add(_account);
		AddNav(panel, Section.Home, "🏠   " + Loc.T("Главная"));
		AddNav(panel, Section.Wave, "🌊   " + Loc.T("Моя волна"));
		panel.Children.Add(Divider());
		AddNav(panel, Section.Tracks, "♥   " + Loc.T("Мои треки"));
		AddNav(panel, Section.Albums, "💿   " + Loc.T("Мои альбомы"));
		AddNav(panel, Section.Artists, "🎤   " + Loc.T("Мои исполнители"));
		AddNav(panel, Section.Playlists, "📃   " + Loc.T("Мои плейлисты"));
		AddNav(panel, Section.LikedPlaylists, "⭐   " + Loc.T("Любимые плейлисты"));
		AddNav(panel, Section.Local, "💽   " + Loc.T("На компьютере"));
		panel.Children.Add(Divider());
		AddNav(panel, Section.History, "🕘   " + Loc.T("История"));
		AddNav(panel, Section.Stats, "📊   " + Loc.T("Статистика"));
		AddNav(panel, Section.Search, "🔍   " + Loc.T("Поиск"));
		AddNav(panel, Section.Settings, "⚙   " + Loc.T("Настройки"));
		return new Border
		{
			Width = 232.0,
			Background = MusicTheme.Alpha(MusicTheme.Side, PanelAlpha),
			Padding = new Thickness(10.0, 18.0, 10.0, 10.0),
			Child = new ScrollViewer
			{
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
				Content = panel
			}
		};
	}

	private static FrameworkElement Divider()
	{
		System.Windows.Shapes.Path wave = CoverShapes.Squiggle(196.0, MusicTheme.Alpha(MusicTheme.Muted, 0.35), 1.6, 2.0, 16.0);
		wave.Margin = new Thickness(8.0, 8.0, 6.0, 8.0);
		return wave;
	}

	private void AddNav(Panel panel, Section section, string text)
	{
		Button b = Btn(text, () => Navigate(section), transparent: true);
		b.HorizontalContentAlignment = HorizontalAlignment.Left;
		b.Padding = new Thickness(12.0, 9.0, 12.0, 9.0);
		b.Margin = new Thickness(0.0, 1.0, 0.0, 1.0);
		_nav[section] = b;
		panel.Children.Add(b);
	}

	private UIElement BuildContent()
	{
		Grid grid = new Grid();
		grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
		_header.Margin = new Thickness(28.0, 20.0, 28.0, 14.0);
		_header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		_header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		_header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		double radius = Math.Min(56.0, MusicTheme.CoverRadius * 1.6);
		_headerCover.Width = 112.0;
		_headerCover.Height = 112.0;
		_headerCover.CornerRadius = new CornerRadius(radius);
		_headerCover.Background = MusicTheme.Surface;
		_headerCover.Clip = CoverShapes.Get(CoverShapes.ForTrack(), 112.0);
		_headerCover.VerticalAlignment = VerticalAlignment.Top;
		Add(_header, _headerCover, 0);
		StackPanel info = new StackPanel
		{
			Margin = new Thickness(20.0, 0.0, 12.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		_backButton.HorizontalAlignment = HorizontalAlignment.Left;
		_backButton.Padding = new Thickness(8.0, 3.0, 8.0, 3.0);
		_backButton.Margin = new Thickness(-8.0, 0.0, 0.0, 4.0);
		_backButton.Foreground = MusicTheme.Muted;
		_backButton.Visibility = Visibility.Collapsed;
		_headerTitle.FontSize = 30.0;
		_headerTitle.FontWeight = FontWeights.SemiBold;
		_headerTitle.TextTrimming = TextTrimming.CharacterEllipsis;
		_headerSub.Foreground = MusicTheme.Muted;
		_headerSub.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
		_headerSub.TextTrimming = TextTrimming.CharacterEllipsis;
		_headerButtons.Orientation = Orientation.Horizontal;
		_headerButtons.Margin = new Thickness(0.0, 14.0, 0.0, 0.0);
		info.Children.Add(_backButton);
		info.Children.Add(_headerTitle);
		info.Children.Add(_headerSub);
		info.Children.Add(_headerButtons);
		Add(_header, info, 1);
		_filterBox.VerticalAlignment = VerticalAlignment.Bottom;
		_filterBox.Width = 220.0;
		_filterBox.Children.Add(new TextBlock
		{
			Text = Loc.T("Фильтр по списку"),
			Foreground = MusicTheme.Muted,
			FontSize = 11.0,
			Margin = new Thickness(2.0, 0.0, 0.0, 4.0)
		});
		StyleBox(_filter);
		_filter.TextChanged += delegate
		{
			ApplyFilter();
		};
		_filterBox.Children.Add(_filter);
		Add(_header, _filterBox, 2);
		grid.Children.Add(_header);
		Grid body = new Grid { Margin = new Thickness(16.0, 0.0, 16.0, 6.0) };
		Grid.SetRow(body, 1);
		SetupList(_list);
		_list.MouseDoubleClick += OnListDoubleClick;
		_list.PreviewMouseLeftButtonUp += OnListClick;
		_list.KeyDown += OnListKey;
		_list.ContextMenu = BuildTrackMenu();
		_status.HorizontalAlignment = HorizontalAlignment.Center;
		_status.VerticalAlignment = VerticalAlignment.Center;
		_status.TextAlignment = TextAlignment.Center;
		_status.TextWrapping = TextWrapping.Wrap;
		_status.MaxWidth = 460.0;
		_status.FontSize = 14.0;
		_status.Foreground = MusicTheme.Muted;
		_page.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		_page.Visibility = Visibility.Collapsed;
		body.Children.Add(_list);
		body.Children.Add(_status);
		body.Children.Add(_page);
		Grid.SetRowSpan(body, 1);
		grid.Children.Add(body);
		return grid;
	}

	// source — список, по строке которого открыто меню (по умолчанию основной список; на странице исполнителя — популярные треки).
	// ---------- волна по треку ----------

	private bool CanTrackWave(MusicTrack track) => _player.Yandex != null && !LocalMusic.IsLocal(track) && YandexMusicClient.TrackStation(track) != null;

	private void StartTrackWave(MusicTrack track)
	{
		Run(async () =>
		{
			await _player.StartTrackWaveAsync(track);
			Notice(Loc.F("Волна по треку «{0}»", track.FullTitle));
		});
	}

	private ContextMenu BuildTrackMenu(ListBox? source = null)
	{
		ListBox list = source ?? _list;
		ContextMenu menu = new ContextMenu();
		menu.Items.Add(new MenuItem { Header = "…" });
		menu.Opened += delegate
		{
			menu.Items.Clear();
			if (list.SelectedItem is not RowVm row || row.Track is not MusicTrack track)
			{
				menu.IsOpen = false;
				return;
			}
			menu.Items.Add(MenuItem(Loc.T("▶  Играть"), () => PlayRow(row, track)));
			menu.Items.Add(MenuItem(Loc.T("⏭  Играть следующим"), () => _player.PlayNext(track)));
			if (CanTrackWave(track))
			{
				menu.Items.Add(MenuItem(Loc.T("🌊  Волна по треку"), () => StartTrackWave(track)));
			}
			menu.Items.Add(MenuItem(_player.IsLiked(track) ? Loc.T("💔  Убрать из «Моих треков»") : Loc.T("♥  Добавить в «Мои треки»"), () => Run(() => _player.ToggleLikeAsync(track))));
			if (ArtistLinks.HasAlbumLink(track))
			{
				menu.Items.Add(MenuItem(Loc.F("💿  Альбом «{0}»", track.AlbumTitle), () => OpenAlbum(track)));
			}
			menu.Items.Add(new Separator());
			menu.Items.Add(MenuItem(Loc.T("📋  Копировать «Исполнитель — Название»"), delegate
			{
				try
				{
					Clipboard.SetText(track.ArtistText + " — " + track.FullTitle);
				}
				catch
				{
				}
			}));
		};
		return menu;
	}

	// ---------- жизненный цикл ----------

	private void OnLoaded()
	{
		IntroAnimation();
		UpdateAccount();
		OnTrackChanged();
		OnStateChanged();
		OnRateChanged();
		OnSleepChanged();
		_tick.Start();
		if (s_reopenSettings)
		{
			s_reopenSettings = false;
			Navigate(Section.Settings);
		}
		else if (_player.Yandex == null)
		{
			Navigate(Section.Login);
		}
		else
		{
			Navigate(ParseSection(_cfg.LastSection));
		}
		if (_player.Yandex != null)
		{
			Run(_player.RefreshLikesAsync);
		}
		// Окно открыли кликом по исполнителю (из мини-плеера и т. п.) — переходим к нему после начального раздела.
		if (_pendingArtist.HasValue)
		{
			(MusicTrack Track, ArtistRef Artist) pending = _pendingArtist.Value;
			_pendingArtist = null;
			OpenArtist(pending.Track, pending.Artist);
		}
		OpenPendingAlbum();
	}

	private void OnClosed()
	{
		_tick.Stop();
		_toastTimer.Stop();
		StopSmooth();
		_player.TrackChanged -= OnTrackChanged;
		_player.StateChanged -= OnStateChanged;
		_player.LoginChanged -= OnLoginChanged;
		_player.LikesChanged -= OnLikesChanged;
		_player.ErrorOccurred -= Toast;
		_player.RateChanged -= OnRateChanged;
		_player.SleepChanged -= OnSleepChanged;
		_player.Queue.Changed -= OnQueueChanged;
		Rect bounds = RestoreBounds;
		if (!bounds.IsEmpty && bounds.Width > 0.0 && bounds.Height > 0.0)
		{
			_cfg.Width = bounds.Width;
			_cfg.Height = bounds.Height;
		}
		_player.SaveSettings();
	}

	// Пересобрать окно с новым оформлением и вернуться в настройки.
	private void Restyle()
	{
		_player.SaveSettings();
		s_reopenSettings = true;
		Dispatcher.BeginInvoke(new Action(MusicHub.Restyle), DispatcherPriority.Background);
	}

	private static Section ParseSection(string? value)
	{
		if (Enum.TryParse(value, out Section s) && s != Section.Login && s != Section.Settings)
		{
			return s;
		}
		return Section.Home;
	}

	// ---------- навигация ----------

	private void Navigate(Section section)
	{
		if (_player.Yandex == null && section != Section.Settings && section != Section.Stats && section != Section.History && section != Section.Local)
		{
			section = Section.Login;
		}
		_section = section;
		UpdateNavLock();
		foreach (KeyValuePair<Section, Button> kv in _nav)
		{
			bool on = kv.Key == section;
			kv.Value.Background = on ? MusicTheme.Surface : Brushes.Transparent;
			kv.Value.Foreground = on ? MusicTheme.Accent : MusicTheme.Fg;
		}
		bool library = section == Section.Tracks || section == Section.Albums || section == Section.Artists || section == Section.Playlists || section == Section.LikedPlaylists;
		foreach (KeyValuePair<Section, Button> kv in _rail)
		{
			bool on = kv.Key == section || (kv.Key == Section.Tracks && library);
			kv.Value.Background = on ? MusicTheme.Surface : Brushes.Transparent;
			kv.Value.Foreground = on ? MusicTheme.Accent : MusicTheme.Fg;
		}
		if (section != Section.Login && section != Section.Settings)
		{
			_cfg.LastSection = section.ToString();
		}
		_back.Clear();
		ShowView(() => LoadSectionAsync(section), push: false);
	}

	// Без входа разделы Яндекса ведут на страницу входа — объясняем это подсказкой.
	private void UpdateNavLock()
	{
		bool locked = _player.Yandex == null;
		foreach (KeyValuePair<Section, Button> kv in _nav.Concat(_rail))
		{
			Button b = kv.Value;
			if (!_navTips.ContainsKey(b))
			{
				_navTips[b] = b.ToolTip;
			}
			object? tip = _navTips[b];
			bool needsLogin = kv.Key != Section.Settings && kv.Key != Section.Stats && kv.Key != Section.History && kv.Key != Section.Local;
			b.ToolTip = locked && needsLogin ? (tip is string s ? s + Loc.T(" — нужен вход в Яндекс Музыку") : Loc.T("Нужен вход в Яндекс Музыку")) : tip;
		}
	}

	private void ShowView(Func<Task> view, bool push)
	{
		if (push && _currentView != null)
		{
			_back.Push(_currentView);
		}
		_currentView = view;
		_backButton.Visibility = _back.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
		RunView(view);
	}

	private void GoBack()
	{
		if (_back.Count == 0)
		{
			return;
		}
		_currentView = _back.Pop();
		_backButton.Visibility = _back.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
		RunView(_currentView);
	}

	private void Refresh()
	{
		if (_currentView != null)
		{
			RunView(_currentView);
		}
	}

	private async void RunView(Func<Task> view)
	{
		try
		{
			await view();
		}
		catch (YandexAuthException ex)
		{
			ShowStatus(ex.Message);
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка: раздел — " + ex.Message);
			ShowStatus(Loc.F("Не удалось загрузить: {0}\nПроверьте интернет и нажмите «Обновить» (F5).", ex.Message));
			if (_headerButtons.Children.Count == 0)
			{
				_headerButtons.Children.Add(Spaced(Btn(Loc.T("⟳  Обновить"), Refresh)));
			}
		}
	}

	private async Task LoadSectionAsync(Section section)
	{
		switch (section)
		{
		case Section.Settings:
			ShowPage(Loc.T("Настройки"), Loc.T("Оформление, воспроизведение, волна и аккаунт"), "⚙", BuildSettingsPage());
			return;
		case Section.Stats:
			ShowPage(Loc.T("Статистика"), Loc.T("Считается только на этом компьютере"), "📊", BuildStatsPage());
			return;
		case Section.History:
			ShowHistory();
			return;
		case Section.Local:
			ShowLocal();
			return;
		}
		YandexMusicClient? y = _player.Yandex;
		if (section == Section.Login || y == null)
		{
			ShowPage(Loc.T("Вход"), Loc.T("Подключите аккаунт Яндекс Музыки"), "Я", BuildLoginPage());
			return;
		}
		switch (section)
		{
		case Section.Home:
			await ShowHomeAsync(y);
			break;
		case Section.Wave:
			ShowWave();
			break;
		case Section.Search:
			ShowSearch();
			break;
		case Section.Tracks:
		{
			int token = BeginList(Loc.T("Мои треки"), "♥", null);
			IReadOnlyList<MusicTrack> tracks = await y.GetLikedTracksAsync();
			if (token == _viewToken)
			{
				_player.SetLiked(tracks);
				SetTracks(tracks, Loc.T("Мои треки"));
			}
			break;
		}
		case Section.Albums:
		{
			int token = BeginList(Loc.T("Мои альбомы"), "💿", null);
			IReadOnlyList<MusicCollection> list = await y.GetLikedAlbumsAsync();
			if (token == _viewToken)
			{
				SetCollections(list, "");
			}
			break;
		}
		case Section.Artists:
		{
			int token = BeginList(Loc.T("Мои исполнители"), "🎤", null);
			IReadOnlyList<MusicCollection> list = await y.GetLikedArtistsAsync();
			if (token == _viewToken)
			{
				SetCollections(list, "");
			}
			break;
		}
		case Section.Playlists:
		{
			int token = BeginList(Loc.T("Мои плейлисты"), "📃", null);
			IReadOnlyList<MusicCollection> list = await y.GetMyPlaylistsAsync();
			if (token == _viewToken)
			{
				SetCollections(list, "");
			}
			break;
		}
		case Section.LikedPlaylists:
		{
			int token = BeginList(Loc.T("Любимые плейлисты"), "⭐", null);
			IReadOnlyList<MusicCollection> list = await y.GetLikedPlaylistsAsync();
			if (token == _viewToken)
			{
				SetCollections(list, "");
			}
			break;
		}
		}
	}

	private static async Task<IReadOnlyList<MusicTrack>> LoadCollectionTracksAsync(YandexMusicClient y, MusicCollection c)
	{
		return c.Kind switch
		{
			CollectionKind.Album => await y.GetAlbumTracksAsync(c.Id),
			CollectionKind.Artist => await y.GetArtistTracksAsync(c.Id),
			_ => await y.GetPlaylistTracksAsync(c.OwnerUid, c.Id)
		};
	}

	private static string GlyphOf(MusicCollection c)
	{
		return c.Kind switch
		{
			CollectionKind.Album => "💿",
			CollectionKind.Artist => "🎤",
			_ => "📃"
		};
	}

	// Исполнитель — полная страница (популярное, альбомы, похожие); альбом и плейлист — список треков.
	private void OpenCollection(MusicCollection c)
	{
		if (c.Kind == CollectionKind.Artist)
		{
			ShowView(() => LoadArtistPageAsync(c), push: true);
			return;
		}
		ShowView(() => LoadCollectionViewAsync(c), push: true);
	}

	private async Task LoadCollectionViewAsync(MusicCollection c)
	{
		YandexMusicClient? y = _player.Yandex;
		if (y == null)
		{
			return;
		}
		string kind = c.Kind switch
		{
			CollectionKind.Album => Loc.T("Альбом"),
			CollectionKind.Artist => Loc.T("Исполнитель"),
			_ => Loc.T("Плейлист")
		};
		bool artist = c.Kind == CollectionKind.Artist;
		int token = BeginList(c.Title, GlyphOf(c), c.Cover(224), kind, avatar: artist);
		// Страницу исполнителя открыли по имени в треке — фото и жанров нет, догружаем их параллельно с треками.
		Task<MusicCollection?>? info = artist && (string.IsNullOrEmpty(c.CoverUri) || c.Subtitle.Length == 0) ? TryGetArtistAsync(y, c.Id) : null;
		IReadOnlyList<MusicTrack> tracks = await LoadCollectionTracksAsync(y, c);
		if (token != _viewToken)
		{
			return;
		}
		SetTracks(tracks, c.Title);
		string subtitle = c.Subtitle;
		if (info != null && await info is MusicCollection full)
		{
			if (token != _viewToken)
			{
				return;
			}
			if (string.IsNullOrEmpty(c.CoverUri) && !string.IsNullOrEmpty(full.CoverUri))
			{
				SetHeaderCover(c.Title, GlyphOf(c), full.Cover(224), avatar: true);
			}
			subtitle = subtitle.Length > 0 ? subtitle : full.Subtitle;
		}
		string sub = kind + (subtitle.Length > 0 ? " · " + subtitle : "");
		if (tracks.Count > 0)
		{
			sub = sub + " · " + MusicFormat.Tracks(tracks.Count) + " · " + MusicFormat.Total(tracks);
		}
		_headerSub.Text = sub;
	}

	// Шапка без фото — не ошибка страницы: сбой загрузки карточки исполнителя только пишем в лог.
	private static async Task<MusicCollection?> TryGetArtistAsync(YandexMusicClient y, string id)
	{
		try
		{
			return await y.GetArtistAsync(id);
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка: карточка исполнителя — " + ex.Message);
			return null;
		}
	}

	// ---------- переход к исполнителю (клик по имени) ----------

	private (MusicTrack Track, ArtistRef Artist)? _pendingArtist;
	private Func<Task>? _artistView;
	private string _artistViewKey = "";

	// Яндекс с id — страница исполнителя; Яндекс без id (старая запись) — поиск по имени;
	// локальный файл — треки этого исполнителя из «На компьютере». Переход кладётся в стек «← Назад».
	internal void OpenArtist(MusicTrack track, ArtistRef artist)
	{
		if (!IsLoaded)
		{
			_pendingArtist = (track, artist);
			return;
		}
		bool local = LocalMusic.IsLocal(track);
		string key = (local ? "local|" : "yandex|") + (artist.Id.Length > 0 ? artist.Id : artist.Name);
		// Повторный клик по тому же исполнителю не плодит одинаковые шаги в «Назад».
		if (_artistView != null && ReferenceEquals(_currentView, _artistView) && key == _artistViewKey)
		{
			return;
		}
		Func<Task> view;
		if (local)
		{
			string name = artist.Name;
			view = () => ShowLocalArtist(name);
		}
		else if (_player.Yandex == null)
		{
			Navigate(Section.Login);
			return;
		}
		else if (artist.Id.Length > 0)
		{
			MusicCollection c = new MusicCollection { Kind = CollectionKind.Artist, Id = artist.Id, Title = artist.Name };
			view = () => LoadArtistPageAsync(c);
		}
		else
		{
			string name = artist.Name;
			view = () => LoadArtistByNameAsync(name);
		}
		_artistView = view;
		_artistViewKey = key;
		ShowView(view, push: true);
	}

	private Task ShowLocalArtist(string name)
	{
		List<MusicTrack> tracks = LocalMusic.Tracks.Where(t => ArtistLinks.Of(t).Any(a => string.Equals(a.Name, name, StringComparison.CurrentCultureIgnoreCase))).ToList();
		BeginList(name, "🎤", null, avatar: true);
		SetTracks(tracks, name, refresh: false);
		string sub = Loc.T("Исполнитель · на компьютере");
		if (tracks.Count > 0)
		{
			sub = sub + " · " + MusicFormat.Tracks(tracks.Count) + " · " + MusicFormat.Total(tracks);
		}
		_headerSub.Text = sub;
		return Task.CompletedTask;
	}

	// Id исполнителя неизвестен: ищем по имени; точное совпадение — сразу его страница, иначе — обычный поиск.
	private async Task LoadArtistByNameAsync(string name)
	{
		YandexMusicClient? y = _player.Yandex;
		if (y == null)
		{
			return;
		}
		int token = BeginList(name, "🎤", null, Loc.T("Исполнитель"), avatar: true);
		MusicSearchResult r = await y.SearchAsync(name);
		if (token != _viewToken)
		{
			return;
		}
		MusicCollection? match = r.Artists.FirstOrDefault(c => string.Equals(c.Title.Trim(), name, StringComparison.CurrentCultureIgnoreCase));
		if (match != null)
		{
			await LoadArtistPageAsync(match);
			return;
		}
		_lastQuery = name;
		ShowSearch();
	}

	private async Task PlayCollectionAsync(MusicCollection c)
	{
		YandexMusicClient? y = _player.Yandex;
		if (y == null)
		{
			return;
		}
		IReadOnlyList<MusicTrack> tracks = await LoadCollectionTracksAsync(y, c);
		if (tracks.Count == 0)
		{
			Toast(Loc.F("В «{0}» нет треков.", c.Title));
			return;
		}
		await _player.PlayListAsync(tracks, 0, c.Title);
	}

	// ---------- списки ----------

	// avatar — страница исполнителя: вместо значка-глифа круглая аватарка (фото или инициалы).
	private int BeginList(string title, string glyph, string? coverUrl, string sub = "", bool avatar = false)
	{
		int token = ++_viewToken;
		_header.Visibility = Visibility.Visible;
		_page.Visibility = Visibility.Collapsed;
		_page.Content = null;
		_list.Visibility = Visibility.Visible;
		_filterBox.Visibility = Visibility.Visible;
		_rows = new List<RowVm>();
		_list.ItemsSource = null;
		_filter.Text = "";
		_viewTracks = Array.Empty<MusicTrack>();
		_viewTitle = title;
		SetHeader(title, sub, glyph, coverUrl, avatar);
		_headerButtons.Children.Clear();
		ShowStatus(Loc.T("Загрузка…"));
		return token;
	}

	private void ShowPage(string title, string sub, string glyph, UIElement content, bool header = true)
	{
		++_viewToken;
		_header.Visibility = header ? Visibility.Visible : Visibility.Collapsed;
		SetHeader(title, sub, glyph, null);
		_headerButtons.Children.Clear();
		_filterBox.Visibility = Visibility.Collapsed;
		_rows = new List<RowVm>();
		_list.ItemsSource = null;
		_list.Visibility = Visibility.Collapsed;
		ShowStatus("");
		_page.Content = content;
		_page.ScrollToTop();
		_page.Visibility = Visibility.Visible;
	}

	private void SetHeader(string title, string sub, string glyph, string? coverUrl, bool avatar = false)
	{
		_headerTitle.Text = title;
		_headerSub.Text = sub;
		SetHeaderCover(title, glyph, coverUrl, avatar);
	}

	// Обложка/аватарка шапки — компонент Components/MusicHeader.cs (2.0).
	private void SetHeaderCover(string title, string glyph, string? coverUrl, bool avatar)
	{
		(Geometry clip, UIElement content) = Metamorph.App.Music.Components.MusicHeader.Cover(title, glyph, coverUrl, avatar, 112.0);
		_headerCover.Clip = clip;
		_headerCover.Child = content;
	}

	private void ShowStatus(string text)
	{
		_status.Text = text;
		_status.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
	}

	private void SetTracks(IReadOnlyList<MusicTrack> tracks, string title, bool refresh = true)
	{
		_viewTracks = tracks;
		_viewTitle = title;
		_headerSub.Text = tracks.Count == 0 ? "" : MusicFormat.Tracks(tracks.Count) + " · " + MusicFormat.Total(tracks);
		_headerButtons.Children.Clear();
		if (tracks.Count > 0)
		{
			_headerButtons.Children.Add(Spaced(Btn(Loc.T("▶  Слушать"), () => Run(() => _player.PlayListAsync(tracks, 0, title)), accent: true)));
			_headerButtons.Children.Add(Spaced(Btn(Loc.T("🔀  Перемешать"), () => Run(() => _player.PlayListAsync(tracks, Random.Shared.Next(tracks.Count), title, shuffle: true)))));
		}
		if (refresh)
		{
			_headerButtons.Children.Add(Spaced(Btn(Loc.T("⟳  Обновить"), Refresh)));
		}
		SetRows(tracks.Select((t, i) => RowVm.FromTrack(t, i + 1, _player.IsLiked(t))).ToList(), Loc.T("Здесь пока пусто."));
	}

	private void SetCollections(IReadOnlyList<MusicCollection> list, string prefix)
	{
		_viewTracks = Array.Empty<MusicTrack>();
		_headerSub.Text = list.Count == 0 ? "" : Loc.F("Всего: {0}", list.Count);
		_headerButtons.Children.Clear();
		_headerButtons.Children.Add(Spaced(Btn(Loc.T("⟳  Обновить"), Refresh)));
		SetRows(list.Select(c => RowVm.FromCollection(c, prefix)).ToList(), Loc.T("Здесь пока пусто."));
	}

	private void SetRows(List<RowVm> rows, string emptyText)
	{
		_rows = rows;
		ApplyFilter();
		ShowStatus(rows.Count == 0 ? emptyText : "");
		MarkCurrent();
	}

	private void ApplyFilter()
	{
		string f = _filter.Text.Trim();
		_list.ItemsSource = f.Length == 0 ? _rows : _rows.Where(r => r.Title.Contains(f, StringComparison.CurrentCultureIgnoreCase) || r.Subtitle.Contains(f, StringComparison.CurrentCultureIgnoreCase)).ToList();
	}

	private void MarkCurrent()
	{
		string? id = _player.Current?.Id;
		foreach (RowVm row in _rows)
		{
			row.IsCurrent = id != null && row.Track?.Id == id;
		}
	}

	private void ShowHistory()
	{
		BeginList(Loc.T("История"), "🕘", null);
		List<MusicTrack> tracks = _player.Stats.History.Select(r => r.ToTrack()).ToList();
		SetTracks(tracks, Loc.T("История"));
		if (tracks.Count == 0)
		{
			ShowStatus(Loc.T("Здесь появятся треки, которые вы слушали в Metamorph."));
			return;
		}
		_headerButtons.Children.Add(Spaced(Danger(Btn(Loc.T("🗑  Очистить"), delegate
		{
			if (MetaDialog.Show(this, Loc.T("Очистить историю прослушиваний?"), Loc.T("Музыка"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
			{
				_player.ClearHistory();
				Refresh();
			}
		}))));
	}

	private void ShowWave()
	{
		BeginList(Loc.T("Моя волна"), "🌊", null, Loc.F("Настроение: {0} · {1}. Подстраивается под лайки и пропуски.", WaveOptions.LabelOf(WaveOptions.Moods, _cfg.WaveMood), WaveOptions.LabelOf(WaveOptions.Diversity, _cfg.WaveDiversity)));
		_filterBox.Visibility = Visibility.Collapsed;
		_headerButtons.Children.Add(Spaced(Btn(_player.IsMyWave ? Loc.T("▶  Перезапустить волну") : Loc.T("▶  Запустить волну"), () => Run(_player.StartWaveAsync), accent: true)));
		_headerButtons.Children.Add(Spaced(Btn(Loc.T("⚙  Настроение"), () => Navigate(Section.Settings), tip: Loc.T("Настройки → «Моя волна»"))));
		ShowWaveQueue();
	}

	private void ShowWaveQueue()
	{
		if (_section != Section.Wave || _page.Visibility == Visibility.Visible || _back.Count > 0)
		{
			return;
		}
		if (!_player.IsMyWave)
		{
			_rows = new List<RowVm>();
			_list.ItemsSource = null;
			ShowStatus(Loc.T("Нажмите «Запустить волну» — Яндекс подберёт музыку под ваш вкус."));
			return;
		}
		_viewTracks = Array.Empty<MusicTrack>();
		_rows = QueueRows(200);
		ApplyFilter();
		ShowStatus(_rows.Count == 0 ? Loc.T("Волна подбирает треки…") : "");
	}

	private List<RowVm> QueueRows(int max)
	{
		PlayQueue q = _player.Queue;
		return q.UpcomingIndices(max).Select((index, n) =>
		{
			MusicTrack t = q.Items[index];
			RowVm row = RowVm.FromTrack(t, 0, _player.IsLiked(t));
			row.QueueIndex = index;
			row.IsCurrent = n == 0;
			return row;
		}).ToList();
	}

	private void ShowSearch()
	{
		BeginList(Loc.T("Поиск"), "🔍", null, Loc.T("Треки, альбомы, исполнители и плейлисты Яндекс Музыки"));
		_filterBox.Visibility = Visibility.Collapsed;
		TextBox box = new TextBox
		{
			Width = 380.0,
			Text = _lastQuery
		};
		StyleBox(box);
		box.KeyDown += (_, e) =>
		{
			if (e.Key == Key.Return)
			{
				e.Handled = true;
				Run(() => SearchAsync(box.Text));
			}
		};
		_headerButtons.Children.Add(Spaced(box));
		_headerButtons.Children.Add(Spaced(Btn(Loc.T("Найти"), () => Run(() => SearchAsync(box.Text)), accent: true)));
		if (_lastQuery.Length > 0)
		{
			Run(() => SearchAsync(_lastQuery));
		}
		else
		{
			ShowStatus(Loc.T("Введите запрос и нажмите Enter."));
		}
		Dispatcher.BeginInvoke(new Action(() => box.Focus()), DispatcherPriority.Input);
	}

	private async Task SearchAsync(string query)
	{
		query = query.Trim();
		YandexMusicClient? y = _player.Yandex;
		if (query.Length == 0 || y == null)
		{
			return;
		}
		_lastQuery = query;
		int token = ++_viewToken;
		_rows = new List<RowVm>();
		_list.ItemsSource = null;
		ShowStatus(Loc.F("Ищу «{0}»…", query));
		MusicSearchResult r = await y.SearchAsync(query);
		if (token != _viewToken)
		{
			return;
		}
		_viewTracks = r.Tracks;
		_viewTitle = Loc.F("Поиск: {0}", query);
		List<RowVm> rows = new List<RowVm>();
		rows.AddRange(r.Tracks.Select((t, i) => RowVm.FromTrack(t, i + 1, _player.IsLiked(t))));
		rows.AddRange(r.Artists.Select(c => RowVm.FromCollection(c, Loc.T("Исполнитель"))));
		rows.AddRange(r.Albums.Select(c => RowVm.FromCollection(c, Loc.T("Альбом"))));
		rows.AddRange(r.Playlists.Select(c => RowVm.FromCollection(c, Loc.T("Плейлист"))));
		_headerSub.Text = Loc.F("Треков: {0} · исполнителей: {1} · альбомов: {2} · плейлистов: {3}", r.Tracks.Count, r.Artists.Count, r.Albums.Count, r.Playlists.Count);
		SetRows(rows, Loc.T("Ничего не нашлось."));
	}

	// ---------- события списка и клавиатура ----------

	private void OnListDoubleClick(object sender, MouseButtonEventArgs e)
	{
		// Двойной клик по имени исполнителя — это переход к нему, а не запуск трека.
		if (ArtistLinks.IsLink(e.OriginalSource))
		{
			return;
		}
		RowVm? row = RowAt(_list, e);
		if (row?.Track is MusicTrack track)
		{
			PlayRow(row, track);
		}
	}

	private void OnListClick(object sender, MouseButtonEventArgs e)
	{
		if (RowAt(_list, e)?.Payload is MusicCollection c)
		{
			OpenCollection(c);
		}
	}

	private void OnListKey(object sender, KeyEventArgs e)
	{
		if (e.Key != Key.Return || _list.SelectedItem is not RowVm row)
		{
			return;
		}
		e.Handled = true;
		if (row.Payload is MusicCollection c)
		{
			OpenCollection(c);
		}
		else if (row.Track is MusicTrack track)
		{
			PlayRow(row, track);
		}
	}

	private void PlayRow(RowVm row, MusicTrack track)
	{
		if (row.QueueIndex >= 0)
		{
			int index = row.QueueIndex;
			Run(() => _player.JumpToAsync(index));
			return;
		}
		PlayFrom(_viewTracks, track, _viewTitle);
	}

	private void PlayFrom(IReadOnlyList<MusicTrack> list, MusicTrack track, string title)
	{
		int i = -1;
		for (int k = 0; k < list.Count; k++)
		{
			if (ReferenceEquals(list[k], track))
			{
				i = k;
				break;
			}
		}
		if (i < 0)
		{
			Run(() => _player.PlayListAsync(new[] { track }, 0, title));
			return;
		}
		Run(() => _player.PlayListAsync(list, i, title));
	}

	private void OnPreviewKey(object sender, KeyEventArgs e)
	{
		Key key = e.Key == Key.System ? e.SystemKey : e.Key;
		bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
		if (ctrl && key == Key.F)
		{
			Navigate(Section.Search);
			e.Handled = true;
			return;
		}
		if (key == Key.Escape && CloseOpenPopup())
		{
			e.Handled = true;
			return;
		}
		if (Keyboard.FocusedElement is TextBox)
		{
			return;
		}
		bool handled = true;
		if (key == Key.Space)
		{
			_player.TogglePlay();
		}
		else if (ctrl && key == Key.Right)
		{
			Run(() => _player.NextAsync(userSkip: true));
		}
		else if (ctrl && key == Key.Left)
		{
			Run(_player.PreviousAsync);
		}
		else if (ctrl && key == Key.Up)
		{
			ChangeVolume(0.05);
		}
		else if (ctrl && key == Key.Down)
		{
			ChangeVolume(-0.05);
		}
		else if (ctrl && key == Key.L)
		{
			Run(ToggleLikeCurrentAsync);
		}
		else if (ctrl && key == Key.M)
		{
			MusicHub.ToggleMini();
		}
		else if (key == Key.OemOpenBrackets)
		{
			_player.SetRate(_player.Rate - 0.05);
		}
		else if (key == Key.OemCloseBrackets)
		{
			_player.SetRate(_player.Rate + 0.05);
		}
		else if (key == Key.F5)
		{
			Refresh();
		}
		else if (key == Key.Back || (key == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt))
		{
			GoBack();
		}
		else
		{
			handled = false;
		}
		e.Handled = handled;
	}

	// ---------- вспомогательное ----------

	private Task ToggleLikeCurrentAsync()
	{
		MusicTrack? t = _player.Current;
		return t == null ? Task.CompletedTask : _player.ToggleLikeAsync(t);
	}

	private async void Run(Func<Task> work)
	{
		try
		{
			await work();
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка: " + ex.Message);
			Toast(ex.Message);
		}
	}

	// Кнопка окна — компонент Components/MusicButton.cs (2.0); метод оставлен, вызовы по всему окну не менялись.
	private static Button Btn(string text, Action click, bool transparent = false, string? tip = null, bool accent = false)
	{
		return Metamorph.App.Music.Components.MusicButton.Create(text, click, transparent, tip, accent);
	}

	// Деструктивные действия (выход, сброс, очистка) — красноватые, чтобы не путать с обычными.
	private static Button Danger(Button b)
	{
		Color red = Color.FromRgb(0xE5, 0x48, 0x4D);
		b.Foreground = new SolidColorBrush(red);
		b.Background = new SolidColorBrush(Color.FromArgb(0x26, red.R, red.G, red.B));
		return b;
	}

	private static void Square(Button b, double fontSize)
	{
		b.Width = 40.0;
		b.Height = 40.0;
		b.Padding = new Thickness(0.0);
		b.FontSize = fontSize;
	}

	private static T Spaced<T>(T element) where T : FrameworkElement
	{
		element.Margin = new Thickness(0.0, 0.0, 8.0, 8.0);
		if (element is Button b)
		{
			b.Padding = new Thickness(16.0, 8.0, 16.0, 8.0);
		}
		return element;
	}

	private static MenuItem MenuItem(string header, Action click)
	{
		MenuItem item = new MenuItem { Header = header };
		item.Click += delegate
		{
			click();
		};
		return item;
	}

	private static TextBlock Para(string text, bool fg = false, double top = 0.0)
	{
		return new TextBlock
		{
			Text = text,
			TextWrapping = TextWrapping.Wrap,
			Foreground = fg ? MusicTheme.Fg : MusicTheme.Muted,
			Margin = new Thickness(0.0, top, 0.0, 8.0),
			LineHeight = 20.0
		};
	}

	private static TextBlock Caption(string text)
	{
		return new TextBlock
		{
			Text = text,
			FontSize = 16.0,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(0.0, 18.0, 0.0, 8.0)
		};
	}

	private static void StyleBox(TextBox box)
	{
		box.Background = MusicTheme.Surface;
		box.Foreground = MusicTheme.Fg;
		box.CaretBrush = MusicTheme.Fg;
		box.BorderThickness = new Thickness(0.0);
		box.Padding = new Thickness(10.0, 7.0, 10.0, 7.0);
		box.VerticalContentAlignment = VerticalAlignment.Center;
	}

	private static void SetupList(ListBox list)
	{
		list.Background = Brushes.Transparent;
		list.BorderThickness = new Thickness(0.0);
		list.Foreground = MusicTheme.Fg;
		list.HorizontalContentAlignment = HorizontalAlignment.Stretch;
		list.ItemContainerStyle = MusicTheme.ItemStyle;
		list.ItemTemplate = MusicTheme.RowTemplate;
		ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
		VirtualizingPanel.SetIsVirtualizing(list, true);
		VirtualizingPanel.SetVirtualizationMode(list, VirtualizationMode.Recycling);
		VirtualizingPanel.SetScrollUnit(list, ScrollUnit.Pixel);
	}

	private static RowVm? RowAt(ListBox list, MouseEventArgs e)
	{
		if (e.OriginalSource is not DependencyObject source)
		{
			return null;
		}
		return (ItemsControl.ContainerFromElement(list, source) as ListBoxItem)?.DataContext as RowVm;
	}

	private static void Add(Grid grid, UIElement element, int column)
	{
		Grid.SetColumn(element, column);
		grid.Children.Add(element);
	}

	// Плавная прокрутка (карусели главной, текст песни).
	private static void AnimateScroll(ScrollViewer viewer, double to, bool horizontal, double ms = 320.0)
	{
		double max = horizontal ? viewer.ScrollableWidth : viewer.ScrollableHeight;
		to = Math.Clamp(to, 0.0, Math.Max(0.0, max));
		double from = horizontal ? viewer.HorizontalOffset : viewer.VerticalOffset;
		if (Math.Abs(to - from) < 0.5)
		{
			return;
		}
		DateTime start = DateTime.UtcNow;
		DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15.0) };
		timer.Tick += delegate
		{
			double k = Math.Min(1.0, (DateTime.UtcNow - start).TotalMilliseconds / ms);
			double eased = 1.0 - Math.Pow(1.0 - k, 3.0);
			double value = from + (to - from) * eased;
			if (horizontal)
			{
				viewer.ScrollToHorizontalOffset(value);
			}
			else
			{
				viewer.ScrollToVerticalOffset(value);
			}
			if (k >= 1.0)
			{
				timer.Stop();
			}
		};
		timer.Start();
	}

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

	private void DarkTitleBar()
	{
		if (!MusicTheme.IsDark)
		{
			return;
		}
		try
		{
			IntPtr hwnd = new WindowInteropHelper(this).Handle;
			int on = 1;
			if (DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int)) != 0)
			{
				DwmSetWindowAttribute(hwnd, 19, ref on, sizeof(int));
			}
		}
		catch
		{
		}
	}
}
