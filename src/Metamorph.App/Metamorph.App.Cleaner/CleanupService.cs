using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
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
		return Scan(paths, CleanupScanner.EnabledCategories(settings));
	}

	public static List<CleanupItem> Scan(AppPaths paths, IEnumerable<CleanupCategory> categories, IProgress<CleanupCategory>? progress = null)
	{
		List<CleanupItem> items = new List<CleanupItem>();
		foreach (CleanupCategory category in categories.Distinct())
		{
			progress?.Report(category);
			items.AddRange(ScanCategory(paths, category));
		}
		return items;
	}

	// Одна категория — и для пересканирования после включения галочки, и для «Обрезать старые логи».
	public static List<CleanupItem> ScanCategory(AppPaths paths, CleanupCategory category)
	{
		List<CleanupItem> items = new List<CleanupItem>();
		string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
		switch (category)
		{
		case CleanupCategory.TempFiles:
			AddFolderContents(items, category, Path.GetTempPath());
			break;
		case CleanupCategory.WindowsTemp:
		{
			string? winDir = Environment.GetEnvironmentVariable("WINDIR");
			if (!string.IsNullOrEmpty(winDir))
			{
				AddFolderContents(items, category, Path.Combine(winDir, "Temp"));
			}
			break;
		}
		case CleanupCategory.RecycleBin:
		{
			long size = RecycleBinSizeBytes();
			if (size > 0)
			{
				items.Add(new CleanupItem { Category = category, Path = "", IsDirectory = true, SizeBytes = size });
			}
			break;
		}
		case CleanupCategory.BrowserCache:
			AddBrowserCaches(items, local);
			break;
		case CleanupCategory.MetamorphLogs:
			AddOldLogs(items, paths);
			break;
		case CleanupCategory.ShaderCache:
			foreach (string dir in ShaderCacheFolders(local))
			{
				AddFolderContents(items, category, dir);
			}
			break;
		case CleanupCategory.ErrorReports:
			AddFolderContents(items, category, Path.Combine(local, "CrashDumps"));
			AddFolderContents(items, category, Path.Combine(local, "Microsoft", "Windows", "WER", "ReportArchive"));
			AddFolderContents(items, category, Path.Combine(local, "Microsoft", "Windows", "WER", "ReportQueue"));
			break;
		case CleanupCategory.AppCache:
			foreach (string dir in AppCacheFolders(local, roaming))
			{
				AddFolderAsItem(items, category, dir);
			}
			break;
		case CleanupCategory.ThumbnailCache:
			AddThumbnailCache(items, local);
			break;
		}
		return items;
	}

	private static readonly string[] ChromiumCacheDirs = { "Cache", "Code Cache", "GPUCache" };

	// Кэш Chromium-браузеров во всех профилях (Default, Profile N) и Firefox. Только папки кэша — не пароли и не история.
	private static void AddBrowserCaches(List<CleanupItem> items, string local)
	{
		string[] roots =
		{
			Path.Combine(local, "Google", "Chrome", "User Data"),
			Path.Combine(local, "Microsoft", "Edge", "User Data"),
			Path.Combine(local, "Yandex", "YandexBrowser", "User Data"),
			Path.Combine(local, "BraveSoftware", "Brave-Browser", "User Data"),
			Path.Combine(local, "Vivaldi", "User Data")
		};
		foreach (string root in roots)
		{
			foreach (string profile in SafeEnumerateDirectories(root))
			{
				if (!CleanupScanner.IsChromiumProfileDir(Path.GetFileName(profile)))
				{
					continue;
				}
				foreach (string dir in ChromiumCacheDirs)
				{
					AddFolderAsItem(items, CleanupCategory.BrowserCache, Path.Combine(profile, dir));
				}
			}
		}
		foreach (string opera in new string[] { "Opera Stable", "Opera GX Stable" })
		{
			foreach (string dir in ChromiumCacheDirs)
			{
				AddFolderAsItem(items, CleanupCategory.BrowserCache, Path.Combine(local, "Opera Software", opera, dir));
				AddFolderAsItem(items, CleanupCategory.BrowserCache, Path.Combine(local, "Opera Software", opera, "Default", dir));
			}
		}
		foreach (string profile in SafeEnumerateDirectories(Path.Combine(local, "Mozilla", "Firefox", "Profiles")))
		{
			AddFolderAsItem(items, CleanupCategory.BrowserCache, Path.Combine(profile, "cache2"));
		}
	}

	private static IEnumerable<string> ShaderCacheFolders(string local)
	{
		string localLow = Path.Combine(Path.GetDirectoryName(local.TrimEnd('\\')) ?? local, "LocalLow");
		return new string[]
		{
			Path.Combine(local, "D3DSCache"),
			Path.Combine(local, "NVIDIA", "DXCache"),
			Path.Combine(local, "NVIDIA", "GLCache"),
			Path.Combine(local, "AMD", "DxCache"),
			Path.Combine(local, "AMD", "DxcCache"),
			Path.Combine(local, "AMD", "GLCache"),
			Path.Combine(local, "AMD", "VkCache"),
			Path.Combine(local, "Intel", "ShaderCache"),
			Path.Combine(localLow, "NVIDIA", "PerDriverVersion", "DXCache"),
			Path.Combine(localLow, "NVIDIA", "PerDriverVersion", "GLCache"),
			Path.Combine(localLow, "Intel", "ShaderCache")
		};
	}

	private static IEnumerable<string> AppCacheFolders(string local, string roaming)
	{
		List<string> list = new List<string>();
		foreach (string dir in ChromiumCacheDirs)
		{
			list.Add(Path.Combine(roaming, "discord", dir));
			list.Add(Path.Combine(roaming, "Code", dir));
		}
		list.Add(Path.Combine(roaming, "Code", "CachedData"));
		list.Add(Path.Combine(local, "Steam", "htmlcache"));
		list.Add(Path.Combine(local, "Spotify", "Data"));
		return list;
	}

	private static void AddThumbnailCache(List<CleanupItem> items, string local)
	{
		string dir = Path.Combine(local, "Microsoft", "Windows", "Explorer");
		try
		{
			if (!Directory.Exists(dir))
			{
				return;
			}
			foreach (string file in Directory.EnumerateFiles(dir, "thumbcache_*.db"))
			{
				long size = SafeLength(file);
				if (size > 0)
				{
					items.Add(new CleanupItem { Category = CleanupCategory.ThumbnailCache, Path = file, IsDirectory = false, SizeBytes = size });
				}
			}
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			Log.Warn("MetaCleaner: эскизы — " + ex.Message);
		}
	}

	public sealed record LargeFile(string Path, long SizeBytes, DateTime Modified);

	// Большие файлы в папках пользователя. Только поиск — удаление лишь по кнопке и в корзину (RecycleBinNative).
	public static List<LargeFile> FindLargeFiles(long minBytes, int max, CancellationToken token)
	{
		Dictionary<string, LargeFile> found = new Dictionary<string, LargeFile>(StringComparer.OrdinalIgnoreCase);
		foreach (string root in UserFolders())
		{
			try
			{
				foreach (string file in Directory.EnumerateFiles(root, "*", RecursiveSkipInaccessible))
				{
					token.ThrowIfCancellationRequested();
					try
					{
						FileInfo info = new FileInfo(file);
						if (info.Length >= minBytes)
						{
							found[info.FullName] = new LargeFile(info.FullName, info.Length, info.LastWriteTime);
						}
					}
					catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
					{
					}
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				Log.Warn("MetaCleaner: большие файлы в " + root + " — " + ex.Message);
			}
		}
		return CleanupScanner.TopBySize(found.Values, (LargeFile f) => f.SizeBytes, minBytes, max);
	}

	private static IEnumerable<string> UserFolders()
	{
		string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		string[] folders =
		{
			Path.Combine(profile, "Downloads"),
			Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
			Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
			Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
			Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
			Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
		};
		return folders.Where(f => !string.IsNullOrEmpty(f) && Directory.Exists(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
	}

	// Какие браузеры сейчас открыты: их кэш занят и очистится только частично.
	public static List<string> RunningBrowsers()
	{
		(string Process, string Name)[] known =
		{
			("chrome", "Chrome"), ("msedge", "Edge"), ("browser", "Яндекс Браузер"), ("opera", "Opera"),
			("brave", "Brave"), ("vivaldi", "Vivaldi"), ("firefox", "Firefox")
		};
		List<string> list = new List<string>();
		foreach ((string process, string name) in known)
		{
			try
			{
				Process[] running = Process.GetProcessesByName(process);
				bool any = running.Length > 0;
				foreach (Process p in running)
				{
					p.Dispose();
				}
				if (any)
				{
					list.Add(name);
				}
			}
			catch (Exception)
			{
			}
		}
		return list;
	}

	public static void ShowInExplorer(string path)
	{
		try
		{
			Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true })?.Dispose();
		}
		catch (Exception ex)
		{
			Log.Warn("MetaCleaner: Проводник — " + ex.Message);
		}
	}

	// Открыть встроенное средство Windows, папку или ссылку ms-settings:.
	public static bool Launch(string target, string? arguments)
	{
		try
		{
			Process.Start(new ProcessStartInfo(target) { UseShellExecute = true, Arguments = arguments ?? "" })?.Dispose();
			return true;
		}
		catch (Exception ex)
		{
			Log.Warn("MetaCleaner: запуск " + target + " — " + ex.Message);
			return false;
		}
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
