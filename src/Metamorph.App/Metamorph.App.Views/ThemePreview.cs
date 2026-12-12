using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Models;

namespace Metamorph.App.Views;

/// <summary>
/// Живой предпросмотр темы без применения (1.8): миниатюра рабочего стола — обои или фон палитры, панель,
/// остров, окно с заголовком и терминал, док — в цветах палитры. Чистая векторная картинка: замороженные кисти,
/// без эффектов, растрового кэша и таймеров; строится один раз при выборе темы.
/// Используется на главной («Сейчас») и в «Галерее» (тему видно до установки, по цветам из index.json).
/// На вкладке «Темы» живое превью выбранной темы уже было (PreviewDesktop из BAML) — его не дублируем.
/// </summary>
internal static class ThemePreview
{
	public sealed class Layout
	{
		public bool Bar { get; init; } = true;
		public bool BarBottom { get; init; }
		public bool Dock { get; init; } = true;
		public bool Island { get; init; } = true;
		public bool AccentTitle { get; init; }
		public bool Taskbar { get; init; } = true;
	}

	// Тема целиком: палитра, обои (картинка/градиент/цвет) и включённые панель, док, остров.
	public static FrameworkElement Build(ThemeProfile theme, string? wallpaperPath, double width = 320.0)
	{
		Brush? wallpaper = null;
		try
		{
			wallpaper = BrushFactory.Wallpaper(theme, wallpaperPath);
		}
		catch (Exception ex)
		{
			Metamorph.Core.Services.Log.Warn("Превью темы: обои — " + ex.Message);
		}
		Layout layout = new Layout
		{
			Bar = theme.Bar.Enabled,
			BarBottom = theme.Bar.Position == BarPosition.Bottom,
			Dock = theme.Dock.Enabled,
			Island = theme.Island.Enabled && theme.Island.Idle != IslandIdle.Hidden,
			AccentTitle = theme.System.AccentOnTitleBars,
			Taskbar = theme.Taskbar.Mode != TaskbarMode.Hidden
		};
		return Build(theme.Palette ?? new Palette(), wallpaper, layout, width);
	}

	// Палитра из галереи: index.json хранит цвета в порядке background, surface, accent, accent2, green, yellow, red, foreground.
	public static Palette FromGallery(IReadOnlyList<string> colors)
	{
		Palette p = new Palette();
		string At(int i, string fallback) => i < colors.Count && !string.IsNullOrWhiteSpace(colors[i]) ? colors[i] : fallback;
		p.Background = At(0, p.Background);
		p.Surface = At(1, p.Surface);
		p.Accent = At(2, p.Accent);
		p.Accent2 = At(3, p.Accent2);
		p.Green = At(4, p.Green);
		p.Yellow = At(5, p.Yellow);
		p.Red = At(6, p.Red);
		p.Foreground = At(7, p.Foreground);
		return p;
	}

	public static FrameworkElement Build(Palette p, Brush? wallpaper, Layout? layout = null, double width = 320.0)
	{
		Layout l = layout ?? new Layout();
		double k = Math.Max(0.4, width / 320.0);
		double W = 320.0 * k, H = 180.0 * k;
		Color bg = ThemeWindowColors.Parse(p.Background, Color.FromRgb(30, 30, 46));
		Color surface = ThemeWindowColors.Parse(p.Surface, Color.FromRgb(49, 50, 68));
		Color fg = ThemeWindowColors.Parse(p.Foreground, Colors.Gainsboro);
		Color accent = ThemeWindowColors.Parse(p.Accent, Colors.MediumPurple);
		Color accent2 = ThemeWindowColors.Parse(p.Accent2, Colors.SteelBlue);
		Color red = ThemeWindowColors.Parse(p.Red, Colors.IndianRed);
		Color green = ThemeWindowColors.Parse(p.Green, Colors.MediumSeaGreen);
		Color yellow = ThemeWindowColors.Parse(p.Yellow, Colors.Goldenrod);
		Brush desktop = wallpaper ?? Gradient(bg, ThemeWindowColors.Mix(bg, accent, 0.28));
		Canvas c = new Canvas { Width = W, Height = H, ClipToBounds = true, Background = desktop };
		double barH = 11.0 * k;
		double taskH = l.Taskbar ? 9.0 * k : 0.0;
		double top = l.Bar && !l.BarBottom ? barH : 0.0;
		double bottom = taskH + (l.Bar && l.BarBottom ? barH : 0.0);
		if (l.Taskbar)
		{
			Add(c, Box(W, taskH, 0.0, Solid(ThemeWindowColors.Mix(bg, Colors.Black, 0.35), 0.92)), 0.0, H - taskH);
		}
		if (l.Bar)
		{
			double y = l.BarBottom ? H - taskH - barH : 0.0;
			Add(c, Box(W, barH, 0.0, Solid(surface, 0.9)), 0.0, y);
			Add(c, Box(6.0 * k, 6.0 * k, 3.0 * k, Solid(accent)), 5.0 * k, y + 2.5 * k);
			for (int i = 0; i < 4; i++)
			{
				Add(c, Box(9.0 * k, 5.0 * k, 2.5 * k, Solid(i == 0 ? accent : fg, i == 0 ? 1.0 : 0.35)), (15.0 + i * 11.0) * k, y + 3.0 * k);
			}
			Add(c, Box(28.0 * k, 5.0 * k, 2.5 * k, Solid(fg, 0.7)), W - 34.0 * k, y + 3.0 * k);
			Add(c, Box(14.0 * k, 5.0 * k, 2.5 * k, Solid(green, 0.85)), W - 52.0 * k, y + 3.0 * k);
		}
		if (l.Island)
		{
			Add(c, Box(66.0 * k, 13.0 * k, 6.5 * k, Solid(Colors.Black, 0.92)), (W - 66.0 * k) / 2.0, top + 3.0 * k);
			Add(c, Box(4.0 * k, 4.0 * k, 2.0 * k, Solid(accent)), (W - 66.0 * k) / 2.0 + 6.0 * k, top + 7.5 * k);
		}
		// Окно с заголовком (кнопки — красный/жёлтый/зелёный палитры) и строками «текста».
		double winX = 26.0 * k, winY = top + 26.0 * k, winW = 150.0 * k, winH = 88.0 * k;
		Color title = l.AccentTitle ? accent : surface;
		Border window = new Border
		{
			Width = winW,
			Height = winH,
			CornerRadius = new CornerRadius(6.0 * k),
			Background = Solid(bg, 0.96),
			BorderBrush = Solid(l.AccentTitle ? accent : ThemeWindowColors.Mix(surface, fg, 0.18)),
			BorderThickness = new Thickness(Math.Max(0.6, 0.8 * k)),
			ClipToBounds = true
		};
		DockPanel winBody = new DockPanel { LastChildFill = true };
		Border titleBar = new Border { Height = 12.0 * k, Background = Solid(title), CornerRadius = new CornerRadius(5.0 * k, 5.0 * k, 0.0, 0.0) };
		StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0.0, 0.0, 5.0 * k, 0.0) };
		foreach (Color dot in new[] { yellow, green, red })
		{
			dots.Children.Add(Box(4.0 * k, 4.0 * k, 2.0 * k, Solid(dot), new Thickness(1.5 * k, 0.0, 0.0, 0.0)));
		}
		titleBar.Child = dots;
		DockPanel.SetDock(titleBar, System.Windows.Controls.Dock.Top);
		winBody.Children.Add(titleBar);
		StackPanel textLines = new StackPanel { Margin = new Thickness(8.0 * k, 8.0 * k, 8.0 * k, 0.0) };
		double[] widths = { 0.62, 0.86, 0.48, 0.74, 0.56 };
		for (int i = 0; i < widths.Length; i++)
		{
			textLines.Children.Add(Box((winW - 16.0 * k) * widths[i], 4.0 * k, 2.0 * k, Solid(i == 0 ? accent : fg, i == 0 ? 0.9 : 0.5), new Thickness(0.0, 0.0, 0.0, 6.0 * k), HorizontalAlignment.Left));
		}
		winBody.Children.Add(textLines);
		window.Child = winBody;
		Add(c, window, winX, winY);
		// Терминал справа: «строки кода» в цветах палитры.
		double termW = 108.0 * k, termH = 62.0 * k;
		Border term = new Border
		{
			Width = termW,
			Height = termH,
			CornerRadius = new CornerRadius(5.0 * k),
			Background = Solid(ThemeWindowColors.Mix(bg, Colors.Black, 0.25), 0.95),
			BorderBrush = Solid(ThemeWindowColors.Mix(surface, fg, 0.12)),
			BorderThickness = new Thickness(Math.Max(0.6, 0.8 * k))
		};
		StackPanel code = new StackPanel { Margin = new Thickness(7.0 * k, 7.0 * k, 7.0 * k, 0.0) };
		(Color Color, double Width)[] codeLines = { (green, 0.45), (accent2, 0.8), (yellow, 0.6), (red, 0.35), (fg, 0.7) };
		foreach ((Color color, double w) in codeLines)
		{
			code.Children.Add(Box((termW - 14.0 * k) * w, 3.5 * k, 1.75 * k, Solid(color, 0.9), new Thickness(0.0, 0.0, 0.0, 5.0 * k), HorizontalAlignment.Left));
		}
		term.Child = code;
		Add(c, term, W - termW - 20.0 * k, winY + 30.0 * k);
		if (l.Dock)
		{
			StackPanel icons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6.0 * k, 4.0 * k, 6.0 * k, 4.0 * k) };
			foreach (Color ic in new[] { accent, accent2, green, yellow, red, fg })
			{
				icons.Children.Add(Box(12.0 * k, 12.0 * k, 3.5 * k, Solid(ic), new Thickness(2.5 * k, 0.0, 2.5 * k, 0.0)));
			}
			Border dock = new Border { CornerRadius = new CornerRadius(8.0 * k), Background = Solid(surface, 0.85), Child = icons };
			dock.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
			Add(c, dock, (W - dock.DesiredSize.Width) / 2.0, H - bottom - dock.DesiredSize.Height - 4.0 * k);
		}
		return new Border
		{
			Child = c,
			CornerRadius = new CornerRadius(8.0),
			ClipToBounds = true,
			HorizontalAlignment = HorizontalAlignment.Left,
			SnapsToDevicePixels = true,
			ToolTip = Loc.T("Превью темы: панель, остров, окно и док в её цветах")
		};
	}

	private static Border Box(double w, double h, double radius, Brush fill, Thickness margin = default, HorizontalAlignment align = HorizontalAlignment.Stretch)
	{
		return new Border
		{
			Width = w,
			Height = h,
			CornerRadius = new CornerRadius(radius),
			Background = fill,
			Margin = margin,
			HorizontalAlignment = align
		};
	}

	private static SolidColorBrush Solid(Color c, double opacity = 1.0)
	{
		SolidColorBrush b = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255.0 * Math.Clamp(opacity, 0.0, 1.0) * c.A / 255.0), c.R, c.G, c.B));
		b.Freeze();
		return b;
	}

	private static Brush Gradient(Color a, Color b)
	{
		LinearGradientBrush g = new LinearGradientBrush(a, b, new Point(0.0, 0.0), new Point(1.0, 1.0));
		g.Freeze();
		return g;
	}

	private static void Add(Canvas c, UIElement e, double x, double y)
	{
		Canvas.SetLeft(e, x);
		Canvas.SetTop(e, y);
		c.Children.Add(e);
	}
}
