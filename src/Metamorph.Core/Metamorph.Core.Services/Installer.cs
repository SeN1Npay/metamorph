using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Metamorph.Core.Native;
using Microsoft.Win32;

namespace Metamorph.Core.Services;

public static class Installer
{
	public const string AppKey = "Metamorph";

	public const string ProgId = "Metamorph.Theme";

	public static string InstallDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Metamorph");

	public static string InstalledExe => Path.Combine(InstallDir, "Metamorph.exe");

	public static string StartMenuShortcut => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Metamorph.lnk");

	// Ярлыки необязательных модулей (см. AppExtensions) — в меню «Пуск» рядом с основным.
	public static string ExtensionShortcutPath(ExtensionShortcut shortcut) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Path.GetFileName(shortcut.FileName));

	public static string UninstallKey => "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\Metamorph";

	public static bool IsInstalled
	{
		get
		{
			if (Reg.Get(UninstallKey, "InstallLocation") is string path)
			{
				return Directory.Exists(path);
			}
			return false;
		}
	}

	public static bool IsRunningFromInstallDir => string.Equals(Path.GetFullPath(AppContext.BaseDirectory).TrimEnd('\\'), Path.GetFullPath(InstallDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

	public static string Install(string version)
	{
		string baseDirectory = AppContext.BaseDirectory;
		Directory.CreateDirectory(InstallDir);
		if (!IsRunningFromInstallDir)
		{
			EnsureSafeSource(baseDirectory, InstallDir);
			CopyDirectory(baseDirectory, InstallDir);
		}
		string installedExe = InstalledExe;
		CreateShortcut(StartMenuShortcut, installedExe, "", "Metamorph — райсинг Windows 10");
		foreach (ExtensionShortcut shortcut in AppExtensions.Shortcuts)
		{
			try
			{
				CreateShortcut(ExtensionShortcutPath(shortcut), installedExe, shortcut.Arguments, shortcut.Description);
			}
			catch (Exception ex)
			{
				Log.Warn("Ярлык " + shortcut.FileName + ": " + ex.Message);
			}
		}
		Register(installedExe, version);
		Log.Info("Установлено в " + InstallDir);
		return installedExe;
	}

	public static void Register(string exe, string version)
	{
		string uninstallKey = UninstallKey;
		Reg.SetString(uninstallKey, "DisplayName", "Metamorph");
		Reg.SetString(uninstallKey, "DisplayVersion", version);
		Reg.SetString(uninstallKey, "Publisher", "Metamorph");
		Reg.SetString(uninstallKey, "DisplayIcon", exe);
		Reg.SetString(uninstallKey, "InstallLocation", Path.GetDirectoryName(exe));
		Reg.SetString(uninstallKey, "UninstallString", "\"" + exe + "\" --uninstall");
		Reg.SetString(uninstallKey, "QuietUninstallString", "\"" + exe + "\" --uninstall --quiet");
		Reg.SetString(uninstallKey, "URLInfoAbout", "https://github.com/");
		Reg.SetDword(uninstallKey, "NoModify", 1u);
		Reg.SetDword(uninstallKey, "NoRepair", 1u);
		Reg.SetDword(uninstallKey, "EstimatedSize", (uint)Math.Max(1L, DirectorySize(Path.GetDirectoryName(exe)) / 1024));
		RegisterFileType(exe);
	}

	public static void RegisterFileType(string exe)
	{
		Reg.SetString("Software\\Classes\\.mmtheme", "", "Metamorph.Theme");
		Reg.SetString("Software\\Classes\\Metamorph.Theme", "", "Metamorph theme");
		Reg.SetString("Software\\Classes\\Metamorph.Theme\\DefaultIcon", "", "\"" + exe + "\",0");
		Reg.SetString("Software\\Classes\\Metamorph.Theme\\shell\\open\\command", "", "\"" + exe + "\" --import \"%1\"");
		SHChangeNotify(134217728, 0u, IntPtr.Zero, IntPtr.Zero);
	}

	public static void Uninstall(bool removeUserData, string userDataDir)
	{
		// Пункт «Проверить в Metamorph» в меню Проводника (вкладка «Защита»).
		foreach (string key in new string[] { "Software\\Classes\\*\\shell\\MetamorphGuardScan", "Software\\Classes\\Directory\\shell\\MetamorphGuardScan" })
		{
			try
			{
				Registry.CurrentUser.DeleteSubKeyTree(key, throwOnMissingSubKey: false);
			}
			catch (Exception ex)
			{
				Log.Warn("Удаление пункта меню Проводника: " + ex.Message);
			}
		}
		AutostartService.SetEnabled(enabled: false, "");
		TryDelete(StartMenuShortcut);
		foreach (ExtensionShortcut shortcut in AppExtensions.Shortcuts)
		{
			TryDelete(ExtensionShortcutPath(shortcut));
		}
		DeleteTree(UninstallKey);
		DeleteTree("Software\\Classes\\Metamorph.Theme");
		if (Reg.Get("Software\\Classes\\.mmtheme", "") as string == "Metamorph.Theme")
		{
			DeleteTree("Software\\Classes\\.mmtheme");
		}
		SHChangeNotify(134217728, 0u, IntPtr.Zero, IntPtr.Zero);
		List<string> list = new List<string>();
		if (Directory.Exists(InstallDir))
		{
			list.Add(InstallDir);
		}
		if (removeUserData && Directory.Exists(userDataDir))
		{
			list.Add(userDataDir);
		}
		list = list.Where(IsSafeToRemove).ToList();
		if (list.Count != 0)
		{
			Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand " + UpdateService.EncodeCommand(RemovalScript(list, Environment.ProcessId)))
			{
				CreateNoWindow = true,
				UseShellExecute = false,
				WorkingDirectory = Path.GetTempPath()
			})?.Dispose();
			Log.Info("Удаление запланировано");
		}
	}

	/// <summary>
	/// Скрипт удаления папок после выхода Metamorph. PowerShell с -LiteralPath вместо «rmdir» в cmd:
	/// пути с кириллицей и «%» не искажаются, и ждём именно завершения процесса, а не фиксированные 3 секунды.
	/// </summary>
	public static string RemovalScript(IEnumerable<string> dirs, int processId)
	{
		List<string> lines = new List<string>
		{
			"$ErrorActionPreference = 'SilentlyContinue'",
			$"Wait-Process -Id {processId} -Timeout 30"
		};
		lines.AddRange(dirs.Select((string d) => "Remove-Item -LiteralPath " + UpdateService.PsQuote(d) + " -Recurse -Force"));
		return string.Join("\n", lines);
	}

	/// <summary>Удаляем только папку «...\Metamorph», не корень диска и не папку профиля.</summary>
	public static bool IsSafeToRemove(string dir)
	{
		if (string.IsNullOrWhiteSpace(dir) || !Path.IsPathFullyQualified(dir))
		{
			Log.Warn("Удаление: путь отклонён — " + dir);
			return false;
		}
		string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir));
		string? root = Path.GetPathRoot(full);
		bool ok = !string.Equals(full, Path.TrimEndingDirectorySeparator(root ?? ""), StringComparison.OrdinalIgnoreCase)
			&& string.Equals(Path.GetFileName(full), "Metamorph", StringComparison.OrdinalIgnoreCase)
			&& !IsProtectedFolder(full);
		if (!ok)
		{
			Log.Warn("Удаление: путь отклонён — " + full);
		}
		return ok;
	}

	private static bool IsProtectedFolder(string full)
	{
		Environment.SpecialFolder[] folders = new Environment.SpecialFolder[]
		{
			Environment.SpecialFolder.UserProfile,
			Environment.SpecialFolder.Desktop,
			Environment.SpecialFolder.MyDocuments,
			Environment.SpecialFolder.ApplicationData,
			Environment.SpecialFolder.LocalApplicationData,
			Environment.SpecialFolder.ProgramFiles,
			Environment.SpecialFolder.Windows
		};
		foreach (Environment.SpecialFolder f in folders)
		{
			string path = Environment.GetFolderPath(f);
			if (path.Length > 0 && string.Equals(Path.TrimEndingDirectorySeparator(path), full, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		string downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
		return string.Equals(downloads, full, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Установка копирует папку, из которой запущен Metamorph. Разрешаем это, только если это папка самой программы,
	/// а не «Загрузки» или рабочий стол, куда exe положили вместе с чужими файлами.
	/// </summary>
	public static void EnsureSafeSource(string source, string target)
	{
		string src = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
		string dst = Path.TrimEndingDirectorySeparator(Path.GetFullPath(target));
		if (dst.StartsWith(src + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidOperationException("Папка установки находится внутри папки, из которой запущен Metamorph.");
		}
		string? root = Path.GetPathRoot(src);
		if (IsProtectedFolder(src) || string.Equals(src, Path.TrimEndingDirectorySeparator(root ?? ""), StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidOperationException("Metamorph запущен из общей папки (" + src + "). Распакуйте программу в отдельную папку и запустите установку оттуда.");
		}
		if (!File.Exists(Path.Combine(src, "Metamorph.dll")) || !File.Exists(Path.Combine(src, "Metamorph.deps.json")))
		{
			throw new InvalidOperationException("В папке " + src + " нет файлов Metamorph — установка отменена.");
		}
	}

	public static void CreateShortcut(string lnkPath, string target, string arguments, string description)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(lnkPath));
		object obj = null;
		try
		{
			obj = new ShellNative.ShellLinkCoClass();
			ShellNative.IShellLinkW obj2 = (ShellNative.IShellLinkW)obj;
			obj2.SetPath(target);
			obj2.SetArguments(arguments);
			obj2.SetDescription(description);
			obj2.SetWorkingDirectory(Path.GetDirectoryName(target));
			obj2.SetIconLocation(target, 0);
			((ShellNative.IPersistFile)obj).Save(lnkPath, remember: true);
		}
		finally
		{
			if (obj != null && Marshal.IsComObject(obj))
			{
				Marshal.ReleaseComObject(obj);
			}
		}
	}

	public static void CopyDirectory(string source, string target)
	{
		foreach (string item in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
		{
			Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, item)));
		}
		foreach (string item2 in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
		{
			string text = Path.Combine(target, Path.GetRelativePath(source, item2));
			Directory.CreateDirectory(Path.GetDirectoryName(text));
			File.Copy(item2, text, overwrite: true);
		}
	}

	private static long DirectorySize(string dir)
	{
		try
		{
			return Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Sum((string f) => new FileInfo(f).Length);
		}
		catch
		{
			return 0L;
		}
	}

	private static void DeleteTree(string key)
	{
		try
		{
			Registry.CurrentUser.DeleteSubKeyTree(key, throwOnMissingSubKey: false);
		}
		catch (Exception ex)
		{
			Log.Warn("Реестр " + key + ": " + ex.Message);
		}
	}

	private static void TryDelete(string file)
	{
		try
		{
			if (File.Exists(file))
			{
				File.Delete(file);
			}
		}
		catch (Exception ex)
		{
			Log.Warn(file + ": " + ex.Message);
		}
	}

	[DllImport("shell32.dll")]
	private static extern void SHChangeNotify(int eventId, uint flags, nint item1, nint item2);
}
