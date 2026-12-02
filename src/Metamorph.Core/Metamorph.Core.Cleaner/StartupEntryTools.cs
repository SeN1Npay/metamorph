using System;

namespace Metamorph.Core.Cleaner;

// Чистая логика разбора команд автозагрузки — без доступа к реестру/файловой системе.
public static class StartupEntryTools
{
	// Имя значения в HKCU\...\Run, под которым Metamorph регистрирует сам себя
	// (см. AutostartService.ValueName) — такую запись не показываем в списке MetaCleaner,
	// ей управляет отдельный переключатель "Запускать с Windows".
	public const string MetamorphValueName = "Metamorph";

	public static bool IsMetamorphEntry(string name, string command)
	{
		if (string.Equals(name, MetamorphValueName, StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		return command.Contains("Metamorph.exe", StringComparison.OrdinalIgnoreCase);
	}

	// Из "\"C:\\Program Files\\App\\app.exe\" --flag --other" достаёт читаемое имя программы:
	// берёт имя файла без расширения, если команда начинается с пути к exe/внутри кавычек;
	// иначе возвращает исходную строку команды как есть (обрезанную для показа).
	public static string DisplayName(string command)
	{
		string trimmed = (command ?? "").Trim();
		if (trimmed.Length == 0)
		{
			return "(пусто)";
		}
		string path = trimmed;
		if (path.StartsWith("\""))
		{
			int end = path.IndexOf('"', 1);
			path = end > 0 ? path.Substring(1, end - 1) : path.Trim('"');
		}
		else
		{
			int space = path.IndexOf(" -");
			if (space < 0)
			{
				space = path.IndexOf(" /");
			}
			if (space > 0)
			{
				path = path.Substring(0, space);
			}
		}
		try
		{
			string fileName = System.IO.Path.GetFileNameWithoutExtension(path);
			return string.IsNullOrWhiteSpace(fileName) ? trimmed : fileName;
		}
		catch (ArgumentException)
		{
			return trimmed;
		}
	}
}
