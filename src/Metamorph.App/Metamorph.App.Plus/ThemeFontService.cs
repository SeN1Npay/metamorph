using System;
using System.Windows;
using System.Windows.Media;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// Применяет шрифт активной темы к ресурсу AppFontFamily (см. ThemeFontResources.cs). Небольшой куратированный
// список — только шрифты, уже установленные в Windows 10/11, без Nerd Fonts и сторонних установок (суд явно
// отверг большую библиотеку шрифтов как лишний объём — задача только в выборе из уже системных).
internal static class ThemeFontService
{
	public static readonly string[] CuratedFonts = { "Segoe UI", "Cascadia Code", "Cascadia Mono", "Consolas" };

	public static void Apply(string? fontFamilyName)
	{
		try
		{
			string name = string.IsNullOrWhiteSpace(fontFamilyName) ? "Segoe UI" : fontFamilyName.Trim();
			FontFamily font = new FontFamily(name);
			if (DyslexiaFontService.IsApplied)
			{
				// Не перебиваем шрифт для дислексии — тема вступит в силу, когда его выключат.
				DyslexiaFontService.RememberUnderlyingFont(font);
				return;
			}
			Application.Current.Resources["AppFontFamily"] = font;
		}
		catch (Exception ex)
		{
			Log.Warn("Шрифт темы: не удалось применить «" + fontFamilyName + "» — " + ex.Message);
		}
	}
}
