using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Metamorph.Core.Localization;
using Metamorph.Core.Security;
using Metamorph.Core.Services;

namespace Metamorph.App.Guard;

// Обновление правил по итоговому проекту: digest → лимиты → свои правила → yarac → контрольный прогон
// (маркер должен найтись, на чистых файлах — ни одной находки) → атомарная замена current/previous; откат одной кнопкой.
internal static class GuardRulesUpdater
{
	private const string MetamorphRules = @"rule METAMORPH_EICAR_Test_File
{
	meta:
		description = ""EICAR antivirus test file (harmless)""
	strings:
		$eicar = ""X5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*""
	condition:
		$eicar at 0
}

rule METAMORPH_Canary_Selftest
{
	meta:
		description = ""Metamorph rules self-test marker""
	strings:
		$m = ""METAMORPH-CANARY-3f9c2a7e-SELFTEST""
	condition:
		$m
}
";

	private static readonly HttpClient Http = CreateHttp();

	private static string StagingDir => Path.Combine(YaraEngine.RulesRoot, "staging");

	public static bool CanRollback => File.Exists(Path.Combine(YaraEngine.PreviousDir, "rules.yarc"));

	private static HttpClient CreateHttp()
	{
		HttpClient h = new HttpClient { Timeout = TimeSpan.FromMinutes(3.0) };
		h.DefaultRequestHeaders.UserAgent.ParseAdd("Metamorph-Guard");
		return h;
	}

	public static async Task<string> InstallOrUpdateAsync(GuardSettings settings, IProgress<string> progress, CancellationToken token)
	{
		YaraEngine.EnsureLayout();
		if (!YaraEngine.BinariesOk())
		{
			progress.Report(Loc.F("Скачиваю YARA {0}…", YaraEngine.YaraTag));
			(string _, string url, string? _) = await AssetAsync("VirusTotal/yara", "tags/" + YaraEngine.YaraTag, n => n.EndsWith("-win64.zip", StringComparison.OrdinalIgnoreCase), token);
			byte[] zip = await Http.GetByteArrayAsync(url, token);
			if (!string.Equals(Convert.ToHexString(SHA256.HashData(zip)).ToLowerInvariant(), YaraEngine.ZipSha256, StringComparison.Ordinal))
			{
				throw new InvalidOperationException(Loc.T("Архив движка YARA не совпал с проверенной версией — не установлен."));
			}
			Directory.CreateDirectory(Path.GetDirectoryName(YaraEngine.YaraExe)!);
			Extract(zip, "yara64.exe", YaraEngine.YaraExe);
			Extract(zip, "yarac64.exe", YaraEngine.YaracExe);
			if (!YaraEngine.BinariesOk())
			{
				throw new InvalidOperationException(Loc.T("Движок YARA после распаковки не прошёл проверку."));
			}
			settings.YaraVersion = YaraEngine.YaraTag;
		}
		progress.Report(Loc.T("Проверяю обновления правил…"));
		(string tag, string rulesUrl, string? digest) = await AssetAsync("YARAHQ/yara-forge", "latest", n => n == "yara-forge-rules-core.zip", token);
		string currentOwn = Path.Combine(YaraEngine.CurrentDir, "metamorph.yar");
		if (tag == settings.RulesVersion && YaraEngine.Installed && File.Exists(currentOwn) && File.ReadAllText(currentOwn).Contains(GuardDefaults.CanaryRule))
		{
			return Loc.T("Уже установлены последние правила.");
		}
		progress.Report(Loc.F("Скачиваю правила YARA Forge {0}…", tag));
		byte[] rulesZip = await Http.GetByteArrayAsync(rulesUrl, token);
		if (rulesZip.Length > 30 * 1024 * 1024)
		{
			throw new InvalidOperationException(Loc.T("Архив правил подозрительно большой — не установлен."));
		}
		if (digest != null && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) && !string.Equals(Convert.ToHexString(SHA256.HashData(rulesZip)).ToLowerInvariant(), digest.Substring(7).Trim().ToLowerInvariant(), StringComparison.Ordinal))
		{
			throw new InvalidOperationException(Loc.T("Контрольная сумма архива правил не совпала — не установлен."));
		}
		return await InstallRulesAsync(settings, ReadEntry(rulesZip, n => n == "yara-rules-core.yar"), tag, progress, token);
	}

	// Ручной импорт (если GitHub недоступен): .zip с .yar внутри или сам .yar.
	public static async Task<string> ImportAsync(GuardSettings settings, string file, IProgress<string> progress, CancellationToken token)
	{
		FileInfo info = new FileInfo(file);
		if (!info.Exists || info.Length > 30 * 1024 * 1024 * 3L)
		{
			throw new InvalidOperationException(Loc.T("Файл правил не найден или слишком большой."));
		}
		byte[] bytes = await File.ReadAllBytesAsync(file, token);
		string text = file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? ReadEntry(bytes, n => n.EndsWith(".yar", StringComparison.OrdinalIgnoreCase)) : Encoding.UTF8.GetString(bytes);
		return await InstallRulesAsync(settings, text, "import-" + DateTime.Now.ToString("yyyyMMdd-HHmm"), progress, token);
	}

	private static async Task<string> InstallRulesAsync(GuardSettings settings, string core, string version, IProgress<string> progress, CancellationToken token)
	{
		string? problem = RulesValidation.Check(core);
		if (problem != null)
		{
			throw new InvalidOperationException(Loc.T(problem));
		}
		if (Directory.Exists(StagingDir))
		{
			Directory.Delete(StagingDir, recursive: true);
		}
		Directory.CreateDirectory(StagingDir);
		string coreYar = Path.Combine(StagingDir, "core.yar");
		string ownYar = Path.Combine(StagingDir, "metamorph.yar");
		string compiled = Path.Combine(StagingDir, "rules.yarc");
		File.WriteAllText(coreYar, core, new UTF8Encoding(false));
		File.WriteAllText(ownYar, MetamorphRules, new UTF8Encoding(false));
		progress.Report(Loc.T("Собираю правила…"));
		(int code, string error) = await YaraEngine.CompileAsync(new string[] { coreYar, ownYar }, compiled, token);
		if (code != 0 || !File.Exists(compiled))
		{
			throw new InvalidOperationException(Loc.T("Правила не собрались: ") + error.Trim());
		}
		progress.Report(Loc.T("Контрольная проверка правил…"));
		await CanaryAsync(compiled, settings, token);
		int count = YaraRules.CountRules(core) + 2;
		await GuardScanner.Gate.WaitAsync(token);
		try
		{
			if (Directory.Exists(YaraEngine.PreviousDir))
			{
				Directory.Delete(YaraEngine.PreviousDir, recursive: true);
			}
			if (Directory.Exists(YaraEngine.CurrentDir))
			{
				Directory.Move(YaraEngine.CurrentDir, YaraEngine.PreviousDir);
			}
			Directory.Move(StagingDir, YaraEngine.CurrentDir);
		}
		finally
		{
			GuardScanner.Gate.Release();
		}
		settings.PreviousRulesVersion = settings.RulesVersion;
		settings.PreviousRuleCount = settings.RuleCount;
		settings.RulesVersion = version;
		settings.RuleCount = count;
		settings.RulesUpdatedUtc = DateTime.UtcNow.ToString("o");
		GuardJournal.Append("rules", Loc.F("Правила обновлены: {0} ({1} шт.), контрольная проверка пройдена", version, count));
		return Loc.F("Готово: правила {0}, {1} шт. Контрольная проверка пройдена.", version, count);
	}

	private static async Task CanaryAsync(string compiled, GuardSettings settings, CancellationToken token)
	{
		string dir = Path.Combine(YaraEngine.Root, "tmp", "canary");
		Directory.CreateDirectory(dir);
		string canary = Path.Combine(dir, "canary.bin");
		File.WriteAllText(canary, "Metamorph self-test file. " + GuardDefaults.CanaryMarker + "\n", Encoding.ASCII);
		string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
		string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
		List<string> files = new List<string> { canary };
		files.AddRange(new string?[] { Path.Combine(system, "notepad.exe"), Path.Combine(system, "kernel32.dll"), Path.Combine(system, "cmd.exe"), Path.Combine(windows, "explorer.exe"), Environment.ProcessPath }.Where(f => f != null && File.Exists(f)).Select(f => f!));
		List<YaraHit> hits = new List<YaraHit>();
		await YaraEngine.ScanListAsync(files, compiled, delegate(YaraHit h)
		{
			lock (hits)
			{
				hits.Add(h);
			}
		}, token);
		if (!hits.Any(h => h.Rule == GuardDefaults.CanaryRule && string.Equals(h.Path, canary, StringComparison.OrdinalIgnoreCase)))
		{
			throw new InvalidOperationException(Loc.T("Контрольная проверка не пройдена: новые правила не нашли контрольный файл. Правила не установлены."));
		}
		HashSet<string> pins = new HashSet<string>(GuardDefaults.Pins.Concat(settings.Pins ?? new List<string>()), StringComparer.Ordinal);
		YaraHit? bad = hits.FirstOrDefault(h => !string.Equals(h.Path, canary, StringComparison.OrdinalIgnoreCase) && !pins.Contains(h.Rule));
		if (bad != null)
		{
			throw new InvalidOperationException(Loc.F("Контрольная проверка не пройдена: правило {0} сработало на чистом файле {1}. Правила не установлены.", bad.Rule, Path.GetFileName(bad.Path)));
		}
	}

	public static string Rollback(GuardSettings settings)
	{
		if (!CanRollback)
		{
			throw new InvalidOperationException(Loc.T("Предыдущих правил нет — откатывать нечего."));
		}
		GuardScanner.Gate.Wait();
		try
		{
			string swap = Path.Combine(YaraEngine.RulesRoot, "swap");
			if (Directory.Exists(swap))
			{
				Directory.Delete(swap, recursive: true);
			}
			Directory.Move(YaraEngine.CurrentDir, swap);
			Directory.Move(YaraEngine.PreviousDir, YaraEngine.CurrentDir);
			Directory.Move(swap, YaraEngine.PreviousDir);
		}
		finally
		{
			GuardScanner.Gate.Release();
		}
		(settings.RulesVersion, settings.PreviousRulesVersion) = (settings.PreviousRulesVersion, settings.RulesVersion);
		(settings.RuleCount, settings.PreviousRuleCount) = (settings.PreviousRuleCount, settings.RuleCount);
		settings.RulesUpdatedUtc = DateTime.UtcNow.ToString("o");
		GuardJournal.Append("rules", Loc.F("Правила откачены на {0}", settings.RulesVersion ?? "?"));
		return Loc.F("Возвращены предыдущие правила: {0}.", settings.RulesVersion ?? "?");
	}

	private static async Task<(string Tag, string Url, string? Digest)> AssetAsync(string repo, string release, Func<string, bool> pick, CancellationToken token)
	{
		string json = await Http.GetStringAsync("https://api.github.com/repos/" + repo + "/releases/" + release, token);
		using JsonDocument doc = JsonDocument.Parse(json);
		string tag = doc.RootElement.GetProperty("tag_name").GetString() ?? "";
		foreach (JsonElement asset in doc.RootElement.GetProperty("assets").EnumerateArray())
		{
			string name = asset.GetProperty("name").GetString() ?? "";
			if (!pick(name))
			{
				continue;
			}
			string url = asset.GetProperty("browser_download_url").GetString() ?? "";
			if (!url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
			{
				throw new InvalidOperationException("Unexpected download host: " + url);
			}
			string? digest = asset.TryGetProperty("digest", out JsonElement d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
			return (tag, url, digest);
		}
		throw new InvalidOperationException(Loc.F("В релизе {0} нет нужного файла.", repo));
	}

	private static void Extract(byte[] zipBytes, string name, string destination)
	{
		using ZipArchive zip = new ZipArchive(new MemoryStream(zipBytes), ZipArchiveMode.Read);
		ZipArchiveEntry entry = zip.Entries.FirstOrDefault(e => string.Equals(Path.GetFileName(e.FullName), name, StringComparison.OrdinalIgnoreCase)) ?? throw new InvalidOperationException(Loc.F("В архиве нет файла {0}.", name));
		string tmp = destination + ".new";
		entry.ExtractToFile(tmp, overwrite: true);
		File.Move(tmp, destination, overwrite: true);
	}

	private static string ReadEntry(byte[] zipBytes, Func<string, bool> pick)
	{
		using ZipArchive zip = new ZipArchive(new MemoryStream(zipBytes), ZipArchiveMode.Read);
		ZipArchiveEntry entry = zip.Entries.FirstOrDefault(e => pick(Path.GetFileName(e.FullName))) ?? throw new InvalidOperationException(Loc.T("В архиве нет файла правил."));
		if (entry.Length > RulesValidation.MaxBytes)
		{
			throw new InvalidOperationException(Loc.T("Файл правил слишком большой."));
		}
		using StreamReader reader = new StreamReader(entry.Open(), Encoding.UTF8);
		return reader.ReadToEnd();
	}
}
