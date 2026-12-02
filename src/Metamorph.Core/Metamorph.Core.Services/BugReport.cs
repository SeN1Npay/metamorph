using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Metamorph.Core.Services;

/// <summary>Ссылка «Сообщить об ошибке»: новый issue на GitHub с версией, Windows и хвостом журнала. Ничего не отправляется само.</summary>
public static class BugReport
{
	public const string NewIssueUrl = "https://github.com/" + UpdateService.DefaultRepository + "/issues/new";

	public const int MaxUrlLength = 7000;

	public static string BuildIssueUrl(string version, string edition, string os, string logTail)
	{
		List<string> lines = logTail.Replace("\r\n", "\n").Split('\n').ToList();
		while (true)
		{
			string body = "### Что случилось\n\n\n### Как повторить\n1. \n\n### Что ожидалось\n\n\n### Окружение\n- Metamorph " + version + " (" + edition + ")\n- " + os + "\n\n### Последние строки журнала\n```\n" + string.Join("\n", lines) + "\n```\n";
			string url = NewIssueUrl + "?labels=bug&title=" + Uri.EscapeDataString("Ошибка: ") + "&body=" + Uri.EscapeDataString(body);
			if (url.Length <= MaxUrlLength || lines.Count == 0)
			{
				return url;
			}
			lines.RemoveAt(0);
		}
	}

	/// <summary>Последние строки журнала (не длиннее 300 символов), путь профиля заменён на %USERPROFILE%.</summary>
	public static string LogTail(string? path, int count)
	{
		if (string.IsNullOrEmpty(path) || !File.Exists(path))
		{
			return "";
		}
		try
		{
			using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
			string[] all = reader.ReadToEnd().Replace("\r\n", "\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
			return Mask(string.Join("\n", all.Skip(Math.Max(0, all.Length - count)).Select((string l) => (l.Length > 300) ? (l.Substring(0, 300) + "…") : l)));
		}
		catch (Exception ex)
		{
			return "(журнал не прочитан: " + ex.Message + ")";
		}
	}

	public static string Mask(string text)
	{
		string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		if (!string.IsNullOrEmpty(profile))
		{
			text = text.Replace(profile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
		}
		return text;
	}
}
