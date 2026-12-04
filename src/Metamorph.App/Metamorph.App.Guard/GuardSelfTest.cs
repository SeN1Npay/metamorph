using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Metamorph.Core.Security;

namespace Metamorph.App.Guard;

// Metamorph.exe --guard-selftest <папка...>: проверка движка без интерфейса (для разработки и поддержки).
// Дважды проверяет папки (второй раз — из кэша) и пишет отчёт в %TEMP%\metamorph-guard-selftest.txt.
internal static class GuardSelfTest
{
	public static int Run(string[] args)
	{
		string report = Path.Combine(Path.GetTempPath(), "metamorph-guard-selftest.txt");
		StringBuilder sb = new StringBuilder();
		try
		{
			List<string> targets = args.SkipWhile(a => a != "--guard-selftest").Skip(1).Where(a => !a.StartsWith("--", StringComparison.Ordinal)).ToList();
			GuardSettings settings = GuardSettingsStore.Load();
			sb.AppendLine("installed=" + YaraEngine.Installed + " binaries=" + YaraEngine.BinariesOk() + " threads=" + YaraEngine.Threads());
			if (args.Contains("--update"))
			{
				string m = Task.Run(() => GuardRulesUpdater.InstallOrUpdateAsync(settings, new Progress<string>(), CancellationToken.None)).GetAwaiter().GetResult();
				GuardSettingsStore.Save(settings);
				sb.AppendLine("update: " + m + " rules=" + settings.RulesVersion + " canRollback=" + GuardRulesUpdater.CanRollback);
			}
			if (args.Contains("--rollback"))
			{
				sb.AppendLine("rollback: " + GuardRulesUpdater.Rollback(settings));
				GuardSettingsStore.Save(settings);
			}
			if (args.Contains("--quarantine"))
			{
				string file = targets.First(File.Exists);
				string before = GuardScanner.Sha256OfFile(file) ?? "";
				GuardSettings temp = new GuardSettings();
				GuardQuarantine.Add(temp, file, "SELFTEST");
				QuarantineEntry entry = temp.Quarantine[0];
				string stored = Path.Combine(YaraEngine.Root, "quarantine", entry.StoredName);
				bool plainInside = File.ReadAllText(stored, Encoding.ASCII).Contains("EICAR-STANDARD");
				sb.AppendLine($"quarantine: originalGone={!File.Exists(file)} stored={File.Exists(stored)} encrypted={entry.Encrypted} plainTextInside={plainInside} firm={GuardService.RestoreQuestion(entry).Contains("кряков")}");
				string back = GuardQuarantine.Restore(temp, entry);
				string after = GuardScanner.Sha256OfFile(back) ?? "";
				sb.AppendLine($"restore: path={back} sameHash={string.Equals(before, after, StringComparison.OrdinalIgnoreCase)} storedGone={!File.Exists(stored)} entries={temp.Quarantine.Count}");
				return 0;
			}
			for (int pass = 1; pass <= 2; pass++)
			{
				GuardScanResult r = Task.Run(() => GuardScanner.ScanAsync(targets, settings, new Progress<string>(), CancellationToken.None)).GetAwaiter().GetResult();
				sb.AppendLine($"pass{pass}: total={r.Total} scanned={r.Scanned} cached={r.Cached} tooLarge={r.TooLarge} ms={r.ElapsedMs} detections={r.Detections.Count}");
				foreach (GuardDetection d in r.Detections.Take(20))
				{
					sb.AppendLine($"  {d.Severity} {d.Rule} score={d.Score} signer={d.Signer} site={d.Site} {d.Path}");
				}
			}
			sb.AppendLine("OK");
			return 0;
		}
		catch (Exception ex)
		{
			sb.AppendLine("ERROR " + ex);
			return 1;
		}
		finally
		{
			File.WriteAllText(report, sb.ToString(), new UTF8Encoding(false));
		}
	}
}
