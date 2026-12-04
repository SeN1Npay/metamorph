using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Metamorph.Core.Cleaner;

// Чистая логика агрегации найденного мусора — без доступа к файловой системе,
// чтобы можно было протестировать без реальных файлов (CleanupService передаёт сюда готовый список).
public static class CleanupScanner
{
	private static readonly Regex ChromiumProfile = new Regex("^Profile [0-9]+$", RegexOptions.CultureInvariant);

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
			CleanupCategory.ShaderCache => "Кэш шейдеров",
			CleanupCategory.ErrorReports => "Отчёты об ошибках",
			CleanupCategory.AppCache => "Кэш приложений",
			CleanupCategory.ThumbnailCache => "Эскизы Проводника",
			_ => category.ToString()
		};
	}

	public static string CategoryDescription(CleanupCategory category)
	{
		return category switch
		{
			CleanupCategory.TempFiles => "Временная папка вашей учётной записи: остатки установщиков и программ.",
			CleanupCategory.WindowsTemp => "Общая временная папка Windows. Без прав администратора часть файлов пропускается.",
			CleanupCategory.RecycleBin => "Удалённые файлы, которые ещё можно восстановить.",
			CleanupCategory.BrowserCache => "Chrome, Edge, Яндекс Браузер, Opera, Brave, Vivaldi и Firefox, все профили. Пароли, история и вкладки не трогаются.",
			CleanupCategory.MetamorphLogs => "Старые журналы Metamorph больше 1 МБ. Текущий журнал остаётся.",
			CleanupCategory.ShaderCache => "Кэш шейдеров DirectX и видеокарты (NVIDIA, AMD, Intel). Игры соберут его заново при запуске.",
			CleanupCategory.ErrorReports => "Отчёты об ошибках Windows и аварийные дампы программ.",
			CleanupCategory.AppCache => "Кэш Discord, Steam, Spotify и VS Code. Аккаунты и настройки остаются.",
			CleanupCategory.ThumbnailCache => "Эскизы картинок в Проводнике. Пересоздаются сами, но первое время папки с фото открываются медленнее.",
			_ => ""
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
			CleanupCategory.ShaderCache => settings.ShaderCache,
			CleanupCategory.ErrorReports => settings.ErrorReports,
			CleanupCategory.AppCache => settings.AppCache,
			CleanupCategory.ThumbnailCache => settings.ThumbnailCache,
			_ => true
		};
	}

	public static void SetEnabled(CleanerSettings settings, CleanupCategory category, bool enabled)
	{
		switch (category)
		{
		case CleanupCategory.TempFiles:
			settings.TempFiles = enabled;
			break;
		case CleanupCategory.WindowsTemp:
			settings.WindowsTemp = enabled;
			break;
		case CleanupCategory.RecycleBin:
			settings.RecycleBin = enabled;
			break;
		case CleanupCategory.BrowserCache:
			settings.BrowserCache = enabled;
			break;
		case CleanupCategory.MetamorphLogs:
			settings.MetamorphLogs = enabled;
			break;
		case CleanupCategory.ShaderCache:
			settings.ShaderCache = enabled;
			break;
		case CleanupCategory.ErrorReports:
			settings.ErrorReports = enabled;
			break;
		case CleanupCategory.AppCache:
			settings.AppCache = enabled;
			break;
		case CleanupCategory.ThumbnailCache:
			settings.ThumbnailCache = enabled;
			break;
		}
	}

	public static List<CleanupCategory> EnabledCategories(CleanerSettings settings)
	{
		return Enum.GetValues<CleanupCategory>().Where(c => IsEnabled(settings, c)).ToList();
	}

	// Самые большие элементы — для раскрывающегося списка «Подробнее».
	public static List<CleanupItem> Largest(IEnumerable<CleanupItem> items, int count)
	{
		return items.OrderByDescending(i => i.SizeBytes).Take(Math.Max(0, count)).ToList();
	}

	// Не меньше minBytes, по убыванию размера, не больше max штук.
	public static List<T> TopBySize<T>(IEnumerable<T> items, Func<T, long> size, long minBytes, int max)
	{
		return items.Where(i => size(i) >= minBytes).OrderByDescending(size).Take(Math.Max(0, max)).ToList();
	}

	// Доля занятого места на диске 0..1 (кривые значения от системы не ломают полосу).
	public static double UsedFraction(long totalBytes, long freeBytes)
	{
		if (totalBytes <= 0)
		{
			return 0.0;
		}
		long free = Math.Clamp(freeBytes, 0L, totalBytes);
		return Math.Clamp((double)(totalBytes - free) / totalBytes, 0.0, 1.0);
	}

	// Папки профилей Chromium-браузеров внутри «User Data»: Default, Profile N, Guest Profile.
	public static bool IsChromiumProfileDir(string? name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return false;
		}
		return name == "Default" || name == "Guest Profile" || ChromiumProfile.IsMatch(name);
	}
}
