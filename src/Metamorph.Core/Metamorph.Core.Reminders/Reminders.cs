using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Metamorph.Core.Reminders;

public enum ReminderRepeat
{
	None,
	Daily,
	Weekdays,
	Weekly
}

public sealed class Reminder
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string Text { get; set; } = "";

	public string Icon { get; set; } = "⏰";

	public DateTime DueAt { get; set; }

	public ReminderRepeat Repeat { get; set; }

	public bool Done { get; set; }

	// Разовое напоминание сработало и ждёт «Готово» или «Отложить».
	public bool Fired { get; set; }

	public DateTime CreatedAt { get; set; } = DateTime.Now;

	public DateTime? DoneAt { get; set; }

	// "" — обычное, "alarm" — будильник с «Моей волной» и плавным нарастанием громкости.
	public string Kind { get; set; } = "";

	// Предупреждение «через N мин» уже показано на острове.
	public bool Warned { get; set; }
}

public sealed class ReminderData
{
	public List<Reminder> Items { get; set; } = new List<Reminder>();

	public bool ShowTicker { get; set; } = true;

	public bool Sound { get; set; } = true;

	public bool MetaSays { get; set; } = true;

	public bool Telegram { get; set; } = true;

	// Где показывать ближайшее: TopRight (под панелью), Side (язычок у правого края), Bottom (над доком), Island, Hidden.
	public string TickerPlace { get; set; } = "TopRight";

	// За сколько минут предупреждать на острове (0 — не предупреждать).
	public int WarnMinutes { get; set; } = 5;
}

// Разбор «человеческого» ввода и расчёт повторов.
public static class ReminderLogic
{
	private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

	private const RegexOptions Opt = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled;

	// «через 10 мин чай», «через час», «через полчаса», «через 1,5 часа», «через 2 дня»
	private static readonly Regex After = new Regex("^через\\s+(?:(\\d+(?:[.,]\\d+)?)\\s*)?(пол\\s*часа|сек\\w*|мин\\w*|час\\w*|дн\\w*|день|недел\\w*|с|м|ч|д)(?=\\s|$|\\.)\\.?\\s*(.*)$", Opt);

	// «10м чай», «2ч созвон»
	private static readonly Regex Short = new Regex("^(\\d+)\\s*(мин|м|час|ч)(?=\\s|$|\\.)\\.?\\s*(.*)$", Opt);

	// «в 18:30 тренировка», «18:30», «завтра в 9 позвонить», «сегодня в 21.15 кино»
	private static readonly Regex At = new Regex("^(?:(сегодня|завтра|послезавтра)\\s+)?(?:в\\s+(\\d{1,2})(?:[:.](\\d{2}))?|(\\d{1,2})[:.](\\d{2}))(?:\\s+|$)(.*)$", Opt);

	// «завтра купить хлеб» — завтра в 9:00
	private static readonly Regex DayOnly = new Regex("^(завтра|послезавтра)(?:\\s+|$)(.*)$", Opt);

	public static bool TryParse(string? input, DateTime now, out DateTime due, out string text)
	{
		due = default(DateTime);
		text = "";
		string s = Regex.Replace((input ?? "").Trim(), "\\s+", " ");
		if (s.Length == 0)
		{
			return false;
		}
		Match m = After.Match(s);
		if (m.Success)
		{
			double n = m.Groups[1].Success ? double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture) : 1.0;
			string unit = m.Groups[2].Value.ToLowerInvariant();
			TimeSpan span = unit.StartsWith("пол") ? TimeSpan.FromMinutes(30.0 * n)
				: unit.StartsWith("с") ? TimeSpan.FromSeconds(n)
				: unit.StartsWith("м") ? TimeSpan.FromMinutes(n)
				: unit.StartsWith("ч") ? TimeSpan.FromHours(n)
				: unit.StartsWith("нед") ? TimeSpan.FromDays(7.0 * n)
				: TimeSpan.FromDays(n);
			return Finish(now + span, span, m.Groups[3].Value, out due, out text);
		}
		m = Short.Match(s);
		if (m.Success)
		{
			double n = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
			TimeSpan span = m.Groups[2].Value.ToLowerInvariant().StartsWith("ч") ? TimeSpan.FromHours(n) : TimeSpan.FromMinutes(n);
			return Finish(now + span, span, m.Groups[3].Value, out due, out text);
		}
		m = At.Match(s);
		if (m.Success)
		{
			int hour = int.Parse(m.Groups[2].Success ? m.Groups[2].Value : m.Groups[4].Value, CultureInfo.InvariantCulture);
			int minute = m.Groups[3].Success ? int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) : (m.Groups[5].Success ? int.Parse(m.Groups[5].Value, CultureInfo.InvariantCulture) : 0);
			if (hour > 23 || minute > 59)
			{
				return false;
			}
			string day = m.Groups[1].Value.ToLowerInvariant();
			DateTime date = now.Date.AddDays(day == "завтра" ? 1 : (day == "послезавтра" ? 2 : 0));
			DateTime when = date.AddHours(hour).AddMinutes(minute);
			if (day.Length == 0 && when <= now)
			{
				when = when.AddDays(1.0);
			}
			due = when;
			text = Clean(m.Groups[6].Value);
			return when > now;
		}
		m = DayOnly.Match(s);
		if (m.Success)
		{
			due = now.Date.AddDays(m.Groups[1].Value.ToLowerInvariant() == "завтра" ? 1 : 2).AddHours(9.0);
			text = Clean(m.Groups[2].Value);
			return true;
		}
		return false;
	}

	// Время может стоять где угодно: «купить хлеб через час», «позвонить маме завтра в 10».
	public static bool TryParseFree(string? input, DateTime now, out DateTime due, out string text)
	{
		if (TryParse(input, now, out due, out text))
		{
			return true;
		}
		string s = Regex.Replace((input ?? "").Trim(), @"\s+", " ");
		foreach (Match m in Anchor.Matches(s))
		{
			if (m.Index == 0)
			{
				continue;
			}
			string head = s.Substring(0, m.Index).Trim().TrimEnd(',', '—', '-').Trim();
			if (TryParse(s.Substring(m.Index), now, out due, out string rest))
			{
				text = Clean((head + " " + rest).Trim());
				return true;
			}
		}
		due = default(DateTime);
		text = "";
		return false;
	}

	private static readonly Regex Anchor = new Regex(@"(?:^|(?<=\s))(через|в|сегодня|завтра|послезавтра|\d{1,2}[:.]\d{2}|\d+\s*(?:м|мин|ч))(?=\s|$|[:.])", Opt);

	private static bool Finish(DateTime when, TimeSpan span, string rest, out DateTime due, out string text)
	{
		due = when;
		text = Clean(rest);
		return span > TimeSpan.Zero && span < TimeSpan.FromDays(400.0);
	}

	private static string Clean(string value)
	{
		string t = value.Trim().TrimStart('-', '—', ':', ',', '.').Trim();
		if (t.Length == 0)
		{
			return "";
		}
		return char.ToUpper(t[0], Ru) + t.Substring(1);
	}

	public static string Describe(DateTime due, DateTime now)
	{
		TimeSpan left = due - now;
		if (left.TotalSeconds <= 30.0)
		{
			if (left.TotalMinutes > -1.0)
			{
				return "сейчас";
			}
			return due.Date == now.Date ? "сегодня в " + due.ToString("HH:mm", Ru) : due.ToString("d MMMM, HH:mm", Ru);
		}
		if (left.TotalMinutes < 60.0)
		{
			return "через " + Math.Max(1, (int)Math.Ceiling(left.TotalMinutes - 0.01)) + " мин";
		}
		if (due.Date == now.Date)
		{
			return "сегодня в " + due.ToString("HH:mm", Ru);
		}
		if (due.Date == now.Date.AddDays(1.0))
		{
			return "завтра в " + due.ToString("HH:mm", Ru);
		}
		return due.ToString("d MMMM, HH:mm", Ru);
	}

	public static string RepeatLabel(ReminderRepeat repeat)
	{
		return repeat switch
		{
			ReminderRepeat.Daily => "каждый день",
			ReminderRepeat.Weekdays => "по будням",
			ReminderRepeat.Weekly => "каждую неделю",
			_ => ""
		};
	}

	// Следующее срабатывание повторяющегося напоминания позже now (null — не повторяется).
	public static DateTime? NextAfter(ReminderRepeat repeat, DateTime due, DateTime now)
	{
		if (repeat == ReminderRepeat.None)
		{
			return null;
		}
		DateTime next = due;
		int guard = 0;
		do
		{
			next = next.AddDays(repeat == ReminderRepeat.Weekly ? 7.0 : 1.0);
			if (repeat == ReminderRepeat.Weekdays)
			{
				while (next.DayOfWeek == DayOfWeek.Saturday || next.DayOfWeek == DayOfWeek.Sunday)
				{
					next = next.AddDays(1.0);
				}
			}
		}
		while (next <= now && ++guard < 2000);
		return next;
	}
}
