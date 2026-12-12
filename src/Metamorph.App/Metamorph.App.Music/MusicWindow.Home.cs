using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;

namespace Metamorph.App.Music;

// Главная: приветствие, большая карточка «Моя волна» с настроением, «Недавно играло» и подборки Яндекса.
internal sealed partial class MusicWindow
{
	private const double CardSize = 164.0;

	private IReadOnlyList<MusicHomeBlock>? _homeBlocks;

	private DateTime _homeLoadedAt;

	private TextBlock? _heroPlayGlyph;

	private async Task ShowHomeAsync(YandexMusicClient y)
	{
		StackPanel page = new StackPanel { Margin = new Thickness(28.0, 22.0, 28.0, 28.0) };
		ShowPage("", "", "", page, header: false);
		int token = _viewToken;
		page.Children.Add(new TextBlock
		{
			Text = Greeting(),
			FontSize = 26.0,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(2.0, 0.0, 0.0, 16.0)
		});
		page.Children.Add(BuildWaveHero());
		List<MusicTrack> recent = _player.Stats.History.Take(16).Select(r => r.ToTrack()).ToList();
		if (recent.Count > 0)
		{
			page.Children.Add(Shelf(Loc.T("Недавно играло"), recent.Select(t => TrackCard(t, recent, Loc.T("Недавно играло"))).ToList()));
		}
		StackPanel remote = new StackPanel();
		page.Children.Add(remote);
		remote.Children.Add(Shelf(Loc.T("Для вас"), Enumerable.Range(0, 6).Select(_ => SkeletonCard()).ToList()));
		IReadOnlyList<MusicHomeBlock> blocks;
		try
		{
			if (_homeBlocks != null && DateTime.Now - _homeLoadedAt < TimeSpan.FromMinutes(10.0))
			{
				blocks = _homeBlocks;
			}
			else
			{
				blocks = await y.GetHomeAsync();
				_homeBlocks = blocks;
				_homeLoadedAt = DateTime.Now;
			}
		}
		catch (Exception ex)
		{
			if (token != _viewToken)
			{
				return;
			}
			remote.Children.Clear();
			remote.Children.Add(Para(Loc.F("Подборки Яндекса не загрузились: {0}", ex.Message)));
			Button retry = Btn(Loc.T("⟳  Повторить"), delegate
			{
				_homeBlocks = null;
				Refresh();
			});
			retry.HorizontalAlignment = HorizontalAlignment.Left;
			remote.Children.Add(retry);
			return;
		}
		if (token != _viewToken)
		{
			return;
		}
		remote.Children.Clear();
		foreach (MusicHomeBlock block in blocks)
		{
			if (block.Collections.Count > 0)
			{
				remote.Children.Add(Shelf(block.Title, block.Collections.Select(c => CollectionCard(c)).ToList()));
			}
			if (block.Tracks.Count > 0)
			{
				IReadOnlyList<MusicTrack> list = block.Tracks;
				string title = block.Title;
				remote.Children.Add(Shelf(title, list.Select(t => TrackCard(t, list, title)).ToList()));
			}
		}
		if (blocks.Count == 0)
		{
			remote.Children.Add(Para(Loc.T("Яндекс пока не прислал подборок.")));
		}
	}

	private string Greeting()
	{
		int hour = DateTime.Now.Hour;
		string part = hour < 5 ? Loc.T("Доброй ночи") : (hour < 12 ? Loc.T("Доброе утро") : (hour < 18 ? Loc.T("Добрый день") : Loc.T("Добрый вечер")));
		string? name = _player.Yandex?.Account?.DisplayName;
		return string.IsNullOrWhiteSpace(name) ? part : part + ", " + name;
	}

	private UIElement BuildWaveHero()
	{
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		double radius = Math.Min(40.0, Math.Max(10.0, MusicTheme.CoverRadius * 2.0));
		MusicTrack? now = _player.IsWave ? _player.Current : null;
		Grid coverGrid = new Grid();
		coverGrid.Children.Add(new TextBlock
		{
			Text = "🌊",
			FontSize = 72.0,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		});
		ImageSource? image = CoverCache.Get(now?.Cover(400), 352);
		if (image != null)
		{
			coverGrid.Children.Add(new Image { Source = image, Stretch = Stretch.UniformToFill });
		}
		Border cover = new Border
		{
			Width = 176.0,
			Height = 176.0,
			CornerRadius = new CornerRadius(radius),
			Background = MusicTheme.Alpha(MusicTheme.Bg, 0.35),
			Clip = CoverShapes.Get(CoverShapes.ForHero(), 176.0),
			Child = coverGrid
		};
		Add(grid, cover, 0);
		StackPanel info = new StackPanel
		{
			Margin = new Thickness(26.0, 0.0, 16.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		info.Children.Add(new TextBlock
		{
			Text = Loc.T("Моя волна"),
			FontSize = 40.0,
			FontWeight = FontWeights.Bold
		});
		TextBlock nowText = new TextBlock
		{
			Foreground = MusicTheme.Fg,
			Opacity = 0.75,
			TextTrimming = TextTrimming.CharacterEllipsis,
			Margin = new Thickness(0.0, 2.0, 0.0, 14.0)
		};
		if (now != null)
		{
			// «Сейчас: Исполнители — Название»: перевод строки сохраняется, имена внутри неё — ссылки.
			string format = Loc.F("Сейчас: {0}", "\u0000");
			int at = format.IndexOf('\u0000');
			string head = at >= 0 ? format.Substring(0, at) : "";
			string tail = at >= 0 ? format.Substring(at + 1) : "";
			ArtistLinks.Fill(nowText, now, Loc.F("Сейчас: {0}", now.ArtistText + " — " + now.FullTitle), _cfg.DynamicColor ? _live : MusicTheme.Accent, head, " — " + now.FullTitle + tail);
		}
		else
		{
			nowText.Text = Loc.T("Бесконечный поток музыки под ваше настроение");
		}
		info.Children.Add(nowText);
		WrapPanel moods = new WrapPanel();
		foreach ((string key, string label) in WaveOptions.Moods)
		{
			string k = key;
			string l = label;
			moods.Children.Add(Chip("✦ " + l, _cfg.WaveMood == k, () => ApplyWave(k, _cfg.WaveDiversity, l)));
		}
		info.Children.Add(moods);
		WrapPanel diversity = new WrapPanel();
		foreach ((string key, string label) in WaveOptions.Diversity)
		{
			string k = key;
			string l = label;
			diversity.Children.Add(Chip(l, _cfg.WaveDiversity == k, () => ApplyWave(_cfg.WaveMood, k, l)));
		}
		info.Children.Add(diversity);
		Add(grid, info, 1);
		if (_player.IsWave)
		{
			StackPanel upcoming = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(0.0, 0.0, 18.0, 0.0)
			};
			foreach (int index in _player.Queue.UpcomingIndices(3).Skip(1))
			{
				MusicTrack t = _player.Queue.Items[index];
				double r = Math.Min(16.0, radius / 2.0);
				upcoming.Children.Add(new Border
				{
					Width = 70.0,
					Height = 70.0,
					CornerRadius = new CornerRadius(r),
					Background = MusicTheme.Alpha(MusicTheme.Bg, 0.35),
					Clip = CoverShapes.Get(CoverShapes.ForTrack(), 70.0),
					Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
					Opacity = 0.9,
					ToolTip = Loc.F("Дальше: {0}", t.ArtistText + " — " + t.FullTitle),
					Child = new Image { Source = CoverCache.Get(t.Cover(200), 140), Stretch = Stretch.UniformToFill }
				});
			}
			Add(grid, upcoming, 2);
		}
		_heroPlayGlyph = new TextBlock
		{
			FontSize = 30.0,
			Foreground = Brushes.Black,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		Border play = new Border
		{
			Width = 80.0,
			Height = 80.0,
			CornerRadius = new CornerRadius(40.0),
			Background = Brushes.White,
			Cursor = Cursors.Hand,
			VerticalAlignment = VerticalAlignment.Center,
			ToolTip = Loc.T("Слушать волну"),
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = new ScaleTransform(1.0, 1.0),
			Clip = CoverShapes.Get(CoverShape.Cookie, 80.0),
			Child = _heroPlayGlyph
		};
		UpdateHeroPlayGlyph();
		play.MouseEnter += delegate
		{
			ScaleTo(play, 1.08);
		};
		play.MouseLeave += delegate
		{
			ScaleTo(play, 1.0);
		};
		play.MouseLeftButtonUp += delegate
		{
			if (_player.IsWave)
			{
				_player.TogglePlay();
				return;
			}
			Run(async () =>
			{
				await _player.StartWaveAsync();
				if (_section == Section.Home)
				{
					Refresh();
				}
			});
		};
		Add(grid, _cfg.Visualizer ? HeroPlay(play) : play, 3);
		return new Border
		{
			CornerRadius = new CornerRadius(26.0),
			Padding = new Thickness(22.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 28.0),
			MinHeight = 220.0,
			Background = HeroBrush(),
			Child = grid
		};
	}

	private void ApplyWave(string mood, string diversity, string label)
	{
		Run(async () =>
		{
			await _player.SetWaveOptionsAsync(mood, diversity);
			Notice(Loc.F("Моя волна: {0}", label));
			if (_section == Section.Home)
			{
				Refresh();
			}
		});
	}

	private void UpdateHeroPlayGlyph()
	{
		if (_heroPlayGlyph == null)
		{
			return;
		}
		bool playing = _player.IsWave && _player.IsPlaying;
		_heroPlayGlyph.Text = playing ? "⏸" : "▶";
		_heroPlayGlyph.Margin = playing ? new Thickness(0.0) : new Thickness(5.0, 0.0, 0.0, 2.0);
	}

	private static Button Chip(string label, bool selected, Action click)
	{
		Button b = Btn(label, click, accent: selected);
		if (!selected)
		{
			b.Background = MusicTheme.Alpha(MusicTheme.Bg, 0.35);
		}
		b.Padding = new Thickness(14.0, 6.0, 14.0, 6.0);
		b.Margin = new Thickness(0.0, 0.0, 8.0, 8.0);
		b.FontSize = 12.5;
		return b;
	}

	private static void ScaleTo(UIElement element, double scale)
	{
		if (element.RenderTransform is not ScaleTransform transform || transform.IsFrozen)
		{
			return;
		}
		DoubleAnimation a = new DoubleAnimation(scale, new Duration(TimeSpan.FromMilliseconds(180.0))) { EasingFunction = EaseOut() };
		transform.BeginAnimation(ScaleTransform.ScaleXProperty, a);
		transform.BeginAnimation(ScaleTransform.ScaleYProperty, a);
	}

	// ---------- карусели ----------

	private UIElement Shelf(string title, IReadOnlyList<UIElement> cards)
	{
		StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
		foreach (UIElement card in cards)
		{
			row.Children.Add(card);
		}
		ScrollViewer viewer = new ScrollViewer
		{
			HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
			VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Content = row,
			Padding = new Thickness(0.0, 6.0, 0.0, 2.0)
		};
		viewer.PreviewMouseWheel += (_, e) =>
		{
			e.Handled = true;
			if (Keyboard.Modifiers == ModifierKeys.Shift)
			{
				AnimateScroll(viewer, viewer.HorizontalOffset - e.Delta * 1.5, horizontal: true, 220.0);
			}
			else
			{
				_page.ScrollToVerticalOffset(_page.VerticalOffset - e.Delta);
			}
		};
		DockPanel head = new DockPanel
		{
			Margin = new Thickness(2.0, 0.0, 0.0, 8.0),
			LastChildFill = true
		};
		Button next = ArrowButton("›", () => AnimateScroll(viewer, viewer.HorizontalOffset + viewer.ViewportWidth * 0.8, horizontal: true));
		Button prev = ArrowButton("‹", () => AnimateScroll(viewer, viewer.HorizontalOffset - viewer.ViewportWidth * 0.8, horizontal: true));
		DockPanel.SetDock(next, System.Windows.Controls.Dock.Right);
		DockPanel.SetDock(prev, System.Windows.Controls.Dock.Right);
		head.Children.Add(next);
		head.Children.Add(prev);
		StackPanel titleBox = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		titleBox.Children.Add(new TextBlock
		{
			Text = title,
			FontSize = 21.0,
			FontWeight = FontWeights.SemiBold,
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		System.Windows.Shapes.Path squiggle = CoverShapes.Squiggle(46.0, _cfg.DynamicColor ? _live : MusicTheme.Accent);
		squiggle.Margin = new Thickness(1.0, 2.0, 0.0, 0.0);
		titleBox.Children.Add(squiggle);
		head.Children.Add(titleBox);
		StackPanel shelf = new StackPanel { Margin = new Thickness(0.0, 0.0, 0.0, 22.0) };
		shelf.Children.Add(head);
		shelf.Children.Add(viewer);
		return shelf;
	}

	private static Button ArrowButton(string text, Action click)
	{
		Button b = Btn(text, click, transparent: true);
		b.Width = 34.0;
		b.Height = 30.0;
		b.Padding = new Thickness(0.0);
		b.FontSize = 18.0;
		b.Margin = new Thickness(4.0, 0.0, 0.0, 0.0);
		return b;
	}

	private UIElement CollectionCard(MusicCollection c)
	{
		string kind = c.Kind switch
		{
			CollectionKind.Album => Loc.T("Альбом"),
			CollectionKind.Artist => Loc.T("Исполнитель"),
			_ => Loc.T("Плейлист")
		};
		string glyph = c.Kind == CollectionKind.Artist ? ArtistNames.Initials(c.Title) : GlyphOf(c);
		return Card(c.Cover(400), c.Title, c.Subtitle.Length > 0 ? c.Subtitle : kind, glyph, () => OpenCollection(c), () => PlayCollectionAsync(c), CoverShapes.ForCollection(c.Kind), c.Kind == CollectionKind.Playlist);
	}

	private UIElement TrackCard(MusicTrack t, IReadOnlyList<MusicTrack> list, string source)
	{
		return Card(t.Cover(400), t.FullTitle, t.ArtistText, "♪", () => PlayFrom(list, t, source), null, CoverShapes.ForTrack(), false, t);
	}

	private UIElement Card(string? coverUrl, string title, string subtitle, string glyph, Action open, Func<Task>? play, CoverShape shape, bool stacked, MusicTrack? track = null)
	{
		double radius = Math.Min(CardSize / 2.0, MusicTheme.CoverRadius * 1.6);
		Grid art = new Grid
		{
			Width = CardSize,
			Height = CardSize,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = ArtTransform()
		};
		if (stacked)
		{
			AddStack(art, shape, CardSize);
		}
		Grid inner = new Grid();
		inner.Children.Add(new TextBlock
		{
			Text = glyph,
			FontSize = 46.0,
			Foreground = MusicTheme.Muted,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		});
		ImageSource? image = CoverCache.Get(coverUrl, 328);
		if (image != null)
		{
			inner.Children.Add(new Image { Source = image, Stretch = Stretch.UniformToFill });
		}
		art.Children.Add(new Border
		{
			CornerRadius = new CornerRadius(radius),
			Background = MusicTheme.Surface,
			Clip = CoverShapes.Get(shape, CardSize),
			Child = inner
		});
		Border? overlay = null;
		if (play != null)
		{
			overlay = new Border
			{
				Width = 46.0,
				Height = 46.0,
				CornerRadius = new CornerRadius(23.0),
				Background = MusicTheme.Accent,
				HorizontalAlignment = HorizontalAlignment.Right,
				VerticalAlignment = VerticalAlignment.Bottom,
				Margin = new Thickness(0.0, 0.0, 10.0, 10.0),
				Opacity = 0.0,
				Cursor = Cursors.Hand,
				ToolTip = Loc.T("Слушать"),
				Child = new TextBlock
				{
					Text = "▶",
					FontSize = 18.0,
					Foreground = MusicTheme.OnAccent,
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness(3.0, 0.0, 0.0, 1.0)
				}
			};
			overlay.MouseLeftButtonUp += (_, e) =>
			{
				e.Handled = true;
				Run(play);
			};
			art.Children.Add(overlay);
		}
		StackPanel card = new StackPanel
		{
			Width = CardSize,
			Margin = new Thickness(0.0, 0.0, 18.0, 0.0),
			Background = Brushes.Transparent,
			Cursor = Cursors.Hand
		};
		card.Children.Add(art);
		card.Children.Add(new TextBlock
		{
			Text = title,
			FontWeight = FontWeights.SemiBold,
			FontSize = 13.5,
			Margin = new Thickness(2.0, 8.0, 2.0, 0.0),
			TextTrimming = TextTrimming.CharacterEllipsis,
			ToolTip = title
		});
		if (subtitle.Length > 0)
		{
			TextBlock sub = new TextBlock
			{
				Foreground = MusicTheme.Muted,
				FontSize = 12.0,
				Margin = new Thickness(2.0, 2.0, 2.0, 0.0),
				TextTrimming = TextTrimming.CharacterEllipsis
			};
			if (track != null)
			{
				// Карточка трека: имена — ссылки; их клик гасится, поэтому карточка не включает трек.
				ArtistLinks.Fill(sub, track, subtitle, _cfg.DynamicColor ? _live : MusicTheme.Accent);
			}
			else
			{
				sub.Text = subtitle;
			}
			card.Children.Add(sub);
		}
		card.MouseEnter += delegate
		{
			HoverArt(art, on: true);
			overlay?.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1.0, FadeOutTime));
		};
		card.MouseLeave += delegate
		{
			HoverArt(art, on: false);
			overlay?.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, FadeInTime));
		};
		card.MouseLeftButtonUp += delegate
		{
			open();
		};
		return card;
	}

	private static UIElement SkeletonCard()
	{
		StackPanel card = new StackPanel
		{
			Width = CardSize,
			Margin = new Thickness(0.0, 0.0, 18.0, 0.0)
		};
		card.Children.Add(new Border { Width = CardSize, Height = CardSize, Background = MusicTheme.Surface, Clip = CoverShapes.Get(CoverShapes.ForTrack(), CardSize) });
		card.Children.Add(new Border { Width = 120.0, Height = 12.0, CornerRadius = new CornerRadius(4.0), Background = MusicTheme.Surface, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2.0, 10.0, 0.0, 0.0) });
		card.Children.Add(new Border { Width = 80.0, Height = 10.0, CornerRadius = new CornerRadius(4.0), Background = MusicTheme.Surface, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2.0, 6.0, 0.0, 0.0) });
		DoubleAnimation shimmer = new DoubleAnimation(0.35, 0.8, new Duration(TimeSpan.FromMilliseconds(900.0)))
		{
			AutoReverse = true,
			RepeatBehavior = RepeatBehavior.Forever
		};
		card.BeginAnimation(UIElement.OpacityProperty, shimmer);
		return card;
	}
}
