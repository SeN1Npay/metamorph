using System;
using System.Collections.Generic;

namespace Metamorph.Core.Models;

// Чем включается сцена.
public enum SceneTrigger
{
	// По активному (переднему) приложению — имя процесса без ".exe".
	Process,

	// По времени суток, диапазон "HH:mm"-"HH:mm" (может переходить через полночь).
	Time,

	// По питанию ноутбука.
	Power
}

public enum ScenePower
{
	// Отключён от сети (на батарее).
	OnBattery,

	// Подключён к сети и заряжается.
	Charging,

	// На батарее и заряд ниже SceneRule.LowBatteryPercent.
	LowBattery
}

// Одно правило «сцены»: условие → профиль настроек. Правила проверяются по порядку списка,
// срабатывает первое включённое совпавшее — порядок в списке и есть приоритет.
// Явно не предусмотрен запуск сторонних процессов/скриптов по срабатыванию — только переключение
// собственных настроек Metamorph (тема, видимость панели/дока, пауза обоев и эффектов).
public sealed class SceneRule
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string Name { get; set; } = "";

	public bool Enabled { get; set; } = true;

	public SceneTrigger Trigger { get; set; } = SceneTrigger.Process;

	// Trigger == Process: имена процессов через запятую, без ".exe" (например "wow, eldenring, csgo").
	public string ProcessNames { get; set; } = "";

	// Trigger == Time.
	public string TimeFrom { get; set; } = "09:00";

	public string TimeTo { get; set; } = "18:00";

	// Trigger == Power.
	public ScenePower Power { get; set; } = ScenePower.OnBattery;

	// Trigger == Power, Power == LowBattery.
	public int LowBatteryPercent { get; set; } = 20;

	// ---------- что применяем, когда правило сработало ----------
	// null/"" — этот аспект не трогаем, оставляем как было.

	// Имя темы (как в галерее тем), а не технический id — та же договорённость, что у PlusSettings.DayTheme и т.п.
	public string? ThemeName { get; set; }

	public bool? BarVisible { get; set; }

	public bool? DockVisible { get; set; }

	// true — поставить обои/эффекты на паузу (например на время игры или презентации).
	public bool? EffectsPaused { get; set; }
}

public sealed class SceneSettings
{
	public bool Enabled { get; set; }

	public List<SceneRule> Rules { get; set; } = new List<SceneRule>();
}
