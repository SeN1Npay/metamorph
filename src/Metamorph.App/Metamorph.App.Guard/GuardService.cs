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

internal sealed record GuardDetection(string Rule, string Path, GuardSeverity Severity, string? Signer, int? Score = null, string? Site = null);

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

	public static string Root => YaraEngine.Root;

	private static string YaraDir => Path.Combine(Root, "yara");

	private static string YaraExe => YaraEngine.YaraExe;

	private static string YaracExe => YaraEngine.YaracExe;

	private static string RulesDir => Path.Combine(Root, "rules");

	private static string CompiledRules => YaraEngine.CompiledRules;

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

	// ---------- YARA: установка и обновление (GuardRulesUpdater)

	public static Task<string> InstallOrUpdateYaraAsync(GuardSettings settings, IProgress<string> progress, CancellationToken token)
	{
		return GuardRulesUpdater.InstallOrUpdateAsync(settings, progress, token);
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
		foreach (string root in new string[] { Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) })
		{
			try
			{
				targets.AddRange(Directory.EnumerateFiles(root).Where(ScanFilter.IsExecutable));
			}
			catch (Exception)
			{
			}
		}
		targets.AddRange(autostartFiles);
		return targets;
	}

	public static List<string> FullTargets()
	{
		return new List<string> { Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) };
	}

	// ---------- карантин и «Не угроза»

	public static void Quarantine(GuardSettings settings, string path, string rule)
	{
		GuardQuarantine.Add(settings, path, rule);
		GuardJournal.Append("quarantine", Loc.F("В карантин: {0} ({1})", path, rule));
	}

	public static string Restore(GuardSettings settings, QuarantineEntry entry)
	{
		string target = GuardQuarantine.Restore(settings, entry);
		GuardJournal.Append("restore", Loc.F("Восстановлен из карантина: {0}", target));
		return target;
	}

	public static void DeleteForever(GuardSettings settings, QuarantineEntry entry)
	{
		GuardQuarantine.Delete(settings, entry);
		GuardJournal.Append("delete", Loc.F("Удалён из карантина навсегда: {0}", entry.OriginalPath));
	}

	// «Не угроза» запоминается по SHA-256: если файл изменится, его проверят заново.
	public static void Trust(GuardSettings settings, GuardDetection detection)
	{
		string? sha = GuardScanner.Sha256OfFile(detection.Path);
		if (sha == null)
		{
			settings.Ignored.Add(GuardIgnore.Key(detection.Rule, detection.Path));
		}
		else if (!settings.TrustedHashes.Contains(sha, StringComparer.OrdinalIgnoreCase))
		{
			settings.TrustedHashes.Add(sha);
		}
		GuardJournal.Append("trust", Loc.F("Отмечен как «Не угроза»: {0} ({1})", detection.Path, detection.Rule));
	}

	public static string RestoreQuestion(QuarantineEntry entry)
	{
		string name = Path.GetFileName(entry.OriginalPath);
		string[] startup = { Environment.GetFolderPath(Environment.SpecialFolder.Startup), Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup) };
		if (QuarantinePolicy.NeedsFirmConfirmation(entry.OriginalPath, startup))
		{
			return Loc.F("«{0}» — файл из «Автозагрузки» или с названием, как у кряков и читов. Именно в таких архивах пишут «антивирус ругается ложно, добавьте в исключения». Точно вернуть его на место?", name);
		}
		return Loc.F("Вернуть «{0}» на место? Делайте это, только если уверены, что файл безопасен.", name);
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
