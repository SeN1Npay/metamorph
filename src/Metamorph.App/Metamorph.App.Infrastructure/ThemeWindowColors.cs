using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Metamorph.Core.Models;
using Metamorph.Core.Services;

namespace Metamorph.App.Infrastructure;

/// <summary>
/// Окно Metamorph в цветах активной темы: палитра темы пишется в уже существующие ключи ресурсов
/// (AccentBrush, PanelBrush, TextBrush…), которыми пользуются ModernStyles и все окна. Без темы — исходные цвета.
/// </summary>
internal static class ThemeWindowColors
{
	private static readonly string[] Keys = { "BaseBrush", "PanelBrush", "CardBrush", "TextBrush", "SubTextBrush", "BorderBrush", "AccentBrush", "AccentTextBrush", "DangerBrush", "CardHoverBrush", "LineBrush", "Accent2Brush", "AccentSoftBrush" };

	private static Dictionary<string, object?>? _originals;

	public static void Apply(Palette? palette)
	{
		Fill(palette);
		try
		{
			Metamorph.App.Views.Ui.RefreshLive();
		}
		catch (Exception ex)
		{
			Log.Warn("Цвета окна: " + ex.Message);
		}
	}

	private static void Fill(Palette? palette)
	{
		try
		{
			ResourceDictionary? res = Application.Current?.Resources;
			if (res == null)
			{
				return;
			}
			if (_originals == null)
			{
				_originals = new Dictionary<string, object?>();
				foreach (string k in Keys)
				{
					_originals[k] = res.Contains(k) ? res[k] : null;
				}
			}
			if (palette == null)
			{
				foreach (string k in Keys)
				{
					if (_originals[k] != null)
					{
						res[k] = _originals[k];
					}
					else
					{
						res.Remove(k);
					}
				}
				return;
			}
			Color bg = Parse(palette.Background, Color.FromRgb(30, 30, 46));
			Color surface = Parse(palette.Surface, Color.FromRgb(49, 50, 68));
			Color fg = Parse(palette.Foreground, Colors.Gainsboro);
			Color accent = Parse(palette.Accent, Colors.MediumPurple);
			Color red = Parse(palette.Red, Colors.IndianRed);
			res["BaseBrush"] = Solid(bg);
			res["PanelBrush"] = Solid(Mix(bg, surface, 0.45));
			res["CardBrush"] = Solid(surface);
			res["TextBrush"] = Solid(fg);
			res["SubTextBrush"] = Solid(Mix(fg, bg, 0.35));
			res["BorderBrush"] = Solid(Mix(surface, fg, 0.18));
			res["AccentBrush"] = Solid(accent);
			res["AccentTextBrush"] = Solid(Luma(accent) > 0.55 ? Color.FromRgb(20, 20, 24) : Colors.White);
			res["DangerBrush"] = Solid(red);
			res["CardHoverBrush"] = Solid(Mix(surface, fg, 0.1));
			res["LineBrush"] = Solid(Mix(bg, fg, 0.12));
			res["Accent2Brush"] = Solid(Parse(palette.Accent2, accent));
			res["AccentSoftBrush"] = Solid(Mix(bg, accent, 0.2));
		}
		catch (Exception ex)
		{
			Log.Warn("Цвета окна по теме: " + ex.Message);
		}
	}

	internal static Color Parse(string? hex, Color fallback)
	{
		try
		{
			return string.IsNullOrWhiteSpace(hex) ? fallback : (Color)ColorConverter.ConvertFromString(hex.Trim());
		}
		catch
		{
			return fallback;
		}
	}

	internal static Color Mix(Color a, Color b, double t)
	{
		return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
	}

	private static double Luma(Color c)
	{
		return (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;
	}

	private static SolidColorBrush Solid(Color c)
	{
		SolidColorBrush b = new SolidColorBrush(c);
		b.Freeze();
		return b;
	}
}