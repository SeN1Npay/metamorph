using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Metamorph.Core.Services;

/// <summary>
/// Экспорт и импорт всего сетапа одним файлом .mmsetup (zip, 1.9): свои темы, активная тема, док, карточки, полки,
/// обои («Мои обои» — ссылки и, по желанию, сами файлы), настройки Metamorph и музыкального плеера.
/// Токены, ключи и зашифрованные DPAPI поля (Яндекс, Telegram, языковая модель) НЕ экспортируются: при импорте
/// они остаются те, что уже есть на этом компьютере. Перед импортом текущие файлы копируются в backup/setup-….
/// </summary>
public static class SetupPackage
{
	public const string Extension = ".mmsetup";

	public const int FormatVersion = 1;

	public const string ManifestName = "manifest.json";

	/// <summary>Файлы данных в корне %AppData%\Metamorph, которые входят в сетап (все — JSON, секреты вырезаются).</summary>
	public static readonly string[] JsonFiles =
	{
		"settings.json", "state.json", "dock.json", "cards.json", "cards-data.json", "shelves.json",
		"music.json", "plus.json", "scenes.json"
	};

	/// <summary>Свои темы.</summary>
	public const string ThemesDir = "themes";

	/// <summary>«Мои обои»: links.json и (по желанию) файлы.</summary>
	public const string WallpaperDir = "wallpapers/library";

	/// <summary>Файлы обоев больше этого размера в сетап не кладутся (видео на гигабайт никому не перешлёшь).</summary>
	public const long MaxWallpaperBytes = 200L * 1024 * 1024;

	// Части имён полей, которые считаются секретами: tokenProtected, apiKeyProtected, yandexTokenProtected, password…
	private static readonly string[] SecretParts = { "token", "secret", "password", "apikey", "api_key", "protected", "cookie", "auth" };

	// Поля, которые не секретны, но относятся к этому компьютеру или сеансу и при переносе только мешают.
	private static readonly string[] LocalOnly = { "savedQueue", "savedPosition", "savedSource", "ownerId", "ownerName", "lastCheckUtc" };

	public sealed class Result
	{
		public int Files { get; set; }
		public List<string> Skipped { get; } = new List<string>();
		public string? BackupDir { get; set; }
	}

	public static bool IsSecretName(string name)
	{
		string n = name.ToLowerInvariant();
		if (n.Contains("maxtoken") || n.Contains("hotkey") || n.Contains("author"))
		{
			return false;
		}
		return SecretParts.Any(p => n.Contains(p, StringComparison.Ordinal));
	}

	private static bool IsLocalOnly(string name) => LocalOnly.Any(l => string.Equals(l, name, StringComparison.OrdinalIgnoreCase));

	/// <summary>JSON без секретов и локальных полей. Повреждённый JSON — null (файл не экспортируется).</summary>
	public static string? StripSecrets(string json)
	{
		JsonNode? root = Parse(json);
		if (root == null)
		{
			return null;
		}
		Strip(root);
		return Write(root);
	}

	/// <summary>Импортированный JSON + секреты и локальные поля из текущего файла этого компьютера (если он есть).</summary>
	public static string MergeKeepingSecrets(string imported, string? current)
	{
		JsonNode? target = Parse(imported);
		if (target == null)
		{
			throw new InvalidDataException("файл в сетапе повреждён");
		}
		Strip(target);
		JsonNode? mine = current == null ? null : Parse(current);
		if (mine != null)
		{
			CopyKept(mine, target);
		}
		return Write(target);
	}

	public static Result Export(string root, string zipPath, bool includeWallpaperFiles, string appVersion)
	{
		Result result = new Result();
		string? dir = Path.GetDirectoryName(Path.GetFullPath(zipPath));
		if (!string.IsNullOrEmpty(dir))
		{
			Directory.CreateDirectory(dir);
		}
		string tmp = zipPath + ".tmp";
		if (File.Exists(tmp))
		{
			File.Delete(tmp);
		}
		using (ZipArchive zip = ZipFile.Open(tmp, ZipArchiveMode.Create))
		{
			foreach (string name in JsonFiles)
			{
				string path = Path.Combine(root, name);
				if (!File.Exists(path))
				{
					continue;
				}
				string? clean = StripSecrets(ReadShared(path));
				if (clean == null)
				{
					result.Skipped.Add(name);
					continue;
				}
				AddText(zip, name, clean);
				result.Files++;
			}
			string themes = Path.Combine(root, ThemesDir);
			if (Directory.Exists(themes))
			{
				foreach (string file in Directory.EnumerateFiles(themes, "*", SearchOption.AllDirectories))
				{
					string rel = ThemesDir + "/" + Path.GetRelativePath(themes, file).Replace('\\', '/');
					AddFile(zip, rel, file);
					result.Files++;
				}
			}
			string library = Path.Combine(root, "wallpapers", "library");
			if (Directory.Exists(library))
			{
				foreach (string file in Directory.EnumerateFiles(library))
				{
					string name = Path.GetFileName(file);
					bool links = string.Equals(name, "links.json", StringComparison.OrdinalIgnoreCase);
					if (!links && !includeWallpaperFiles)
					{
						continue;
					}
					if (!links && new FileInfo(file).Length > MaxWallpaperBytes)
					{
						result.Skipped.Add(WallpaperDir + "/" + name);
						continue;
					}
					AddFile(zip, WallpaperDir + "/" + name, file);
					result.Files++;
				}
			}
			Dictionary<string, object> manifest = new Dictionary<string, object>
			{
				["format"] = FormatVersion,
				["app"] = "Metamorph " + appVersion,
				["created"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
				["wallpaperFiles"] = includeWallpaperFiles
			};
			AddText(zip, ManifestName, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
		}
		File.Move(tmp, zipPath, overwrite: true);
		return result;
	}

	/// <summary>
	/// Импорт: проверяет манифест, копирует текущие версии затрагиваемых файлов в backupRoot/setup-ГГГГММДД-ЧЧММСС,
	/// затем записывает файлы сетапа. settings.json и music.json сливаются с текущими — секреты этого компьютера сохраняются.
	/// Пути вне папки данных (zip-slip) и лишние файлы игнорируются.
	/// </summary>
	public static Result Import(string root, string zipPath, string backupRoot)
	{
		Result result = new Result();
		using ZipArchive zip = ZipFile.OpenRead(zipPath);
		CheckManifest(zip);
		List<(ZipArchiveEntry Entry, string Target)> plan = new List<(ZipArchiveEntry, string)>();
		foreach (ZipArchiveEntry entry in zip.Entries)
		{
			if (entry.FullName.EndsWith("/", StringComparison.Ordinal) || entry.FullName == ManifestName)
			{
				continue;
			}
			string? target = TargetFor(root, entry.FullName);
			if (target == null)
			{
				result.Skipped.Add(entry.FullName);
				continue;
			}
			plan.Add((entry, target));
		}
		string backup = Path.Combine(backupRoot, "setup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
		foreach ((ZipArchiveEntry Entry, string Target) item in plan)
		{
			string target = item.Target;
			if (!File.Exists(target))
			{
				continue;
			}
			string copy = Path.Combine(backup, Path.GetRelativePath(root, target));
			Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
			File.Copy(target, copy, overwrite: true);
			result.BackupDir = backup;
		}
		foreach ((ZipArchiveEntry Entry, string Target) item in plan)
		{
			ZipArchiveEntry entry = item.Entry;
			string target = item.Target;
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(target)!);
				string name = entry.FullName;
				if (JsonFiles.Contains(name, StringComparer.OrdinalIgnoreCase))
				{
					string? current = File.Exists(target) ? ReadShared(target) : null;
					WriteAtomic(target, MergeKeepingSecrets(ReadEntry(entry), current));
				}
				else
				{
					string tmp = target + ".tmp";
					entry.ExtractToFile(tmp, overwrite: true);
					File.Move(tmp, target, overwrite: true);
				}
				result.Files++;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException)
			{
				result.Skipped.Add(entry.FullName + " — " + ex.Message);
			}
		}
		return result;
	}

	/// <summary>Отложенный импорт: файл проверяется и кладётся в папку данных, а применяется при следующем запуске
	/// до того, как плеер, док и карточки прочитают свои файлы (иначе при выходе они записали бы старые настройки поверх).</summary>
	public const string PendingName = "setup-pending" + Extension;

	public static string PendingPath(string root) => Path.Combine(root, PendingName);

	public static void Stage(string root, string zipPath)
	{
		using (ZipArchive zip = ZipFile.OpenRead(zipPath))
		{
			CheckManifest(zip);
		}
		Directory.CreateDirectory(root);
		File.Copy(zipPath, PendingPath(root), overwrite: true);
	}

	/// <summary>Применить отложенный импорт (зовётся при запуске); null — ничего не ждало. Файл удаляется в любом случае.</summary>
	public static Result? ApplyPending(string root)
	{
		string pending = PendingPath(root);
		if (!File.Exists(pending))
		{
			return null;
		}
		try
		{
			return Import(root, pending, Path.Combine(root, "backup"));
		}
		finally
		{
			try
			{
				File.Delete(pending);
			}
			catch (IOException)
			{
			}
			catch (UnauthorizedAccessException)
			{
			}
		}
	}

	private static void CheckManifest(ZipArchive zip)
	{
		ZipArchiveEntry? manifestEntry = zip.GetEntry(ManifestName);
		if (manifestEntry == null)
		{
			throw new InvalidDataException("это не файл сетапа Metamorph (нет manifest.json)");
		}
		JsonNode? manifest = Parse(ReadEntry(manifestEntry));
		int format;
		try
		{
			format = manifest?["format"]?.GetValue<int>() ?? 0;
		}
		catch (Exception)
		{
			format = 0;
		}
		if (format < 1 || format > FormatVersion)
		{
			throw new InvalidDataException("неизвестная версия файла сетапа: " + format);
		}
	}

	/// <summary>Куда положить запись архива; null — запись не из сетапа или ведёт за пределы папки данных.</summary>
	public static string? TargetFor(string root, string entryName)
	{
		string name = entryName.Replace('\\', '/');
		if (name.Contains("..", StringComparison.Ordinal) || name.StartsWith("/", StringComparison.Ordinal) || name.Contains(':'))
		{
			return null;
		}
		bool allowed = JsonFiles.Contains(name, StringComparer.OrdinalIgnoreCase)
			|| (name.StartsWith(ThemesDir + "/", StringComparison.OrdinalIgnoreCase) && name.Length > ThemesDir.Length + 1)
			|| (name.StartsWith(WallpaperDir + "/", StringComparison.OrdinalIgnoreCase) && name.IndexOf('/', WallpaperDir.Length + 1) < 0 && name.Length > WallpaperDir.Length + 1);
		if (!allowed)
		{
			return null;
		}
		string full = Path.GetFullPath(Path.Combine(root, name.Replace('/', Path.DirectorySeparatorChar)));
		string rootFull = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
		return full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase) ? full : null;
	}

	private static void Strip(JsonNode node)
	{
		if (node is JsonObject obj)
		{
			foreach (KeyValuePair<string, JsonNode?> kv in obj.ToList())
			{
				if (IsSecretName(kv.Key) || IsLocalOnly(kv.Key))
				{
					obj.Remove(kv.Key);
				}
				else if (kv.Value != null)
				{
					Strip(kv.Value);
				}
			}
		}
		else if (node is JsonArray arr)
		{
			foreach (JsonNode? item in arr)
			{
				if (item != null)
				{
					Strip(item);
				}
			}
		}
	}

	// Секретные и локальные поля из файла этого компьютера переносятся в импортированный по тем же путям.
	private static void CopyKept(JsonNode from, JsonNode to)
	{
		if (from is not JsonObject src || to is not JsonObject dst)
		{
			return;
		}
		foreach (KeyValuePair<string, JsonNode?> kv in src.ToList())
		{
			if (IsSecretName(kv.Key) || IsLocalOnly(kv.Key))
			{
				dst[kv.Key] = kv.Value?.DeepClone();
			}
			else if (kv.Value is JsonObject && dst[kv.Key] is JsonObject)
			{
				CopyKept(kv.Value, dst[kv.Key]!);
			}
		}
	}

	private static JsonNode? Parse(string json)
	{
		try
		{
			return JsonNode.Parse(json, null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
		}
		catch (JsonException)
		{
			return null;
		}
	}

	private static string Write(JsonNode node)
	{
		return node.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
	}

	private static string ReadShared(string path)
	{
		using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
		return reader.ReadToEnd();
	}

	private static string ReadEntry(ZipArchiveEntry entry)
	{
		using StreamReader reader = new StreamReader(entry.Open(), Encoding.UTF8);
		return reader.ReadToEnd();
	}

	private static void AddText(ZipArchive zip, string name, string content)
	{
		using StreamWriter writer = new StreamWriter(zip.CreateEntry(name, CompressionLevel.Optimal).Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		writer.Write(content);
	}

	private static void AddFile(ZipArchive zip, string name, string path)
	{
		using FileStream input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		using Stream output = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
		input.CopyTo(output);
	}

	private static void WriteAtomic(string path, string content)
	{
		string tmp = path + ".tmp";
		File.WriteAllText(tmp, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		File.Move(tmp, path, overwrite: true);
	}
}
