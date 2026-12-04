using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Metamorph.Core.Security;

public static class GuardDefaults
{
	// Правила, которые на ПК автора срабатывали на заведомо чистые файлы (libcrypto, подписанный установщик Epic Games).
	public static readonly string[] Pins = { "MALPEDIA_Win_Cactus_Auto", "COD3NYM_SUSP_NET_Shellcode_Loader_Indicators_Jan24" };

	public const string CanaryRule = "METAMORPH_Canary_Selftest";

	public const string CanaryMarker = "METAMORPH-CANARY-3f9c2a7e-SELFTEST";

	public const long MaxFileBytes = 100L * 1024 * 1024;
}

// Строка yara64 с -m: «ПРАВИЛО [ключ="значение",score=80] путь».
public sealed record YaraHit(string Rule, IReadOnlyDictionary<string, string> Meta, string Path)
{
	public int? Score => Meta.TryGetValue("score", out string? s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : null;

	public string? Author => Meta.TryGetValue("author", out string? a) ? a : null;
}

public static class YaraHitParser
{
	private static readonly Regex RuleName = new Regex("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);

	public static YaraHit? Parse(string? line)
	{
		if (string.IsNullOrWhiteSpace(line))
		{
			return null;
		}
		string text = line.Trim();
		int space = text.IndexOf(' ');
		if (space <= 0)
		{
			return null;
		}
		string rule = text.Substring(0, space);
		if (!RuleName.IsMatch(rule) || rule == "error" || rule == "warning")
		{
			return null;
		}
		Dictionary<string, string> meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		int i = space + 1;
		if (i < text.Length && text[i] == '[')
		{
			i++;
			while (i < text.Length && text[i] != ']')
			{
				int eq = text.IndexOf('=', i);
				if (eq < 0)
				{
					return null;
				}
				string key = text.Substring(i, eq - i).Trim(' ', ',');
				i = eq + 1;
				string value;
				if (i < text.Length && text[i] == '"')
				{
					StringBuilder sb = new StringBuilder();
					i++;
					while (i < text.Length && text[i] != '"')
					{
						if (text[i] == '\\' && i + 1 < text.Length)
						{
							i++;
							sb.Append(text[i] == 'n' ? '\n' : (text[i] == 't' ? '\t' : text[i]));
						}
						else
						{
							sb.Append(text[i]);
						}
						i++;
					}
					i++;
					value = sb.ToString();
				}
				else
				{
					int end = i;
					while (end < text.Length && text[end] != ',' && text[end] != ']')
					{
						end++;
					}
					value = text.Substring(i, end - i);
					i = end;
				}
				if (key.Length > 0)
				{
					meta[key] = value;
				}
				if (i < text.Length && text[i] == ',')
				{
					i++;
				}
			}
			if (i >= text.Length)
			{
				return null;
			}
			i++;
		}
		string path = i < text.Length ? text.Substring(i).Trim() : "";
		return path.Length == 0 ? null : new YaraHit(rule, meta, path);
	}
}

public enum SignatureState
{
	None,
	Valid,
	Invalid
}

public sealed record VerdictInput(string Rule, int? Score, SignatureState Signature, bool IsDll, bool SignedExeNearby);

// Вердикт по итоговому проекту: «Опасно» — только свои правила или score ≥ 80 без действительной подписи;
// шумные классы правил не выше «Подозрительно»; подпись понижает, недействительная подпись повышает.
public static class GuardVerdict
{
	public const string OwnPrefix = "METAMORPH_";

	public static bool IsCapped(string rule)
	{
		string r = rule.ToUpperInvariant();
		return r.Contains("SUSP") || r.Contains("HKTL") || r.Contains("HACKTOOL") || r.Contains("PUA") || r.EndsWith("_AUTO", StringComparison.Ordinal) || r.Contains("_AUTO_");
	}

	public static GuardSeverity Evaluate(VerdictInput v)
	{
		if (v.Rule == YaraRules.EicarRule)
		{
			return GuardSeverity.Info;
		}
		bool own = v.Rule.StartsWith(OwnPrefix, StringComparison.Ordinal);
		bool capped = !own && IsCapped(v.Rule);
		GuardSeverity s = own ? GuardSeverity.Danger : (capped ? GuardSeverity.Warning : (v.Score >= 80 ? GuardSeverity.Danger : GuardSeverity.Warning));
		if (v.Signature == SignatureState.Valid)
		{
			s = YaraRules.Downgrade(s);
		}
		else if (v.Signature == SignatureState.Invalid)
		{
			if (s == GuardSeverity.Info)
			{
				s = GuardSeverity.Warning;
			}
			else if (s == GuardSeverity.Warning && !capped)
			{
				s = GuardSeverity.Danger;
			}
		}
		if (v.IsDll && v.SignedExeNearby && s == GuardSeverity.Danger)
		{
			s = GuardSeverity.Warning;
		}
		return s;
	}
}

public sealed record CachedHit(string Rule, int? Score);

public sealed class ScanCacheEntry
{
	public long Size { get; set; }

	public long Mtime { get; set; }

	public string Rules { get; set; } = "";

	public long Seen { get; set; }

	public List<CachedHit> Hits { get; set; } = new List<CachedHit>();
}

// Кэш проверок: файл с тем же размером, временем изменения и версией правил повторно не проверяется.
public sealed class ScanCache
{
	public Dictionary<string, ScanCacheEntry> Entries { get; set; } = new Dictionary<string, ScanCacheEntry>(StringComparer.OrdinalIgnoreCase);

	public bool TryGet(string path, long size, long mtime, string rules, out ScanCacheEntry? entry)
	{
		if (Entries.TryGetValue(path, out ScanCacheEntry? e) && e.Size == size && e.Mtime == mtime && e.Rules == rules)
		{
			e.Seen = DateTime.UtcNow.Ticks;
			entry = e;
			return true;
		}
		entry = null;
		return false;
	}

	public void Put(string path, long size, long mtime, string rules, IEnumerable<CachedHit> hits)
	{
		Entries[path] = new ScanCacheEntry { Size = size, Mtime = mtime, Rules = rules, Seen = DateTime.UtcNow.Ticks, Hits = hits.ToList() };
	}

	public void Trim(int max)
	{
		if (Entries.Count <= max)
		{
			return;
		}
		foreach (string key in Entries.OrderBy(p => p.Value.Seen).Take(Entries.Count - max).Select(p => p.Key).ToList())
		{
			Entries.Remove(key);
		}
	}

	public static ScanCache Load(string file)
	{
		try
		{
			if (File.Exists(file))
			{
				ScanCache? c = JsonSerializer.Deserialize<ScanCache>(File.ReadAllText(file));
				if (c?.Entries != null)
				{
					return new ScanCache { Entries = new Dictionary<string, ScanCacheEntry>(c.Entries, StringComparer.OrdinalIgnoreCase) };
				}
			}
		}
		catch (Exception)
		{
		}
		return new ScanCache();
	}

	public void Save(string file)
	{
		string tmp = file + ".tmp";
		File.WriteAllText(tmp, JsonSerializer.Serialize(this));
		File.Move(tmp, file, overwrite: true);
	}
}

public static class ScanFilter
{
	private const FileAttributes CloudMask = (FileAttributes)(0x1000 | 0x40000 | 0x400000);

	// Облачные файлы OneDrive (не скачаны): чтение заставило бы их скачать.
	public static bool IsCloudPlaceholder(FileAttributes attributes)
	{
		return (attributes & CloudMask) != 0;
	}

	public static bool IsExecutable(string path)
	{
		string ext = Path.GetExtension(path).ToLowerInvariant();
		return ext == ".exe" || ext == ".dll" || ext == ".scr" || ext == ".msi" || ext == ".com";
	}
}

public static class GuardExclusions
{
	public static bool IsUnder(string path, string root)
	{
		if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(root))
		{
			return false;
		}
		string r = root.Replace('/', '\\').TrimEnd('\\') + "\\";
		return path.Replace('/', '\\').StartsWith(r, StringComparison.OrdinalIgnoreCase);
	}

	public static bool IsExcluded(string path, IEnumerable<string> folders)
	{
		return (folders ?? Array.Empty<string>()).Any(f => IsUnder(path, f));
	}

	// Нельзя исключить корень диска, весь профиль или папку выше профиля, папку Windows.
	public static string? Validate(string folder, string profile, string windows)
	{
		string f = (folder ?? "").Replace('/', '\\').TrimEnd('\\');
		if (f.Length <= 3)
		{
			return "Нельзя исключить весь диск.";
		}
		string p = profile.TrimEnd('\\');
		if (string.Equals(f, p, StringComparison.OrdinalIgnoreCase) || IsUnder(p, f))
		{
			return "Нельзя исключить весь профиль пользователя.";
		}
		if (string.Equals(f, windows.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) || IsUnder(f, windows))
		{
			return "Нельзя исключить папку Windows.";
		}
		return null;
	}
}

public static class QuarantinePolicy
{
	private static readonly Regex Risky = new Regex("crack|cheat|keygen|activat|patch|loader|inject|kms", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	// Восстановление в «Автозагрузку» и файлов с именами как у кряков/читов — только после твёрдого вопроса.
	public static bool NeedsFirmConfirmation(string path, IEnumerable<string> startupDirs)
	{
		return startupDirs.Any(d => GuardExclusions.IsUnder(path, d)) || Risky.IsMatch(Path.GetFileName(path ?? ""));
	}

	public static bool IsForbiddenTarget(string path, IEnumerable<string> systemDirs)
	{
		return systemDirs.Any(d => GuardExclusions.IsUnder(path, d));
	}
}

public static class RulesValidation
{
	public const int MaxBytes = 64 * 1024 * 1024;

	public const int MaxRules = 30000;

	private static readonly Regex Include = new Regex(@"^\s*include\s+""", RegexOptions.Multiline | RegexOptions.CultureInvariant);

	public static string? Check(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return "Пустой файл правил.";
		}
		if (text.Length > MaxBytes)
		{
			return "Файл правил слишком большой.";
		}
		if (Include.IsMatch(text))
		{
			return "Правила с include не принимаются.";
		}
		int n = YaraRules.CountRules(text);
		if (n == 0)
		{
			return "В файле нет правил.";
		}
		return n > MaxRules ? "Слишком много правил." : null;
	}
}

// Zone.Identifier: откуда скачан файл (сайт).
public static class ZoneIdentifier
{
	public static string? Site(IEnumerable<string> lines)
	{
		string? host = null;
		string? referrer = null;
		foreach (string raw in lines ?? Array.Empty<string>())
		{
			string line = (raw ?? "").Trim();
			if (line.StartsWith("HostUrl=", StringComparison.OrdinalIgnoreCase))
			{
				host = line.Substring(8);
			}
			else if (line.StartsWith("ReferrerUrl=", StringComparison.OrdinalIgnoreCase))
			{
				referrer = line.Substring(12);
			}
		}
		foreach (string? url in new string?[] { referrer, host })
		{
			if (!string.IsNullOrWhiteSpace(url) && Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
			{
				return uri.Host;
			}
		}
		return null;
	}
}
