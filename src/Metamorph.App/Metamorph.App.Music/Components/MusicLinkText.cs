using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Metamorph.Core.Music;

namespace Metamorph.App.Music.Components;

/// <summary>
/// Строка-ссылка (2.0, E1): подпись с кликабельными исполнителями (и альбомом), обрезка многоточием.
/// Обёртка над ArtistLinks.Fill — повторное заполнение тем же треком ничего не пересобирает.
/// </summary>
internal static class MusicLinkText
{
	public static TextBlock Create(double fontSize, Brush foreground, Thickness margin)
	{
		return new TextBlock
		{
			Foreground = foreground,
			FontSize = fontSize,
			Margin = margin,
			TextTrimming = TextTrimming.CharacterEllipsis
		};
	}

	/// <summary>Трек есть — имена ссылками; нет — обычный текст fallback.</summary>
	public static TextBlock Create(MusicTrack? track, string fallback, Brush hover, double fontSize, Brush foreground, Thickness margin, bool album = false)
	{
		TextBlock block = Create(fontSize, foreground, margin);
		if (track != null)
		{
			ArtistLinks.Fill(block, track, fallback, hover, album: album);
		}
		else
		{
			block.Text = fallback;
		}
		return block;
	}
}
