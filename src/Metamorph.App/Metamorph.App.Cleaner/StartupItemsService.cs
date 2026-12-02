using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Metamorph.Core.Cleaner;
using Metamorph.Core.Services;

namespace Metamorph.App.Cleaner;

// Список и управление автозагрузкой других программ (не Metamorph — тот управляется
// отдельным переключателем "Запускать с Windows" в основных настройках).
// Работает только с HKCU\...\Run и папкой автозагрузки текущего пользователя — обе не требуют
// прав администратора. HKLM/системная автозагрузка сознательно не трогаются.
internal static class StartupItemsService
{
	private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

	private static string DisabledFolder(AppPaths paths)
	{
		string dir = Path.Combine(paths.Root, "startup-disabled");
		Directory.CreateDirectory(dir);
		return dir;
	}

	public static List<StartupEntry> List(AppPaths paths, CleanerSettings settings)
	{
		List<StartupEntry> result = new List<StartupEntry>();
		try
		{
			foreach (string name in Reg.ValueNames(RunKey))
			{
				if (Reg.Get(RunKey, name) is string command)
				{
					if (StartupEntryTools.IsMetamorphEntry(name, command))
					{
						continue;
					}
					result.Add(new StartupEntry
					{
						Name = name,
						Command = command,
						Source = StartupSource.HkcuRun,
						Enabled = true,
						DisplayName = StartupEntryTools.DisplayName(command)
					});
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("MetaCleaner: автозагрузка (реестр) — " + ex.Message);
		}
		try
		{
			string folder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
			foreach (string file in SafeFiles(folder))
			{
				result.Add(new StartupEntry
				{
					Name = Path.GetFileName(file),
					Command = file,
					Source = StartupSource.StartupFolder,
					Enabled = true,
					DisplayName = StartupEntryTools.DisplayName(file)
				});
			}
		}
		catch (Exception ex)
		{
			Log.Warn("MetaCleaner: автозагрузка (папка) — " + ex.Message);
		}
		// Отключённые через MetaCleaner записи показываем тоже, но с Enabled = false,
		// чтобы их можно было включить обратно.
		foreach (DisabledStartupBackup backup in settings.DisabledStartup)
		{
			result.Add(new StartupEntry
			{
				Name = backup.Name,
				Command = backup.Command,
				Source = backup.Source,
				Enabled = false,
				DisplayName = StartupEntryTools.DisplayName(backup.Command)
			});
		}
		return result.OrderBy(e => e.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
	}

	public static void SetEnabled(AppPaths paths, CleanerSettings settings, StartupEntry entry, bool enabled)
	{
		if (enabled)
		{
			Enable(paths, settings, entry);
		}
		else
		{
			Disable(paths, settings, entry);
		}
	}

	private static void Disable(AppPaths paths, CleanerSettings settings, StartupEntry entry)
	{
		try
		{
			if (entry.Source == StartupSource.HkcuRun)
			{
				Reg.Delete(RunKey, entry.Name);
			}
			else
			{
				string target = Path.Combine(DisabledFolder(paths), entry.Name);
				if (File.Exists(entry.Command) && !File.Exists(target))
				{
					File.Move(entry.Command, target);
				}
			}
			settings.DisabledStartup.RemoveAll(b => b.Name == entry.Name && b.Source == entry.Source);
			settings.DisabledStartup.Add(new DisabledStartupBackup { Name = entry.Name, Command = entry.Command, Source = entry.Source });
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			Log.Warn("MetaCleaner: отключение автозагрузки " + entry.Name + " — " + ex.Message);
		}
	}

	private static void Enable(AppPaths paths, CleanerSettings settings, StartupEntry entry)
	{
		try
		{
			if (entry.Source == StartupSource.HkcuRun)
			{
				Reg.SetString(RunKey, entry.Name, entry.Command);
			}
			else
			{
				string disabled = Path.Combine(DisabledFolder(paths), entry.Name);
				if (File.Exists(disabled) && !File.Exists(entry.Command))
				{
					File.Move(disabled, entry.Command);
				}
			}
			settings.DisabledStartup.RemoveAll(b => b.Name == entry.Name && b.Source == entry.Source);
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			Log.Warn("MetaCleaner: включение автозагрузки " + entry.Name + " — " + ex.Message);
		}
	}

	private static IEnumerable<string> SafeFiles(string folder)
	{
		try
		{
			return Directory.Exists(folder) ? Directory.EnumerateFiles(folder).ToList() : Enumerable.Empty<string>();
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			return Enumerable.Empty<string>();
		}
	}
}
