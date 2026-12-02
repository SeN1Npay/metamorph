using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Metamorph.Core.Cleaner;
using Metamorph.Core.Services;

namespace Metamorph.App.Cleaner;

// Реальное сканирование/удаление мусора на диске. Вся агрегация/форматирование — в
// Metamorph.Core.Cleaner.CleanupScanner (чистая логика, протестирована отдельно).
// Правило безопасности: трогаем ТОЛЬКО известные temp/cache-папки и свои старые логи.
// Documents/Desktop/Downloads и что-либо, выбранное пользователем вручную, здесь не участвует.
internal static class CleanupService
{
	// Рекурсивный обход без остановки на первой закрытой подпапке (скрытые/системные файлы тоже считаются, ссылки-точки пропускаются).
	private static readonly EnumerationOptions RecursiveSkipInaccessible = new EnumerationOptions
	{
		RecurseSubdirectories = true,
		IgnoreInaccessible = true,
		AttributesToSkip = FileAttributes.ReparsePoint
	};

	// Сканирует все включённые в settings категории. Ошибки доступа к отдельным файлам/папкам
	// не прерывают сканирование — просто пропускаем то, что не смогли посчитать.
	public static List<CleanupItem> Scan(AppPaths paths, CleanerSettings settings)
	{
		List<CleanupItem> items = new List<CleanupItem>();
		if (settings.TempFiles)
		{
			AddFolderContents(items, CleanupCategory.TempFiles, Path.GetTempPath());
		}
		if (settings.WindowsTemp)
		{
			string? winTemp = Environment.GetEnvironmentVariable("WINDIR");
			if (!string.IsNullOrEmpty(winTemp))
			{
				AddFolderContents(items, CleanupCategory.WindowsTemp, Path.Combine(winTemp, "Temp"));
			}
		}
		if (settings.RecycleBin)
		{
			long size = RecycleBinSizeBytes();
			if (size > 0)
			{
				items.Add(new CleanupItem { Category = CleanupCategory.RecycleBin, Path = "", IsDirectory = true, SizeBytes = size });
			}
		}
		if (settings.BrowserCache)
		{
			string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			AddFolderAsItem(items, CleanupCategory.BrowserCache, Path.Combine(localAppData, "Google", "Chrome", "User Data", "Default", "Cache"));
			AddFolderAsItem(items, CleanupCategory.BrowserCache, Path.Combine(localAppData, "Microsoft", "Edge", "User Data", "Default", "Cache"));
			string firefoxProfiles = Path.Combine(localAppData, "Mozilla", "Firefox", "Profiles");
			try
			{
				if (Directory.Exists(firefoxProfiles))
				{
					foreach (string profile in Directory.EnumerateDirectories(firefoxProfiles))
					{
						AddFolderAsItem(items, CleanupCategory.BrowserCache, Path.Combine(profile, "cache2"));
					}
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				Log.Warn("MetaCleaner: Firefox cache — " + ex.Message);
			}
		}
		if (settings.MetamorphLogs)
		{
			AddOldLogs(items, paths);
		}
		return items;
	}

	// Удаляет выбранные элементы. Один залоченный/недоступный файл не роняет всю операцию —
	// ошибка по нему логируется и пропускается, остальное чистится дальше.
	public static long Clean(IEnumerable<CleanupItem> items)
	{
		long freed = 0L;
		foreach (CleanupItem item in items.Where(i => i.Selected))
		{
			try
			{
				if (item.Category == CleanupCategory.RecycleBin)
				{
					freed += item.SizeBytes;
					Shell32Native.EmptyRecycleBin();
					continue;
				}
				if (item.IsDirectory)
				{
				// Сначала пробуем удалить папку целиком (и temp-подпапки, и кэш браузера пересоздаются
				// системой/браузером сами) — это и быстрее, и freed совпадает с посчитанным при сканировании.
				// Если что-то внутри залочено — откатываемся на удаление по файлу (частичная очистка).
				try
				{
					Directory.Delete(item.Path, recursive: true);
					freed += item.SizeBytes;
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
					Log.Warn("MetaCleaner: папка " + item.Path + " удалена частично — " + ex.Message);
					freed += CleanFolderContents(item.Path);
				}
				}
				else if (File.Exists(item.Path))
				{
					long size = SafeLength(item.Path);
					File.Delete(item.Path);
					freed += size;
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				Log.Warn("MetaCleaner: не удалось удалить " + item.Path + " — " + ex.Message);
			}
		}
		return freed;
	}

	public static void FlushDnsCache()
	{
		try
		{
			using System.Diagnostics.Process? p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ipconfig", "/flushdns")
			{
				CreateNoWindow = true,
				UseShellExecute = false,
				WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
			});
			p?.WaitForExit(5000);
		}
		catch (Exception ex)
		{
			Log.Warn("MetaCleaner: сброс DNS-кэша — " + ex.Message);
		}
	}

	// Обрезает metamorph.old.log и любые другие *.old.log в папке Metamorph, если они больше 1 МБ —
	// это ротированные логи, актуальный metamorph.log не трогаем.
	private static void AddOldLogs(List<CleanupItem> items, AppPaths paths)
	{
		try
		{
			string? dir = Path.GetDirectoryName(paths.LogFile);
			if (dir == null || !Directory.Exists(dir))
			{
				return;
			}
			foreach (string file in Directory.EnumerateFiles(dir, "*.old.log"))
			{
				long size = SafeLength(file);
				if (size > 1024L * 1024L)
				{
					items.Add(new CleanupItem { Category = CleanupCategory.MetamorphLogs, Path = file, IsDirectory = false, SizeBytes = size });
				}
			}
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			Log.Warn("MetaCleaner: логи Metamorph — " + ex.Message);
		}
	}

	// Добавляет СОДЕРЖИМОЕ папки как отдельные элементы (файл за файлом), чтобы одна залоченная
	// иконка/лог не блокировала удаление остального содержимого той же temp-папки.
	private static void AddFolderContents(List<CleanupItem> items, CleanupCategory category, string folder)
	{
		try
		{
			if (!Directory.Exists(folder))
			{
				return;
			}
			foreach (string file in SafeEnumerateFiles(folder))
			{
				long size = SafeLength(file);
				if (size > 0)
				{
					items.Add(new CleanupItem { Category = category, Path = file, IsDirectory = false, SizeBytes = size });
				}
			}
			foreach (string subDir in SafeEnumerateDirectories(folder))
			{
				long size = DirectorySizeBytes(subDir);
				if (size > 0)
				{
					items.Add(new CleanupItem { Category = category, Path = subDir, IsDirectory = true, SizeBytes = size });
				}
			}
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			Log.Warn("MetaCleaner: " + folder + " — " + ex.Message);
		}
	}

	// Добавляет ЦЕЛУЮ папку как один элемент (кэш браузера целиком — его не разбиваем на файлы,
	// их там десятки тысяч, и браузер пересоздаст папку сам при следующем запуске).
	private static void AddFolderAsItem(List<CleanupItem> items, CleanupCategory category, string folder)
	{
		long size = DirectorySizeBytes(folder);
		if (size > 0)
		{
			items.Add(new CleanupItem { Category = category, Path = folder, IsDirectory = true, SizeBytes = size });
		}
	}

	private static long CleanFolderContents(string folder)
	{
		long freed = 0L;
		if (!Directory.Exists(folder))
		{
			return 0L;
		}
		foreach (string file in SafeEnumerateFiles(folder))
		{
			try
			{
				long size = SafeLength(file);
				File.Delete(file);
				freed += size;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				Log.Warn("MetaCleaner: не удалось удалить " + file + " — " + ex.Message);
			}
		}
		foreach (string subDir in SafeEnumerateDirectories(folder))
		{
			try
			{
				long size = DirectorySizeBytes(subDir);
				Directory.Delete(subDir, recursive: true);
				freed += size;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				Log.Warn("MetaCleaner: не удалось удалить " + subDir + " — " + ex.Message);
			}
		}
		return freed;
	}

	private static long DirectorySizeBytes(string folder)
	{
		// В отличие от SafeEnumerateFiles (только верхний уровень, для перечисления отдельных
		// элементов в AddFolderContents), тут считаем размер РЕКУРСИВНО — кэш браузера и temp-подпапки
		// часто многоуровневые, и верхнего уровня для точного размера недостаточно.
		long total = 0L;
		try
		{
			if (!Directory.Exists(folder))
			{
				return 0L;
			}
			foreach (string file in Directory.EnumerateFiles(folder, "*", RecursiveSkipInaccessible))
			{
				total += SafeLength(file);
			}
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			if (ex is not UnauthorizedAccessException) { Log.Warn("MetaCleaner: размер " + folder + " — " + ex.Message); } // без прав администратора это ожидаемо
		}
		return total;
	}

	private static long RecycleBinSizeBytes()
	{
		try
		{
			return Shell32Native.QueryRecycleBinSizeBytes();
		}
		catch (Exception ex)
		{
			Log.Warn("MetaCleaner: размер корзины — " + ex.Message);
			return 0L;
		}
	}

	private static long SafeLength(string file)
	{
		try
		{
			return new FileInfo(file).Length;
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			return 0L;
		}
	}

	private static IEnumerable<string> SafeEnumerateFiles(string folder)
	{
		try
		{
			return Directory.EnumerateFiles(folder, "*", SearchOption.TopDirectoryOnly).ToList();
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			return Enumerable.Empty<string>();
		}
	}

	private static IEnumerable<string> SafeEnumerateDirectories(string folder)
	{
		try
		{
			return Directory.EnumerateDirectories(folder, "*", SearchOption.TopDirectoryOnly).ToList();
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			return Enumerable.Empty<string>();
		}
	}
}
