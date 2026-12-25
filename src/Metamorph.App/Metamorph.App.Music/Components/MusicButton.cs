using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Metamorph.App.Music.Components;

/// <summary>Кнопка окна «Музыка» (стиль — из ресурсов окна, MusicTheme.ButtonStyle). Тот же код, что был в MusicWindow.Btn.</summary>
internal static class MusicButton
{
	// Один набор значков на всё приложение: Segoe MDL2 вместо эмодзи.
	private static readonly System.Collections.Generic.Dictionary<string, string> Icons = new System.Collections.Generic.Dictionary<string, string>
	{
		["🔁"] = "\uE8EE", ["🔂"] = "\uE8ED", ["⏮"] = "\uE892", ["⏭"] = "\uE893", ["🔀"] = "\uE8B1", ["👎"] = "\uE8E0", ["🌊"] = "\uE9D9",
		["♡"] = "\uEB51", ["♥"] = "\uEB52", ["🔊"] = "\uE995", ["🔉"] = "\uE994", ["🔇"] = "\uE74F", ["⏲"] = "\uE916", ["⏹"] = "\uE71A", ["＋"] = "\uE710",
		["📝"] = "\uE8BD", ["☰"] = "\uE8FD", ["⧉"] = "\uE8A7", ["⛶"] = "\uE740", ["🔍"] = "\uE721", ["⚙"] = "\uE713", ["📊"] = "\uE9D2",
		["▶"] = "\uE768", ["⏸"] = "\uE769", ["🎵"] = "\uE8D6", ["🖥"] = "\uE7F4", ["✕"] = "\uE711", ["⟳"] = "\uE72C", ["←"] = "\uE72B"
	};

	/// <summary>Подпись кнопки: ведущий значок рисуется шрифтом значков, текст за ним остаётся текстом.</summary>
	public static object Glyph(string text)
	{
		string t = text.Trim();
		int space = t.IndexOf(' ');
		string head = space < 0 ? t : t.Substring(0, space);
		string tail = space < 0 ? "" : t.Substring(space).Trim();
		if (!Icons.TryGetValue(head, out string? icon))
		{
			return text;
		}
		TextBlock mark = new TextBlock { Text = icon, FontFamily = new FontFamily("Segoe MDL2 Assets"), VerticalAlignment = VerticalAlignment.Center };
		if (tail.Length == 0)
		{
			return mark;
		}
		StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
		row.Children.Add(mark);
		TextBlock label = new TextBlock { Text = Icons.TryGetValue(tail, out string? second) ? second : tail, Margin = new Thickness(8.0, 0.0, 0.0, 0.0), VerticalAlignment = VerticalAlignment.Center };
		if (second != null)
		{
			label.FontFamily = mark.FontFamily;
		}
		row.Children.Add(label);
		return row;
	}

	public static Button Create(string text, Action click, bool transparent = false, string? tip = null, bool accent = false)
	{
		Button b = new Button { Content = Glyph(text) };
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
			System.Windows.Automation.AutomationProperties.SetName(b, tip);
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
