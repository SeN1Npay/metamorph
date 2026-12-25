using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;

namespace Metamorph.App.Music;

// Мини-плеер: маленькое перетаскиваемое окно поверх всех (обложка, трек, ⏮ ⏯ ⏭ ♥, прогресс).
// Колёсико — громкость, пробел — пауза, двойной клик по обложке — открыть большое окно.
internal sealed class MiniPlayerWindow : Window
{
	private readonly MusicPlayer _player;
	private readonly DispatcherTimer _tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250.0) };
	private readonly Image _cover = new Image();
	private readonly TextBlock _title = new TextBlock();
	private readonly TextBlock _artist = new TextBlock();
	private readonly Border _fill = new Border();
	private readonly Grid _track = new Grid();
	private readonly Button _play;
	private readonly Button _like;
	private string? _coverKey;
	private Border? _coverBox;

	public MiniPlayerWindow(MusicPlayer player)
	{
		MusicStringsB.Ensure();
		_player = player;
		MusicTheme.Load(player.Settings);
		MusicTheme.Apply(Resources);
		Title = Loc.T("Metamorph — мини-плеер");
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		Topmost = player.Settings.MiniTopmost;
		Foreground = MusicTheme.Fg;
		FontSize = 13.0;
		UseLayoutRounding = true;
		Width = 410.0;
		Height = 142.0;
		Rect area = SystemParameters.WorkArea;
		double left = player.Settings.MiniLeft ?? (area.Right - Width - 12.0);
		double top = player.Settings.MiniTop ?? (area.Bottom - Height - 12.0);
		if (left < SystemParameters.VirtualScreenLeft - 50.0 || left > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 80.0 || top < SystemParameters.VirtualScreenTop - 20.0 || top > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 60.0)
		{
			left = area.Right - Width - 12.0;
			top = area.Bottom - Height - 12.0;
		}
		Left = left;
		Top = top;
		_play = Small("▶", _player.TogglePlay, Loc.T("Играть / пауза"));
		_like = Small("♡", () => Run(ToggleLikeAsync), Loc.T("Нравится"));
		Content = Build();
		_player.TrackChanged += Update;
		_player.StateChanged += Update;
		_player.LikesChanged += Update;
		_tick.Tick += delegate
		{
			UpdateProgress();
		};
		Loaded += delegate
		{
			Update();
			_tick.Start();
		};
		Closed += delegate
		{
			_tick.Stop();
			_player.TrackChanged -= Update;
			_player.StateChanged -= Update;
			_player.LikesChanged -= Update;
			_player.Settings.MiniLeft = Left;
			_player.Settings.MiniTop = Top;
			_player.SaveSettings();
		};
		MouseLeftButtonDown += (_, e) =>
		{
			// Большое окно — только двойным кликом по обложке, остальное окно лишь перетаскивается.
			if (e.ClickCount == 2 && _coverBox != null && _coverBox.IsMouseOver)
			{
				MusicHub.Show();
				return;
			}
			try
			{
				DragMove();
			}
			catch (InvalidOperationException)
			{
			}
		};
		MouseWheel += (_, e) =>
		{
			_player.Volume = Math.Clamp(_player.Volume + (e.Delta > 0 ? 0.05 : -0.05), 0.0, 1.0);
			ToolTip = Loc.F("Громкость: {0}%", Math.Round(_player.Volume * 100.0));
		};
		KeyDown += (_, e) =>
		{
			if (e.Key == Key.Space)
			{
				_player.TogglePlay();
				e.Handled = true;
			}
		};
	}

	private UIElement Build()
	{
		double radius = Math.Min(36.0, MusicTheme.CoverRadius);
		Grid grid = new Grid();
		grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
		grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		_cover.Stretch = Stretch.UniformToFill;
		Border cover = new Border
		{
			Width = 74.0,
			Height = 74.0,
			CornerRadius = new CornerRadius(radius),
			Background = MusicTheme.Surface,
			Clip = CoverShapes.Get(CoverShapes.ForNowPlaying() == CoverShape.Vinyl ? CoverShape.Circle : CoverShapes.ForNowPlaying(), 74.0),
			Child = _cover,
			ToolTip = Loc.T("Двойной клик — открыть «Музыку»")
		};
		_coverBox = cover;
		Grid.SetColumn(cover, 0);
		grid.Children.Add(cover);
		StackPanel middle = new StackPanel
		{
			Margin = new Thickness(12.0, 0.0, 6.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		_title.FontFamily = Metamorph.App.Infrastructure.Surfaces.Display;
		_title.FontSize = 15.0;
		_title.TextTrimming = TextTrimming.CharacterEllipsis;
		_artist.Opacity = 0.78;
		_artist.FontSize = 12.0;
		_artist.TextTrimming = TextTrimming.CharacterEllipsis;
		middle.Children.Add(_title);
		middle.Children.Add(_artist);
		StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-8.0, 4.0, 0.0, 0.0) };
		buttons.Children.Add(Small("⏮", () => Run(_player.PreviousAsync), Loc.T("Предыдущий")));
		_play.Background = MusicTheme.Fg;
		_play.Foreground = MusicTheme.Bg;
		_play.Width = 36.0;
		_play.Height = 36.0;
		_play.Padding = new Thickness(0.0);
		buttons.Children.Add(_play);
		buttons.Children.Add(Small("⏭", () => Run(() => _player.NextAsync(userSkip: true)), Loc.T("Следующий")));
		buttons.Children.Add(_like);
		middle.Children.Add(buttons);
		Grid.SetColumn(middle, 1);
		grid.Children.Add(middle);
		StackPanel side = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
		side.Children.Add(Small("⛶", MusicHub.Show, Loc.T("Открыть большое окно")));
		side.Children.Add(Small("✕", Close, Loc.T("Закрыть мини-плеер (музыка продолжит играть)")));
		Grid.SetColumn(side, 2);
		grid.Children.Add(side);
		_track.Height = 4.0;
		_track.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
		_track.Children.Add(new Border { CornerRadius = new CornerRadius(2.0), Background = MusicTheme.Surface });
		_fill.CornerRadius = new CornerRadius(2.0);
		_fill.Background = MusicTheme.Accent;
		_fill.HorizontalAlignment = HorizontalAlignment.Left;
		_fill.Width = 0.0;
		_track.Children.Add(_fill);
		Grid.SetRow(_track, 1);
		Grid.SetColumnSpan(_track, 3);
		grid.Children.Add(_track);
		grid.Margin = new Thickness(12.0, 10.0, 12.0, 10.0);
		Grid face = new Grid();
		face.SizeChanged += delegate
		{
			face.Clip = new RectangleGeometry(new Rect(0.0, 0.0, face.ActualWidth, face.ActualHeight), 21.0, 21.0);
		};
		face.Children.Add(new MusicStage(MusicTheme.Accent, MusicTheme.Accent) { Ground = 106.0 });
		face.Children.Add(grid);
		return new Border
		{
			Margin = new Thickness(10.0),
			CornerRadius = new CornerRadius(22.0),
			Background = MusicTheme.Alpha(MusicTheme.Bar, 0.97),
			BorderBrush = MusicTheme.Alpha(MusicTheme.Muted, 0.3),
			BorderThickness = new Thickness(1.0),
			Effect = new DropShadowEffect { BlurRadius = 14.0, ShadowDepth = 2.0, Opacity = 0.4, Color = Colors.Black },
			Child = face
		};
	}

	private static Button Small(string text, Action click, string tip)
	{
		Button b = new Button
		{
			Content = Metamorph.App.Music.Components.MusicButton.Glyph(text),
			Background = Brushes.Transparent,
			Padding = new Thickness(8.0, 3.0, 8.0, 3.0),
			Margin = new Thickness(1.0),
			FontSize = 14.0,
			ToolTip = tip
		};
		b.Click += delegate
		{
			click();
		};
		return b;
	}

	private async void Run(Func<System.Threading.Tasks.Task> work)
	{
		try
		{
			await work();
		}
		catch (Exception ex)
		{
			ToolTip = ex.Message;
		}
	}

	private System.Threading.Tasks.Task ToggleLikeAsync()
	{
		MusicTrack? t = _player.Current;
		return t == null ? System.Threading.Tasks.Task.CompletedTask : _player.ToggleLikeAsync(t);
	}

	private void Update()
	{
		MusicTrack? t = _player.Current;
		_title.Text = t?.FullTitle ?? Loc.T("Ничего не играет");
		// Имена — ссылки; их нажатие помечается обработанным, поэтому окно не начинает перетаскиваться.
		ArtistLinks.Fill(_artist, t, t?.ArtistText ?? Loc.T("Откройте «Музыку» и выберите трек"), MusicTheme.Accent);
		string key = t?.CoverUri ?? "";
		if (key != _coverKey)
		{
			_coverKey = key;
			_cover.Source = CoverCache.Get(t?.Cover(200), 148);
		}
		bool liked = _player.IsLiked(t);
		_like.Content = Metamorph.App.Music.Components.MusicButton.Glyph(liked ? "♥" : "♡");
		_like.Foreground = liked ? MusicTheme.Accent : MusicTheme.Fg;
		UpdateProgress();
	}

	private void UpdateProgress()
	{
		_play.Content = Metamorph.App.Music.Components.MusicButton.Glyph(_player.IsLoading ? "…" : (_player.IsPlaying ? "⏸" : "▶"));
		double duration = _player.Duration.TotalSeconds;
		double share = duration > 0.0 ? Math.Clamp(_player.Position.TotalSeconds / duration, 0.0, 1.0) : 0.0;
		_fill.Width = Math.Max(0.0, _track.ActualWidth * share);
	}
}
