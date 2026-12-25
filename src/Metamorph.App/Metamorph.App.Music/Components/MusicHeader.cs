using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Metamorph.Core.Music;

namespace Metamorph.App.Music.Components;

/// <summary>
/// Шапки окна «Музыка» (2.0, E1): заголовок раздела с волнистой чертой (полки главной и страницы исполнителя)
/// и обложка/аватарка большой шапки списка (то, что раньше собирал MusicWindow.SetHeaderCover).
/// </summary>
internal static class MusicHeader
{
	/// <summary>Заголовок раздела: шрифтом заголовков.</summary>
	public static StackPanel Section(string title, Brush squiggle)
	{
		StackPanel box = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		box.Children.Add(new TextBlock
		{
			Text = title,
			FontSize = 19.0,
			FontFamily = Metamorph.App.Infrastructure.Surfaces.Display,
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		return box;
	}

	/// <summary>Содержимое обложки большой шапки: аватарка исполнителя или глиф + картинка. Возвращает (форму, содержимое).</summary>
	public static (Geometry Clip, UIElement Content) Cover(string title, string glyph, string? coverUrl, bool avatar, double size)
	{
		if (avatar)
		{
			return (CoverShapes.Get(CoverShapes.ForCollection(CollectionKind.Artist), size), ArtistAvatar.WithPhoto(title, coverUrl, size));
		}
		CoverShape shape = glyph == "🎤" ? CoverShapes.ForCollection(CollectionKind.Artist) : (glyph == "📃" || glyph == "⭐" ? CoverShapes.ForCollection(CollectionKind.Playlist) : CoverShapes.ForTrack());
		Grid g = new Grid();
		g.Children.Add(new TextBlock
		{
			Text = glyph,
			FontSize = 44.0,
			Foreground = MusicTheme.Accent,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		});
		ImageSource? image = CoverCache.Get(coverUrl, (int)Math.Round(size * 2.0));
		if (image != null)
		{
			g.Children.Add(new Image
			{
				Source = image,
				Stretch = Stretch.UniformToFill
			});
		}
		return (CoverShapes.Get(shape, size), g);
	}
}
