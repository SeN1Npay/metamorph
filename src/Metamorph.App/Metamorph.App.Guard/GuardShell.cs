using System;
using Metamorph.Core.Localization;
using Metamorph.Core.Services;
using Microsoft.Win32;

namespace Metamorph.App.Guard;

// Пункт «Проверить в Metamorph» в меню Проводника (HKCU, без прав администратора). Удаляется при удалении Metamorph.
internal static class GuardShell
{
	public const string Verb = "MetamorphGuardScan";

	public static readonly string[] Keys = { "Software\\Classes\\*\\shell\\" + Verb, "Software\\Classes\\Directory\\shell\\" + Verb };

	public static void Register()
	{
		try
		{
			string? exe = Environment.ProcessPath;
			if (string.IsNullOrEmpty(exe))
			{
				return;
			}
			foreach (string path in Keys)
			{
				using RegistryKey key = Registry.CurrentUser.CreateSubKey(path);
				key.SetValue("MUIVerb", Loc.T("Проверить в Metamorph"));
				key.SetValue("Icon", "\"" + exe + "\",0");
				using RegistryKey command = key.CreateSubKey("command");
				command.SetValue("", "\"" + exe + "\" --guard-scan \"%1\"");
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Защита: меню Проводника — " + ex.Message);
		}
	}
}
