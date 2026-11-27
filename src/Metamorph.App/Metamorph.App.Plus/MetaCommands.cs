using System;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Metamorph.App.Reminders;
using Metamorph.Core.Assistant;
using Metamorph.Core.Mascot;
using Metamorph.Core.Reminders;

namespace Metamorph.App.Plus;

// Новые команды Меты (чат, голос, Telegram) и инструменты для языковой модели:
// «напомни …», «будильник на 7:30», «мои напоминания», «добавь задачу …», «мои задачи»,
// «запиши …» (заметка), «фокус» / «фокус на 45 минут» / «стоп фокус».
internal static class MetaCommands
{
	private const RegexOptions Opt = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

	private static readonly Regex Remind = new Regex("^(?:мета[,!\\s]+)?(?:пожалуйста\\s+)?(?:напомни(?:ть)?|поставь напоминание|создай напоминание|напоминание)(?:\\s+мне)?[,:]?\\s+(.+)$", Opt);

	private static readonly Regex Alarm = new Regex("^(?:мета[,!\\s]+)?(?:поставь\\s+|заведи\\s+)?(?:будильник(?:\\s+на)?|разбуди(?:\\s+меня)?)\\s+(.+)$", Opt);

	private static readonly Regex ListReminders = new Regex("^(?:мета[,!\\s]+)?(?:мои |какие |покажи )?(?:напоминания|что (?:ты )?(?:мне )?напомнишь)[?!.]*$", Opt);

	private static readonly Regex AddTask = new Regex("^(?:мета[,!\\s]+)?(?:добавь|запиши|создай|новая)\\s+(?:в список\\s+)?задач[ау]\\s*[:,]?\\s+(.+)$", Opt);

	private static readonly Regex ListTasks = new Regex("^(?:мета[,!\\s]+)?(?:мои |какие |покажи )?(?:задачи|дела|список дел)[?!.]*$", Opt);

	private static readonly Regex Note = new Regex("^(?:мета[,!\\s]+)?(?:запиши|заметка|запомни)\\s*[:,]?\\s+(.+)$", Opt);

	private static readonly Regex Focus = new Regex("^(?:мета[,!\\s]+)?(?:включи\\s+|запусти\\s+|начни\\s+)?(?:фокус|режим фокуса)(?:\\s+с музыкой)?(?:\\s+на\\s+(\\d+)\\s*мин\\w*)?[?!.]*$", Opt);

	private static readonly Regex StopFocus = new Regex("^(?:мета[,!\\s]+)?(?:стоп|выключи|останови|хватит)\\s+фокус\\w*[?!.]*$", Opt);

	private static bool _registered;

	public static void Register()
	{
		if (_registered)
		{
			return;
		}
		_registered = true;
		AssistantExtensions.Handlers.Add(HandleAsync);
		AssistantExtensions.Tools.Add(new ExtensionTool(new LlmTool("create_reminder", "Create a reminder that pops up at the top of the screen. 'when' is natural Russian time like 'через 20 минут', 'в 18:30', 'завтра в 9'. Set alarm=true to wake the user with music.", Schema(("text", "string", "What to remind about"), ("when", "string", "When, in natural Russian"), ("alarm", "boolean", "Wake up with music"))), RunCreateReminder));
		AssistantExtensions.Tools.Add(new ExtensionTool(new LlmTool("list_reminders", "List the user's upcoming reminders.", Schema()), (_, _) => Task.FromResult(DescribeReminders())));
		AssistantExtensions.Tools.Add(new ExtensionTool(new LlmTool("add_task", "Add a task to the user's to-do list; may include a deadline in natural Russian inside the title.", Schema(("title", "string", "Task, optionally with time"))), (args, _) => Task.FromResult("ok: " + Productivity.AddTask(Str(args, "title")).Title)));
		AssistantExtensions.Tools.Add(new ExtensionTool(new LlmTool("add_note", "Save a quick note for the user.", Schema(("text", "string", "Note text"))), (args, _) => Task.FromResult("ok: " + Productivity.AddNote(Str(args, "text")).Text)));
		AssistantExtensions.Tools.Add(new ExtensionTool(new LlmTool("start_focus", "Start a Pomodoro focus session with music.", Schema(("minutes", "integer", "Focus length in minutes (default 25)"))), (args, _) =>
		{
			int minutes = int.TryParse(Str(args, "minutes"), out int m) ? m : 0;
			FocusService.Start(minutes > 0 ? minutes : null);
			return Task.FromResult("ok: focus started");
		}));
	}

	private static JsonObject Schema(params (string Name, string Type, string Desc)[] props)
	{
		JsonObject properties = new JsonObject();
		JsonArray required = new JsonArray();
		foreach ((string name, string type, string desc) in props)
		{
			properties[name] = new JsonObject { ["type"] = type, ["description"] = desc };
			if (type != "boolean")
			{
				required.Add(name);
			}
		}
		return new JsonObject { ["type"] = "object", ["properties"] = properties, ["required"] = required };
	}

	private static string Str(JsonObject args, string key)
	{
		if (args[key] is JsonValue value)
		{
			return value.TryGetValue(out string? s) ? s ?? "" : value.ToJsonString();
		}
		return "";
	}

	private static Task<string> RunCreateReminder(JsonObject args, AssistantSource source)
	{
		string text = Str(args, "text");
		string when = Str(args, "when");
		bool alarm = Str(args, "alarm") == "true";
		if (!ReminderLogic.TryParseFree(when + " " + text, DateTime.Now, out DateTime due, out string parsed) && !ReminderLogic.TryParseFree(when, DateTime.Now, out due, out _))
		{
			return Task.FromResult("error: could not understand time '" + when + "'. Use 'через N минут' or 'в HH:MM'.");
		}
		Reminder r = ReminderService.Add(text.Length > 0 ? text : "Напоминание", due, ReminderRepeat.None, alarm ? "⏰" : "🔔", alarm ? "alarm" : "");
		return Task.FromResult("ok: reminder set " + ReminderLogic.Describe(r.DueAt, DateTime.Now));
	}

	private static AssistantReply Reply(string text, MascotAction mood = MascotAction.Happy)
	{
		return new AssistantReply(text, IntentKind.Unknown, mood);
	}

	private static Task<AssistantReply?> HandleAsync(string text, AssistantSource source)
	{
		return Task.FromResult(Handle(text.Trim()));
	}

	private static AssistantReply? Handle(string text)
	{
		DateTime now = DateTime.Now;
		Match m = Alarm.Match(text);
		if (m.Success)
		{
			string when = m.Groups[1].Value.Trim();
			if (char.IsDigit(when.FirstOrDefault()))
			{
				when = "в " + when;
			}
			if (!ReminderLogic.TryParseFree(when, now, out DateTime due, out string rest))
			{
				return Reply("На когда поставить будильник? Например: «будильник на 7:30».", MascotAction.Think);
			}
			Reminder r = ReminderService.Add(rest.Length > 0 ? rest : "Подъём! ☀", due, ReminderRepeat.None, "⏰", "alarm");
			return Reply("Будильник " + ReminderLogic.Describe(r.DueAt, now) + " — разбужу «Моей волной» и плавно прибавлю звук ⏰");
		}
		if (ListReminders.IsMatch(text))
		{
			return Reply(DescribeReminders());
		}
		m = Remind.Match(text);
		if (m.Success)
		{
			string body = Regex.Replace(m.Groups[1].Value.Trim(), "^(?:о том,? что|что|чтобы|про)\\s+", "", Opt);
			if (!ReminderLogic.TryParseFree(body, now, out DateTime due, out string what))
			{
				return Reply("Когда напомнить? Скажи, например: «напомни через 20 минут выключить чайник».", MascotAction.Think);
			}
			Reminder r = ReminderService.Add(what.Length > 0 ? what : "Напоминание", due, ReminderRepeat.None, "🔔");
			return Reply("Напомню " + ReminderLogic.Describe(r.DueAt, now) + ": «" + r.Text + "» 🔔");
		}
		m = AddTask.Match(text);
		if (m.Success)
		{
			TaskItem task = Productivity.AddTask(m.Groups[1].Value);
			return Reply("Записала задачу: «" + task.Title + "»" + (task.Due.HasValue ? " — напомню " + ReminderLogic.Describe(task.Due.Value, now) : "") + " ✅");
		}
		if (ListTasks.IsMatch(text))
		{
			var open = Productivity.Data.Tasks.Where(t => !t.Done).OrderByDescending(t => t.Starred).Take(7).ToList();
			if (open.Count == 0)
			{
				return Reply("Задач нет — свободен как ветер! 🍃");
			}
			return Reply("Задачи: " + string.Join("; ", open.Select(t => (t.Starred ? "★ " : "") + t.Title + (t.Due.HasValue ? " (" + ReminderLogic.Describe(t.Due.Value, now) + ")" : ""))) + ".");
		}
		m = Note.Match(text);
		if (m.Success)
		{
			Productivity.AddNote(m.Groups[1].Value.Trim());
			return Reply("Записала в заметки 📝");
		}
		if (StopFocus.IsMatch(text))
		{
			FocusService.Stop();
			return Reply("Фокус остановлен. Сегодня " + Productivity.Data.FocusSessionsToday + " 🍅 — супер!");
		}
		m = Focus.Match(text);
		if (m.Success)
		{
			int? minutes = m.Groups[1].Success && int.TryParse(m.Groups[1].Value, out int v) ? v : null;
			FocusService.Start(minutes);
			return Reply("Фокус на " + Productivity.Data.FocusMinutes + " минут! Я включу музыку и не буду отвлекать 🍅");
		}
		return null;
	}

	private static string DescribeReminders()
	{
		var list = ReminderService.Upcoming.Take(6).ToList();
		if (list.Count == 0)
		{
			return "Напоминаний нет. Скажи «напомни через 10 минут …» — и я запомню.";
		}
		StringBuilder sb = new StringBuilder("Ближайшие: ");
		sb.Append(string.Join("; ", list.Select(r => ReminderLogic.Describe(r.DueAt, DateTime.Now) + " — " + r.Text)));
		return sb.Append('.').ToString();
	}
}
