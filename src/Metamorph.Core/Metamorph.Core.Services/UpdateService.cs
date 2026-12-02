using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Metamorph.Core.Services;

public sealed class UpdateService
{
	private static readonly HttpClient Http = CreateClient();

	private readonly AppPaths _paths;

	public UpdateService(AppPaths paths)
	{
		_paths = paths;
	}

	private static HttpClient CreateClient()
	{
		HttpClient httpClient = new HttpClient();
		httpClient.Timeout = TimeSpan.FromSeconds(60.0);
		httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Metamorph-Updater/1.0");
		httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
		return httpClient;
	}

	/// <summary>Репозиторий проекта: обновления по умолчанию берутся из его релизов.</summary>
	public const string DefaultRepository = "SeN1Npay/metamorph";

	/// <summary>Репозиторий из настроек, а если он не задан или задан неверно — репозиторий проекта.</summary>
	public static string EffectiveRepository(string? repo)
	{
		if (!IsValidRepository(repo))
		{
			return DefaultRepository;
		}
		return repo!.Trim();
	}

	public static bool IsValidRepository(string? repo)
	{
		if (!string.IsNullOrWhiteSpace(repo))
		{
			return Regex.IsMatch(repo.Trim(), "^[\\w.-]+/[\\w.-]+$");
		}
		return false;
	}

	public async Task<ReleaseInfo?> GetLatestAsync(string repository, CancellationToken ct = default(CancellationToken))
	{
		if (!IsValidRepository(repository))
		{
			return null;
		}
		return ParseRelease(await Http.GetStringAsync("https://api.github.com/repos/" + repository.Trim() + "/releases/latest", ct));
	}

	public static ReleaseInfo? ParseRelease(string json)
	{
		using JsonDocument jsonDocument = JsonDocument.Parse(json);
		JsonElement rootElement = jsonDocument.RootElement;
		JsonElement value;
		string text = (rootElement.TryGetProperty("tag_name", out value) ? (value.GetString() ?? "") : "");
		if (!TryParseVersion(text, out Version version))
		{
			return null;
		}
		List<ReleaseAsset> list = new List<ReleaseAsset>();
		if (rootElement.TryGetProperty("assets", out var value2))
		{
			foreach (JsonElement item in value2.EnumerateArray())
			{
				list.Add(new ReleaseAsset(item.GetProperty("name").GetString() ?? "", item.GetProperty("browser_download_url").GetString() ?? "", item.TryGetProperty("size", out var value3) ? value3.GetInt64() : 0));
			}
		}
		JsonElement value4;
		JsonElement value5;
		return new ReleaseInfo(text, version, rootElement.TryGetProperty("body", out value4) ? (value4.GetString() ?? "") : "", rootElement.TryGetProperty("html_url", out value5) ? (value5.GetString() ?? "") : "", list);
	}

	public static bool TryParseVersion(string? text, out Version version)
	{
		version = new Version(0, 0);
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		string text2 = text.Trim().TrimStart('v', 'V');
		int num = text2.IndexOfAny(new char[3] { '-', '+', ' ' });
		if (num > 0)
		{
			text2 = text2.Substring(0, num);
		}
		if (!Version.TryParse(text2.Contains('.') ? text2 : (text2 + ".0"), out Version result))
		{
			return false;
		}
		version = new Version(result.Major, result.Minor, Math.Max(0, result.Build));
		return true;
	}

	public static bool IsNewer(Version candidate, Version current)
	{
		return candidate > new Version(current.Major, current.Minor, Math.Max(0, current.Build));
	}

	public static ReleaseAsset? PickAsset(ReleaseInfo release, bool standalone)
	{
		List<ReleaseAsset> source = release.Assets.Where((ReleaseAsset a) => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && !a.Name.Contains("source", StringComparison.OrdinalIgnoreCase)).ToList();
		return source.FirstOrDefault((ReleaseAsset a) => a.Name.Contains("standalone", StringComparison.OrdinalIgnoreCase) == standalone) ?? source.FirstOrDefault();
	}

	/// <summary>Public-установщик Inno Setup из релиза (Metamorph-Setup-x.y.z.exe, без -Full).</summary>
	public static ReleaseAsset? PickInstaller(ReleaseInfo release)
	{
		return release.Assets.FirstOrDefault((ReleaseAsset a) => a.Name.StartsWith("Metamorph-Setup", StringComparison.OrdinalIgnoreCase) && a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !a.Name.Contains("-Full", StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>Чем обновляться: копия из папки установки — установщиком, иначе zip-архивом (если его нет — установщиком).</summary>
	public static (ReleaseAsset? Asset, bool ViaInstaller) ChooseUpdate(ReleaseInfo release, bool standalone, bool runningFromInstallDir)
	{
		ReleaseAsset? installer = PickInstaller(release);
		if (runningFromInstallDir && (object?)installer != null)
		{
			return (installer, true);
		}
		ReleaseAsset? zip = PickAsset(release, standalone);
		if ((object?)zip != null)
		{
			return (zip, false);
		}
		return (installer, (object?)installer != null);
	}

	/// <summary>Где искать хэш файла: сначала общий SHA256SUMS*, затем отдельный «имя.sha256».</summary>
	public static IReadOnlyList<ReleaseAsset> ChecksumSources(ReleaseInfo release, ReleaseAsset asset)
	{
		List<ReleaseAsset> list = new List<ReleaseAsset>();
		list.AddRange(release.Assets.Where((ReleaseAsset a) => a.Name.StartsWith("SHA256SUMS", StringComparison.OrdinalIgnoreCase)));
		list.AddRange(release.Assets.Where((ReleaseAsset a) => string.Equals(a.Name, asset.Name + ".sha256", StringComparison.OrdinalIgnoreCase)));
		return list;
	}

	/// <summary>Хэш из файла контрольных сумм: строка «хэш  имя» или файл, где записан только хэш.</summary>
	public static string? FindHashIn(string sums, string fileName)
	{
		string? hash = FindHash(sums, fileName);
		if (hash != null)
		{
			return hash;
		}
		string[] array = sums.Split(new char[4] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
		if (array.Length == 1 && Regex.IsMatch(array[0], "^[0-9a-fA-F]{64}$"))
		{
			return array[0].ToLowerInvariant();
		}
		return null;
	}

	/// <summary>Скачивает файл релиза и проверяет SHA-256. Без контрольной суммы обновление не ставится.</summary>
	public async Task<string> DownloadVerifiedAsync(ReleaseInfo release, ReleaseAsset asset, IProgress<double>? progress = null, CancellationToken ct = default(CancellationToken))
	{
		Directory.CreateDirectory(_paths.Updates);
		string path = Path.Combine(_paths.Updates, asset.Name);
		await DownloadFileAsync(asset, path, progress, ct);
		string? expected = null;
		foreach (ReleaseAsset source in ChecksumSources(release, asset))
		{
			expected = FindHashIn(await Http.GetStringAsync(source.Url, ct), asset.Name);
			if (expected != null)
			{
				break;
			}
		}
		if (expected == null)
		{
			throw new InvalidDataException("В релизе нет контрольной суммы для " + asset.Name + " — обновление отменено");
		}
		if (!string.Equals(expected, Sha256(path), StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidDataException("Контрольная сумма " + asset.Name + " не совпала — обновление отменено");
		}
		return path;
	}

	private static async Task DownloadFileAsync(ReleaseAsset asset, string path, IProgress<double>? progress, CancellationToken ct)
	{
		using HttpResponseMessage response = await Http.GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead, ct);
		response.EnsureSuccessStatusCode();
		long total = response.Content.Headers.ContentLength ?? asset.Size;
		await using Stream input = await response.Content.ReadAsStreamAsync(ct);
		await using FileStream output = File.Create(path);
		byte[] buffer = new byte[81920];
		long done = 0L;
		int read;
		while ((read = await input.ReadAsync(buffer, ct)) > 0)
		{
			await output.WriteAsync(buffer.AsMemory(0, read), ct);
			done += read;
			if (total > 0)
			{
				progress?.Report((double)done / (double)total);
			}
		}
	}

	/// <summary>Распаковывает проверенный zip релиза и возвращает папку с Metamorph.exe.</summary>
	public string ExtractRelease(ReleaseInfo release, string zipPath)
	{
		string text = Path.Combine(_paths.Updates, release.Version.ToString());
		if (Directory.Exists(text))
		{
			Directory.Delete(text, recursive: true);
		}
		ZipFile.ExtractToDirectory(zipPath, text);
		string[] entries = Directory.GetFileSystemEntries(text);
		if (entries.Length == 1 && Directory.Exists(entries[0]))
		{
			text = entries[0];
		}
		if (!File.Exists(Path.Combine(text, "Metamorph.exe")))
		{
			throw new InvalidDataException("В архиве нет Metamorph.exe");
		}
		return text;
	}

	/// <summary>После выхода Metamorph тихо запускает установщик и затем стартует установленную версию.</summary>
	public static void ScheduleInstaller(string installerPath, string installDir, int processId)
	{
		RunHiddenPowerShell(InstallerScript(installerPath, installDir, processId));
	}

	/// <summary>Скрипт тихой установки (PowerShell — пути с кириллицей не ломаются, см. ReplaceScript).</summary>
	public static string InstallerScript(string installerPath, string installDir, int processId)
	{
		string exe = Path.Combine(installDir, "Metamorph.exe");
		return string.Join("\n",
			"$ErrorActionPreference = 'SilentlyContinue'",
			$"Wait-Process -Id {processId} -Timeout 120",
			"Start-Process -FilePath " + PsQuote(installerPath) + " -ArgumentList '/SILENT','/SUPPRESSMSGBOXES','/NORESTART','/CLOSEAPPLICATIONS' -Wait",
			"if (Test-Path -LiteralPath " + PsQuote(exe) + ") { Start-Process -FilePath " + PsQuote(exe) + " -ArgumentList '--minimized' }");
	}

	/// <summary>Строка в одинарных кавычках PowerShell: внутри ничего не раскрывается, апостроф удваивается.</summary>
	public static string PsQuote(string value)
	{
		return "'" + value.Replace("'", "''") + "'";
	}

	/// <summary>Аргумент -EncodedCommand: UTF-16LE в Base64, поэтому кодировка консоли не важна.</summary>
	public static string EncodeCommand(string script)
	{
		return Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
	}

	private static void RunHiddenPowerShell(string script)
	{
		Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand " + EncodeCommand(script))
		{
			CreateNoWindow = true,
			UseShellExecute = false
		})?.Dispose();
	}

	public static string? FindHash(string sums, string fileName)
	{
		string[] array = sums.Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			string[] array2 = array[i].Trim().Split(new char[3] { ' ', '\t', '*' }, StringSplitOptions.RemoveEmptyEntries);
			if (array2.Length >= 2 && string.Equals(array2[^1], fileName, StringComparison.OrdinalIgnoreCase))
			{
				return array2[0].ToLowerInvariant();
			}
		}
		return null;
	}

	public async Task<string> DownloadAsync(ReleaseInfo release, ReleaseAsset asset, IProgress<double>? progress = null, CancellationToken ct = default(CancellationToken))
	{
		return ExtractRelease(release, await DownloadVerifiedAsync(release, asset, progress, ct));
	}

	public static string Sha256(string file)
	{
		using FileStream source = File.OpenRead(file);
		return Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant();
	}

	/// <summary>После выхода Metamorph копирует новые файлы в папку программы и запускает её снова.</summary>
	public static void ScheduleReplace(string newFilesDir, string installDir, int processId)
	{
		RunHiddenPowerShell(ReplaceScript(newFilesDir, installDir, processId));
	}

	/// <summary>
	/// Скрипт замены файлов. PowerShell, а не .cmd: cmd.exe читает .cmd в OEM-кодировке (866),
	/// и пути с кириллицей (C:\Users\Сергей\...) в нём ломались — обновление молча не ставилось.
	/// </summary>
	public static string ReplaceScript(string newFilesDir, string installDir, int processId)
	{
		string exe = Path.Combine(installDir, "Metamorph.exe");
		return string.Join("\n",
			"$ErrorActionPreference = 'SilentlyContinue'",
			$"Wait-Process -Id {processId} -Timeout 120",
			"robocopy " + PsQuote(newFilesDir.TrimEnd('\\')) + " " + PsQuote(installDir.TrimEnd('\\')) + " /E /NFL /NDL /NJH /NJS /R:3 /W:1 | Out-Null",
			"Start-Process -FilePath " + PsQuote(exe) + " -ArgumentList '--minimized'");
	}
}
