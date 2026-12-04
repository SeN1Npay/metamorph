using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Metamorph.Core.Localization;
using Metamorph.Core.Security;
using Metamorph.Core.Services;

namespace Metamorph.App.Guard;

// Запуск yara64: сверка SHA-256 движка перед каждым запуском (файл держится открытым с запретом записи,
// чтобы его не подменили между проверкой и запуском), Job Object с лимитом памяти и низким приоритетом,
// список файлов в UTF-16 (yara читает --scan-list как UTF-16 — так работает кириллица).
internal static class YaraEngine
{
	public const string YaraTag = "v4.6.0";

	public const string ZipSha256 = "5e7124f173ed442458429ac0f79a4db2c024cc183c595737d477a7575d81e6dc";

	public const string Yara64Sha256 = "6b4897b945f408080645ec06e2d2540f067a57a68d5e5830781cdc1d88fc41e2";

	public const string Yarac64Sha256 = "1e9ff85a0d866501b86879f32032573afe8f49c2b6714df8678a89e9b4458178";

	public const ulong MemoryLimitBytes = 1024UL * 1024 * 1024;

	public static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Metamorph", "guard");

	public static string YaraExe => Path.Combine(Root, "yara", "yara64.exe");

	public static string YaracExe => Path.Combine(Root, "yara", "yarac64.exe");

	public static string RulesRoot => Path.Combine(Root, "rules");

	public static string CurrentDir => Path.Combine(RulesRoot, "current");

	public static string PreviousDir => Path.Combine(RulesRoot, "previous");

	public static string CompiledRules => Path.Combine(CurrentDir, "rules.yarc");

	private static string TmpDir => Path.Combine(Root, "tmp");

	public static bool Installed
	{
		get
		{
			EnsureLayout();
			return File.Exists(YaraExe) && File.Exists(CompiledRules);
		}
	}

	// Перенос правил из раскладки 1.7.2-черновика (guard\rules.yarc) в guard\rules\current.
	public static void EnsureLayout()
	{
		try
		{
			string legacy = Path.Combine(Root, "rules.yarc");
			if (File.Exists(CompiledRules) || !File.Exists(legacy))
			{
				return;
			}
			Directory.CreateDirectory(CurrentDir);
			File.Move(legacy, CompiledRules);
			foreach (string name in new string[] { "core.yar", "metamorph.yar" })
			{
				string source = Path.Combine(RulesRoot, name);
				if (File.Exists(source))
				{
					File.Move(source, Path.Combine(CurrentDir, name), overwrite: true);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Защита: перенос правил — " + ex.Message);
		}
	}

	public static int Threads()
	{
		int threads = Math.Clamp(Environment.ProcessorCount / 2, 1, 4);
		try
		{
			if (System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline)
			{
				threads = 1;
			}
		}
		catch (Exception)
		{
		}
		return threads;
	}

	// Открыть файл движка на чтение с запретом записи и сверить хэш. Поток держать открытым до конца запуска.
	public static FileStream OpenVerified(string path, string expectedSha256)
	{
		FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
		try
		{
			string actual = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
			if (!string.Equals(actual, expectedSha256, StringComparison.Ordinal))
			{
				throw new InvalidOperationException(Loc.F("Файл движка {0} не совпадает с проверенной версией — запуск отменён. Переустановите движок кнопкой «Обновить правила».", Path.GetFileName(path)));
			}
			return stream;
		}
		catch
		{
			stream.Dispose();
			throw;
		}
	}

	public static bool BinariesOk()
	{
		try
		{
			using (OpenVerified(YaraExe, Yara64Sha256))
			using (OpenVerified(YaracExe, Yarac64Sha256))
			{
				return true;
			}
		}
		catch (Exception)
		{
			return false;
		}
	}

	// Проверка списка файлов одним запуском. Повтор один раз, если yara завершилась с ошибкой (не по отмене).
	public static async Task ScanListAsync(IReadOnlyList<string> files, string rulesPath, Action<YaraHit> onHit, CancellationToken token)
	{
		if (files.Count == 0)
		{
			return;
		}
		Directory.CreateDirectory(TmpDir);
		string list = Path.Combine(TmpDir, "list-" + Guid.NewGuid().ToString("N") + ".txt");
		File.WriteAllText(list, string.Join("\n", files) + "\n", new UnicodeEncoding(bigEndian: false, byteOrderMark: false));
		try
		{
			using FileStream engineLock = OpenVerified(YaraExe, Yara64Sha256);
			int threads = Threads();
			for (int attempt = 0; attempt < 2; attempt++)
			{
				List<string> args = new List<string> { "-C", "-w", "-f", "-m", "-p", threads.ToString(System.Globalization.CultureInfo.InvariantCulture), "-z", GuardDefaults.MaxFileBytes.ToString(System.Globalization.CultureInfo.InvariantCulture), "--scan-list", rulesPath, list };
				(int code, string error) = await RunAsync(YaraExe, args, delegate(string line)
				{
					YaraHit? hit = YaraHitParser.Parse(line);
					if (hit != null)
					{
						onHit(hit);
					}
				}, token);
				if (code == 0)
				{
					return;
				}
				Log.Warn("Защита: yara завершилась с кодом " + code + (attempt == 0 ? ", повторяю" : "") + " — " + error.Trim());
			}
			throw new InvalidOperationException(Loc.T("Движок YARA дважды завершился с ошибкой. Подробности в журнале Metamorph."));
		}
		finally
		{
			try
			{
				File.Delete(list);
			}
			catch (Exception)
			{
			}
		}
	}

	public static async Task<(int Code, string Error)> CompileAsync(IReadOnlyList<string> sources, string output, CancellationToken token)
	{
		using FileStream compilerLock = OpenVerified(YaracExe, Yarac64Sha256);
		List<string> args = new List<string> { "-w" };
		args.AddRange(sources);
		args.Add(output);
		return await RunAsync(YaracExe, args, null, token);
	}

	private static async Task<(int Code, string Error)> RunAsync(string exe, IReadOnlyList<string> args, Action<string>? onLine, CancellationToken token)
	{
		ProcessStartInfo psi = new ProcessStartInfo(exe)
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			StandardOutputEncoding = Encoding.UTF8,
			StandardErrorEncoding = Encoding.UTF8
		};
		foreach (string a in args)
		{
			psi.ArgumentList.Add(a);
		}
		using JobObject job = new JobObject(MemoryLimitBytes);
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
		if (!job.Assign(p))
		{
			try
			{
				p.PriorityClass = ProcessPriorityClass.BelowNormal;
			}
			catch (Exception)
			{
			}
		}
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
