using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Metamorph.App.Mascot;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Games;
using Metamorph.Core.Localization;
using Metamorph.Core.Mascot;

namespace Metamorph.App.Games;

// Экран выбора игры: мир выбранной игры во всё окно, Мета стоит в нём. Анимация — лёгкий таймер, только пока окно активно.
internal sealed class HubPage : GamePage
{
	// Место Меты задано в координатах картинки 280×160: где стоят ноги и какого она роста.
	private sealed record World(string Id, string Title, string About, DrawSurface Art, Point Feet, double Size)
	{
		public TextBlock? Word { get; set; }
	}

	private const double W = 280.0;

	private const double H = 160.0;

	private readonly GameWindow _window;

	private readonly World[] _worlds;

	private readonly StackPanel _words = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(26.0, 20.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Top };

	private readonly TextBlock _name;

	private readonly TextBlock _about;

	private readonly TextBlock _best;

	private readonly StackPanel _poster;

	private readonly MascotCanvas _meta = new MascotCanvas { Width = W, Height = H, IsHitTestVisible = false };

	private Point _feet;

	private double _size;

	private readonly MascotAnimator _anim = new MascotAnimator(5);

	private readonly MascotColors _colors;

	private readonly DispatcherTimer _timer = new DispatcherTimer(DispatcherPriority.Render)
	{
		Interval = TimeSpan.FromMilliseconds(33.0)
	};

	private readonly Stopwatch _clock = Stopwatch.StartNew();

	private double _last;

	private double _nextClip;

	private int _selected;

	public override string Id => "hub";

	public override string Title => Loc.T("Игры с Метой");

	public HubPage(App app, GamePalette pal, GameWindow window)
		: base(app, pal)
	{
		_window = window;
		_colors = MascotColors.From(app.Services.Settings.Current.Mascot, pal.Source);
		Background = GamePalette.Solid(pal.Bg);
		_worlds = new World[3]
		{
			new World(GameHub.Dino, Loc.T("Мета-раннер"), Loc.T("Беги, прыгай и пригибайся! Кристаллы, тыквы, летучие мыши — и день сменяет ночь."), new DrawSurface((dc, w, h) => DrawRunnerArt(dc, w, h)), new Point(192.0, H * 0.86), 0.43),
			new World(GameHub.Tetris, Loc.T("Тетрис"), Loc.T("Классика с SRS, запасом и T-спинами. Мета болеет за тебя рядом со стаканом."), new DrawSurface((dc, w, h) => DrawTetrisArt(dc, w, h)), new Point(195.5, 87.0), 0.36),
			new World(GameHub.Platformer, Loc.T("Мета-платформер"), Loc.T("Прыгай по блокам, топчи слаймиков и добегай до флага! Четыре мира и бесконечный режим."), new DrawSurface((dc, w, h) => PlatformerArt.DrawCard(dc, Pal, w, h)), new Point(194.0, 141.0), 0.40)
		};
		Grid scene = new Grid { Width = W, Height = H };
		foreach (World world in _worlds)
		{
			world.Art.Opacity = 0.0;
			scene.Children.Add(world.Art);
		}
		scene.Children.Add(_meta);
		Children.Add(new Viewbox { Child = scene, Stretch = Stretch.UniformToFill, ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Right });
		// Тень под текстом: слева и сверху сцена уходит в цвет фона темы.
		LinearGradientBrush side = new LinearGradientBrush { StartPoint = new Point(0.0, 0.5), EndPoint = new Point(1.0, 0.5) };
		side.GradientStops.Add(new GradientStop(GamePalette.WithAlpha(pal.Bg, 0.94), 0.0));
		side.GradientStops.Add(new GradientStop(GamePalette.WithAlpha(pal.Bg, 0.78), 0.34));
		side.GradientStops.Add(new GradientStop(GamePalette.WithAlpha(pal.Bg, 0.0), 0.62));
		Children.Add(new System.Windows.Shapes.Rectangle { Fill = side, IsHitTestVisible = false });
		LinearGradientBrush above = new LinearGradientBrush { StartPoint = new Point(0.5, 0.0), EndPoint = new Point(0.5, 1.0) };
		above.GradientStops.Add(new GradientStop(GamePalette.WithAlpha(pal.Bg, 0.85), 0.0));
		above.GradientStops.Add(new GradientStop(GamePalette.WithAlpha(pal.Bg, 0.0), 0.2));
		Children.Add(new System.Windows.Shapes.Rectangle { Fill = above, IsHitTestVisible = false });
		for (int i = 0; i < _worlds.Length; i++)
		{
			int index = i;
			TextBlock word = Text(_worlds[i].Title, 18.0, pal.Fg, FontWeights.Normal);
			word.FontFamily = Surfaces.Display;
			word.Margin = new Thickness(10.0, 6.0, 18.0, 8.0);
			Border hit = new Border { Child = word, Background = Brushes.Transparent, Cursor = Cursors.Hand };
			hit.MouseLeftButtonUp += delegate(object _, MouseButtonEventArgs e)
			{
				e.Handled = true;
				Select(index, animate: true);
			};
			_worlds[i].Word = word;
			_words.Children.Add(hit);
		}
		Children.Add(_words);
		_name = Text("", 64.0, pal.Fg, FontWeights.Normal);
		_name.HorizontalAlignment = HorizontalAlignment.Left;
		_about = Text("", 15.0, pal.Fg, FontWeights.Normal);
		_about.TextWrapping = TextWrapping.Wrap;
		_about.TextAlignment = TextAlignment.Left;
		_about.HorizontalAlignment = HorizontalAlignment.Left;
		_about.MaxWidth = 380.0;
		_about.LineHeight = 21.0;
		_about.Margin = new Thickness(0.0, 6.0, 0.0, 20.0);
		_best = Text("", 15.0, pal.Yellow, FontWeights.SemiBold);
		_best.VerticalAlignment = VerticalAlignment.Center;
		Color ink = GamePalette.Luma(Pal.Accent) > 0.6 ? GamePalette.Darken(Pal.Bg, 0.3) : Colors.White;
		TextBlock go = Text(Loc.T("Играть"), 18.0, ink, FontWeights.Normal);
		go.FontFamily = Surfaces.Display;
		CutBorder play = new CutBorder { Shape = CutShape.Blade, Background = GamePalette.Solid(Pal.Accent), Padding = new Thickness(34.0, 11.0, 34.0, 13.0), Margin = new Thickness(0.0, 0.0, 22.0, 0.0), Cursor = Cursors.Hand, Child = go };
		play.MouseEnter += delegate
		{
			play.Background = GamePalette.Solid(GamePalette.Lighten(Pal.Accent, 0.14));
		};
		play.MouseLeave += delegate
		{
			play.Background = GamePalette.Solid(Pal.Accent);
		};
		play.MouseLeftButtonUp += delegate(object _, MouseButtonEventArgs e)
		{
			e.Handled = true;
			Play(_worlds[_selected].Id);
		};
		System.Windows.Automation.AutomationProperties.SetName(play, Loc.T("Играть"));
		StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
		actions.Children.Add(play);
		actions.Children.Add(_best);
		TextBlock hint = Text(Loc.T("← → — выбрать · Enter — играть · Esc — закрыть"), 12.5, pal.Fg, FontWeights.Normal);
		hint.Opacity = 0.75;
		hint.HorizontalAlignment = HorizontalAlignment.Left;
		hint.Margin = new Thickness(0.0, 26.0, 0.0, 0.0);
		_poster = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(36.0, 0.0, 0.0, 30.0), RenderTransform = new TranslateTransform() };
		_poster.Children.Add(new Viewbox { Child = _name, StretchDirection = StretchDirection.DownOnly, MaxWidth = 520.0, HorizontalAlignment = HorizontalAlignment.Left });
		_poster.Children.Add(_about);
		_poster.Children.Add(actions);
		_poster.Children.Add(hint);
		Children.Add(_poster);
		string? last = GameHub.Scores.LastGame;
		_selected = last == GameHub.Tetris ? 1 : (last == GameHub.Platformer || last == GameHub.PlatformerEndless ? 2 : 0);
		Select(_selected, animate: false);
		_anim.Facing = 1.0;
		_anim.Play(MascotClip.Wave, restart: true);
		_nextClip = 3.5;
		_timer.Tick += delegate
		{
			Frame();
		};
	}

	public override void OnShown()
	{
		StartTimer();
	}

	public override void OnActivated()
	{
		StartTimer();
	}

	public override void OnDeactivated()
	{
		_timer.Stop();
	}

	public override void Close()
	{
		_timer.Stop();
	}

	public override bool OnKey(Key key, bool down, bool repeat)
	{
		if (!down)
		{
			return key is Key.Left or Key.Right or Key.Enter or Key.Space;
		}
		switch (key)
		{
		case Key.Left:
		case Key.A:
			Select(Math.Max(0, _selected - 1), animate: true);
			return true;
		case Key.Right:
		case Key.D:
			Select(Math.Min(_worlds.Length - 1, _selected + 1), animate: true);
			return true;
		case Key.Tab:
			Select((_selected + 1) % _worlds.Length, animate: true);
			return true;
		case Key.Enter:
		case Key.Space:
			if (!repeat)
			{
				Play(_worlds[_selected].Id);
			}
			return true;
		case Key.D1:
			Play(GameHub.Dino);
			return true;
		case Key.D2:
			Play(GameHub.Tetris);
			return true;
		case Key.D3:
			Play(GameHub.Platformer);
			return true;
		default:
			return false;
		}
	}

	private void StartTimer()
	{
		_last = _clock.Elapsed.TotalSeconds;
		Frame();
		_timer.Start();
	}

	private void Play(string id)
	{
		_timer.Stop();
		_window.Navigate(id, force: true);
	}

	private void Select(int index, bool animate)
	{
		_selected = index;
		World now = _worlds[index];
		GameRecord rec = GameHub.Scores.Get(now.Id);
		_name.Text = now.Title;
		_about.Text = now.About;
		_best.Text = rec.Best > 0 ? Loc.F("Рекорд: {0}", rec.Best) : Loc.T("Рекорда пока нет");
		bool move = animate && !Motion.Reduced;
		foreach (World world in _worlds)
		{
			bool on = ReferenceEquals(world, now);
			if (world.Word != null)
			{
				world.Word.Opacity = on ? 1.0 : 0.55;
			}
			world.Art.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1.0 : 0.0, TimeSpan.FromMilliseconds(move ? 380.0 : 1.0)));
		}
		if (!move || _size <= 0.0)
		{
			_feet = now.Feet;
			_size = now.Size;
			return;
		}
		// Мета перепрыгивает в новый мир, афиша подъезжает следом.
		_anim.Play(MascotClip.Jump, restart: true);
		_nextClip = 0.9;
		((TranslateTransform)_poster.RenderTransform).BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-36.0, 0.0, TimeSpan.FromMilliseconds(320.0)) { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } });
	}

	private void Frame()
	{
		double now = _clock.Elapsed.TotalSeconds;
		double dt = Math.Clamp(now - _last, 0.0, 0.1);
		_last = now;
		_nextClip -= dt;
		if (_nextClip <= 0.0)
		{
			MascotClip clip = _anim.Clip == MascotClip.Idle ? (_clock.Elapsed.TotalSeconds % 3.0 < 1.5 ? MascotClip.Wave : MascotClip.Happy) : MascotClip.Idle;
			_anim.Play(clip, restart: true);
			_nextClip = clip == MascotClip.Idle ? 4.0 : 2.6;
		}
		Point mouse = Mouse.GetPosition(_meta);
		_anim.LookX = Math.Clamp((mouse.X - _feet.X) / 90.0, -1.0, 1.0);
		_anim.LookY = Math.Clamp((mouse.Y - _feet.Y + 50.0) / 90.0, -1.0, 1.0);
		World now2 = _worlds[_selected];
		double k = 1.0 - Math.Exp(-9.0 * dt);
		_feet = new Point(_feet.X + (now2.Feet.X - _feet.X) * k, _feet.Y + (now2.Feet.Y - _feet.Y) * k);
		_size += (now2.Size - _size) * k;
		MascotPose pose = _anim.Update(dt);
		_meta.SetShadow(_feet, 84.0 * _size, 1.0);
		_meta.SetItems(MascotRig.Render(pose, _colors, Affine.Scale(_size, _size).Then(Affine.Translate(_feet.X, _feet.Y))));
	}

	private void DrawRunnerArt(DrawingContext dc, double w, double h)
	{
		dc.DrawRectangle(GamePalette.Vertical((GamePalette.Mix(Pal.Bg, Pal.Accent2, 0.45), 0.0), (GamePalette.Mix(Pal.Bg, Pal.Yellow, 0.18), 1.0)), null, new Rect(0.0, 0.0, w, h));
		dc.DrawEllipse(GamePalette.Solid(Pal.Yellow, 0.9), null, new Point(w * 0.8, h * 0.28), 18.0, 18.0);
		dc.DrawEllipse(GamePalette.Solid(Pal.Yellow, 0.18), null, new Point(w * 0.8, h * 0.28), 30.0, 30.0);
		StreamGeometry hills = new StreamGeometry();
		using (StreamGeometryContext c = hills.Open())
		{
			c.BeginFigure(new Point(0.0, h), isFilled: true, isClosed: true);
			c.LineTo(new Point(0.0, h * 0.62), isStroked: false, isSmoothJoin: true);
			c.BezierTo(new Point(w * 0.2, h * 0.42), new Point(w * 0.35, h * 0.7), new Point(w * 0.55, h * 0.55), isStroked: false, isSmoothJoin: true);
			c.BezierTo(new Point(w * 0.75, h * 0.4), new Point(w * 0.9, h * 0.66), new Point(w, h * 0.58), isStroked: false, isSmoothJoin: true);
			c.LineTo(new Point(w, h), isStroked: false, isSmoothJoin: true);
		}
		hills.Freeze();
		dc.DrawGeometry(GamePalette.Solid(GamePalette.Mix(Pal.Bg, Pal.Accent, 0.35), 0.85), null, hills);
		double gy = h * 0.86;
		dc.DrawRectangle(GamePalette.Solid(GamePalette.Mix(Pal.Surface, Pal.Accent, 0.2)), null, new Rect(0.0, gy, w, h - gy));
		dc.DrawLine(GamePalette.Pen(Pal.Accent, 2.0), new Point(0.0, gy), new Point(w, gy));
		RunnerArt art = new RunnerArt(Pal);
		TransformPool pool = new TransformPool();
		art.Crystal(dc, pool, 150.0, gy, 1.0, 1.0, 0);
		art.Crystal(dc, pool, 168.0, gy, 0.75, 0.7, 1);
		art.Pumpkin(dc, pool, 226.0, gy, 0.9);
		art.Bat(dc, pool, 190.0, 58.0, 1.0, 0);
	}

	private void DrawTetrisArt(DrawingContext dc, double w, double h)
	{
		dc.DrawRectangle(GamePalette.Vertical((GamePalette.Mix(Pal.Bg, Pal.Accent, 0.22), 0.0), (GamePalette.Darken(Pal.Bg, 0.2), 1.0)), null, new Rect(0.0, 0.0, w, h));
		double c = 13.0;
		double ox = 150.0;
		double oy = h - c * 6 - 8.0;
		dc.DrawRoundedRectangle(GamePalette.Solid(Pal.Surface, 0.5), GamePalette.Pen(Pal.Fg, 1.0, 0.12), new Rect(ox - 4.0, oy - 4.0, c * 8 + 8.0, c * 6 + 8.0), 8.0, 8.0);
		CellStyle[] styles = TetrisArt.Styles(Pal);
		string[] rows = { "........", "...2....", "..222...", "6.....11", "66.4.311", "6544433." };
		for (int y = 0; y < rows.Length; y++)
		{
			for (int x = 0; x < rows[y].Length; x++)
			{
				char ch = rows[y][x];
				if (ch != '.')
				{
					styles[ch - '0'].Draw(dc, ox + x * c, oy + y * c, c);
				}
			}
		}
	}

	private TextBlock Text(string text, double size, Color color, FontWeight weight)
	{
		return new TextBlock
		{
			Text = text,
			FontSize = size,
			FontWeight = weight,
			FontFamily = size >= 20.0 ? Surfaces.Display : new FontFamily("Segoe UI Variable Display, Segoe UI"),
			Foreground = GamePalette.Solid(color),
			HorizontalAlignment = HorizontalAlignment.Center,
			TextAlignment = TextAlignment.Center
		};
	}
}
