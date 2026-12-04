using System;
using System.IO;
using System.Security.Cryptography;
using Metamorph.Core.Localization;
using Metamorph.Core.Security;

namespace Metamorph.App.Guard;

// Карантин: файл шифруется AES-256 (ключ защищён DPAPI пользователя) и хранится без расширения —
// случайно запустить его нельзя. Восстановление — со сверкой SHA-256 и никогда не в системные папки.
internal static class GuardQuarantine
{
	private static string Dir => Path.Combine(YaraEngine.Root, "quarantine");

	public static void Add(GuardSettings settings, string path, string rule)
	{
		FileInfo info = new FileInfo(path);
		if (!info.Exists)
		{
			throw new FileNotFoundException(Loc.T("Файл уже удалён или перемещён."), path);
		}
		Directory.CreateDirectory(Dir);
		string full = info.FullName;
		string sha = GuardScanner.Sha256OfFile(full) ?? throw new IOException(Loc.T("Файл не читается — возможно, он сейчас запущен."));
		byte[] key = RandomNumberGenerator.GetBytes(32);
		byte[] iv = RandomNumberGenerator.GetBytes(16);
		string id = Guid.NewGuid().ToString("N");
		string stored = Path.Combine(Dir, id + ".mmq");
		string tmp = stored + ".tmp";
		using (Aes aes = Aes.Create())
		{
			aes.Key = key;
			aes.IV = iv;
			using FileStream source = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read);
			using FileStream target = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write);
			using CryptoStream crypto = new CryptoStream(target, aes.CreateEncryptor(), CryptoStreamMode.Write);
			source.CopyTo(crypto);
		}
		File.Move(tmp, stored);
		try
		{
			File.SetAttributes(full, FileAttributes.Normal);
			File.Delete(full);
		}
		catch
		{
			File.Delete(stored);
			throw;
		}
		settings.Quarantine.Add(new QuarantineEntry
		{
			Id = id,
			OriginalPath = full,
			StoredName = id + ".mmq",
			Rule = rule,
			SizeBytes = info.Length,
			DateUtc = DateTime.UtcNow.ToString("o"),
			Encrypted = true,
			ProtectedKey = Convert.ToBase64String(DpapiNative.Protect(key)),
			Iv = Convert.ToBase64String(iv),
			Sha256 = sha
		});
	}

	public static string Restore(GuardSettings settings, QuarantineEntry entry)
	{
		string[] system =
		{
			Environment.GetFolderPath(Environment.SpecialFolder.Windows),
			Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
			Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
		};
		string target = entry.OriginalPath;
		if (string.IsNullOrWhiteSpace(target) || QuarantinePolicy.IsForbiddenTarget(target, system))
		{
			throw new InvalidOperationException(Loc.T("Восстанавливать файлы в системные папки нельзя."));
		}
		if (File.Exists(target))
		{
			target = Path.Combine(Path.GetDirectoryName(target) ?? "", Path.GetFileNameWithoutExtension(target) + " (восстановлено)" + Path.GetExtension(target));
		}
		string? parent = Path.GetDirectoryName(target);
		if (!string.IsNullOrEmpty(parent))
		{
			Directory.CreateDirectory(parent);
		}
		string source = Path.Combine(Dir, Path.GetFileName(entry.StoredName));
		if (!entry.Encrypted)
		{
			File.Move(source, target);
		}
		else
		{
			byte[] key = DpapiNative.Unprotect(Convert.FromBase64String(entry.ProtectedKey ?? ""));
			string tmp = target + ".mmrestore";
			using (Aes aes = Aes.Create())
			{
				aes.Key = key;
				aes.IV = Convert.FromBase64String(entry.Iv ?? "");
				using FileStream input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
				using CryptoStream crypto = new CryptoStream(input, aes.CreateDecryptor(), CryptoStreamMode.Read);
				using FileStream output = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write);
				crypto.CopyTo(output);
			}
			string? sha = GuardScanner.Sha256OfFile(tmp);
			if (entry.Sha256 != null && !string.Equals(sha, entry.Sha256, StringComparison.OrdinalIgnoreCase))
			{
				File.Delete(tmp);
				throw new InvalidDataException(Loc.T("Файл в карантине повреждён: контрольная сумма не совпала. Восстановление отменено."));
			}
			File.Move(tmp, target);
			File.Delete(source);
		}
		settings.Quarantine.RemoveAll(q => q.Id == entry.Id);
		return target;
	}

	public static void Delete(GuardSettings settings, QuarantineEntry entry)
	{
		string source = Path.Combine(Dir, Path.GetFileName(entry.StoredName));
		if (File.Exists(source))
		{
			File.Delete(source);
		}
		settings.Quarantine.RemoveAll(q => q.Id == entry.Id);
	}
}
