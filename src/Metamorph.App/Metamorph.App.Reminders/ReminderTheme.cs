using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;

namespace Metamorph.App.Reminders;

// Цвета активной темы Metamorph и стиль кнопок для окон напоминаний.
internal static class ReminderTheme
{
	private const string ButtonXaml = "<Style xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:mm=\"clr-namespace:Metamorph.App.Infrastructure;assembly=Metamorph\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" TargetType=\"Button\">"
		+ "<Setter Property=\"Foreground\" Value=\"{DynamicResource RemFg}\"/><Setter Property=\"Background\" Value=\"{DynamicResource RemSurface}\"/>"
		+ "<Setter Property=\"Padding\" Value=\"12,6\"/><Setter Property=\"Cursor\" Value=\"Hand\"/><Setter Property=\"FocusVisualStyle\" Value=\"{x:Null}\"/>"
		+ "<Setter Property=\"Template\"><Setter.Value><ControlTemplate TargetType=\"Button\">"
		+ "<mm:CutBorder x:Name=\"Bd\" Cut=\"8\" Background=\"{TemplateBinding Background}\" Padding=\"{TemplateBinding Padding}\">"
		+ "<ContentPresenter HorizontalAlignment=\"{TemplateBinding HorizontalContentAlignment}\" VerticalAlignment=\"Center\"/></mm:CutBorder>"
		+ "<ControlTemplate.Triggers><Trigger Property=\"IsMouseOver\" Value=\"True\"><Setter TargetName=\"Bd\" Property=\"Opacity\" Value=\"0.82\"/></Trigger>"
		+ "<Trigger Property=\"IsPressed\" Value=\"True\"><Setter TargetName=\"Bd\" Property=\"Opacity\" Value=\"0.65\"/></Trigger>"
		+ "<Trigger Property=\"IsEnabled\" Value=\"False\"><Setter TargetName=\"Bd\" Property=\"Opacity\" Value=\"0.4\"/></Trigger></ControlTemplate.Triggers>"
		+ "</ControlTemplate></Setter.Value></Setter></Style>";

	private static Style? _button;

	public static SolidColorBrush Bg { get; private set; } = Brushes.Black;
	public static SolidColorBrush Surface { get; private set; } = Brushes.DimGray;
	public static SolidColorBrush Fg { get; private set; } = Brushes.White;
	public static SolidColorBrush Muted { get; private set; } = Brushes.Gray;
	public static SolidColorBrush Accent { get; private set; } = Brushes.MediumPurple;
	public static SolidColorBrush OnAccent { get; private set; } = Brushes.Black;
	public static bool IsDark { get; private set; } = true;

	// Акцент из обоев (Metamorph Плюс); null — акцент темы.
	public static string? AccentOverride { get; set; }

	public static void Load()
	{
		string bg = P("Background", "#1E1E2E");
		string fg = P("Foreground", "#CDD6F4");
		string accent = AccentOverride ?? P("Accent", "#CBA6F7");
		Bg = BrushFactory.Solid(bg);
		Surface = BrushFactory.Solid(P("Surface", "#313244"));
		Fg = BrushFactory.Solid(fg);
		Muted = BrushFactory.Solid(P("Muted", "#6C7086"));
		Accent = BrushFactory.Solid(accent);
		Color a = BrushFactory.ToColor(accent);
		OnAccent = BrushFactory.Solid((0.2126 * a.R + 0.7152 * a.G + 0.0722 * a.B) / 255.0 > 0.6 ? "#111114" : "#FFFFFF");
		Color b = BrushFactory.ToColor(bg);
		IsDark = (0.2126 * b.R + 0.7152 * b.G + 0.0722 * b.B) / 255.0 < 0.5;
	}

	public static void Apply(ResourceDictionary resources)
	{
		Load();
		resources["RemFg"] = Fg;
		resources["RemSurface"] = Surface;
		_button ??= (Style)XamlReader.Parse(ButtonXaml);
		resources[typeof(Button)] = _button;
	}

	public static SolidColorBrush Alpha(SolidColorBrush brush, double opacity)
	{
		Color c = brush.Color;
		SolidColorBrush result = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255.0 * Math.Clamp(opacity, 0.0, 1.0)), c.R, c.G, c.B));
		result.Freeze();
		return result;
	}

	public static Button Btn(string text, Action click, bool accent = false, bool transparent = false, string? tip = null)
	{
		Button b = new Button { Content = Loc.T(text) };
		if (accent)
		{
			b.Background = Accent;
			b.Foreground = OnAccent;
			b.FontWeight = FontWeights.SemiBold;
		}
		else if (transparent)
		{
			b.Background = Brushes.Transparent;
		}
		if (tip != null)
		{
			b.ToolTip = Loc.T(tip);
		}
		b.Click += delegate
		{
			click();
		};
		return b;
	}

	private static string P(string name, string fallback)
	{
		try
		{
			object? palette = App.Current?.Session?.Active?.Palette;
			if (palette?.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(palette) is string s && s.Length > 0)
			{
				return s;
			}
		}
		catch
		{
		}
		return fallback;
	}
}
