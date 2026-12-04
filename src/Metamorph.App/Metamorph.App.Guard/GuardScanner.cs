using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Metamorph.Core.Localization;
using Metamorph.Core.Security;
using Metamorph.Core.Services;

namespace Metamorph.App.Guard;

internal sealed record GuardScanResult(List<GuardDetection> Detections, int Total, int Scanned, int Cached, int TooLarge, long ElapsedMs);

// Обход папок для проверки YARA: пропуск ссылок на другие папки (junction/symlink), облачных файлов OneDrive,
// исключений и файлов больше 100 МБ; кэш по размеру, времени изменения и версии правил; один запуск yara на весь список.
internal static class GuardScanner
{
	private static string CacheFile => Path.Combine(YaraEngine.Root, "scan-cache.json");

	// Одна проверка за раз: общий кэш, и правила не меняются посреди проверки.
	internal static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);

	public static async Task<GuardScanResult> ScanAsync(IEnumerable<string> targets, GuardSettings settings, IProgress<string> progress, CancellationToken token)
	{
		await Gate.WaitAsync(token);
		try
		{
			return await ScanCoreAsync(targets, settings, progress, token);
		}
		finally
		{
			Gate.Release();
		}
	}

	private static async Task<GuardScanResult> ScanCoreAsync(IEnumerable<string> targets, GuardSettings settings, IProgress<string> progress, CancellationToken token)
	{
		Stopwatch sw = Stopwatch.StartNew();
		string rulesKey = (settings.RulesVersion ?? "?") + "|" + (settings.YaraVersion ?? "?");
		List<string> exclusions = (settings.Exclusions ?? new List<string>()).ToList();
		ScanCache cache = await Task.Run(() => ScanCache.Load(CacheFile), token);
		List<string> toScan = new List<string>();
		Dictionary<string, (long Size, long Mtime)> stamps = new Dictionary<string, (long, long)>(StringComparer.OrdinalIgnoreCase);
		List<(string Path, CachedHit Hit)> hits = new List<(string, CachedHit)>();
		int total = 0;
		int cached = 0;
		int tooLarge = 0;
		await Task.Run(delegate
		{
			EnumerationOptions options = new EnumerationOptions
			{
				RecurseSubdirectories = true,
				IgnoreInaccessible = true,
				AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Offline,
				ReturnSpecialDirectories = false
			};
			foreach (string raw in targets.Where(t => !string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.OrdinalIgnoreCase))
			{
				token.ThrowIfCancellationRequested();
				string target = raw.TrimEnd('\\');
				if (File.Exists(target))
				{
					Consider(target);
				}
				else if (Directory.Exists(target) && target.Length > 3)
				{
					progress.Report(target);
					IEnumerable<string> files;
					try
					{
						files = Directory.EnumerateFiles(target, "*", options);
					}
					catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
					{
						continue;
					}
					foreach (string file in files)
					{
						Consider(file);
					}
				}
			}
		}, token);

		void Consider(string file)
		{
			token.ThrowIfCancellationRequested();
			FileInfo info;
			try
			{
				info = new FileInfo(file);
				if (!info.Exists || ScanFilter.IsCloudPlaceholder(info.Attributes) || (info.Attributes & FileAttributes.ReparsePoint) != 0)
				{
					return;
				}
			}
			catch (Exception)
			{
				return;
			}
			string full = info.FullName;
			if (GuardExclusions.IsExcluded(full, exclusions))
			{
				return;
			}
			total++;
			long size = info.Length;
			if (size == 0)
			{
				return;
			}
			if (size > GuardDefaults.MaxFileBytes)
			{
				if (ScanFilter.IsExecutable(full))
				{
					tooLarge++;
				}
				return;
			}
			long mtime = info.LastWriteTimeUtc.Ticks;
			if (cache.TryGet(full, size, mtime, rulesKey, out ScanCacheEntry? entry))
			{
				cached++;
				foreach (CachedHit h in entry!.Hits)
				{
					hits.Add((full, h));
				}
				return;
			}
			if (stamps.TryAdd(full, (size, mtime)))
			{
				toScan.Add(full);
			}
		}

		if (toScan.Count > 0)
		{
			progress.Report(Loc.F("Проверяю файлы: {0}", toScan.Count));
			Dictionary<string, List<CachedHit>> fresh = new Dictionary<string, List<CachedHit>>(StringComparer.OrdinalIgnoreCase);
			await YaraEngine.ScanListAsync(toScan, YaraEngine.CompiledRules, delegate(YaraHit hit)
			{
				lock (fresh)
				{
					if (!fresh.TryGetValue(hit.Path, out List<CachedHit>? list))
					{
						list = new List<CachedHit>();
						fresh[hit.Path] = list;
					}
					list.Add(new CachedHit(hit.Rule, hit.Score));
				}
			}, token);
			foreach (string file in toScan)
			{
				List<CachedHit> found = fresh.TryGetValue(file, out List<CachedHit>? f) ? f : new List<CachedHit>();
				(long size, long mtime) = stamps[file];
				cache.Put(file, size, mtime, rulesKey, found);
				foreach (CachedHit h in found)
				{
					hits.Add((file, h));
				}
			}
			await Task.Run(delegate
			{
				try
				{
					cache.Trim(300000);
					cache.Save(CacheFile);
				}
				catch (Exception ex)
				{
					Log.Warn("Защита: кэш не сохранён — " + ex.Message);
				}
			});
		}
		List<GuardDetection> detections = await Task.Run(() => BuildDetections(hits, settings), token);
		return new GuardScanResult(detections, total, toScan.Count, cached, tooLarge, sw.ElapsedMilliseconds);
	}

	public static List<GuardDetection> BuildDetections(IEnumerable<(string Path, CachedHit Hit)> hits, GuardSettings settings)
	{
		HashSet<string> pins = new HashSet<string>(GuardDefaults.Pins.Concat(settings.Pins ?? new List<string>()), StringComparer.Ordinal) { GuardDefaults.CanaryRule };
		HashSet<string> trusted = new HashSet<string>(settings.TrustedHashes ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
		Dictionary<string, (SignatureState State, string? Signer)> signatures = new Dictionary<string, (SignatureState, string?)>(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, string?> hashes = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
		List<GuardDetection> list = new List<GuardDetection>();
		foreach ((string path, CachedHit hit) in hits.GroupBy(x => x.Path + "|" + x.Hit.Rule, StringComparer.OrdinalIgnoreCase).Select(g => g.First()))
		{
			if (pins.Contains(hit.Rule) || GuardIgnore.IsIgnored(settings, hit.Rule, path) || !File.Exists(path))
			{
				continue;
			}
			if (trusted.Count > 0)
			{
				if (!hashes.TryGetValue(path, out string? sha))
				{
					sha = Sha256OfFile(path);
					hashes[path] = sha;
				}
				if (sha != null && trusted.Contains(sha))
				{
					continue;
				}
			}
			if (!signatures.TryGetValue(path, out var sig))
			{
				sig = AuthenticodeNative.Check(path);
				signatures[path] = sig;
			}
			bool isDll = string.Equals(Path.GetExtension(path), ".dll", StringComparison.OrdinalIgnoreCase);
			bool signedExeNearby = isDll && SignedExeNearby(path);
			GuardSeverity severity = GuardVerdict.Evaluate(new VerdictInput(hit.Rule, hit.Score, sig.State, isDll, signedExeNearby));
			list.Add(new GuardDetection(hit.Rule, path, severity, sig.Signer, hit.Score, DownloadSite(path)));
		}
		return list.OrderByDescending(d => d.Severity).ThenBy(d => d.Path, StringComparer.OrdinalIgnoreCase).ToList();
	}

	public static string? Sha256OfFile(string path)
	{
		try
		{
			using FileStream s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			return Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant();
		}
		catch (Exception)
		{
			return null;
		}
	}

	private static bool SignedExeNearby(string dllPath)
	{
		try
		{
			string? dir = Path.GetDirectoryName(dllPath);
			return dir != null && Directory.EnumerateFiles(dir, "*.exe").Take(10).Any(exe => AuthenticodeNative.Check(exe).State == SignatureState.Valid);
		}
		catch (Exception)
		{
			return false;
		}
	}

	public static string? DownloadSite(string path)
	{
		try
		{
			string ads = path + ":Zone.Identifier";
			return File.Exists(ads) ? ZoneIdentifier.Site(File.ReadAllLines(ads)) : null;
		}
		catch (Exception)
		{
			return null;
		}
	}

	// Подпись строки находки: путь, подпись, откуда скачан, оценка правила.
	public static string Describe(GuardDetection d)
	{
		List<string> parts = new List<string> { d.Path, d.Signer != null ? Loc.F("подписан: {0}", d.Signer) : Loc.T("без цифровой подписи") };
		if (!string.IsNullOrEmpty(d.Site))
		{
			parts.Add(Loc.F("скачан с {0}", d.Site));
		}
		if (d.Score.HasValue)
		{
			parts.Add(Loc.F("оценка правила: {0}", d.Score.Value));
		}
		return string.Join(" · ", parts);
	}
}
