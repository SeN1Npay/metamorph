using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Metamorph.App.Cleaner;
using Metamorph.Core.Cleaner;
using Metamorph.Core.Localization;
using Metamorph.Core.Security;
using Metamorph.Core.Services;
using Microsoft.Win32;

namespace Metamorph.App.Guard;

internal enum GuardScanKind
{
	Quick,
	Full,
	Folder
}

internal sealed record GuardDetection(string Rule, string Path, GuardSeverity Severity, string? Signer);

internal sealed record GuardCheck(GuardSeverity Severity, string Title, string Details, string? Path = null, StartupEntry? Startup = null);

// Защита: Defender, если он работает, иначе движок YARA с правилами YARA Forge (оба скачиваются с GitHub по кнопке).
// Без прав администратора. Постоянной защиты YARA не даёт — только проверки по запросу.
internal static class GuardService
{
	private const string EicarYar = @"rule METAMORPH_EICAR_Test_File
{
	meta:
		description = ""EICAR antivirus test file (harmless)""
	strings:
		$eicar = ""X5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*""
	condition:
		$eicar at 0
}
";

	private const string StatusScript = @"[Console]::OutputEncoding = [Text.Encoding]::UTF8
$s = Get-Service WinDefend -ErrorAction SilentlyContinue
if ($s) { 'Service=' + $s.Status } else { 'Service=Missing' }
try {
  $m = Get-MpComputerStatus -ErrorAction Stop
  'AntivirusEnabled=' + $m.AntivirusEnabled
  'RTP=' + $m.RealTimeProtectionEnabled
  'SigVersion=' + $m.AntivirusSignatureVersion
  'SigAge=' + $m.AntivirusSignatureAge
  if ($m.QuickScanEndTime) { 'QuickScanEnd=' + $m.QuickScanEndTime.ToString('o') }
  if ($m.FullScanEndTime) { 'FullScanEnd=' + $m.FullScanEndTime.ToString('o') }
} catch { 'MpError=' + $_.Exception.Message }
Get-CimInstance -Namespace root/SecurityCenter2 -ClassName AntiVirusProduct -ErrorAction SilentlyContinue | ForEach-Object { 'AV=' + $_.displayName + '|' + $_.productState }
";

	private static readonly HttpClient Http = CreateHttp();

	public static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Metamorph", "guard");

	private static string YaraDir => Path.Combine(Root, "yara");

	private static string YaraExe => Path.Combine(YaraDir, "yara64.exe");

	private static string YaracExe => Path.Combine(YaraDir, "yarac64.exe");

	private static string RulesDir => Path.Combine(Root, "rules");

	private static string CompiledRules => Path.Combine(Root, "rules.yarc");

	private static string QuarantineDir => Path.Combine(Root, "quarantine");

	public static bool YaraInstalled => File.Exists(YaraExe) && File.Exists(CompiledRules);

	private static HttpClient CreateHttp()
	{
		HttpClient h = new HttpClient { Timeout = TimeSpan.FromMinutes(3.0) };
		h.DefaultRequestHeaders.UserAgent.ParseAdd("Metamorph-Guard");
		return h;
	}

	// ---------- Defender

	public static DefenderStatus GetDefenderStatus()
	{
		try
		{
			string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(StatusScript));
			ProcessStartInfo psi = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encoded)
			{
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardOutput = true,
				StandardOutputEncoding = Encoding.UTF8
			};
			using Process? p = Process.Start(psi);
			if (p == null)
			{
				return new DefenderStatus { Error = "powershell" };
			}
			Task<string> read = p.StandardOutput.ReadToEndAsync();
			if (!p.WaitForExit(30000))
			{
				try
				{
					p.Kill(entireProcessTree: true);
				}
				catch
				{
				}
				return new DefenderStatus { Error = "timeout" };
			}
			return DefenderStatusParser.Parse(read.Result.Split('\n'));
		}
		catch (Exception ex)
		{
			Log.Warn("Защита: состояние Defender — " + ex.Message);
			return new DefenderStatus { Error = ex.Message };
		}
	}

	public static async Task<DefenderScanResult> ScanDefenderAsync(GuardScanKind kind, string? folder, CancellationToken token)
	{
		string mp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Windows Defender", "MpCmdRun.exe");
		if (!File.Exists(mp))
		{
			return new DefenderScanResult(DefenderScanOutcome.Failed, 0, Array.Empty<string>(), "MpCmdRun.exe");
		}
		string args = kind switch
		{
			GuardScanKind.Quick => "-Scan -ScanType 1",
			GuardScanKind.Full => "-Scan -ScanType 2",
			_ => "-Scan -ScanType 3 -File " + Quote(folder ?? "")
		};
		StringBuilder output = new StringBuilder();
		(int code, string error) = await RunAsync(mp, args, delegate(string line)
		{
			lock (output)
			{
				output.AppendLine(line);
			}
		}, token);
		return DefenderScanResult.Parse(code, output.ToString() + error);
	}

	// ---------- YARA: установка и обновление

	public static async Task<string> InstallOrUpdateYaraAsync(GuardSettings settings, IProgress<string> progress, CancellationToken token)
	{
		Directory.CreateDirectory(YaraDir);
		Directory.CreateDirectory(RulesDir);
		progress.Report(Loc.T("Проверяю обновления на GitHub…"));
		(string yaraTag, string yaraUrl, string? yaraDigest) = await LatestAssetAsync("VirusTotal/yara", n => n.EndsWith("-win64.zip", StringComparison.OrdinalIgnoreCase), token);
		(string rulesTag, string rulesUrl, string? rulesDigest) = await LatestAssetAsync("YARAHQ/yara-forge", n => n == "yara-forge-rules-core.zip", token);
		bool engineChanged = false;
		if (!File.Exists(YaraExe) || !File.Exists(YaracExe) || settings.YaraVersion != yaraTag)
		{
			progress.Report(Loc.F("Скачиваю YARA {0}…", yaraTag));
			byte[] zip = await DownloadVerifiedAsync(yaraUrl, yaraDigest, token);
			ExtractEntries(zip, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
			{
				["yara64.exe"] = YaraExe,
				["yarac64.exe"] = YaracExe
			});
			settings.YaraVersion = yaraTag;
			engineChanged = true;
		}
		string coreYar = Path.Combine(RulesDir, "core.yar");
		if (!engineChanged && File.Exists(CompiledRules) && File.Exists(coreYar) && settings.RulesVersion == rulesTag)
		{
			return Loc.T("Уже установлены последние версии.");
		}
		progress.Report(Loc.F("Скачиваю правила YARA Forge {0}…", rulesTag));
		byte[] rulesZip = await DownloadVerifiedAsync(rulesUrl, rulesDigest, token);
		ExtractEntries(rulesZip, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["yara-rules-core.yar"] = coreYar });
		string mmYar = Path.Combine(RulesDir, "metamorph.yar");
		File.WriteAllText(mmYar, EicarYar, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		progress.Report(Loc.T("Собираю правила…"));
		string tmp = CompiledRules + ".tmp";
		(int code, string error) = await RunAsync(YaracExe, "-w " + Quote(coreYar) + " " + Quote(mmYar) + " " + Quote(tmp), null, token);
		if (code != 0 || !File.Exists(tmp))
		{
			throw new InvalidOperationException(Loc.T("Правила не собрались: ") + error.Trim());
		}
		File.Move(tmp, CompiledRules, overwrite: true);
		settings.RulesVersion = rulesTag;
		settings.RuleCount = YaraRules.CountRules(File.ReadAllText(coreYar)) + 1;
		settings.RulesUpdatedUtc = DateTime.UtcNow.ToString("o");
		return Loc.F("Готово: YARA {0}, правила YARA Forge {1} ({2} шт.).", settings.YaraVersion ?? "?", rulesTag, settings.RuleCount);
	}

	private static async Task<(string Tag, string Url, string? Digest)> LatestAssetAsync(string repo, Func<string, bool> pick, CancellationToken token)
	{
		string json = await Http.GetStringAsync("https://api.github.com/repos/" + repo + "/releases/latest", token);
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
			string? digest = asset.TryGetProperty("digest", out JsonElement d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
			if (!url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
			{
				throw new InvalidOperationException("Unexpected download host: " + url);
			}
			return (tag, url, digest);
		}
		throw new InvalidOperationException(Loc.F("В релизе {0} нет нужного файла.", repo));
	}

	private static async Task<byte[]> DownloadVerifiedAsync(string url, string? digest, CancellationToken token)
	{
		byte[] bytes = await Http.GetByteArrayAsync(url, token);
		if (digest != null && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
		{
			string actual = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
			if (!string.Equals(actual, digest.Substring(7).Trim().ToLowerInvariant(), StringComparison.Ordinal))
			{
				throw new InvalidOperationException(Loc.T("Контрольная сумма скачанного файла не совпала — файл не установлен."));
			}
		}
		else
		{
			Log.Warn("Защита: у файла нет контрольной суммы в релизе — " + url);
		}
		return bytes;
	}

	private static void ExtractEntries(byte[] zipBytes, Dictionary<string, string> wanted)
	{
		using MemoryStream ms = new MemoryStream(zipBytes);
		using ZipArchive zip = new ZipArchive(ms, ZipArchiveMode.Read);
		foreach (KeyValuePair<string, string> pair in wanted)
		{
			ZipArchiveEntry? entry = zip.Entries.FirstOrDefault(e => string.Equals(Path.GetFileName(e.FullName), pair.Key, StringComparison.OrdinalIgnoreCase));
			if (entry == null)
			{
				throw new InvalidOperationException(Loc.F("В архиве нет файла {0}.", pair.Key));
			}
			string tmp = pair.Value + ".new";
			entry.ExtractToFile(tmp, overwrite: true);
			File.Move(tmp, pair.Value, overwrite: true);
		}
	}

	// ---------- YARA: проверка

	public static List<string> QuickTargets(IEnumerable<string> autostartFiles)
	{
		string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		List<string> targets = new List<string>
		{
			Path.Combine(profile, "Downloads"),
			Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
			Path.GetTempPath(),
			Environment.GetFolderPath(Environment.SpecialFolder.Startup)
		};
		targets.AddRange(autostartFiles);
		return targets;
	}

	public static List<string> FullTargets()
	{
		return new List<string> { Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) };
	}

	public static async Task<List<YaraMatch>> ScanYaraAsync(IEnumerable<string> targets, IProgress<string> progress, CancellationToken token)
	{
		List<YaraMatch> matches = new List<YaraMatch>();
		int threads = Math.Clamp(Environment.ProcessorCount / 2, 1, 8);
		foreach (string raw in targets.Where(t => !string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.OrdinalIgnoreCase).ToList())
		{
			token.ThrowIfCancellationRequested();
			string target = raw.TrimEnd('\\');
			bool dir = Directory.Exists(target);
			if ((!dir && !File.Exists(target)) || (dir && target.Length <= 3))
			{
				continue;
			}
			progress.Report(dir ? target : Path.GetFileName(target));
			string args = "-C -w -f -p " + threads + " -z 104857600 " + (dir ? "-r " : "") + Quote(CompiledRules) + " " + Quote(target);
			await RunAsync(YaraExe, args, delegate(string line)
			{
				YaraMatch? m = YaraOutput.ParseLine(line);
				if (m != null)
				{
					lock (matches)
					{
						matches.Add(m);
					}
				}
			}, token);
		}
		return matches;
	}

	public static List<GuardDetection> BuildDetections(IEnumerable<YaraMatch> matches, GuardSettings settings)
	{
		List<GuardDetection> list = new List<GuardDetection>();
		Dictionary<string, string?> signers = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
		foreach (YaraMatch m in matches.GroupBy(x => GuardIgnore.Key(x.Rule, x.Path)).Select(g => g.First()))
		{
			if (GuardIgnore.IsIgnored(settings, m.Rule, m.Path))
			{
				continue;
			}
			if (!signers.TryGetValue(m.Path, out string? signer))
			{
				signer = AuthenticodeNative.TrustedSigner(m.Path);
				signers[m.Path] = signer;
			}
			GuardSeverity severity = YaraRules.Severity(m.Rule);
			if (signer != null)
			{
				severity = YaraRules.Downgrade(severity);
			}
			list.Add(new GuardDetection(m.Rule, m.Path, severity, signer));
		}
		return list.OrderByDescending(d => d.Severity).ThenBy(d => d.Path, StringComparer.OrdinalIgnoreCase).ToList();
	}

	// ---------- карантин

	public static void Quarantine(GuardSettings settings, string path, string rule)
	{
		Directory.CreateDirectory(QuarantineDir);
		FileInfo info = new FileInfo(path);
		string id = Guid.NewGuid().ToString("N");
		string stored = id + ".mmq";
		long size = info.Length;
		File.Move(info.FullName, Path.Combine(QuarantineDir, stored));
		settings.Quarantine.Add(new QuarantineEntry { Id = id, OriginalPath = info.FullName, StoredName = stored, Rule = rule, SizeBytes = size, DateUtc = DateTime.UtcNow.ToString("o") });
	}

	public static string Restore(GuardSettings settings, QuarantineEntry entry)
	{
		string source = Path.Combine(QuarantineDir, Path.GetFileName(entry.StoredName));
		string target = entry.OriginalPath;
		if (File.Exists(target))
		{
			target = Path.Combine(Path.GetDirectoryName(target) ?? "", Path.GetFileNameWithoutExtension(target) + " (восстановлено)" + Path.GetExtension(target));
		}
		string? parent = Path.GetDirectoryName(target);
		if (!string.IsNullOrEmpty(parent))
		{
			Directory.CreateDirectory(parent);
		}
		File.Move(source, target);
		settings.Quarantine.RemoveAll(q => q.Id == entry.Id);
		return target;
	}

	public static void DeleteForever(GuardSettings settings, QuarantineEntry entry)
	{
		string source = Path.Combine(QuarantineDir, Path.GetFileName(entry.StoredName));
		if (File.Exists(source))
		{
			File.Delete(source);
		}
		settings.Quarantine.RemoveAll(q => q.Id == entry.Id);
	}

	// ---------- проверка системы

	public static List<GuardCheck> RunSystemChecks(AppPaths paths, CleanerSettings cleaner, DefenderStatus defender)
	{
		List<GuardCheck> list = new List<GuardCheck>();
		SecurityProduct? other = defender.OtherProducts.FirstOrDefault(p => p.Enabled);
		if (defender.Usable)
		{
			list.Add(new GuardCheck(GuardSeverity.Ok, Loc.T("Defender включён"), ""));
			if (defender.RealTime == false)
			{
				list.Add(new GuardCheck(GuardSeverity.Warning, Loc.T("Постоянная защита Defender выключена"), Loc.T("Файлы проверяются, только когда вы запускаете проверку.")));
			}
			if (defender.SignatureAgeDays > 7)
			{
				list.Add(new GuardCheck(GuardSeverity.Warning, Loc.F("Базы Defender устарели: {0} дн.", defender.SignatureAgeDays), Loc.T("Обновите их в «Безопасности Windows».")));
			}
		}
		else if (other != null)
		{
			list.Add(new GuardCheck(other.UpToDate ? GuardSeverity.Ok : GuardSeverity.Warning, Loc.F("Работает антивирус: {0}", other.Name), other.UpToDate ? "" : Loc.T("Его базы устарели.")));
		}
		else
		{
			list.Add(new GuardCheck(GuardSeverity.Danger, Loc.T("Антивирус не работает"), Loc.T("Defender выключен. Metamorph проверяет файлы правилами YARA только по кнопке — постоянной защиты нет.")));
		}
		const string system = "HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Policies\\System";
		try
		{
			if (Registry.GetValue(system, "EnableLUA", null) is int lua && lua == 0)
			{
				list.Add(new GuardCheck(GuardSeverity.Danger, Loc.T("Контроль учётных записей (UAC) выключен"), Loc.T("Любая программа получает права администратора без вопроса.")));
			}
			else if (Registry.GetValue(system, "ConsentPromptBehaviorAdmin", null) is int consent && consent == 0)
			{
				list.Add(new GuardCheck(GuardSeverity.Warning, Loc.T("UAC повышает права без подтверждения"), Loc.T("Программы получают права администратора, не спрашивая вас.")));
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Защита: UAC — " + ex.Message);
		}
		string hosts = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");
		try
		{
			if (File.Exists(hosts))
			{
				HostsReport report = HostsAnalysis.Analyze(File.ReadAllLines(hosts));
				foreach ((string host, string ip) in report.Redirects.Take(10))
				{
					list.Add(new GuardCheck(GuardSeverity.Danger, Loc.F("hosts подменяет адрес {0}", host), Loc.F("{0} перенаправлен на {1}. Так делают фишинговые программы, если вы не настраивали это сами.", host, ip), hosts));
				}
				if (report.Redirects.Count == 0)
				{
					list.Add(new GuardCheck(GuardSeverity.Ok, Loc.T("Подмен адресов в hosts нет"), report.BlockedCount > 0 ? Loc.F("Заблокировано адресов: {0}", report.BlockedCount) : ""));
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Защита: hosts — " + ex.Message);
		}
		const string inet = "HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Internet Settings";
		try
		{
			bool proxy = Registry.GetValue(inet, "ProxyEnable", null) is int pe && pe == 1;
			string? server = Registry.GetValue(inet, "ProxyServer", null) as string;
			string? pac = Registry.GetValue(inet, "AutoConfigURL", null) as string;
			if (proxy)
			{
				list.Add(new GuardCheck(GuardSeverity.Warning, Loc.F("Включён прокси: {0}", server ?? "?"), Loc.T("Если вы его не настраивали, трафик браузеров может идти через чужой сервер.")));
			}
			if (!string.IsNullOrWhiteSpace(pac))
			{
				list.Add(new GuardCheck(GuardSeverity.Warning, Loc.F("Настроен сценарий прокси: {0}", pac), Loc.T("Если вы его не настраивали, трафик браузеров может идти через чужой сервер.")));
			}
			if (!proxy && string.IsNullOrWhiteSpace(pac))
			{
				list.Add(new GuardCheck(GuardSeverity.Ok, Loc.T("Прокси не настроен"), ""));
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Защита: прокси — " + ex.Message);
		}
		AddStartupChecks(list, paths, cleaner);
		return list;
	}

	private static void AddStartupChecks(List<GuardCheck> list, AppPaths paths, CleanerSettings cleaner)
	{
		List<StartupEntry> entries;
		try
		{
			entries = StartupItemsService.List(paths, cleaner);
		}
		catch (Exception ex)
		{
			Log.Warn("Защита: автозагрузка — " + ex.Message);
			return;
		}
		string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		string[] roots = { Path.GetTempPath(), Path.Combine(profile, "Downloads"), Environment.GetEnvironmentVariable("PUBLIC") ?? "" };
		string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
		int enabled = 0;
		int problems = 0;
		foreach (StartupEntry entry in entries.Where(e => e.Enabled))
		{
			enabled++;
			string exe = GuardPaths.ExecutablePath(Environment.ExpandEnvironmentVariables(entry.Command ?? ""));
			string name = entry.DisplayName ?? entry.Name;
			string ext = Path.GetExtension(exe).ToLowerInvariant();
			if (exe.Length == 0 || ext == ".lnk")
			{
				continue;
			}
			if (!File.Exists(exe))
			{
				list.Add(new GuardCheck(GuardSeverity.Info, Loc.F("Автозагрузка: файл не найден — {0}", name), exe, null, entry));
				problems++;
			}
			else if (GuardPaths.IsSuspiciousLocation(exe, roots))
			{
				list.Add(new GuardCheck(GuardSeverity.Danger, Loc.F("Автозагрузка из подозрительной папки: {0}", name), exe, exe, entry));
				problems++;
			}
			else if (ext == ".bat" || ext == ".cmd" || ext == ".vbs" || ext == ".js" || ext == ".ps1")
			{
				list.Add(new GuardCheck(GuardSeverity.Warning, Loc.F("Скрипт в автозагрузке: {0}", name), exe, exe, entry));
				problems++;
			}
			else if (!exe.StartsWith(windows, StringComparison.OrdinalIgnoreCase) && AuthenticodeNative.TrustedSigner(exe) == null)
			{
				list.Add(new GuardCheck(GuardSeverity.Warning, Loc.F("Без цифровой подписи в автозагрузке: {0}", name), exe, exe, entry));
				problems++;
			}
		}
		if (problems == 0)
		{
			list.Add(new GuardCheck(GuardSeverity.Ok, Loc.F("Автозагрузка: проблем не найдено ({0} программ)", enabled), ""));
		}
	}

	// ---------- общее

	private static string Quote(string s)
	{
		return "\"" + s.TrimEnd('\\') + "\"";
	}

	private static async Task<(int Code, string Error)> RunAsync(string exe, string args, Action<string>? onLine, CancellationToken token)
	{
		ProcessStartInfo psi = new ProcessStartInfo(exe, args)
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			StandardOutputEncoding = Encoding.UTF8,
			StandardErrorEncoding = Encoding.UTF8
		};
		using Process p = new Process { StartInfo = psi };
		StringBuilder error = new StringBuilder();
		p.OutputDataReceived += delegate(object _, DataReceivedEventArgs e)
		{
			if (e.Data != null)
			{
				onLine?.Invoke(e.Data);
			}
		};
		p.ErrorDataReceived += delegate(object _, DataReceivedEventArgs e)
		{
			if (e.Data == null)
			{
				return;
			}
			lock (error)
			{
				if (error.Length < 4000)
				{
					error.AppendLine(e.Data);
				}
			}
		};
		p.Start();
		p.BeginOutputReadLine();
		p.BeginErrorReadLine();
		using (token.Register(delegate
		{
			try
			{
				if (!p.HasExited)
				{
					p.Kill(entireProcessTree: true);
				}
			}
			catch
			{
			}
		}))
		{
			await p.WaitForExitAsync(CancellationToken.None);
		}
		token.ThrowIfCancellationRequested();
		return (p.ExitCode, error.ToString());
	}
}
