using System;

namespace Metamorph.Core.Colors;

// Проверка контраста по WCAG 2.x (относительная яркость sRGB и формула коэффициента контраста).
// Тонкая обёртка над уже существующей математикой в ColorMath — не дублирует формулы, только даёт
// понятные имена для вызова из редактора тем (см. EditorView.cs).
public static class ContrastChecker
{
	// Относительная яркость sRGB по формуле WCAG, значение 0..1.
	public static double RelativeLuminance(Rgba c)
	{
		return ColorMath.RelativeLuminance(c);
	}

	// Коэффициент контраста двух цветов по WCAG, значение от 1 (одинаковые) до 21 (чёрный/белый).
	public static double ContrastRatio(Rgba a, Rgba b)
	{
		return ColorMath.Contrast(a, b);
	}

	// WCAG AA для обычного текста — минимум 4.5:1.
	public static bool MeetsAA(double ratio)
	{
		return ratio >= 4.5;
	}
}
