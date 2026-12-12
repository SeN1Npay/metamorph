using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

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
			return MaskSecrets(string.Join("\n", all.Skip(Math.Max(0, all.Length - count)).Select((string l) => (l.Length > 300) ? (l.Substring(0, 300) + "…") : l)));
		}
		catch (Exception ex)
		{
			return "(журнал не прочитан: " + ex.Message + ")";
		}
	}

	// ---------- «Сообщить о сбое» (2.0, E5) ----------

	public const string CrashMarkerName = "last-crash.txt";

	private static readonly (Regex Pattern, string Replacement)[] SecretPatterns =
	{
		// Пути профиля любого пользователя: C:\Users\имя\… → %USERPROFILE%\…
		(new Regex(@"\b[A-Za-z]:[\\/](?:Users|Пользователи)[\\/][^\\/:*?""<>|\r\n]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "%USERPROFILE%"),
		(new Regex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.CultureInvariant), "<e-mail>"),
		(new Regex(@"(access_token|token|api[_-]?key|apikey|secret|password)=[^&\s""']+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "$1=***"),
		(new Regex(@"(""[A-Za-z_]*(?:[Tt]oken|[Ss]ecret|[Pp]assword|[Aa]pi[Kk]ey|[Pp]rotected)[A-Za-z_]*""\s*:\s*)""[^""]*""", RegexOptions.CultureInvariant), "$1\"***\""),
		(new Regex(@"\b(OAuth|Bearer)\s+[A-Za-z0-9_\-\.=]{12,}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "$1 ***"),
		// Токены Яндекса (y0_…, AQAAAA…), ботов Telegram (123456:AA…), ключи языковых моделей (sk-…).
		(new Regex(@"\by0_[A-Za-z0-9_\-]{16,}", RegexOptions.CultureInvariant), "***"),
		(new Regex(@"\bAQAAA[A-Za-z0-9_\-]{16,}", RegexOptions.CultureInvariant), "***"),
		(new Regex(@"\b\d{6,12}:[A-Za-z0-9_\-]{30,}\b", RegexOptions.CultureInvariant), "***"),
		(new Regex(@"\bsk-[A-Za-z0-9_\-]{16,}", RegexOptions.CultureInvariant), "***"),
		// Прочие длинные «случайные» строки (DPAPI, base64, ключи) — от 40 символов без пробелов и разделителей пути.
		(new Regex(@"[A-Za-z0-9+/=_\-]{40,}", RegexOptions.CultureInvariant), "***")
	};

	/// <summary>Маскирует путь профиля (любого пользователя), e-mail, токены и ключи. Применяется ко всему, что уходит в отчёт.</summary>
	public static string MaskSecrets(string? text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		string result = Mask(text);
		foreach ((Regex pattern, string replacement) in SecretPatterns)
		{
			result = pattern.Replace(result, replacement);
		}
		return result;
	}

	/// <summary>Записать краткую сводку о падении (тип, сообщение, начало стека) — её покажут при следующем запуске.</summary>
	public static void MarkCrash(string root, Exception? ex)
	{
		try
		{
			StringBuilder sb = new StringBuilder();
			sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)).Append(' ');
			sb.AppendLine(ex == null ? "(неизвестная ошибка)" : ex.GetType().FullName + ": " + ex.Message);
			if (ex?.StackTrace != null)
			{
				foreach (string line in ex.StackTrace.Replace("\r\n", "\n").Split('\n').Take(10))
				{
					sb.AppendLine(line.TrimEnd());
				}
			}
			Directory.CreateDirectory(root);
			File.WriteAllText(Path.Combine(root, CrashMarkerName), MaskSecrets(sb.ToString()), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		}
		catch (Exception inner) when (inner is IOException || inner is UnauthorizedAccessException)
		{
		}
	}

	/// <summary>Сводка о прошлом падении (и удалить её); null — падения не было.</summary>
	public static string? TakeCrash(string root)
	{
		string path = Path.Combine(root, CrashMarkerName);
		try
		{
			if (!File.Exists(path))
			{
				return null;
			}
			string text = File.ReadAllText(path);
			File.Delete(path);
			return text.Trim().Length == 0 ? null : text;
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			return null;
		}
	}

	/// <summary>Текст отчёта для предпросмотра и формы Issue: что случилось, окружение, сбой, последние строки журнала. Всё замаскировано.</summary>
	public static (string Title, string Body) BuildCrashReport(string version, string edition, string os, string logTail, string? crash)
	{
		string firstLine = (crash ?? "").Replace("\r\n", "\n").Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "";
		// В заголовок — тип ошибки без даты (первые 19 символов — «ГГГГ-ММ-ДД ЧЧ:ММ:СС»).
		if (firstLine.Length > 20 && char.IsDigit(firstLine[0]))
		{
			firstLine = firstLine.Substring(20);
		}
		string title = firstLine.Length == 0 ? "Сбой: " : "Сбой: " + (firstLine.Length > 90 ? firstLine.Substring(0, 90) + "…" : firstLine);
		StringBuilder body = new StringBuilder();
		body.Append("### Что случилось\n\n\n### Как повторить\n1. \n\n### Окружение\n- Metamorph ").Append(version).Append(" (").Append(edition).Append(")\n- ").Append(os).Append('\n');
		if (!string.IsNullOrWhiteSpace(crash))
		{
			body.Append("\n### Сбой\n```\n").Append(crash.Trim()).Append("\n```\n");
		}
		body.Append("\n").Append(LogHeading).Append(logTail.Trim()).Append("\n```\n");
		return (MaskSecrets(title), MaskSecrets(body.ToString()));
	}

	private const string LogHeading = "### Последние строки журнала\n```\n";

	/// <summary>Ссылка на предзаполненную форму Issue. Длинное тело обрезается с начала журнала, затем целиком — до MaxUrlLength.</summary>
	public static string BuildIssueUrl(string title, string body)
	{
		string Url(string b) => NewIssueUrl + "?labels=bug&title=" + Uri.EscapeDataString(title) + "&body=" + Uri.EscapeDataString(b);
		string url = Url(body);
		if (url.Length <= MaxUrlLength)
		{
			return url;
		}
		int start = body.IndexOf(LogHeading, StringComparison.Ordinal);
		if (start >= 0)
		{
			string head = body.Substring(0, start + LogHeading.Length);
			string rest = body.Substring(start + LogHeading.Length);
			int end = rest.LastIndexOf("\n```", StringComparison.Ordinal);
			List<string> log = (end >= 0 ? rest.Substring(0, end) : rest).Split('\n').ToList();
			while (log.Count > 0)
			{
				log.RemoveAt(0);
				url = Url(head + "…\n" + string.Join("\n", log) + "\n```\n");
				if (url.Length <= MaxUrlLength)
				{
					return url;
				}
			}
			body = head + "…\n```\n";
		}
		string cut = body;
		while (cut.Length > 0 && Url(cut + "…").Length > MaxUrlLength)
		{
			cut = cut.Substring(0, Math.Max(0, cut.Length - Math.Max(50, cut.Length / 10)));
		}
		return Url(cut + "…");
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
