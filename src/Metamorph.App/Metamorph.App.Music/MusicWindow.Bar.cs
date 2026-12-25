using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;
using System.Globalization;

namespace Metamorph.App.Music;

// Колонка-сцена: трек, управление, плавный прогресс и «пилюля» инструментов:
// скорость (Slowed / Nightcore…), таймер сна, громкость, добавить в плейлист, текст, очередь, мини-плеер.
internal sealed partial class MusicWindow
{
	private static readonly Duration FadeOutTime = new Duration(TimeSpan.FromMilliseconds(150.0));
	private static readonly Duration FadeInTime = new Duration(TimeSpan.FromMilliseconds(240.0));

	private readonly Image _bgImage = new Image();
	private readonly Image _barImage = new Image();
	private readonly TextBlock _barTitle = new TextBlock();
	private readonly TextBlock _barArtist = new TextBlock();
	private readonly TextBlock _toast = new TextBlock();
	private readonly TextBlock _pos = new TextBlock();
	private readonly TextBlock _dur = new TextBlock();
	private readonly WaveSlider _progress = new WaveSlider();
	private readonly SolidColorBrush _live = new SolidColorBrush(Colors.MediumPurple);
	private readonly SolidColorBrush _live2 = new SolidColorBrush(Colors.HotPink);
	private readonly TextBlock _playGlyph = new TextBlock();
	private RotateTransform? _playSpin;
	private RotateTransform? _coverSpin;
	private string? _liveKey;
	private readonly Dictionary<Popup, DateTime> _popupClosedAt = new Dictionary<Popup, DateTime>();
	private Grid _barGrid = new Grid();
	private Button _like = new Button();
	private Button _dislike = new Button();
	private Button _trackWave = new Button();
	private Button _play = new Button();
	private Button _shuffle = new Button();
	private Button _repeat = new Button();
	private Button _speedButton = new Button();
	private Button _sleepButton = new Button();
	private Button _volumeButton = new Button();
	private Button _addButton = new Button();
	private Button _lyricsButton = new Button();
	private Button _queueButton = new Button();
	private Popup? _speedPopup;
	private Popup? _sleepPopup;
	private Popup? _volumePopup;
	private Popup? _addPopup;
	private Slider? _rateSlider;
	private Slider? _volumeSlider;
	private TextBlock? _rateText;
	private TextBlock? _sleepText;
	private Button? _cancelSleepButton;
	private TextBlock? _volumeText;
	private bool _updatingRate;
	private bool _seeking;
	private double _beforeMute = 0.8;
	private TimeSpan _sampledPos;
	private DateTime _sampledAt = DateTime.UtcNow;
	private bool _sampledPlaying;
	private int _shownSecond = -1;
	private bool _rendering;
	private string? _shownTrackKey;
	private string? _bgKey;

	private static IEasingFunction EaseOut()
	{
		CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };
		ease.Freeze();
		return ease;
	}

	// ---------- фон из обложки ----------

	private void SetupBackdrop()
	{
		_bgImage.Stretch = Stretch.UniformToFill;
		_bgImage.IsHitTestVisible = false;
		_bgImage.Opacity = 0.0;
		// Крошечная картинка, растянутая с линейной интерполяцией, выглядит как размытие и ничего не стоит GPU.
		RenderOptions.SetBitmapScalingMode(_bgImage, BitmapScalingMode.Linear);
	}

	private void UpdateBackdropCover(MusicTrack? track)
	{
		if (_cfg.BackdropStyle != 1 && _cfg.BackdropStyle != 3)
		{
			return;
		}
		string key = track?.CoverUri ?? "";
		if (key == _bgKey)
		{
			return;
		}
		_bgKey = key;
		ImageSource? image = CoverCache.Get(track?.Cover(50), 24);
		DoubleAnimation fade = new DoubleAnimation(0.0, FadeOutTime);
		fade.Completed += delegate
		{
			if (_bgKey != key)
			{
				return;
			}
			_bgImage.Source = image;
			_bgImage.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(image == null ? 0.0 : (MusicTheme.IsDark ? 0.42 : 0.3), new Duration(TimeSpan.FromMilliseconds(700.0))) { EasingFunction = EaseOut() });
		};
		_bgImage.BeginAnimation(UIElement.OpacityProperty, fade);
	}

	// ---------- построение панели ----------

	private const double StageWidth = 372.0;

	// Левая колонка: обложка висит луной над холмами в цвете трека, Мета танцует перед ней, под землёй управление.
	private UIElement BuildStage()
	{
		Grid grid = new Grid { Width = StageWidth, ClipToBounds = true };
		_barGrid = grid;
		grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
		grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		MusicStage land = new MusicStage(_cfg.DynamicColor ? _live : MusicTheme.Accent, _cfg.DynamicColor ? _live2 : MusicTheme.Accent);
		Grid.SetRowSpan(land, 2);
		grid.Children.Add(land);
		Grid scene = new Grid();
		scene.SizeChanged += delegate
		{
			land.Ground = scene.ActualHeight;
		};
		_barImage.Stretch = Stretch.UniformToFill;
		Border cover = new Border
		{
			Width = 240.0,
			Height = 240.0,
			Background = MusicTheme.Surface,
			Clip = CoverShapes.Get(CoverShapes.ForNowPlaying(), 240.0),
			Child = BarCoverContent(),
			Cursor = Cursors.Hand,
			ToolTip = Loc.T("Открыть текст песни")
		};
		cover.MouseLeftButtonUp += delegate
		{
			ToggleDrawer("lyrics");
		};
		Grid moon = new Grid { Width = 300.0, Height = 300.0 };
		moon.Children.Add(new System.Windows.Shapes.Ellipse { Fill = _cfg.DynamicColor ? _live2 : MusicTheme.Accent, Opacity = 0.28 });
		moon.Children.Add(cover);
		scene.Children.Add(new Viewbox { Child = moon, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(24.0, 22.0, 24.0, 34.0) });
		scene.Children.Add(new StageMeta(() => _player.IsPlaying));
		grid.Children.Add(scene);
		StackPanel below = new StackPanel { Margin = new Thickness(24.0, 14.0, 24.0, 18.0) };
		Grid.SetRow(below, 1);
		grid.Children.Add(below);
		DockPanel left = new DockPanel { LastChildFill = true };
		below.Children.Add(left);
		_like = Btn("♡", () => Run(ToggleLikeCurrentAsync), transparent: true, tip: Loc.T("Нравится (Ctrl+L)"));
		_like.FontSize = 20.0;
		_like.Click += delegate
		{
			Motion.Pop(_like, 1.45);
			UiSounds.Click();
		};
		_like.Padding = new Thickness(8.0, 4.0, 8.0, 4.0);
		_like.VerticalAlignment = VerticalAlignment.Center;
		DockPanel.SetDock(_like, System.Windows.Controls.Dock.Right);
		left.Children.Add(_like);
		if (_cfg.Visualizer && !PowerSaver.Active)
		{
			MiniViz viz = new MiniViz
			{
				Fill = _cfg.DynamicColor ? _live : MusicTheme.Accent,
				IsPlaying = () => _player.IsPlaying,
				Margin = new Thickness(6.0, 0.0, 2.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			};
			DockPanel.SetDock(viz, System.Windows.Controls.Dock.Right);
			left.Children.Add(viz);
		}
		StackPanel text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		_barTitle.FontSize = 23.0;
		_barTitle.FontFamily = Surfaces.Display;
		_barTitle.TextWrapping = TextWrapping.Wrap;
		_barTitle.MaxHeight = 62.0;
		_barTitle.TextTrimming = TextTrimming.CharacterEllipsis;
		_barArtist.FontSize = 13.5;
		_barArtist.Margin = new Thickness(0.0, 3.0, 0.0, 0.0);
		_barArtist.Foreground = MusicTheme.Muted;
		_barArtist.TextTrimming = TextTrimming.CharacterEllipsis;
		_toast.FontSize = 11.0;
		_toast.Foreground = MusicTheme.Red;
		_toast.TextTrimming = TextTrimming.CharacterEllipsis;
		_toast.Visibility = Visibility.Collapsed;
		text.Children.Add(_barTitle);
		text.Children.Add(_barArtist);
		text.Children.Add(_toast);
		left.Children.Add(text);
		StackPanel buttons = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		_repeat = Btn("🔁", _player.CycleRepeat, transparent: true, tip: Loc.T("Повтор: выкл → все → один трек"));
		Button prev = Btn("⏮", () => Run(_player.PreviousAsync), transparent: true, tip: Loc.T("Предыдущий (Ctrl+←)"));
		_play = Btn("▶", _player.TogglePlay, tip: Loc.T("Играть / пауза (пробел)"));
		Button next = Btn("⏭", () => Run(() => _player.NextAsync(userSkip: true)), transparent: true, tip: Loc.T("Следующий (Ctrl+→)"));
		_shuffle = Btn("🔀", () => _player.SetShuffle(!_player.Shuffle), transparent: true, tip: Loc.T("Перемешивание"));
		ToolTipService.SetShowOnDisabled(_shuffle, true);
		_dislike = Btn("👎", () => Run(_player.DislikeCurrentAsync), transparent: true, tip: Loc.T("Не нравится — больше не предлагать в волне"));
		_trackWave = Btn("🌊", StartTrackWaveFromBar, transparent: true, tip: Loc.T("Волна по текущему треку — похожая музыка без конца"));
		foreach (Button b in new[] { _repeat, prev, next, _shuffle, _dislike, _trackWave })
		{
			b.FontSize = 17.0;
			b.Padding = new Thickness(9.0, 9.0, 9.0, 9.0);
			b.VerticalAlignment = VerticalAlignment.Center;
		}
		_play.Width = 60.0;
		_play.Height = 60.0;
		_play.Padding = new Thickness(0.0);
		_play.FontSize = 17.0;
		_play.Background = MusicTheme.Fg;
		_play.Foreground = MusicTheme.Bg;
		_play.Margin = new Thickness(6.0, 0.0, 6.0, 0.0);
		_play.RenderTransformOrigin = new Point(0.5, 0.5);
		_play.RenderTransform = new ScaleTransform(1.0, 1.0);
		SetupPlayButton();
		_play.Click += delegate
		{
			Pulse();
		};
		buttons.Margin = new Thickness(0.0, 8.0, 0.0, 10.0);
		foreach (Button b in new[] { _trackWave, _repeat, prev, _play, next, _shuffle, _dislike })
		{
			buttons.Children.Add(b);
		}
		Grid progress = new Grid { Margin = new Thickness(0.0, 12.0, 0.0, 0.0) };
		progress.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		progress.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		progress.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		foreach (TextBlock t in new[] { _pos, _dur })
		{
			t.Foreground = MusicTheme.Muted;
			t.FontSize = 11.0;
			t.Width = 38.0;
			t.VerticalAlignment = VerticalAlignment.Center;
		}
		_dur.TextAlignment = TextAlignment.Right;
		Typography.SetNumeralAlignment(_pos, FontNumeralAlignment.Tabular);
		Typography.SetNumeralAlignment(_dur, FontNumeralAlignment.Tabular);
		_progress.Maximum = 1.0;
		_progress.VerticalAlignment = VerticalAlignment.Center;
		_progress.Margin = new Thickness(4.0, 0.0, 4.0, 0.0);
		_progress.Wavy = _cfg.WavyProgress;
		_progress.TrackBrush = MusicTheme.Alpha(MusicTheme.Muted, 0.45);
		_progress.ThumbBrush = MusicTheme.Fg;
		_progress.WaveBrush = _cfg.DynamicColor ? _live : MusicTheme.Accent;
		_progress.DragStarted += delegate
		{
			_seeking = true;
		};
		_progress.Dragging += v =>
		{
			_pos.Text = MusicFormat.Time(TimeSpan.FromSeconds(v));
		};
		_progress.Seeked += v =>
		{
			_player.Seek(TimeSpan.FromSeconds(v));
			_sampledPos = TimeSpan.FromSeconds(v);
			_sampledAt = DateTime.UtcNow;
			_seeking = false;
		};
		Add(progress, _pos, 0);
		Add(progress, _progress, 1);
		Add(progress, _dur, 2);
		below.Children.Add(progress);
		below.Children.Add(buttons);
		_speedButton = PillButton("1×", () => TogglePopup(ref _speedPopup, _speedButton, BuildSpeedPanel, 300.0), Loc.T("Скорость воспроизведения ([ и ])"));
		_speedButton.FontSize = 12.0;
		_speedButton.FontWeight = FontWeights.SemiBold;
		_speedButton.MinWidth = 40.0;
		_sleepButton = PillButton("⏲", () => TogglePopup(ref _sleepPopup, _sleepButton, BuildSleepPanel, 280.0), Loc.T("Таймер сна"));
		_volumeButton = PillButton("🔊", () => TogglePopup(ref _volumePopup, _volumeButton, BuildVolumePanel, 260.0), Loc.T("Громкость (Ctrl+↑/↓, колёсико)"));
		_volumeButton.MouseWheel += (_, e) =>
		{
			ChangeVolume(e.Delta > 0 ? 0.05 : -0.05);
			e.Handled = true;
		};
		_addButton = PillButton("＋", OpenAddPopup, Loc.T("Добавить в плейлист"));
		_lyricsButton = PillButton("📝", () => ToggleDrawer("lyrics"), Loc.T("Текст песни"));
		_queueButton = PillButton("☰", () => ToggleDrawer("queue"), Loc.T("Очередь"));
		Button mini = PillButton("⧉", MusicHub.ToggleMini, Loc.T("Мини-плеер (Ctrl+M)"));
		Button full = PillButton("⛶", () => NowPlayingWindow.Toggle(idle: false), Loc.T("Полный экран (Ctrl+Alt+F)"));
		Typography.SetNumeralAlignment(_sleepButton, FontNumeralAlignment.Tabular);
		StackPanel tools = new StackPanel { Orientation = Orientation.Horizontal };
		foreach (Button b in new[] { _speedButton, _sleepButton, _volumeButton, _addButton, _lyricsButton, _queueButton, full, mini })
		{
			tools.Children.Add(b);
		}
		tools.HorizontalAlignment = HorizontalAlignment.Center;
		below.Children.Add(tools);
		UpdateVolumeUi();
		return grid;
	}

	private static Button PillButton(string text, Action click, string tip)
	{
		Button b = Btn(text, click, transparent: true, tip: tip);
		b.FontSize = 15.0;
		b.Padding = new Thickness(9.0, 7.0, 9.0, 7.0);
		b.Margin = new Thickness(1.0, 0.0, 1.0, 0.0);
		return b;
	}

	private static Button MenuButton(string text, Action click)
	{
		Button b = Btn(text, click, transparent: true);
		b.HorizontalContentAlignment = HorizontalAlignment.Left;
		b.HorizontalAlignment = HorizontalAlignment.Stretch;
		b.Padding = new Thickness(10.0, 7.0, 10.0, 7.0);
		return b;
	}

	// ---------- всплывающие панели ----------

	// Попап добавляется в дерево окна, чтобы на него действовали стили кнопок и цвета темы.
	private Popup MakePopup(UIElement target, double width)
	{
		Border box = new Border
		{
			Width = width,
			Background = MusicTheme.Alpha(MusicTheme.Surface, 0.98),
			BorderBrush = MusicTheme.Alpha(MusicTheme.Muted, 0.35),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(14.0),
			Padding = new Thickness(14.0, 10.0, 14.0, 12.0),
			Effect = new DropShadowEffect { BlurRadius = 18.0, ShadowDepth = 2.0, Opacity = 0.35, Color = Colors.Black }
		};
		TextElement.SetForeground(box, MusicTheme.Fg);
		Grid frame = new Grid();
		frame.Children.Add(box);
		Popup popup = new Popup
		{
			PlacementTarget = target,
			Placement = PlacementMode.Top,
			StaysOpen = false,
			AllowsTransparency = true,
			PopupAnimation = PopupAnimation.Fade,
			VerticalOffset = -4.0,
			HorizontalOffset = -width / 2.0 + 20.0,
			Child = new Border { Padding = new Thickness(12.0), Child = frame },
			Tag = box
		};
		Button close = Btn("✕", () => popup.IsOpen = false, transparent: true, tip: Loc.T("Закрыть (Esc)"));
		close.Width = 26.0;
		close.Height = 26.0;
		close.Padding = new Thickness(0.0);
		close.FontSize = 11.0;
		close.HorizontalAlignment = HorizontalAlignment.Right;
		close.VerticalAlignment = VerticalAlignment.Top;
		close.Margin = new Thickness(0.0, 7.0, 8.0, 0.0);
		frame.Children.Add(close);
		popup.PreviewKeyDown += (_, e) =>
		{
			if (e.Key == Key.Escape)
			{
				popup.IsOpen = false;
				e.Handled = true;
			}
		};
		popup.Closed += delegate
		{
			_popupClosedAt[popup] = DateTime.UtcNow;
		};
		_barGrid.Children.Add(popup);
		return popup;
	}

	// Esc закрывает открытый попап панели (скорость, таймер, громкость, «добавить»).
	private bool CloseOpenPopup()
	{
		bool closed = false;
		foreach (Popup? p in new[] { _speedPopup, _sleepPopup, _volumePopup, _addPopup })
		{
			if (p != null && p.IsOpen)
			{
				p.IsOpen = false;
				closed = true;
			}
		}
		return closed;
	}

	// Клик по кнопке сначала закрывает попап (StaysOpen=false) — поэтому только что закрытый не открываем снова.
	private bool JustClosed(Popup? popup)
	{
		return popup != null && _popupClosedAt.TryGetValue(popup, out DateTime at) && DateTime.UtcNow - at < TimeSpan.FromMilliseconds(250.0);
	}

	private void TogglePopup(ref Popup? popup, UIElement target, Func<UIElement> build, double width)
	{
		if (JustClosed(popup))
		{
			return;
		}
		if (popup == null)
		{
			popup = MakePopup(target, width);
		}
		if (popup.IsOpen)
		{
			popup.IsOpen = false;
			return;
		}
		((Border)popup.Tag).Child = build();
		popup.IsOpen = true;
	}

	private static TextBlock PopupTitle(string text)
	{
		return new TextBlock
		{
			Text = text,
			FontSize = 15.0,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(0.0, 0.0, 28.0, 4.0),
			TextTrimming = TextTrimming.CharacterEllipsis
		};
	}

	private UIElement BuildSpeedPanel()
	{
		StackPanel sp = new StackPanel();
		sp.Children.Add(PopupTitle(Loc.T("Скорость")));
		_rateText = new TextBlock { Foreground = MusicTheme.Muted, Margin = new Thickness(0.0, 0.0, 0.0, 10.0) };
		sp.Children.Add(_rateText);
		WrapPanel presets = new WrapPanel();
		foreach ((string name, double rate) in SpeedPresets.All)
		{
			double value = rate;
			Button b = Btn(name + "\n" + rate.ToString("0.##") + "×", () => _player.SetRate(value));
			b.Width = 84.0;
			b.Padding = new Thickness(4.0, 6.0, 4.0, 6.0);
			b.Margin = new Thickness(0.0, 0.0, 6.0, 6.0);
			b.FontSize = 12.0;
			if (Math.Abs(_player.Rate - rate) < 0.004)
			{
				b.Background = MusicTheme.Accent;
				b.Foreground = MusicTheme.OnAccent;
			}
			presets.Children.Add(b);
		}
		sp.Children.Add(presets);
		_rateSlider = new Slider
		{
			Minimum = 0.5,
			Maximum = 2.0,
			TickFrequency = 0.05,
			IsSnapToTickEnabled = true,
			SmallChange = 0.05,
			LargeChange = 0.1,
			IsMoveToPointEnabled = true,
			Value = _player.Rate,
			Margin = new Thickness(0.0, 8.0, 0.0, 2.0)
		};
		_rateSlider.ValueChanged += (_, e) =>
		{
			if (!_updatingRate)
			{
				_player.SetRate(e.NewValue);
			}
		};
		sp.Children.Add(_rateSlider);
		Grid scale = new Grid();
		scale.Children.Add(new TextBlock { Text = (0.5).ToString("0.#", CultureInfo.CurrentCulture) + "×", Foreground = MusicTheme.Muted, FontSize = 11.0, HorizontalAlignment = HorizontalAlignment.Left });
		scale.Children.Add(new TextBlock { Text = "1×", Foreground = MusicTheme.Muted, FontSize = 11.0, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0.0, 0.0, 90.0, 0.0) });
		scale.Children.Add(new TextBlock { Text = "2×", Foreground = MusicTheme.Muted, FontSize = 11.0, HorizontalAlignment = HorizontalAlignment.Right });
		sp.Children.Add(scale);
		Button reset = Btn(Loc.T("Сбросить до 1×"), () => _player.SetRate(1.0));
		reset.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		reset.HorizontalAlignment = HorizontalAlignment.Left;
		sp.Children.Add(reset);
		sp.Children.Add(new TextBlock { Text = Loc.T("[ и ] на клавиатуре — шаг 0,05. Меняется на лету, сохраняется между треками."), Foreground = MusicTheme.Muted, FontSize = 11.0, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0.0, 8.0, 0.0, 0.0) });
		OnRateChanged();
		return sp;
	}

	private UIElement BuildSleepPanel()
	{
		StackPanel sp = new StackPanel();
		sp.Children.Add(PopupTitle(Loc.T("Таймер сна")));
		_sleepText = new TextBlock { Foreground = MusicTheme.Muted, Margin = new Thickness(0.0, 0.0, 0.0, 10.0) };
		sp.Children.Add(_sleepText);
		WrapPanel times = new WrapPanel();
		foreach (int minutes in new[] { 15, 30, 45, 60, 90 })
		{
			int m = minutes;
			Button b = Btn(m + " " + Loc.T("мин"), () => _player.SetSleepTimer(TimeSpan.FromMinutes(m)));
			b.Margin = new Thickness(0.0, 0.0, 6.0, 6.0);
			times.Children.Add(b);
		}
		sp.Children.Add(times);
		sp.Children.Add(MenuButton("⏹  " + Loc.T("После текущего трека"), _player.SetSleepAfterTrack));
		_cancelSleepButton = MenuButton("⊘  " + Loc.T("Выключить таймер"), _player.CancelSleep);
		sp.Children.Add(_cancelSleepButton);
		sp.Children.Add(new TextBlock { Text = Loc.T("В конце музыка плавно затихает за 4 секунды."), Foreground = MusicTheme.Muted, FontSize = 11.0, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0.0, 8.0, 0.0, 0.0) });
		OnSleepChanged();
		return sp;
	}

	private UIElement BuildVolumePanel()
	{
		StackPanel sp = new StackPanel();
		sp.Children.Add(PopupTitle(Loc.T("Громкость")));
		DockPanel row = new DockPanel { Margin = new Thickness(0.0, 6.0, 0.0, 6.0) };
		_volumeText = new TextBlock { Width = 44.0, TextAlignment = TextAlignment.Right, Foreground = MusicTheme.Muted, VerticalAlignment = VerticalAlignment.Center };
		DockPanel.SetDock(_volumeText, System.Windows.Controls.Dock.Right);
		row.Children.Add(_volumeText);
		_volumeSlider = new Slider
		{
			Minimum = 0.0,
			Maximum = 1.0,
			Value = _player.Volume,
			IsMoveToPointEnabled = true,
			VerticalAlignment = VerticalAlignment.Center
		};
		_volumeSlider.ValueChanged += (_, e) => SetVolume(e.NewValue);
		row.Children.Add(_volumeSlider);
		sp.Children.Add(row);
		sp.Children.Add(MenuButton("🔇  " + Loc.T("Выключить / вернуть звук"), ToggleMute));
		UpdateVolumeUi();
		return sp;
	}

	private void OpenAddPopup()
	{
		if (JustClosed(_addPopup))
		{
			return;
		}
		if (_addPopup != null && _addPopup.IsOpen)
		{
			_addPopup.IsOpen = false;
			return;
		}
		MusicTrack? track = _player.Current;
		if (track == null)
		{
			Toast(Loc.T("Сначала включите трек."));
			return;
		}
		Popup popup = _addPopup ??= MakePopup(_addButton, 300.0);
		StackPanel sp = new StackPanel();
		sp.Children.Add(PopupTitle(Loc.F("Добавить «{0}»", track.FullTitle)));
		sp.Children.Add(MenuButton(_player.IsLiked(track) ? "💔  " + Loc.T("Убрать из «Моих треков»") : "♥  " + Loc.T("В «Мои треки»"), delegate
		{
			popup.IsOpen = false;
			Run(() => _player.ToggleLikeAsync(track));
		}));
		sp.Children.Add(MenuButton("⏭  " + Loc.T("Играть следующим ещё раз"), delegate
		{
			popup.IsOpen = false;
			_player.PlayNext(track);
			Notice(Loc.T("Будет сыгран снова после текущего."));
		}));
		TextBlock loading = new TextBlock { Text = Loc.T("Загружаю плейлисты…"), Foreground = MusicTheme.Muted, Margin = new Thickness(0.0, 10.0, 0.0, 4.0) };
		sp.Children.Add(loading);
		StackPanel list = new StackPanel();
		sp.Children.Add(new ScrollViewer
		{
			MaxHeight = 280.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = list
		});
		((Border)popup.Tag).Child = sp;
		popup.IsOpen = true;
		Run(async () =>
		{
			IReadOnlyList<MusicCollection> playlists = await _player.GetMyPlaylistsAsync();
			loading.Text = playlists.Count == 0 ? Loc.T("Своих плейлистов пока нет.") : Loc.T("В плейлист:");
			foreach (MusicCollection playlist in playlists)
			{
				MusicCollection target = playlist;
				list.Children.Add(MenuButton("📃  " + target.Title, delegate
				{
					popup.IsOpen = false;
					Run(async () =>
					{
						await _player.AddToPlaylistAsync(target, track);
						Notice(Loc.F("Добавлено в «{0}»", target.Title));
					});
				}));
			}
		});
	}

	// ---------- громкость ----------

	private void ChangeVolume(double delta)
	{
		SetVolume(_player.Volume + delta);
	}

	private void SetVolume(double value)
	{
		value = Math.Clamp(value, 0.0, 1.0);
		_player.Volume = value;
		if (_volumeSlider != null && Math.Abs(_volumeSlider.Value - value) > 0.001)
		{
			_volumeSlider.Value = value;
		}
		UpdateVolumeUi();
	}

	private void ToggleMute()
	{
		if (_player.Volume > 0.001)
		{
			_beforeMute = _player.Volume;
			SetVolume(0.0);
		}
		else
		{
			SetVolume(_beforeMute > 0.01 ? _beforeMute : 0.6);
		}
	}

	private void UpdateVolumeUi()
	{
		double v = _player.Volume;
		_volumeButton.Content = Metamorph.App.Music.Components.MusicButton.Glyph(v <= 0.001 ? "🔇" : (v < 0.4 ? "🔉" : "🔊"));
		if (_volumeText != null)
		{
			_volumeText.Text = Math.Round(v * 100.0) + "%";
		}
	}

	// ---------- реакция на плеер ----------

	private void OnTrackChanged()
	{
		MusicTrack? t = _player.Current;
		UpdateLiveColor(t);
		AnimateTrackInfo(t, t?.FullTitle ?? Loc.T("Ничего не играет"), t == null ? Loc.T("Выберите трек или запустите «Мою волну»") : t.ArtistText, CoverCache.Get(t?.Cover(400), 480));
		UpdateBackdropCover(t);
		Title = t == null ? Loc.T("Metamorph — Музыка") : t.ArtistText + " — " + t.FullTitle + " · Metamorph";
		_dislike.Visibility = _player.IsWave ? Visibility.Visible : Visibility.Collapsed;
		UpdateTrackWaveButton();
		UpdateLikeButton();
		MarkCurrent();
		RefreshQueue();
		OnLyricsTrackChanged();
		UpdateProgress();
	}

	// Кнопка 🌊 видна для трека Яндекса; подсвечена, когда уже играет волна именно по нему.
	private void UpdateTrackWaveButton()
	{
		MusicTrack? t = _player.Current;
		string? station = t == null || LocalMusic.IsLocal(t) || _player.Yandex == null ? null : YandexMusicClient.TrackStation(t);
		_trackWave.Visibility = station != null ? Visibility.Visible : Visibility.Collapsed;
		_trackWave.Foreground = station != null && _player.IsWave && _player.Station == station ? MusicTheme.Accent : MusicTheme.Fg;
	}

	private void StartTrackWaveFromBar()
	{
		if (_player.Current is MusicTrack t)
		{
			StartTrackWave(t);
		}
	}

	private void OnStateChanged()
	{
		SetPlayGlyph(_player.IsLoading ? "…" : (_player.IsPlaying ? "⏸" : "▶"));
		_shuffle.Foreground = _player.Shuffle ? MusicTheme.Accent : MusicTheme.Muted;
		_shuffle.IsEnabled = !_player.IsWave;
		_shuffle.ToolTip = _player.IsWave ? Loc.T("В «Моей волне» перемешивание недоступно") : Loc.T("Перемешивание");
		_repeat.Content = Metamorph.App.Music.Components.MusicButton.Glyph(_player.Queue.Repeat == RepeatMode.One ? "🔂" : "🔁");
		_repeat.Foreground = _player.Queue.Repeat == RepeatMode.Off ? MusicTheme.Muted : MusicTheme.Accent;
		_dislike.Visibility = _player.IsWave ? Visibility.Visible : Visibility.Collapsed;
		UpdateTrackWaveButton();
		UpdateHeroPlayGlyph();
	}

	private void OnRateChanged()
	{
		double rate = _player.Rate;
		_speedButton.Content = SpeedPresets.Describe(rate);
		_speedButton.Foreground = Math.Abs(rate - 1.0) > 0.001 ? MusicTheme.Accent : MusicTheme.Fg;
		if (_rateText != null)
		{
			_rateText.Text = Loc.F("Сейчас: {0}× · {1}", rate.ToString("0.00", CultureInfo.CurrentCulture), SpeedPresets.Describe(rate));
		}
		if (_rateSlider != null && Math.Abs(_rateSlider.Value - rate) > 0.001)
		{
			_updatingRate = true;
			_rateSlider.Value = rate;
			_updatingRate = false;
		}
	}

	private void OnSleepChanged()
	{
		DateTime? at = _player.SleepAt;
		string state;
		if (at.HasValue)
		{
			TimeSpan left = at.Value - DateTime.Now;
			if (left < TimeSpan.Zero)
			{
				left = TimeSpan.Zero;
			}
			string clock = left.TotalHours >= 1.0 ? left.ToString("h\\:mm\\:ss") : left.ToString("m\\:ss");
			_sleepButton.Content = Metamorph.App.Music.Components.MusicButton.Glyph("⏲ " + clock);
			_sleepButton.Foreground = MusicTheme.Accent;
			state = Loc.F("Пауза через {0}", clock);
		}
		else if (_player.SleepAfterTrack)
		{
			_sleepButton.Content = Metamorph.App.Music.Components.MusicButton.Glyph("⏲ ⏹");
			_sleepButton.Foreground = MusicTheme.Accent;
			state = Loc.T("Пауза после текущего трека");
		}
		else
		{
			_sleepButton.Content = Metamorph.App.Music.Components.MusicButton.Glyph("⏲");
			_sleepButton.Foreground = MusicTheme.Fg;
			state = Loc.T("Таймер выключен");
		}
		if (_sleepText != null)
		{
			_sleepText.Text = state;
		}
		if (_cancelSleepButton != null)
		{
			_cancelSleepButton.IsEnabled = at.HasValue || _player.SleepAfterTrack;
		}
	}

	private void OnLoginChanged()
	{
		UpdateAccount();
		Navigate(_player.Yandex == null ? Section.Login : Section.Home);
		if (_player.Yandex != null)
		{
			Run(_player.RefreshLikesAsync);
		}
	}

	private void OnLikesChanged()
	{
		foreach (RowVm row in _rows)
		{
			if (row.Track != null)
			{
				row.Liked = _player.IsLiked(row.Track);
			}
		}
		UpdateLikeButton();
	}

	private void OnQueueChanged()
	{
		RefreshQueue();
		ShowWaveQueue();
	}

	private void UpdateLikeButton()
	{
		MusicTrack? t = _player.Current;
		bool liked = _player.IsLiked(t);
		_like.Content = Metamorph.App.Music.Components.MusicButton.Glyph(liked ? "♥" : "♡");
		_like.Foreground = liked ? MusicTheme.Accent : MusicTheme.Fg;
		_like.IsEnabled = t != null;
	}

	private void UpdateAccount()
	{
		YandexMusicClient? y = _player.Yandex;
		if (y == null)
		{
			_account.Text = Loc.T("Вход не выполнен");
			return;
		}
		MusicAccount? a = y.Account;
		if (a != null)
		{
			_account.Text = a.DisplayName + (a.HasPlus ? " · " + Loc.T("Плюс") : "");
			return;
		}
		_account.Text = Loc.T("Подключаюсь…");
		Run(async () =>
		{
			try
			{
				await y.GetAccountAsync();
			}
			catch
			{
				_account.Text = Loc.T("Нет связи с Яндексом");
				throw;
			}
			if (y.Account != null)
			{
				_account.Text = y.Account.DisplayName + (y.Account.HasPlus ? " · " + Loc.T("Плюс") : "");
			}
		});
	}

	// ---------- плавный прогресс ----------

	private void UpdateProgress()
	{
		TimeSpan duration = _player.Duration;
		TimeSpan position = _player.Position;
		SampleProgress(position, duration);
		if (_seeking)
		{
			_pos.Text = MusicFormat.Time(TimeSpan.FromSeconds(_progress.Value));
		}
		_dur.Text = MusicFormat.Time(duration);
		if (!_player.IsLoading)
		{
			string glyph = _player.IsPlaying ? "⏸" : "▶";
			if (_playGlyph.Text != glyph)
			{
				SetPlayGlyph(glyph);
				UpdateHeroPlayGlyph();
			}
		}
		UpdateLyricsPosition(position);
	}

	// Замер позиции раз в 400 мс; между замерами — досчёт по часам с учётом скорости.
	private void SampleProgress(TimeSpan position, TimeSpan duration)
	{
		_sampledPos = position;
		_sampledAt = DateTime.UtcNow;
		_sampledPlaying = _player.IsPlaying && !_player.IsLoading;
		_progress.Playing = _sampledPlaying;
		if (!_seeking)
		{
			_progress.Maximum = Math.Max(1.0, duration.TotalSeconds);
		}
		bool animate = _sampledPlaying && IsVisible && WindowState != WindowState.Minimized;
		SetRendering(animate);
		if (!animate && !_seeking)
		{
			MoveProgress(position.TotalSeconds, snap: true);
		}
	}

	private void SetRendering(bool on)
	{
		if (on == _rendering)
		{
			return;
		}
		_rendering = on;
		if (on)
		{
			CompositionTarget.Rendering += OnRenderFrame;
		}
		else
		{
			CompositionTarget.Rendering -= OnRenderFrame;
		}
	}

	private void StopSmooth()
	{
		SetRendering(on: false);
	}

	private void OnRenderFrame(object? sender, EventArgs e)
	{
		if (_seeking)
		{
			return;
		}
		double elapsed = _sampledPlaying ? (DateTime.UtcNow - _sampledAt).TotalSeconds * _player.Rate : 0.0;
		MoveProgress(_sampledPos.TotalSeconds + elapsed, snap: false);
	}

	private void MoveProgress(double seconds, bool snap)
	{
		seconds = Math.Clamp(seconds, 0.0, _progress.Maximum);
		double current = _progress.Value;
		double diff = seconds - current;
		_progress.Value = (snap || Math.Abs(diff) > 1.5) ? seconds : (current + diff * 0.3);
		int second = (int)seconds;
		if (second != _shownSecond)
		{
			_shownSecond = second;
			_pos.Text = MusicFormat.Time(TimeSpan.FromSeconds(second));
		}
	}

	// ---------- анимации ----------

	private void AnimateTrackInfo(MusicTrack? track, string title, string artist, ImageSource? cover)
	{
		string key = track?.Key ?? "";
		if (_shownTrackKey == null || key == _shownTrackKey)
		{
			_shownTrackKey = key;
			_barTitle.Text = title;
			SetBarArtist(track, artist);
			_barImage.Source = cover;
			return;
		}
		_shownTrackKey = key;
		UIElement[] parts = { _barTitle, _barArtist, _barImage };
		DoubleAnimation fadeOut = new DoubleAnimation(0.0, FadeOutTime) { EasingFunction = EaseOut() };
		fadeOut.Completed += delegate
		{
			if (_shownTrackKey != key)
			{
				return;
			}
			_barTitle.Text = title;
			SetBarArtist(track, artist);
			_barImage.Source = cover;
			foreach (UIElement part in parts)
			{
				part.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1.0, FadeInTime) { EasingFunction = EaseOut() });
			}
		};
		_barTitle.BeginAnimation(UIElement.OpacityProperty, fadeOut);
		_barArtist.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, FadeOutTime));
		_barImage.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, FadeOutTime));
	}

	// Исполнители в нижней панели — отдельные ссылки, за ними « · Альбом» ссылкой на страницу альбома
	// (без трека — подсказка обычным текстом). Зовётся только при смене трека, не на тиках.
	private void SetBarArtist(MusicTrack? track, string fallback)
	{
		ArtistLinks.Fill(_barArtist, track, fallback, _cfg.DynamicColor ? _live : MusicTheme.Accent, album: true);
	}

	private void Pulse()
	{
		if (_play.RenderTransform is not ScaleTransform scale)
		{
			return;
		}
		DoubleAnimation bounce = new DoubleAnimation(0.86, 1.0, new Duration(TimeSpan.FromMilliseconds(260.0)))
		{
			EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.6 }
		};
		scale.BeginAnimation(ScaleTransform.ScaleXProperty, bounce);
		scale.BeginAnimation(ScaleTransform.ScaleYProperty, bounce);
	}

	private void Toast(string message)
	{
		ShowToast(message, MusicTheme.Red);
	}

	private void Notice(string message)
	{
		ShowToast(message, MusicTheme.Accent);
	}

	private void ShowToast(string message, Brush color)
	{
		_toast.Text = message;
		_toast.ToolTip = message;
		_toast.Foreground = color;
		_toast.Visibility = Visibility.Visible;
		_toast.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, FadeInTime));
		_toastTimer.Stop();
		_toastTimer.Start();
	}

	private void FadeOutToast()
	{
		DoubleAnimation fade = new DoubleAnimation(0.0, new Duration(TimeSpan.FromMilliseconds(320.0)));
		fade.Completed += delegate
		{
			if (!_toastTimer.IsEnabled)
			{
				_toast.Visibility = Visibility.Collapsed;
			}
		};
		_toast.BeginAnimation(UIElement.OpacityProperty, fade);
	}
}
