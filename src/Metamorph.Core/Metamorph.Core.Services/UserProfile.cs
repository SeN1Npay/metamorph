using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Metamorph.Core.Services;

/// <summary>
/// Профиль человека (не путать с ProfileStore — это хранилище тем). Хранится только на этом компьютере в user.json
/// и никуда не отправляется: ни в Telegram, ни в языковую модель.
/// </summary>
public sealed class UserProfile
{
	public string Name { get; set; } = "";

	/// <summary>Путь к картинке-аватару; пусто — буква имени на круге цвета темы.</summary>
	public string? AvatarPath { get; set; }

	/// <summary>Мета здоровается по имени при запуске.</summary>
	public bool GreetOnStart { get; set; } = true;

	public List<string> FavoriteThemes { get; set; } = new List<string>();

	/// <summary>Последние применённые темы, новая — первая.</summary>
	public List<string> ThemeHistory { get; set; } = new List<string>();

	/// <summary>Полученные достижения: id → когда получено (см. AchievementBook).</summary>
	public Dictionary<string, DateTime> Achievements { get; set; } = new Dictionary<string, DateTime>();

	/// <summary>Приветствие первого запуска уже показано или пропущено.</summary>
	public bool WelcomeDone { get; set; }
}

public sealed class UserProfileStore
{
	public const int HistoryLimit = 20;

	private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { WriteIndented = true };

	private readonly string _file;

	public string FilePath => _file;

	public UserProfileStore(AppPaths paths)
		: this(Path.Combine(paths.Root, "user.json"))
	{
	}

	public UserProfileStore(string file)
	{
		_file = file;
	}

	public UserProfile Load()
	{
		try
		{
			if (!File.Exists(_file))
			{
				return new UserProfile();
			}
			UserProfile p = JsonSerializer.Deserialize<UserProfile>(File.ReadAllText(_file), Json) ?? new UserProfile();
			p.Name ??= "";
			p.FavoriteThemes ??= new List<string>();
			p.ThemeHistory ??= new List<string>();
			p.Achievements ??= new Dictionary<string, DateTime>();
			return p;
		}
		catch (Exception ex)
		{
			Log.Warn("Профиль: user.json не прочитан — " + ex.Message);
			SafeFile.Preserve(_file);
			return new UserProfile();
		}
	}

	public void Save(UserProfile profile)
	{
		SafeFile.WriteAtomic(_file, JsonSerializer.Serialize(profile, Json));
	}

	/// <summary>Запомнить применённую тему: в начало списка, без повторов, не больше HistoryLimit.</summary>
	public static void RecordTheme(UserProfile p, string? themeId)
	{
		if (string.IsNullOrWhiteSpace(themeId))
		{
			return;
		}
		p.ThemeHistory.RemoveAll(id => string.Equals(id, themeId, StringComparison.OrdinalIgnoreCase));
		p.ThemeHistory.Insert(0, themeId);
		if (p.ThemeHistory.Count > HistoryLimit)
		{
			p.ThemeHistory.RemoveRange(HistoryLimit, p.ThemeHistory.Count - HistoryLimit);
		}
	}

	/// <summary>Приветствие первого запуска: только пока его не показывали и имя ещё не задано.</summary>
	public static bool NeedsWelcome(UserProfile p)
	{
		return !p.WelcomeDone && (p.Name ?? "").Trim().Length == 0;
	}

	/// <summary>Тема, которая была до текущей, или null.</summary>
	public static string? PreviousTheme(UserProfile p)
	{
		return p.ThemeHistory.Count > 1 ? p.ThemeHistory[1] : null;
	}

	public static bool ToggleFavorite(UserProfile p, string themeId)
	{
		if (p.FavoriteThemes.RemoveAll(id => string.Equals(id, themeId, StringComparison.OrdinalIgnoreCase)) > 0)
		{
			return false;
		}
		p.FavoriteThemes.Add(themeId);
		return true;
	}

	/// <summary>«Доброе утро, Сергей!» — по времени суток; без имени — просто приветствие.</summary>
	public static string Greeting(string? name, DateTime now)
	{
		int h = now.Hour;
		string part = h < 5 ? "Доброй ночи" : h < 12 ? "Доброе утро" : h < 18 ? "Добрый день" : h < 23 ? "Добрый вечер" : "Доброй ночи";
		string n = (name ?? "").Trim();
		return n.Length == 0 ? part + "!" : part + ", " + n + "!";
	}

	/// <summary>Одна-две заглавные буквы для круглого аватара.</summary>
	public static string Initials(string? name)
	{
		string[] parts = (name ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
		if (parts.Length == 0)
		{
			return "?";
		}
		string s = parts[0].Substring(0, 1) + (parts.Length > 1 ? parts[1].Substring(0, 1) : "");
		return s.ToUpperInvariant();
	}
}