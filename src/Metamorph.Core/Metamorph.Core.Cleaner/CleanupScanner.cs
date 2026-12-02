using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Metamorph.Core.Cleaner;

// Чистая логика агрегации найденного мусора — без доступа к файловой системе,
// чтобы можно было протестировать без реальных файлов (CleanupService передаёт сюда готовый список).
public static class CleanupScanner
{
	public static long TotalBytes(IEnumerable<CleanupItem> items)
	{
		return items.Sum(i => i.SizeBytes);
	}

	public static long SelectedBytes(IEnumerable<CleanupItem> items)
	{
		return items.Where(i => i.Selected).Sum(i => i.SizeBytes);
	}

	public static IReadOnlyDictionary<CleanupCategory, long> ByCategory(IEnumerable<CleanupItem> items)
	{
		return items.GroupBy(i => i.Category).ToDictionary(g => g.Key, g => g.Sum(i => i.SizeBytes));
	}

	public static int SelectedCount(IEnumerable<CleanupItem> items)
	{
		return items.Count(i => i.Selected);
	}

	// Человекочитаемый размер: "0 Б", "128 КБ", "3.4 МБ", "1.2 ГБ".
	public static string FormatSize(long bytes)
	{
		if (bytes < 1024)
		{
			return bytes + " Б";
		}
		string[] units = { "КБ", "МБ", "ГБ", "ТБ" };
		double value = bytes;
		int unit = -1;
		while (value >= 1024.0 && unit < units.Length - 1)
		{
			value /= 1024.0;
			unit++;
		}
		return value.ToString(value < 10.0 ? "0.0" : "0", CultureInfo.InvariantCulture) + " " + units[Math.Max(0, unit)];
	}

	public static string CategoryLabel(CleanupCategory category)
	{
		return category switch
		{
			CleanupCategory.TempFiles => "Временные файлы",
			CleanupCategory.WindowsTemp => "Временные файлы Windows",
			CleanupCategory.RecycleBin => "Корзина",
			CleanupCategory.BrowserCache => "Кэш браузеров",
			CleanupCategory.MetamorphLogs => "Старые логи Metamorph",
			_ => category.ToString()
		};
	}

	public static bool IsEnabled(CleanerSettings settings, CleanupCategory category)
	{
		return category switch
		{
			CleanupCategory.TempFiles => settings.TempFiles,
			CleanupCategory.WindowsTemp => settings.WindowsTemp,
			CleanupCategory.RecycleBin => settings.RecycleBin,
			CleanupCategory.BrowserCache => settings.BrowserCache,
			CleanupCategory.MetamorphLogs => settings.MetamorphLogs,
			_ => true
		};
	}
}
