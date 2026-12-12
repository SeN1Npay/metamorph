using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Metamorph.App.Music.Components;

/// <summary>Кнопка окна «Музыка» (стиль — из ресурсов окна, MusicTheme.ButtonStyle). Тот же код, что был в MusicWindow.Btn.</summary>
internal static class MusicButton
{
	public static Button Create(string text, Action click, bool transparent = false, string? tip = null, bool accent = false)
	{
		Button b = new Button { Content = text };
		if (transparent)
		{
			b.Background = Brushes.Transparent;
		}
		if (accent)
		{
			b.Background = MusicTheme.Accent;
			b.Foreground = MusicTheme.OnAccent;
			b.FontWeight = FontWeights.SemiBold;
		}
		if (tip != null)
		{
			b.ToolTip = tip;
		}
		b.Click += delegate
		{
			click();
		};
		return b;
	}

	// Стрелка прокрутки полки «‹ ›».
	public static Button Arrow(string text, Action click)
	{
		Button b = Create(text, click, transparent: true);
		b.Width = 34.0;
		b.Height = 30.0;
		b.Padding = new Thickness(0.0);
		b.FontSize = 18.0;
		b.Margin = new Thickness(4.0, 0.0, 0.0, 0.0);
		return b;
	}
}
