using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Music;

namespace Metamorph.App.Music;

// Живой стиль окна: фон (обложка / аврора), цвет из обложки, кнопка Play-«печенька», пластинка, плавающая панель.
internal sealed partial class MusicWindow
{
	private void AddBackdrop(Grid root)
	{
		_live.Color = MusicTheme.Accent.Color;
		_live2.Color = ColorTools.Vivid(MusicTheme.Accent.Color, MusicTheme.IsDark, 60.0);
		// «Меньше анимаций» и режим экономии: вместо живой авроры — только размытая обложка.
		int style = (Motion.Reduced || PowerSaver.Active) && _cfg.BackdropStyle >= 2 ? 1 : _cfg.BackdropStyle;
		if (style == 1 || style == 3)
		{
			SetupBackdrop();
			Grid.SetRowSpan(_bgImage, 2);
			root.Children.Add(_bgImage);
		}
		if (style == 2 || style == 3)
		{
			Canvas aurora = Aurora.Build(_live, _live2, MusicTheme.Accent);
			aurora.Opacity = MusicTheme.IsDark ? (style == 3 ? 0.5 : 0.65) : 0.35;
			Grid.SetRowSpan(aurora, 2);
			root.Children.Add(aurora);
		}
	}

	private void UpdateLiveColor(MusicTrack? track)
	{
		if (!_cfg.DynamicColor)
		{
			return;
		}
		string key = track?.CoverUri ?? "";
		if (key == _liveKey)
		{
			return;
		}
		_liveKey = key;
		if (track == null)
		{
			ColorTools.AnimateTo(_live, MusicTheme.Accent.Color);
			ColorTools.AnimateTo(_live2, ColorTools.Vivid(MusicTheme.Accent.Color, MusicTheme.IsDark, 60.0));
			return;
		}
		ColorTools.FromCover(CoverCache.Get(track.Cover(50), 24), color =>
		{
			if (_liveKey != key)
			{
				return;
			}
			ColorTools.AnimateTo(_live, ColorTools.Vivid(color, MusicTheme.IsDark));
			ColorTools.AnimateTo(_live2, ColorTools.Vivid(color, MusicTheme.IsDark, 48.0));
		});
	}

	// Появление окна: содержимое проявляется и «пружинит» до настоящего размера.
	private void IntroAnimation()
	{
		if (Content is not FrameworkElement root)
		{
			return;
		}
		root.Opacity = 0.0;
		root.RenderTransformOrigin = new Point(0.5, 0.5);
		root.RenderTransform = new ScaleTransform(0.975, 0.975);
		Motion.SpringIn(root);
		UiSounds.Soft();
	}

	private UIElement BarCoverContent()
	{
		if (CoverShapes.ForNowPlaying() != CoverShape.Vinyl)
		{
			return _barImage;
		}
		_coverSpin = new RotateTransform();
		Grid g = new Grid { RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = _coverSpin };
		g.Children.Add(_barImage);
		g.Children.Add(CoverShapes.VinylOverlay(58.0));
		return g;
	}

	// Кнопка Play в форме «печеньки» (Material 3 Expressive) медленно вращается, пока играет музыка.
	private void SetupPlayButton()
	{
		_playGlyph.HorizontalAlignment = HorizontalAlignment.Center;
		_playGlyph.VerticalAlignment = VerticalAlignment.Center;
		_playGlyph.FontSize = 17.0;
		_playGlyph.Foreground = MusicTheme.Bg;
		_playGlyph.Text = "▶";
		if (!_cfg.FancyPlay)
		{
			_play.Content = _playGlyph;
			return;
		}
		_play.Width = 56.0;
		_play.Height = 56.0;
		_play.Background = Brushes.Transparent;
		_playSpin = new RotateTransform();
		Path cookie = new Path
		{
			Data = CoverShapes.Get(CoverShape.Cookie, 52.0),
			Fill = MusicTheme.Fg,
			Width = 52.0,
			Height = 52.0,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = _playSpin
		};
		Grid content = new Grid();
		content.Children.Add(cookie);
		content.Children.Add(_playGlyph);
		_play.Content = content;
	}

	private void SetPlayGlyph(string glyph)
	{
		_playGlyph.Text = glyph;
		_playGlyph.Margin = glyph == "▶" ? new Thickness(3.0, 0.0, 0.0, 1.0) : new Thickness(0.0);
		bool playing = glyph == "⏸";
		Spin(_playSpin, playing, 16.0);
		Spin(_coverSpin, playing, 9.0);
	}

	private static void Spin(RotateTransform? spin, bool on, double seconds)
	{
		if (spin == null || Motion.Reduced)
		{
			return;
		}
		double angle = spin.Angle % 360.0;
		if (on)
		{
			DoubleAnimation forever = new DoubleAnimation(angle, angle + 360.0, new Duration(TimeSpan.FromSeconds(seconds))) { RepeatBehavior = RepeatBehavior.Forever };
			Timeline.SetDesiredFrameRate(forever, 30);
			spin.BeginAnimation(RotateTransform.AngleProperty, forever);
		}
		else
		{
			spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(angle, angle + 25.0, new Duration(TimeSpan.FromMilliseconds(700.0))) { EasingFunction = EaseOut() });
		}
	}

	private UIElement WrapBar(Grid grid)
	{
		if (!_cfg.FloatingBar)
		{
			return new Border
			{
				Background = MusicTheme.Alpha(MusicTheme.Bar, PanelAlpha),
				BorderBrush = GlowLine(),
				BorderThickness = new Thickness(0.0, 1.5, 0.0, 0.0),
				Padding = new Thickness(16.0, 10.0, 16.0, 10.0),
				Child = grid
			};
		}
		return new Border
		{
			Margin = new Thickness(14.0, 2.0, 14.0, 12.0),
			CornerRadius = new CornerRadius(26.0),
			Background = MusicTheme.Alpha(MusicTheme.Bar, 0.93),
			BorderBrush = GlowLine(),
			BorderThickness = new Thickness(1.2),
			Padding = new Thickness(16.0, 10.0, 16.0, 10.0),
			Effect = new DropShadowEffect { BlurRadius = 26.0, ShadowDepth = 4.0, Opacity = 0.38, Color = Colors.Black },
			Child = grid
		};
	}

	// Рамка-«свечение»: прозрачно по краям, цвет трека в центре.
	private Brush GlowLine()
	{
		LinearGradientBrush brush = new LinearGradientBrush { StartPoint = new Point(0.0, 0.5), EndPoint = new Point(1.0, 0.5) };
		foreach ((double offset, double alpha) in new[] { (0.0, 0.05), (0.35, 0.55), (0.65, 0.55), (1.0, 0.05) })
		{
			GradientStop stop = new GradientStop { Offset = offset };
			BindingOperations.SetBinding(stop, GradientStop.ColorProperty, new Binding("Color") { Source = _cfg.DynamicColor ? _live : MusicTheme.Accent, Converter = new AlphaColorConverter(alpha) });
			brush.GradientStops.Add(stop);
		}
		return brush;
	}

	// Градиент карточки волны, привязанный к цвету трека.
	private Brush HeroBrush()
	{
		LinearGradientBrush brush = new LinearGradientBrush { StartPoint = new Point(0.0, 0.0), EndPoint = new Point(1.0, 1.0) };
		GradientStop a = new GradientStop { Offset = 0.0 };
		BindingOperations.SetBinding(a, GradientStop.ColorProperty, new Binding("Color") { Source = _cfg.DynamicColor ? _live : MusicTheme.Accent, Converter = new AlphaColorConverter(0.62) });
		GradientStop b = new GradientStop { Offset = 0.55 };
		BindingOperations.SetBinding(b, GradientStop.ColorProperty, new Binding("Color") { Source = _cfg.DynamicColor ? _live2 : MusicTheme.Accent, Converter = new AlphaColorConverter(0.3) });
		Color s = MusicTheme.Surface.Color;
		brush.GradientStops.Add(a);
		brush.GradientStops.Add(b);
		brush.GradientStops.Add(new GradientStop(Color.FromArgb(215, s.R, s.G, s.B), 1.0));
		return brush;
	}

	// Наведение на обложку карточки: поднять, чуть наклонить, цветное свечение.
	private void HoverArt(FrameworkElement art, bool on)
	{
		if (art.RenderTransform is not TransformGroup group || group.Children.Count < 3)
		{
			return;
		}
		Duration time = new Duration(TimeSpan.FromMilliseconds(on ? 220.0 : 300.0));
		IEasingFunction ease = on ? new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.4 } : EaseOut();
		ScaleTransform scale = (ScaleTransform)group.Children[0];
		RotateTransform rotate = (RotateTransform)group.Children[1];
		TranslateTransform move = (TranslateTransform)group.Children[2];
		scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(on ? 1.05 : 1.0, time) { EasingFunction = ease });
		scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(on ? 1.05 : 1.0, time) { EasingFunction = ease });
		rotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(on ? -2.5 : 0.0, time) { EasingFunction = ease });
		move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(on ? -6.0 : 0.0, time) { EasingFunction = ease });
		art.Effect = on ? new DropShadowEffect { Color = (_cfg.DynamicColor ? _live : MusicTheme.Accent).Color, BlurRadius = 28.0, ShadowDepth = 0.0, Opacity = 0.6 } : null;
	}

	private static Transform ArtTransform()
	{
		TransformGroup group = new TransformGroup();
		group.Children.Add(new ScaleTransform(1.0, 1.0));
		group.Children.Add(new RotateTransform(0.0));
		group.Children.Add(new TranslateTransform());
		return group;
	}

	// «Стопка» за обложкой плейлиста: две повёрнутые цветные карточки.
	private void AddStack(Grid art, CoverShape shape, double size)
	{
		foreach ((double angle, double alpha, double dx) in new[] { (9.0, 0.35, 8.0), (-6.0, 0.55, -4.0) })
		{
			TransformGroup g = new TransformGroup();
			g.Children.Add(new RotateTransform(angle));
			g.Children.Add(new TranslateTransform(dx, -4.0));
			art.Children.Add(new Path
			{
				Data = CoverShapes.Get(shape, size * 0.92),
				Fill = MusicTheme.Alpha(_cfg.DynamicColor ? MusicTheme.Accent : MusicTheme.Accent, alpha),
				Width = size * 0.92,
				Height = size * 0.92,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				RenderTransformOrigin = new Point(0.5, 0.5),
				RenderTransform = g
			});
		}
	}

	// Большая кнопка волны внутри «живой капли», которая дышит в такт музыке.
	private UIElement HeroPlay(Border play)
	{
		Grid host = new Grid { Width = 170.0, Height = 170.0, VerticalAlignment = VerticalAlignment.Center };
		SolidColorBrush color = _cfg.DynamicColor ? _live : MusicTheme.Accent;
		host.Children.Add(new SpectrumBlob
		{
			Inner = AlphaColorConverter.Glow(color, 0.75, 0.55),
			Outer = AlphaColorConverter.Glow(_cfg.DynamicColor ? _live2 : MusicTheme.Accent, 0.45, 0.25),
			IsPlaying = () => _player.IsMyWave && _player.IsPlaying
		});
		play.HorizontalAlignment = HorizontalAlignment.Center;
		host.Children.Add(play);
		return host;
	}
}
