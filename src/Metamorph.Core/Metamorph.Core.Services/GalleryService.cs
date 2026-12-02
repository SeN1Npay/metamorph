using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Metamorph.Core.Models;

namespace Metamorph.Core.Services;

public sealed class GalleryService
{
	/// <summary>Репозиторий проекта: галерея тем лежит в его папке gallery/.</summary>
	public const string DefaultRepository = "SeN1Npay/metamorph";

	public const string DefaultIndexUrl = "https://raw.githubusercontent.com/" + DefaultRepository + "/main/gallery/index.json";

	public const string ContributeUrl = "https://github.com/" + DefaultRepository + "/tree/main/gallery";

	private static readonly HttpClient Http;

	private static readonly JsonSerializerOptions Options;

	private readonly AppPaths _paths;

	private readonly ProfileStore _store;

	static GalleryService()
	{
		Http = new HttpClient
		{
			Timeout = TimeSpan.FromSeconds(30.0)
		};
		Options = new JsonSerializerOptions
		{
			PropertyNameCaseInsensitive = true,
			ReadCommentHandling = JsonCommentHandling.Skip,
			AllowTrailingCommas = true
		};
		Http.DefaultRequestHeaders.UserAgent.ParseAdd("Metamorph/1.0");
	}

	public GalleryService(AppPaths paths, ProfileStore store)
	{
		_paths = paths;
		_store = store;
	}

	public static string ResolveIndexUrl(AppSettings settings)
	{
		if (!string.IsNullOrWhiteSpace(settings.Gallery.IndexUrl))
		{
			return settings.Gallery.IndexUrl.Trim();
		}
		if (!UpdateService.IsValidRepository(settings.Updates.Repository))
		{
			return DefaultIndexUrl;
		}
		return "https://raw.githubusercontent.com/" + settings.Updates.Repository.Trim() + "/main/gallery/index.json";
	}

	public static GalleryIndex Parse(string json)
	{
		return JsonSerializer.Deserialize<GalleryIndex>(json, Options) ?? new GalleryIndex();
	}

	public static string ResolveUrl(string indexUrl, string entryUrl)
	{
		if (!Uri.TryCreate(entryUrl, UriKind.Absolute, out Uri result))
		{
			return new Uri(new Uri(indexUrl), entryUrl).ToString();
		}
		return result.ToString();
	}

	public async Task<GalleryIndex> LoadAsync(string indexUrl, CancellationToken ct = default(CancellationToken))
	{
		if (File.Exists(indexUrl))
		{
			return Parse(await File.ReadAllTextAsync(indexUrl, ct));
		}
		return Parse(await Http.GetStringAsync(indexUrl, ct));
	}

	public async Task<ThemeProfile> InstallAsync(string indexUrl, GalleryEntry entry, CancellationToken ct = default(CancellationToken))
	{
		string text = Path.Combine(_paths.Root, "downloads");
		Directory.CreateDirectory(text);
		string file = Path.Combine(text, Base16Safe(entry.Id) + ".mmtheme");
		if (File.Exists(indexUrl))
		{
			File.Copy(Path.Combine(Path.GetDirectoryName(indexUrl), entry.Url), file, overwrite: true);
		}
		else
		{
			string path = file;
			await File.WriteAllBytesAsync(path, await Http.GetByteArrayAsync(ResolveUrl(indexUrl, entry.Url), ct), ct);
		}
		if (!string.IsNullOrWhiteSpace(entry.Sha256) && !string.Equals(UpdateService.Sha256(file), entry.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidDataException("Контрольная сумма пакета темы не совпала");
		}
		if (!IsZip(file))
		{
			WrapJsonTheme(file);
		}
		return ThemePackage.Import(file, _paths, _store);
	}

	/// <summary>Пакет .mmtheme — это zip ("PK"); иначе в галерее лежит обычная JSON-тема.</summary>
	private static bool IsZip(string file)
	{
		using FileStream fileStream = File.OpenRead(file);
		return fileStream.Length >= 4 && fileStream.ReadByte() == 0x50 && fileStream.ReadByte() == 0x4B;
	}

	/// <summary>Проверяет JSON-тему и упаковывает её в .mmtheme, чтобы импорт шёл одним путём.</summary>
	private static void WrapJsonTheme(string file)
	{
		string json = File.ReadAllText(file);
		ThemeProfile? profile;
		try
		{
			profile = ThemeJson.Deserialize(json);
		}
		catch (JsonException ex)
		{
			throw new InvalidDataException("Файл темы повреждён: " + ex.Message, ex);
		}
		if (profile == null)
		{
			throw new InvalidDataException("Файл темы пустой");
		}
		IReadOnlyList<string> errors = ThemeValidator.Validate(profile);
		if (errors.Count > 0)
		{
			throw new InvalidDataException("Тема не прошла проверку: " + string.Join("; ", errors));
		}
		string tmp = file + ".zip";
		if (File.Exists(tmp))
		{
			File.Delete(tmp);
		}
		using (ZipArchive zip = ZipFile.Open(tmp, ZipArchiveMode.Create))
		{
			using StreamWriter writer = new StreamWriter(zip.CreateEntry("theme.json", CompressionLevel.Optimal).Open());
			writer.Write(json);
		}
		File.Move(tmp, file, overwrite: true);
	}

	private static string Base16Safe(string id)
	{
		return Base16.Slug(string.IsNullOrWhiteSpace(id) ? "theme" : id);
	}
}
