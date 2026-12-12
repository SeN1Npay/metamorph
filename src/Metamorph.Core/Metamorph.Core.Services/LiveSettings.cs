using System;
using System.Collections.Generic;

namespace Metamorph.Core.Services;

/// <summary>
/// Настройки 1.9–2.0, которые не относятся к теме: режим экономии, тема из обложки, строка караоке на острове,
/// обои на каждом мониторе. Хранятся в settings.json (раздел "live"). Секретов здесь нет.
/// </summary>
public sealed class LiveSettings
{
	/// <summary>"auto" — включается при работе от батареи, "on" — всегда, "off" — никогда.</summary>
	public string PowerSaver { get; set; } = PowerSaverPolicy.Auto;

	/// <summary>Акцент панели и острова берётся из обложки текущего трека (мягкий режим, выключен по умолчанию).</summary>
	public bool CoverTheme { get; set; }

	/// <summary>Вместе с темой из обложки перекрашивать и рамки окон (DWM). Отдельная галочка: это заметнее и дороже.</summary>
	public bool CoverThemeBorders { get; set; }

	/// <summary>Текущая строка синхронного текста песни на острове.</summary>
	public bool IslandKaraoke { get; set; }

	/// <summary>Свои статичные обои на каждом мониторе (поверх обоев темы).</summary>
	public bool WallpaperPerMonitor { get; set; }

	/// <summary>Имя монитора (\\.\DISPLAY1…) → путь к картинке.</summary>
	public Dictionary<string, string> MonitorWallpapers { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	/// <summary>Панель на всех мониторах, даже если тема просит только основной (bar.screens = primary).</summary>
	public bool BarAllMonitors { get; set; }
}

/// <summary>Правило режима экономии без привязки к Windows — чтобы его можно было проверить тестами.</summary>
public static class PowerSaverPolicy
{
	public const string Off = "off";
	public const string Auto = "auto";
	public const string On = "on";

	public static string Normalize(string? mode)
	{
		string m = (mode ?? "").Trim().ToLowerInvariant();
		return m == Off || m == On ? m : Auto;
	}

	public static bool IsActive(string? mode, bool onBattery)
	{
		string m = Normalize(mode);
		return m == On || (m == Auto && onBattery);
	}
}
