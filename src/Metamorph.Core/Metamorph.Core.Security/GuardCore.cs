using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace Metamorph.Core.Security;

public enum GuardSeverity
{
	Ok,
	Info,
	Warning,
	Danger
}

public sealed record YaraMatch(string Rule, string Path);

// Настройки и состояние защиты: guard.json рядом с остальными настройками Metamorph.
public sealed class GuardSettings
{
	public string? YaraVersion { get; set; }

	public string? RulesVersion { get; set; }

	public int RuleCount { get; set; }

	public string? RulesUpdatedUtc { get; set; }

	public string? LastScanUtc { get; set; }

	public string? LastScanSummary { get; set; }

	public List<QuarantineEntry> Quarantine { get; set; } = new List<QuarantineEntry>();

	// «Это не угроза» по SHA-256 файла: изменённый файл проверяется заново.
	public List<string> TrustedHashes { get; set; } = new List<string>();

	// Исключённые папки (не корень диска и не весь профиль — см. GuardExclusions.Validate).
	public List<string> Exclusions { get; set; } = new List<string>();

	// Отключённые пользователем правила (вдобавок к GuardDefaults.Pins).
	public List<string> Pins { get; set; } = new List<string>();

	public string? PreviousRulesVersion { get; set; }

	public int PreviousRuleCount { get; set; }

	// Проверка новых загрузок: null — по умолчанию (включена, если Defender не работает).
	public bool? WatchDownloads { get; set; }

	public string? LastWatchUtc { get; set; }

	// Старый формат «Не угроза» (правило + путь) — читается для совместимости.
	public List<string> Ignored { get; set; } = new List<string>();
}

public sealed class QuarantineEntry
{
	public string Id { get; set; } = "";

	public string OriginalPath { get; set; } = "";

	public string StoredName { get; set; } = "";

	public string Rule { get; set; } = "";

	public long SizeBytes { get; set; }

	public string DateUtc { get; set; } = "";

	// Новый карантин: содержимое зашифровано AES, ключ защищён DPAPI текущего пользователя.
	public bool Encrypted { get; set; }

	public string? ProtectedKey { get; set; }

	public string? Iv { get; set; }

	public string? Sha256 { get; set; }
}

public static class GuardIgnore
{
	public static string Key(string rule, string path)
	{
		return rule + "|" + (path ?? "").Trim().ToLowerInvariant();
	}

	public static bool IsIgnored(GuardSettings settings, string rule, string path)
	{
		string key = Key(rule, path);
		return (settings.Ignored ?? new List<string>()).Any(k => string.Equals(k, key, StringComparison.Ordinal));
	}
}

// Вывод yara64: «ИМЯ_ПРАВИЛА путь». Строки с ошибками и предупреждениями пропускаются.
public static class YaraOutput
{
	private static readonly Regex RuleName = new Regex("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);

	public static YaraMatch? ParseLine(string? line)
	{
		if (string.IsNullOrWhiteSpace(line))
		{
			return null;
		}
		string text = line.Trim();
		int space = text.IndexOf(' ');
		if (space <= 0 || space == text.Length - 1)
		{
			return null;
		}
		string rule = text.Substring(0, space);
		if (!RuleName.IsMatch(rule) || rule == "error" || rule == "warning")
		{
			return null;
		}
		return new YaraMatch(rule, text.Substring(space + 1).Trim());
	}
}

public static class YaraRules
{
	public const string EicarRule = "METAMORPH_EICAR_Test_File";

	// Правила «подозрительное», хакерские инструменты и автосгенерированные (Malpedia *_Auto) дают больше ложных срабатываний.
	public static GuardSeverity Severity(string rule)
	{
		if (rule == EicarRule)
		{
			return GuardSeverity.Info;
		}
		string r = rule.ToUpperInvariant();
		if (r.Contains("SUSP") || r.Contains("HKTL") || r.Contains("HACKTOOL") || r.Contains("PUA") || r.EndsWith("_AUTO", StringComparison.Ordinal) || r.Contains("_AUTO_"))
		{
			return GuardSeverity.Warning;
		}
		return GuardSeverity.Danger;
	}

	// Файл с действительной цифровой подписью — на ступень менее тревожно.
	public static GuardSeverity Downgrade(GuardSeverity severity)
	{
		return severity switch
		{
			GuardSeverity.Danger => GuardSeverity.Warning,
			GuardSeverity.Warning => GuardSeverity.Info,
			_ => severity
		};
	}

	public static int CountRules(string text)
	{
		return Regex.Matches(text ?? "", @"^\s*(?:(?:private|global)\s+)*rule\s+[A-Za-z_]\w*", RegexOptions.Multiline).Count;
	}

	// «20261129» → дата релиза правил YARA Forge.
	public static string FormatRulesVersion(string? version, CultureInfo culture)
	{
		if (version != null && version.Length == 8 && DateTime.TryParseExact(version, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime d))
		{
			return d.ToString("d", culture);
		}
		return version ?? "";
	}
}

public sealed record SecurityProduct(string Name, bool Enabled, bool UpToDate);

public sealed class DefenderStatus
{
	public bool ServiceRunning { get; set; }

	public bool? AntivirusEnabled { get; set; }

	public bool? RealTime { get; set; }

	public string? SignatureVersion { get; set; }

	public int? SignatureAgeDays { get; set; }

	public DateTime? QuickScanEnd { get; set; }

	public DateTime? FullScanEnd { get; set; }

	public string? Error { get; set; }

	public List<SecurityProduct> Products { get; set; } = new List<SecurityProduct>();

	public bool Usable => ServiceRunning && AntivirusEnabled == true && Error == null;

	public IEnumerable<SecurityProduct> OtherProducts => Products.Where(p => p.Name.IndexOf("Defender", StringComparison.OrdinalIgnoreCase) < 0);
}

// Разбор строк «ключ=значение», которые печатает скрипт состояния Defender (GuardService.GetDefenderStatus).
public static class DefenderStatusParser
{
	public static DefenderStatus Parse(IEnumerable<string> lines)
	{
		DefenderStatus s = new DefenderStatus();
		foreach (string raw in lines ?? Array.Empty<string>())
		{
			string line = (raw ?? "").Trim();
			int eq = line.IndexOf('=');
			if (eq <= 0)
			{
				continue;
			}
			string key = line.Substring(0, eq);
			string value = line.Substring(eq + 1).Trim();
			switch (key)
			{
			case "Service":
				s.ServiceRunning = value.Equals("Running", StringComparison.OrdinalIgnoreCase);
				break;
			case "AntivirusEnabled":
				s.AntivirusEnabled = ParseBool(value);
				break;
			case "RTP":
				s.RealTime = ParseBool(value);
				break;
			case "SigVersion":
				s.SignatureVersion = value.Length == 0 ? null : value;
				break;
			case "SigAge":
				s.SignatureAgeDays = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int age) && age >= 0 && age < 65535 ? age : null;
				break;
			case "QuickScanEnd":
				s.QuickScanEnd = ParseDate(value);
				break;
			case "FullScanEnd":
				s.FullScanEnd = ParseDate(value);
				break;
			case "MpError":
				s.Error = value.Length == 0 ? "?" : value;
				break;
			case "AV":
			{
				int bar = value.LastIndexOf('|');
				if (bar > 0 && int.TryParse(value.Substring(bar + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int state))
				{
					s.Products.Add(new SecurityProduct(value.Substring(0, bar), ProductEnabled(state), ProductUpToDate(state)));
				}
				break;
			}
			}
		}
		return s;
	}

	// productState из Центра безопасности: биты 12–15 — включён, 4–7 — базы устарели.
	public static bool ProductEnabled(int state)
	{
		return ((state >> 12) & 0xF) == 1;
	}

	public static bool ProductUpToDate(int state)
	{
		return ((state >> 4) & 0xF) == 0;
	}

	private static bool? ParseBool(string value)
	{
		return bool.TryParse(value, out bool b) ? b : null;
	}

	private static DateTime? ParseDate(string value)
	{
		return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime d) && d.Year > 2000 ? d : null;
	}
}

public enum DefenderScanOutcome
{
	Clean,
	Threats,
	Failed
}

public sealed record DefenderScanResult(DefenderScanOutcome Outcome, int ThreatCount, IReadOnlyList<string> ThreatNames, string Message)
{
	private static readonly Regex Found = new Regex(@"found\s+(\d+)\s+threats", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly Regex ThreatLine = new Regex(@"^\s*Threat\s*:\s*(.+?)\s*$", RegexOptions.Multiline | RegexOptions.CultureInvariant);

	// MpCmdRun: 0 — угроз нет, 2 — найдены угрозы или ошибка (различаем по тексту).
	public static DefenderScanResult Parse(int exitCode, string? output)
	{
		string text = output ?? "";
		List<string> names = ThreatLine.Matches(text).Select(m => m.Groups[1].Value).Distinct().ToList();
		Match found = Found.Match(text);
		if (found.Success && int.TryParse(found.Groups[1].Value, out int count) && count > 0)
		{
			return new DefenderScanResult(DefenderScanOutcome.Threats, count, names, "");
		}
		if (names.Count > 0)
		{
			return new DefenderScanResult(DefenderScanOutcome.Threats, names.Count, names, "");
		}
		if (text.IndexOf("Failed with hr", StringComparison.OrdinalIgnoreCase) >= 0 || (exitCode != 0 && text.IndexOf("found no threats", StringComparison.OrdinalIgnoreCase) < 0))
		{
			string line = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? ("exit " + exitCode);
			return new DefenderScanResult(DefenderScanOutcome.Failed, 0, names, line);
		}
		return new DefenderScanResult(DefenderScanOutcome.Clean, 0, names, "");
	}
}

public sealed record HostsReport(IReadOnlyList<(string Host, string Ip)> Redirects, int BlockedCount);

// hosts: блокировки (0.0.0.0, 127.x) — обычное дело для «отключателей телеметрии»; подмена адреса сайта на чужой IP — признак фишинга.
public static class HostsAnalysis
{
	public static HostsReport Analyze(IEnumerable<string> lines)
	{
		List<(string, string)> redirects = new List<(string, string)>();
		int blocked = 0;
		foreach (string raw in lines ?? Array.Empty<string>())
		{
			string line = raw ?? "";
			int hash = line.IndexOf('#');
			if (hash >= 0)
			{
				line = line.Substring(0, hash);
			}
			string[] parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length < 2 || !IPAddress.TryParse(parts[0], out IPAddress? ip))
			{
				continue;
			}
			foreach (string host in parts.Skip(1))
			{
				if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host.Equals("localhost.localdomain", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				if (IsBlockAddress(ip))
				{
					blocked++;
				}
				else
				{
					redirects.Add((host, parts[0]));
				}
			}
		}
		return new HostsReport(redirects, blocked);
	}

	public static bool IsBlockAddress(IPAddress ip)
	{
		return IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any) || ip.Equals(IPAddress.IPv6None);
	}
}

public static class GuardPaths
{
	// Программы из автозагрузки, живущие во временной папке, Загрузках, общей папке или корзине, — частый признак заражения.
	public static bool IsSuspiciousLocation(string? path, IEnumerable<string> suspiciousRoots)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return false;
		}
		string full = path.Replace('/', '\\');
		if (full.IndexOf("\\$Recycle.Bin\\", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			return true;
		}
		foreach (string root in suspiciousRoots)
		{
			if (string.IsNullOrWhiteSpace(root))
			{
				continue;
			}
			string r = root.Replace('/', '\\').TrimEnd('\\') + "\\";
			if (full.StartsWith(r, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}

	// Путь к запускаемому файлу из командной строки автозагрузки: кавычки, пробелы до «.exe», rundll32 «файл.dll,точка».
	public static string ExecutablePath(string? command)
	{
		string c = (command ?? "").Trim();
		if (c.Length == 0)
		{
			return "";
		}
		string exe;
		string rest;
		if (c[0] == '"')
		{
			int end = c.IndexOf('"', 1);
			exe = end > 0 ? c.Substring(1, end - 1) : c.Substring(1);
			rest = end > 0 ? c.Substring(end + 1).Trim() : "";
		}
		else
		{
			Match m = Regex.Match(c, @"^(.+?\.(exe|com|bat|cmd|scr))(\s|$)", RegexOptions.IgnoreCase);
			if (m.Success)
			{
				exe = m.Groups[1].Value;
				rest = c.Substring(m.Groups[1].Length).Trim();
			}
			else
			{
				int space = c.IndexOf(' ');
				exe = space > 0 ? c.Substring(0, space) : c;
				rest = space > 0 ? c.Substring(space + 1).Trim() : "";
			}
		}
		if (System.IO.Path.GetFileName(exe).Equals("rundll32.exe", StringComparison.OrdinalIgnoreCase) && rest.Length > 0)
		{
			string arg = rest.Trim('"');
			int comma = arg.IndexOf(',');
			return (comma > 0 ? arg.Substring(0, comma) : arg).Trim().Trim('"');
		}
		return exe;
	}
}
