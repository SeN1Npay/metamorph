using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Music;

// Полноэкранный «Сейчас играет»: огромная обложка в «живой капле», аврора цвета трека, текст-караоке.
// Режим «покой» (idle) включается сам, если долго не трогать ПК, и закрывается от любого движения.
internal sealed class NowPlayingWindow : Window
{
	private const double CoverSize = 400.0;

	private static NowPlayingWindow? _instance;

	private readonly MusicPlayer _player;
	private readonly bool _idle;
	private readonly SolidColorBrush _live = new SolidColorBrush(MusicTheme.Accent.Color);
	private readonly SolidColorBrush _live2 = new SolidColorBrush(MusicTheme.Accent.Color);
	private readonly Image _bg = new Image { Stretch = Stretch.UniformToFill, Opacity = 0.45, IsHitTestVisible = false };
	private readonly Image _cover = new Image { Stretch = Stretch.UniformToFill };
	private readonly TextBlock _title = new TextBlock();
	private readonly TextBlock _artist = new TextBlock();
	private readonly TextBlock _album = new TextBlock();
	private readonly TextBlock _pos = new TextBlock();
	private readonly TextBlock _dur = new TextBlock();
	private readonly TextBlock _clock = new TextBlock();
	private readonly TextBlock _playGlyph = new TextBlock();
	private readonly WaveSlider _wave = new WaveSlider();
	private readonly StackPanel _lyrics = new StackPanel();
	private readonly ScrollViewer _lyricsScroll = new ScrollViewer();
	private readonly List<TextBlock> _lines = new List<TextBlock>();
	private readonly DispatcherTimer _tick = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(60.0) };
	private readonly Grid _content = new Grid();
	private readonly StackPanel _chrome = new StackPanel();
	private Button _like = new Button();
	private RotateTransform? _spin;
	private MusicLyrics? _lyricsData;
	private string? _trackKey;
	private int _line = -1;
	private double _scrollTarget;
	private bool _seeking;
	private Point? _mouseStart;
	private DateTime _lastMove = DateTime.UtcNow;
	private DateTime _opened = DateTime.UtcNow;
	private bool _closing;
	private bool _chromeDim;
	private Border? _escHint;

	public static bool IsOpen => _instance != null;

	public static void Toggle(bool idle)
	{
		try
		{
			if (_instance != null)
			{
				if (!idle)
				{
					_instance.Dismiss();
				}
				return;
			}
			MusicPlayer player = MusicHub.Player;
			if (idle && !player.IsPlaying)
			{
				return;
			}
			NowPlayingWindow window = new NowPlayingWindow(player, idle);
			_instance = window;
			window.Closed += delegate
			{
				_instance = null;
			};
			window.Show();
			if (!idle)
			{
				window.Activate();
			}
		}
		catch (Exception ex)
		{
			Log.Error("Полноэкранный плеер", ex);
		}
	}

	private NowPlayingWindow(MusicPlayer player, bool idle)
	{
		MusicStringsB.Ensure();
		_player = player;
		_idle = idle;
		MusicTheme.Load(player.Settings);
		MusicTheme.Apply(Resources);
		Title = Loc.T("Metamorph — сейчас играет");
		WindowStyle = WindowStyle.None;
		ResizeMode = ResizeMode.NoResize;
		Topmost = true;
		ShowInTaskbar = !idle;
		Background = MusicTheme.Bg;
		Foreground = MusicTheme.Fg;
		FontSize = 14.0;
		UseLayoutRounding = true;
		WindowStartupLocation = WindowStartupLocation.Manual;
		PlaceOn(System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position));
		Content = Build();
		_tick.Tick += delegate
		{
			Tick();
		};
		Loaded += delegate
		{
			WindowState = WindowState.Maximized;
			Tick();
			_tick.Start();
			Motion.SpringIn(_content);
			_escHint?.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, new Duration(TimeSpan.FromMilliseconds(600.0))) { BeginTime = TimeSpan.FromSeconds(3.5) });
		};
		Closed += delegate
		{
			_tick.Stop();
		};
		PreviewKeyDown += OnKey;
		PreviewMouseMove += OnMouseMove;
		PreviewMouseDown += delegate
		{
			if (_idle)
			{
				Dismiss();
			}
		};
	}

	private void PlaceOn(System.Windows.Forms.Screen screen)
	{
		double scale = SystemParameters.PrimaryScreenWidth / Math.Max(1, System.Windows.Forms.Screen.PrimaryScreen?.Bounds.Width ?? 1);
		System.Drawing.Rectangle b = screen.Bounds;
		Left = b.Left * scale;
		Top = b.Top * scale;
		Width = b.Width * scale;
		Height = b.Height * scale;
	}

	private void NextScreen()
	{
		System.Windows.Forms.Screen[] screens = System.Windows.Forms.Screen.AllScreens;
		if (screens.Length < 2)
		{
			return;
		}
		System.Windows.Forms.Screen current = System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle);
		int index = Array.FindIndex(screens, s => s.DeviceName == current.DeviceName);
		WindowState = WindowState.Normal;
		PlaceOn(screens[(index + 1) % screens.Length]);
		WindowState = WindowState.Maximized;
	}

	private UIElement Build()
	{
		Grid root = new Grid();
		RenderOptions.SetBitmapScalingMode(_bg, BitmapScalingMode.Linear);
		root.Children.Add(_bg);
		if (!Motion.Reduced && !Metamorph.App.Infrastructure.PowerSaver.Active)
		{
			Canvas aurora = Aurora.Build(_live, _live2, MusicTheme.Accent);
			aurora.Opacity = 0.75;
			root.Children.Add(aurora);
		}
		Color bg = MusicTheme.Bg.Color;
		root.Children.Add(new Border
		{
			IsHitTestVisible = false,
			Background = new LinearGradientBrush(Color.FromArgb(60, bg.R, bg.G, bg.B), Color.FromArgb(200, bg.R, bg.G, bg.B), 90.0)
		});
		MusicStage land = new MusicStage(_live, _live2);
		StageMeta meta = new StageMeta(() => _player.IsPlaying) { Width = 260.0, Height = 460.0, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom };
		root.SizeChanged += delegate
		{
			land.Ground = root.ActualHeight * 0.88;
			meta.Margin = new Thickness(24.0, 0.0, 0.0, root.ActualHeight * 0.08);
		};
		root.Children.Add(land);
		root.Children.Add(meta);
		_content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		_content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		_content.Margin = new Thickness(60.0, 50.0, 60.0, 50.0);
		_content.Opacity = 0.0;
		_content.RenderTransformOrigin = new Point(0.5, 0.5);
		_content.RenderTransform = new ScaleTransform(0.94, 0.94);
		_content.Children.Add(BuildPlayer());
		UIElement lyrics = BuildLyrics();
		Grid.SetColumn(lyrics, 1);
		_content.Children.Add(lyrics);
		root.Children.Add(_content);
		_clock.FontSize = 64.0;
		_clock.FontWeight = FontWeights.Light;
		_clock.Margin = new Thickness(60.0, 0.0, 0.0, 40.0);
		_clock.HorizontalAlignment = HorizontalAlignment.Left;
		_clock.VerticalAlignment = VerticalAlignment.Bottom;
		_clock.Opacity = 0.85;
		_clock.Visibility = _idle ? Visibility.Visible : Visibility.Collapsed;
		System.Windows.Documents.Typography.SetNumeralAlignment(_clock, FontNumeralAlignment.Tabular);
		root.Children.Add(_clock);
		_chrome.Orientation = Orientation.Horizontal;
		_chrome.HorizontalAlignment = HorizontalAlignment.Right;
		_chrome.VerticalAlignment = VerticalAlignment.Top;
		_chrome.Margin = new Thickness(0.0, 18.0, 22.0, 0.0);
		if (System.Windows.Forms.Screen.AllScreens.Length > 1)
		{
			_chrome.Children.Add(ChromeButton("🖥", NextScreen, Loc.T("На другой монитор (витрина)")));
		}
		_chrome.Children.Add(ChromeButton("🎵", delegate
		{
			Dismiss();
			MusicHub.Show();
		}, Loc.T("Открыть плеер")));
		_chrome.Children.Add(ChromeButton("✕", Dismiss, Loc.T("Закрыть (Esc)")));
		_chrome.Visibility = _idle ? Visibility.Collapsed : Visibility.Visible;
		root.Children.Add(_chrome);
		if (!_idle)
		{
			_escHint = new Border
			{
				Background = MusicTheme.Alpha(MusicTheme.Surface, 0.85),
				CornerRadius = new CornerRadius(16.0),
				Padding = new Thickness(16.0, 8.0, 16.0, 8.0),
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Top,
				Margin = new Thickness(0.0, 24.0, 0.0, 0.0),
				IsHitTestVisible = false,
				Child = new TextBlock { Text = Loc.T("Esc — выход"), FontSize = 14.0, Foreground = MusicTheme.Fg }
			};
			root.Children.Add(_escHint);
		}
		return root;
	}

	private UIElement BuildPlayer()
	{
		StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Width = 560.0 };
		Grid art = new Grid { Width = 560.0, Height = 520.0 };
		if (_player.Settings.Visualizer && !Metamorph.App.Infrastructure.PowerSaver.Active)
		{
			art.Children.Add(new SpectrumBlob
			{
				Inner = AlphaColorConverter.Glow(_live, 0.7, 0.45),
				Outer = AlphaColorConverter.Glow(_live2, 0.45, 0.2),
				IsPlaying = () => _player.IsPlaying
			});
		}
		CoverShape shape = CoverShapes.ForNowPlaying();
		Grid coverInner = new Grid();
		coverInner.Children.Add(new TextBlock { Text = "♪", FontSize = 120.0, Foreground = MusicTheme.Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
		coverInner.Children.Add(_cover);
		if (shape == CoverShape.Vinyl)
		{
			coverInner.Children.Add(CoverShapes.VinylOverlay(CoverSize));
		}
		_spin = new RotateTransform();
		Border coverBox = new Border
		{
			Width = CoverSize,
			Height = CoverSize,
			Background = MusicTheme.Surface,
			Clip = CoverShapes.Get(shape, CoverSize),
			Child = coverInner,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = _spin
		};
		art.Children.Add(coverBox);
		sp.Children.Add(art);
		_title.FontSize = 38.0;
		_title.FontFamily = Metamorph.App.Infrastructure.Surfaces.Display;
		_title.TextAlignment = TextAlignment.Center;
		_title.TextWrapping = TextWrapping.Wrap;
		_title.MaxHeight = 104.0;
		_artist.FontSize = 19.0;
		_artist.Opacity = 0.8;
		_artist.TextAlignment = TextAlignment.Center;
		_artist.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
		_album.FontSize = 13.0;
		_album.Foreground = MusicTheme.Muted;
		_album.TextAlignment = TextAlignment.Center;
		_album.Margin = new Thickness(0.0, 2.0, 0.0, 14.0);
		sp.Children.Add(_title);
		sp.Children.Add(_artist);
		sp.Children.Add(_album);
		_wave.WaveBrush = _live;
		_wave.TrackBrush = MusicTheme.Alpha(MusicTheme.Fg, 0.25);
		_wave.ThumbBrush = MusicTheme.Fg;
		_wave.Wavy = _player.Settings.WavyProgress;
		_wave.Height = 30.0;
		_wave.DragStarted += delegate
		{
			_seeking = true;
		};
		_wave.Dragging += v =>
		{
			_pos.Text = MusicFormat.Time(TimeSpan.FromSeconds(v));
		};
		_wave.Seeked += v =>
		{
			_player.Seek(TimeSpan.FromSeconds(v));
			_seeking = false;
		};
		sp.Children.Add(_wave);
		Grid times = new Grid();
		foreach (TextBlock t in new[] { _pos, _dur })
		{
			t.Foreground = MusicTheme.Muted;
			t.FontSize = 12.0;
			System.Windows.Documents.Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular);
			times.Children.Add(t);
		}
		_dur.HorizontalAlignment = HorizontalAlignment.Right;
		sp.Children.Add(times);
		StackPanel controls = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0.0, 14.0, 0.0, 0.0) };
		controls.Children.Add(CtlButton("⏮", () => Run(_player.PreviousAsync), 52.0));
		Path cookie = new Path
		{
			Data = CoverShapes.Get(CoverShape.Cookie, 80.0),
			Fill = MusicTheme.Fg,
			Width = 80.0,
			Height = 80.0
		};
		_playGlyph.FontSize = 26.0;
		_playGlyph.Foreground = MusicTheme.Bg;
		_playGlyph.HorizontalAlignment = HorizontalAlignment.Center;
		_playGlyph.VerticalAlignment = VerticalAlignment.Center;
		Grid playContent = new Grid();
		playContent.Children.Add(cookie);
		playContent.Children.Add(_playGlyph);
		Button play = new Button { Content = playContent, Width = 86.0, Height = 86.0, Background = Brushes.Transparent, Padding = new Thickness(0.0), Margin = new Thickness(18.0, 0.0, 18.0, 0.0) };
		play.Click += delegate
		{
			_player.TogglePlay();
			Motion.Pop(play, 0.9);
		};
		controls.Children.Add(play);
		controls.Children.Add(CtlButton("⏭", () => Run(() => _player.NextAsync(userSkip: true)), 52.0));
		_like = CtlButton("♡", () => Run(() => _player.Current == null ? Task.CompletedTask : _player.ToggleLikeAsync(_player.Current)), 52.0);
		_like.Click += delegate
		{
			Motion.Pop(_like, 1.45);
			UiSounds.Click();
		};
		controls.Children.Add(_like);
		sp.Children.Add(controls);
		return sp;
	}

	private UIElement BuildLyrics()
	{
		_lyrics.Margin = new Thickness(20.0, 260.0, 20.0, 320.0);
		_lyricsScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
		_lyricsScroll.Content = _lyrics;
		_lyricsScroll.IsHitTestVisible = !_idle;
		LinearGradientBrush fade = new LinearGradientBrush { StartPoint = new Point(0.5, 0.0), EndPoint = new Point(0.5, 1.0) };
		fade.GradientStops.Add(new GradientStop(Colors.Transparent, 0.0));
		fade.GradientStops.Add(new GradientStop(Colors.Black, 0.18));
		fade.GradientStops.Add(new GradientStop(Colors.Black, 0.82));
		fade.GradientStops.Add(new GradientStop(Colors.Transparent, 1.0));
		_lyricsScroll.OpacityMask = fade;
		return _lyricsScroll;
	}

	private static Button CtlButton(string text, Action click, double size)
	{
		Button b = new Button { Content = Metamorph.App.Music.Components.MusicButton.Glyph(text), Width = size, Height = size, FontSize = 22.0, Padding = new Thickness(0.0), Background = Brushes.Transparent, Margin = new Thickness(4.0, 0.0, 4.0, 0.0) };
		b.Click += delegate
		{
			click();
		};
		return b;
	}

	private static Button ChromeButton(string text, Action click, string tip)
	{
		Button b = CtlButton(text, click, 44.0);
		b.FontSize = 17.0;
		b.ToolTip = tip;
		return b;
	}

	private async void Run(Func<Task> work)
	{
		try
		{
			await work();
		}
		catch (Exception ex)
		{
			Log.Warn("Полноэкранный плеер: " + ex.Message);
		}
	}

	private void Tick()
	{
		MusicTrack? t = _player.Current;
		string key = t?.Key ?? "";
		if (key != _trackKey)
		{
			_trackKey = key;
			OnTrack(t);
		}
		TimeSpan duration = _player.Duration;
		TimeSpan position = _player.Position;
		_wave.Maximum = Math.Max(1.0, duration.TotalSeconds);
		_wave.Playing = _player.IsPlaying;
		if (!_seeking)
		{
			_wave.Value = position.TotalSeconds;
			_pos.Text = MusicFormat.Time(position);
		}
		_dur.Text = MusicFormat.Time(duration);
		string glyph = _player.IsPlaying ? "⏸" : "▶";
		if (_playGlyph.Text != glyph)
		{
			_playGlyph.Text = glyph;
			_playGlyph.Margin = glyph == "▶" ? new Thickness(5.0, 0.0, 0.0, 2.0) : new Thickness(0.0);
			Spin(_player.IsPlaying && CoverShapes.ForNowPlaying() == CoverShape.Vinyl);
		}
		bool liked = _player.IsLiked(t);
		_like.Content = Metamorph.App.Music.Components.MusicButton.Glyph(liked ? "♥" : "♡");
		_like.Foreground = liked ? _live : MusicTheme.Fg;
		_clock.Text = DateTime.Now.ToString("HH:mm", Loc.Culture) + "\n" + DateTime.Now.ToString("dddd, d MMMM", Loc.Culture);
		UpdateLyrics(position);
		// Кнопки не прячем полностью: ✕ остаётся полупрозрачным и кликабельным.
		if (!_idle && !_chromeDim && (DateTime.UtcNow - _lastMove).TotalSeconds > 3.0)
		{
			_chromeDim = true;
			_chrome.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.35, new Duration(TimeSpan.FromMilliseconds(400.0))));
			Cursor = Cursors.None;
		}
		if (_idle && !_player.IsPlaying && (DateTime.UtcNow - _opened).TotalSeconds > 5.0)
		{
			Dismiss();
		}
	}

	private void Spin(bool on)
	{
		if (_spin == null)
		{
			return;
		}
		double angle = _spin.Angle % 360.0;
		_spin.BeginAnimation(RotateTransform.AngleProperty, on ? new DoubleAnimation(angle, angle + 360.0, new Duration(TimeSpan.FromSeconds(12.0))) { RepeatBehavior = RepeatBehavior.Forever } : new DoubleAnimation(angle, angle + 20.0, new Duration(TimeSpan.FromMilliseconds(800.0))) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
	}

	private void OnTrack(MusicTrack? track)
	{
		_title.Text = track?.FullTitle ?? Loc.T("Ничего не играет");
		if (_idle)
		{
			// В режиме заставки любой клик закрывает окно — ссылки там не нужны.
			_artist.Text = track?.ArtistText ?? "";
		}
		else
		{
			ArtistLinks.Fill(_artist, track, track?.ArtistText ?? "", _live, before: Dismiss);
		}
		_album.Text = track?.AlbumTitle ?? "";
		_cover.Source = CoverCache.Get(track?.Cover(1000), 800);
		_bg.Source = CoverCache.Get(track?.Cover(50), 24);
		Motion.Pop(_title, 1.04);
		ColorTools.FromCover(CoverCache.Get(track?.Cover(50), 24), color =>
		{
			ColorTools.AnimateTo(_live, ColorTools.Vivid(color, MusicTheme.IsDark));
			ColorTools.AnimateTo(_live2, ColorTools.Vivid(color, MusicTheme.IsDark, 48.0));
		});
		LoadLyrics(track);
	}

	private async void LoadLyrics(MusicTrack? track)
	{
		_lyricsData = null;
		_line = -1;
		_lines.Clear();
		_lyrics.Children.Clear();
		if (track == null || _player.Yandex == null)
		{
			return;
		}
		string key = track.Key;
		MusicLyrics? lyrics = null;
		try
		{
			lyrics = await _player.GetLyricsAsync(track);
		}
		catch (Exception ex)
		{
			Log.Warn("Полноэкранный плеер: текст — " + ex.Message);
		}
		if (key != _trackKey)
		{
			return;
		}
		if (lyrics == null || lyrics.Lines.Count == 0)
		{
			_lyrics.Children.Add(new TextBlock { Text = "♪", FontSize = 64.0, Foreground = MusicTheme.Muted, Opacity = 0.5 });
			_lyrics.Children.Add(new TextBlock { Text = Loc.T("Текста нет — просто слушайте"), FontSize = 22.0, Foreground = MusicTheme.Muted });
			return;
		}
		_lyricsData = lyrics;
		foreach (LyricLine line in lyrics.Lines)
		{
			TextBlock block = new TextBlock
			{
				Text = line.Text.Length == 0 ? "♪" : line.Text,
				FontSize = lyrics.Synced ? 30.0 : 22.0,
				FontWeight = FontWeights.Bold,
				TextWrapping = TextWrapping.Wrap,
				Opacity = lyrics.Synced ? 0.32 : 0.85,
				Margin = new Thickness(0.0, 10.0, 0.0, 10.0),
				RenderTransformOrigin = new Point(0.0, 0.5),
				RenderTransform = new ScaleTransform(1.0, 1.0)
			};
			if (lyrics.Synced && line.Time.HasValue && !_idle)
			{
				TimeSpan at = line.Time.Value;
				block.Cursor = Cursors.Hand;
				block.MouseLeftButtonUp += delegate
				{
					_player.Seek(at);
				};
			}
			_lyrics.Children.Add(block);
			_lines.Add(block);
		}
		_lyricsScroll.ScrollToTop();
		_scrollTarget = 0.0;
	}

	private void UpdateLyrics(TimeSpan position)
	{
		if (Math.Abs(_lyricsScroll.VerticalOffset - _scrollTarget) > 0.5)
		{
			_lyricsScroll.ScrollToVerticalOffset(_lyricsScroll.VerticalOffset + (_scrollTarget - _lyricsScroll.VerticalOffset) * 0.16);
		}
		if (_lyricsData == null || !_lyricsData.Synced)
		{
			return;
		}
		int index = LyricsParser.IndexAt(_lyricsData.Lines, position + TimeSpan.FromMilliseconds(250.0));
		if (index == _line || index >= _lines.Count)
		{
			return;
		}
		if (_line >= 0 && _line < _lines.Count)
		{
			Highlight(_lines[_line], on: false);
		}
		_line = index;
		if (index < 0)
		{
			return;
		}
		TextBlock current = _lines[index];
		Highlight(current, on: true);
		try
		{
			Point at = current.TranslatePoint(new Point(0.0, 0.0), _lyrics);
			_scrollTarget = Math.Clamp(at.Y - _lyricsScroll.ViewportHeight * 0.38 + 260.0, 0.0, Math.Max(0.0, _lyricsScroll.ScrollableHeight));
		}
		catch (InvalidOperationException)
		{
		}
	}

	private void Highlight(TextBlock block, bool on)
	{
		Duration time = new Duration(TimeSpan.FromMilliseconds(320.0));
		block.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(on ? 1.0 : 0.32, time));
		block.Foreground = on ? (Brush)_live : MusicTheme.Fg;
		if (block.RenderTransform is ScaleTransform scale)
		{
			DoubleAnimation grow = new DoubleAnimation(on ? 1.06 : 1.0, time) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.4 } };
			scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
			scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
		}
	}

	private void OnMouseMove(object sender, MouseEventArgs e)
	{
		Point p = e.GetPosition(this);
		if (_idle)
		{
			if (_mouseStart == null)
			{
				_mouseStart = p;
			}
			else if ((p - _mouseStart.Value).Length > 8.0 && (DateTime.UtcNow - _opened).TotalSeconds > 1.0)
			{
				Dismiss();
			}
			return;
		}
		_lastMove = DateTime.UtcNow;
		if (_chromeDim)
		{
			_chromeDim = false;
			_chrome.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1.0, new Duration(TimeSpan.FromMilliseconds(200.0))));
		}
		Cursor = null;
	}

	private void OnKey(object sender, KeyEventArgs e)
	{
		if (_idle)
		{
			Dismiss();
			return;
		}
		switch (e.Key)
		{
		case Key.Escape:
			Dismiss();
			break;
		case Key.Space:
			_player.TogglePlay();
			break;
		case Key.Right:
			_player.Seek(_player.Position + TimeSpan.FromSeconds(5.0));
			break;
		case Key.Left:
			_player.Seek(_player.Position - TimeSpan.FromSeconds(5.0));
			break;
		default:
			return;
		}
		e.Handled = true;
	}

	public void Dismiss()
	{
		if (_closing)
		{
			return;
		}
		_closing = true;
		DoubleAnimation fade = new DoubleAnimation(0.0, new Duration(TimeSpan.FromMilliseconds(220.0)));
		fade.Completed += delegate
		{
			Close();
		};
		if (Content is UIElement root)
		{
			root.BeginAnimation(UIElement.OpacityProperty, fade);
		}
		else
		{
			Close();
		}
	}
}
