using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;

namespace Metamorph.App.Music.Components;

/// <summary>
/// Карточка и полка (карусель) окна «Музыка» (2.0, E1) — код, который был в MusicWindow.Home.cs (Card/Shelf).
/// Главная пользуется ими через прежние методы-обёртки MusicWindow.Card/Shelf, страница исполнителя — напрямую.
/// Новых эффектов нет: свечение при наведении по-прежнему делает окно (IMusicHost.HoverArt).
/// </summary>
internal static class MusicCard
{
	public const double Size = 164.0;

	private static readonly Duration FadeOutTime = new Duration(TimeSpan.FromMilliseconds(150.0));
	private static readonly Duration FadeInTime = new Duration(TimeSpan.FromMilliseconds(240.0));

	public static UIElement Build(IMusicHost host, string? coverUrl, string title, string subtitle, string glyph, Action open, Func<Task>? play, CoverShape shape, bool stacked, MusicTrack? track = null)
	{
		double radius = Math.Min(Size / 2.0, MusicTheme.CoverRadius * 1.6);
		Grid art = new Grid
		{
			Width = Size,
			Height = Size,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = ArtTransform()
		};
		if (stacked)
		{
			host.AddStack(art, shape, Size);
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
			Clip = CoverShapes.Get(shape, Size),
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
				host.Run(play);
			};
			art.Children.Add(overlay);
		}
		StackPanel card = new StackPanel
		{
			Width = Size,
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
			// Карточка трека: имена — ссылки; их клик гасится, поэтому карточка не включает трек.
			card.Children.Add(MusicLinkText.Create(track, subtitle, host.LinkHover, 12.0, MusicTheme.Muted, new Thickness(2.0, 2.0, 2.0, 0.0)));
		}
		card.MouseEnter += delegate
		{
			host.HoverArt(art, true);
			overlay?.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1.0, FadeOutTime));
		};
		card.MouseLeave += delegate
		{
			host.HoverArt(art, false);
			overlay?.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, FadeInTime));
		};
		card.MouseLeftButtonUp += delegate
		{
			open();
		};
		return card;
	}

	/// <summary>Полка: заголовок с «волной», стрелки и горизонтальная лента карточек. Колёсико прокручивает страницу,
	/// Shift+колёсико — ленту.</summary>
	public static UIElement Shelf(IMusicHost host, string title, IReadOnlyList<UIElement> cards)
	{
		StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
		foreach (UIElement item in cards)
		{
			row.Children.Add(item);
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
				host.Scroll(viewer, viewer.HorizontalOffset - e.Delta * 1.5, true, 220.0);
			}
			else
			{
				host.Page.ScrollToVerticalOffset(host.Page.VerticalOffset - e.Delta);
			}
		};
		DockPanel head = new DockPanel
		{
			Margin = new Thickness(2.0, 0.0, 0.0, 8.0),
			LastChildFill = true
		};
		Button next = MusicButton.Arrow("›", () => host.Scroll(viewer, viewer.HorizontalOffset + viewer.ViewportWidth * 0.8, true, 320.0));
		Button prev = MusicButton.Arrow("‹", () => host.Scroll(viewer, viewer.HorizontalOffset - viewer.ViewportWidth * 0.8, true, 320.0));
		DockPanel.SetDock(next, System.Windows.Controls.Dock.Right);
		DockPanel.SetDock(prev, System.Windows.Controls.Dock.Right);
		head.Children.Add(next);
		head.Children.Add(prev);
		head.Children.Add(MusicHeader.Section(title, host.LinkHover));
		StackPanel shelf = new StackPanel { Margin = new Thickness(0.0, 0.0, 0.0, 22.0) };
		shelf.Children.Add(head);
		shelf.Children.Add(viewer);
		return shelf;
	}

	// Масштаб, наклон и подъём обложки при наведении (анимирует IMusicHost.HoverArt).
	private static Transform ArtTransform()
	{
		TransformGroup group = new TransformGroup();
		group.Children.Add(new ScaleTransform(1.0, 1.0));
		group.Children.Add(new RotateTransform(0.0));
		group.Children.Add(new TranslateTransform());
		return group;
	}
}
