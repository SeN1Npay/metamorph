using System;
using System.Linq;
using Metamorph.Core.Models;

namespace Metamorph.Core.Services;

// Что видно сейчас: момент времени, активный процесс, состояние питания.
// Собирается на стороне приложения (SceneService) и передаётся сюда — сам движок не трогает Win32/WinForms,
// поэтому его можно тестировать без UI-слоя.
public readonly struct SceneContext
{
	public DateTime Now { get; }

	// Имя процесса активного окна без ".exe", либо null, если не удалось определить.
	public string? ForegroundProcess { get; }

	public bool HasBattery { get; }

	// true — работает от батареи (не подключён к сети).
	public bool OnBattery { get; }

	// 0..100.
	public double BatteryPercent { get; }

	public SceneContext(DateTime now, string? foregroundProcess, bool hasBattery, bool onBattery, double batteryPercent)
	{
		Now = now;
		ForegroundProcess = foregroundProcess;
		HasBattery = hasBattery;
		OnBattery = onBattery;
		BatteryPercent = batteryPercent;
	}
}

// Чистая логика «Контекстных сцен»: правило (условие) → профиль настроек.
// Объединяет повторяющиеся по вердикту суда идеи (авто-тема под приложение, контекстные режимы,
// профили окружения, игровой режим) в один механизм: упорядоченный список правил, первое совпавшее выигрывает.
// Не запускает и не останавливает сторонние процессы — только решает, какое правило (если есть) сейчас активно.
public static class SceneEngine
{
	// Первое включённое совпавшее правило, или null, если ни одно не подходит (или функция выключена целиком).
	public static SceneRule? Match(SceneSettings settings, SceneContext ctx)
	{
		if (!settings.Enabled)
		{
			return null;
		}
		foreach (SceneRule rule in settings.Rules)
		{
			if (rule.Enabled && Matches(rule, ctx))
			{
				return rule;
			}
		}
		return null;
	}

	public static bool Matches(SceneRule rule, SceneContext ctx)
	{
		switch (rule.Trigger)
		{
		case SceneTrigger.Process:
			return MatchesProcess(rule.ProcessNames, ctx.ForegroundProcess);
		case SceneTrigger.Time:
			return MatchesTime(rule.TimeFrom, rule.TimeTo, ctx.Now.TimeOfDay);
		case SceneTrigger.Power:
			return MatchesPower(rule, ctx);
		default:
			return false;
		}
	}

	public static bool MatchesProcess(string? processNames, string? foregroundProcess)
	{
		if (string.IsNullOrWhiteSpace(processNames) || string.IsNullOrWhiteSpace(foregroundProcess))
		{
			return false;
		}
		string fg = Normalize(foregroundProcess);
		return processNames.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.Select(Normalize)
			.Any(name => name.Length > 0 && name == fg);
	}

	private static string Normalize(string process)
	{
		string p = process.Trim();
		if (p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
		{
			p = p.Substring(0, p.Length - 4);
		}
		return p.Trim().ToLowerInvariant();
	}

	public static bool MatchesTime(string? from, string? to, TimeSpan now)
	{
		if (!TimeOfDayParser.TryParse(from, out TimeSpan start) || !TimeOfDayParser.TryParse(to, out TimeSpan end))
		{
			return false;
		}
		if (start == end)
		{
			return false;
		}
		if (start < end)
		{
			return now >= start && now < end;
		}
		// Диапазон переходит через полночь (например 22:00-06:00).
		return now >= start || now < end;
	}

	public static bool MatchesPower(SceneRule rule, SceneContext ctx)
	{
		if (!ctx.HasBattery)
		{
			return false;
		}
		switch (rule.Power)
		{
		case ScenePower.OnBattery:
			return ctx.OnBattery;
		case ScenePower.Charging:
			return !ctx.OnBattery;
		case ScenePower.LowBattery:
			return ctx.OnBattery && ctx.BatteryPercent <= rule.LowBatteryPercent;
		default:
			return false;
		}
	}
}
