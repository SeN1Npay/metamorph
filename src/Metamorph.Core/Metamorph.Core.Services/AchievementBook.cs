using System;
using System.Collections.Generic;
using System.Linq;
using Metamorph.Core.Localization;

namespace Metamorph.Core.Services;

public sealed record AchievementInfo(string Id, string Title, string Description);

// Факты вне профиля, от которых зависят достижения (прогресс мета-платформера).
public sealed record AchievementFacts(int PlatformerUnlocked, int PlatformerBestStage);

/// <summary>
/// Достижения профиля. Хранятся в user.json (UserProfile.Achievements), каждое засчитывается один раз.
/// Часть следует из состояния (имя, история тем, прогресс игры), часть — из событий (шаг назад, секретный код).
/// </summary>
public static class AchievementBook
{
	public const string Named = "named";

	public const string FirstTheme = "first-theme";

	public const string TenThemes = "ten-themes";

	public const string StepBack = "step-back";

	public const string PlatformerLevel = "platformer-level";

	public const string PlatformerStage10 = "platformer-stage-10";

	public const string Konami = "konami";

	public const string Cleaner = "cleaner";

	public static readonly IReadOnlyList<AchievementInfo> All = new AchievementInfo[]
	{
		new AchievementInfo(Named, "Знакомство", "Указать имя в профиле"),
		new AchievementInfo(FirstTheme, "Первая тема", "Применить любую тему"),
		new AchievementInfo(TenThemes, "Коллекционер", "Применить 10 разных тем"),
		new AchievementInfo(StepBack, "Шаг назад", "Вернуть предыдущую тему"),
		new AchievementInfo(PlatformerLevel, "Прыжок", "Пройти первый уровень мета-платформера"),
		new AchievementInfo(PlatformerStage10, "Марафонец", "Дойти до 10-го этапа бесконечного режима"),
		new AchievementInfo(Konami, "Секрет", "Найти секретный код"),
		new AchievementInfo(Cleaner, "Чистюля", "Освободить место через MetaCleaner")
	};

	static AchievementBook()
	{
		Loc.AddEnglish(("Знакомство", "Introductions"), ("Указать имя в профиле", "Set your name in the profile"), ("Первая тема", "First theme"), ("Применить любую тему", "Apply any theme"), ("Коллекционер", "Collector"), ("Применить 10 разных тем", "Apply 10 different themes"), ("Шаг назад", "One step back"), ("Вернуть предыдущую тему", "Go back to the previous theme"), ("Прыжок", "Jump"), ("Пройти первый уровень мета-платформера", "Clear the first level of the Meta platformer"), ("Марафонец", "Marathoner"), ("Дойти до 10-го этапа бесконечного режима", "Reach stage 10 in endless mode"), ("Секрет", "Secret"), ("Найти секретный код", "Find the secret code"), ("Чистюля", "Neat freak"), ("Освободить место через MetaCleaner", "Free up space with MetaCleaner"), ("Достижения", "Achievements"), ("Достижения: {0} из {1}", "Achievements: {0} of {1}"), ("Достижение: {0}!", "Achievement: {0}!"), ("Новые достижения: {0}", "New achievements: {0}"), (" — ещё не получено", " — not earned yet"));
	}

	public static AchievementInfo? Find(string? id)
	{
		return All.FirstOrDefault((AchievementInfo a) => string.Equals(a.Id, id, StringComparison.Ordinal));
	}

	public static bool Has(UserProfile p, string id)
	{
		return p.Achievements != null && p.Achievements.ContainsKey(id);
	}

	public static int Count(UserProfile p)
	{
		return All.Count((AchievementInfo a) => Has(p, a.Id));
	}

	/// <summary>Засчитать достижение. true — только если оно известно и получено впервые.</summary>
	public static bool Unlock(UserProfile p, string id, DateTime now)
	{
		if ((object?)Find(id) == null)
		{
			return false;
		}
		p.Achievements ??= new Dictionary<string, DateTime>();
		if (p.Achievements.ContainsKey(id))
		{
			return false;
		}
		p.Achievements[id] = now;
		return true;
	}

	/// <summary>Достижения, которые следуют из профиля и прогресса. Возвращает только новые и сразу их засчитывает.</summary>
	public static List<AchievementInfo> Evaluate(UserProfile p, AchievementFacts facts, DateTime now)
	{
		List<AchievementInfo> fresh = new List<AchievementInfo>();
		int themes = (p.ThemeHistory ?? new List<string>()).Where((string id) => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
		Check(p, fresh, (p.Name ?? "").Trim().Length > 0, Named, now);
		Check(p, fresh, themes >= 1, FirstTheme, now);
		Check(p, fresh, themes >= 10, TenThemes, now);
		Check(p, fresh, facts.PlatformerUnlocked >= 2, PlatformerLevel, now);
		Check(p, fresh, facts.PlatformerBestStage >= 10, PlatformerStage10, now);
		return fresh;
	}

	private static void Check(UserProfile p, List<AchievementInfo> fresh, bool condition, string id, DateTime now)
	{
		if (condition && Unlock(p, id, now))
		{
			fresh.Add(Find(id)!);
		}
	}
}
