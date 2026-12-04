using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Metamorph.Core.Services;

namespace Metamorph.App.Guard;

// Журнал защиты за 30 дней: проверки, находки, карантин, исключения, обновления правил.
internal static class GuardJournal
{
	private sealed record Entry(string Utc, string Kind, string Text);

	private static readonly object Lock = new object();

	private static string FilePath => Path.Combine(YaraEngine.Root, "journal.jsonl");

	public static void Append(string kind, string text)
	{
		try
		{
			lock (Lock)
			{
				Directory.CreateDirectory(YaraEngine.Root);
				File.AppendAllText(FilePath, JsonSerializer.Serialize(new Entry(DateTime.UtcNow.ToString("o"), kind, text)) + "\n", new UTF8Encoding(false));
				FileInfo info = new FileInfo(FilePath);
				if (info.Length > 512 * 1024)
				{
					List<string> keep = Read().Select(e => JsonSerializer.Serialize(new Entry(e.Utc.ToString("o"), e.Kind, e.Text))).ToList();
					File.WriteAllText(FilePath, string.Join("\n", keep) + "\n", new UTF8Encoding(false));
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Защита: журнал — " + ex.Message);
		}
	}

	public static List<(DateTime Utc, string Kind, string Text)> Recent(int count)
	{
		lock (Lock)
		{
			return Read().Reverse().Take(count).ToList();
		}
	}

	private static IEnumerable<(DateTime Utc, string Kind, string Text)> Read()
	{
		if (!File.Exists(FilePath))
		{
			return Array.Empty<(DateTime, string, string)>();
		}
		DateTime since = DateTime.UtcNow.AddDays(-30.0);
		List<(DateTime, string, string)> list = new List<(DateTime, string, string)>();
		foreach (string line in File.ReadAllLines(FilePath))
		{
			try
			{
				Entry? e = JsonSerializer.Deserialize<Entry>(line);
				if (e != null && DateTime.TryParse(e.Utc, null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime t) && t.ToUniversalTime() >= since)
				{
					list.Add((t.ToUniversalTime(), e.Kind, e.Text));
				}
			}
			catch (Exception)
			{
			}
		}
		return list;
	}
}
