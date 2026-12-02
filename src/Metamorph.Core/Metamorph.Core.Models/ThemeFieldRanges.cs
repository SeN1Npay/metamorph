using System;
using System.Collections.Generic;

namespace Metamorph.Core.Models;

// Диапазоны допустимых значений для числовых полей темы — зеркалит Range(...) вызовы в
// ThemeValidator.Validate, но доступно editor-у ДО сохранения, чтобы подсвечивать и
// автоматически поправлять значение прямо в поле, а не только после нажатия
// «Применить»/«Сохранить» (когда пользователь уже не понимает, что случилось).
// Ключ — (тип настроек, имя свойства), т.к. одно и то же имя (например Opacity)
// имеет разный допустимый диапазон в разных разделах темы.
public static class ThemeFieldRanges
{
	private static readonly Dictionary<(Type, string), (double Min, double Max)> Ranges = new Dictionary<(Type, string), (double, double)>
	{
		[(typeof(BarSettings), nameof(BarSettings.Height))] = (16.0, 80.0),
		[(typeof(BarSettings), nameof(BarSettings.Opacity))] = (0.0, 1.0),
		[(typeof(BarSettings), nameof(BarSettings.FontSize))] = (8.0, 32.0),
		[(typeof(DockSettings), nameof(DockSettings.IconSize))] = (24.0, 128.0),
		[(typeof(DockSettings), nameof(DockSettings.Magnification))] = (1.0, 3.0),
		[(typeof(DockSettings), nameof(DockSettings.MagnifyRange))] = (1.0, 6.0),
		[(typeof(DockSettings), nameof(DockSettings.Spacing))] = (0.0, 32.0),
		[(typeof(DockSettings), nameof(DockSettings.Padding))] = (2.0, 32.0),
		[(typeof(DockSettings), nameof(DockSettings.Margin))] = (0.0, 64.0),
		[(typeof(DockSettings), nameof(DockSettings.CornerRadius))] = (0.0, 64.0),
		[(typeof(DockSettings), nameof(DockSettings.Opacity))] = (0.0, 1.0),
		[(typeof(DockSettings), nameof(DockSettings.AnimationSpeed))] = (0.25, 3.0),
		[(typeof(WallpaperSettings), nameof(WallpaperSettings.IntervalMinutes))] = (1.0, 1440.0),
		[(typeof(TaskbarSettings), nameof(TaskbarSettings.Opacity))] = (0.0, 1.0),
		[(typeof(ScriptModuleSettings), nameof(ScriptModuleSettings.IntervalSeconds))] = (1.0, 86400.0),
		[(typeof(WeatherSettings), nameof(WeatherSettings.Latitude))] = (-90.0, 90.0),
		[(typeof(WeatherSettings), nameof(WeatherSettings.Longitude))] = (-180.0, 180.0),
		[(typeof(ActiveBorderSettings), nameof(ActiveBorderSettings.Width))] = (1.0, 16.0),
		[(typeof(ActiveBorderSettings), nameof(ActiveBorderSettings.Radius))] = (0.0, 32.0),
		[(typeof(TilingSettings), nameof(TilingSettings.Gaps))] = (0.0, 64.0),
		[(typeof(TilingSettings), nameof(TilingSettings.MasterRatio))] = (0.2, 0.8),
		[(typeof(WidgetSettings), nameof(WidgetSettings.Scale))] = (0.5, 3.0),
		[(typeof(WidgetSettings), nameof(WidgetSettings.Opacity))] = (0.0, 1.0),
		[(typeof(IslandSettings), nameof(IslandSettings.Height))] = (24.0, 60.0),
		[(typeof(IslandSettings), nameof(IslandSettings.Width))] = (120.0, 600.0),
		[(typeof(IslandSettings), nameof(IslandSettings.ExpandedWidth))] = (240.0, 800.0),
		[(typeof(IslandSettings), nameof(IslandSettings.Offset))] = (0.0, 200.0),
		[(typeof(IslandSettings), nameof(IslandSettings.Opacity))] = (0.2, 1.0),
		[(typeof(IslandSettings), nameof(IslandSettings.TrackPopupSeconds))] = (0.0, 30.0),
		[(typeof(IslandSettings), nameof(IslandSettings.AnimationSpeed))] = (0.25, 3.0),
		[(typeof(CursorSettings), nameof(CursorSettings.Size))] = (32.0, 128.0)
	};

	public static bool TryGet(Type declaringType, string propertyName, out double min, out double max)
	{
		if (Ranges.TryGetValue((declaringType, propertyName), out (double Min, double Max) range))
		{
			min = range.Min;
			max = range.Max;
			return true;
		}
		min = double.NegativeInfinity;
		max = double.PositiveInfinity;
		return false;
	}
}
