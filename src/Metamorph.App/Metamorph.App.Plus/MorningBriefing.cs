using System;
using System.Linq;
using Metamorph.App.Infrastructure;
using Metamorph.App.Reminders;
using Metamorph.Core.Localization;
using Metamorph.Core.Services;
using Metamorph.Core.Reminders;

namespace Metamorph.App.Plus;

internal sealed class MorningBriefingSettings
{
	public bool Enabled { get; set; }

	// Час (0-23), в который Мета говорит утренний брифинг.
	public int Hour { get; set; } = 9;

	// "yyyy-MM-dd" — на какой день уже сказан брифинг, чтобы не повторять его каждый тик в течение этого часа.
	public string? LastSentDate { get; set; }
}

// «Утренний брифинг» (идеи суда 19 и 26, объединённые в итоговую рекомендацию): текстовый бриф от Меты
// по расписанию — читается в чате/пузыре Меты (MascotSay), без голоса и без Telegram. Ровно один раз в день,
// в выбранный час: сколько напоминаний и задач сегодня, и какая тема сейчас активна.
internal static class MorningBriefing
{
	private static MorningBriefingSettings _settings = new MorningBriefingSettings();

	private static bool _locReady;

	public static MorningBriefingSettings Settings => _settings;

	private static string FilePath => System.IO.Path.Combine(Metamorph.App.Music.MusicSettingsStore.Root, "morning-briefing.json");

	public static void Start()
	{
		RegisterEnglish();
		_settings = Metamorph.App.Music.MusicSettingsStore.Read<MorningBriefingSettings>(FilePath) ?? new MorningBriefingSettings();
	}

	public static void Save()
	{
		Metamorph.App.Music.MusicSettingsStore.Write(FilePath, _settings);
	}

	// Вызывается из общего тика «Плюс» (раз в ~2 секунды) — дешёвая проверка часа и даты.
	public static void Tick()
	{
		if (!_settings.Enabled)
		{
			return;
		}
		string today = DateTime.Now.ToString("yyyy-MM-dd");
		if (DateTime.Now.Hour != _settings.Hour || _settings.LastSentDate == today)
		{
			return;
		}
		_settings.LastSentDate = today;
		Save();
		try
		{
			Speak();
		}
		catch (Exception ex)
		{
			Log.Error("Утренний брифинг", ex);
		}
	}

	private static void Speak()
	{
		App? app = App.Current;
		if (app == null)
		{
			return;
		}
		string text = Compose(app);
		app.MascotSay(text);
	}

	private static string Compose(App app)
	{
		var reminders = ReminderService.Upcoming.Where(r => r.DueAt.Date == DateTime.Today).ToList();
		var tasks = Metamorph.App.Plus.Productivity.Data.Tasks.Where(t => !t.Done).ToList();
		string themeName = app.Session.Active?.Name ?? Loc.T("не выбрана");
		string part1 = Loc.F("Доброе утро! Тема сейчас: «{0}».", themeName);
		string part2 = reminders.Count == 0
			? Loc.T("Напоминаний на сегодня нет.")
			: Loc.F("Напоминаний на сегодня: {0} ({1}).", reminders.Count, string.Join(", ", reminders.Take(3).Select(r => r.Text)));
		string part3 = tasks.Count == 0
			? Loc.T("Открытых задач нет — отличное начало!")
			: Loc.F("Открытых задач: {0} ({1}).", tasks.Count, string.Join(", ", tasks.Take(3).Select(t => t.Title)));
		return part1 + " " + part2 + " " + part3;
	}

	private static void RegisterEnglish()
	{
		if (_locReady)
		{
			return;
		}
		_locReady = true;
		Loc.AddEnglish(
			("не выбрана", "none selected"),
			("Доброе утро! Тема сейчас: «{0}».", "Good morning! Current theme: \"{0}\"."),
			("Напоминаний на сегодня нет.", "No reminders for today."),
			("Напоминаний на сегодня: {0} ({1}).", "Reminders for today: {0} ({1})."),
			("Открытых задач нет — отличное начало!", "No open tasks — great start!"),
			("Открытых задач: {0} ({1}).", "Open tasks: {0} ({1})."));
	}
}
