using System;
using System.Collections.Generic;
using System.Linq;
using Metamorph.Core.Input;

namespace Metamorph.Core.Services;

public static class HotkeyActions
{
	public const string Launcher = "launcher";

	public const string ToggleDock = "toggleDock";

	public const string ToggleBar = "toggleBar";

	public const string NextTheme = "nextTheme";

	public const string DayNight = "dayNight";

	public const string ShowMain = "showMain";

	public const string SnapLeft = "snapLeft";

	public const string SnapRight = "snapRight";

	public const string SnapUp = "snapUp";

	public const string SnapDown = "snapDown";

	public const string Maximize = "maximize";

	public const string Center = "center";

	public const string TileAll = "tileAll";

	public const string ShowIsland = "showIsland";

	public const string NextWallpaper = "nextWallpaper";

	public const string PauseWallpaper = "pauseWallpaper";

	public const string Assistant = "assistant";

	public const string SurpriseTheme = "surpriseTheme";

	public const string EditDesktop = "editDesktop";

	public const string Games = "games";

	public const string MagnifierLoupe = "magnifierLoupe";

	// Действия Metamorph Плюс. Раньше их сочетания были зашиты в PlusService и регистрировались раньше основных,
	// из-за чего «День/ночь», «Окно Metamorph», «Остров», «Пауза обоев» и «Удиви меня» никогда не срабатывали.
	// Теперь все сочетания живут в одном словаре settings.hotkeys и регистрируются одним HotkeyManager.
	public const string MusicPlayPause = "musicPlayPause";

	public const string MusicNext = "musicNext";

	public const string MusicPrevious = "musicPrevious";

	public const string MusicLike = "musicLike";

	public const string MusicMini = "musicMini";

	public const string NowPlaying = "nowPlaying";

	public const string QuickReminder = "quickReminder";

	public const string ClipboardHistory = "clipboardHistory";

	public const string Focus = "focus";

	public const string VoiceNote = "voiceNote";

	public const string NotificationHistory = "notificationHistory";

	public const string DoNotDisturb = "doNotDisturb";

	public const string QuietMode = "quietMode";

	public static readonly IReadOnlyList<string> Plus = new string[13]
	{
		MusicPlayPause, MusicNext, MusicPrevious, MusicLike, MusicMini, NowPlaying, QuickReminder,
		ClipboardHistory, Focus, VoiceNote, NotificationHistory, DoNotDisturb, QuietMode
	};

	public static bool IsPlus(string action)
	{
		return Plus.Contains(action, StringComparer.OrdinalIgnoreCase);
	}

	// Старые значения по умолчанию, совпадавшие с клавишами Плюс: (основное действие, старое сочетание, действие Плюс).
	private static readonly (string Action, string OldGesture, string PlusAction)[] LegacyConflicts = new (string, string, string)[5]
	{
		("dayNight", "Ctrl+Alt+N", "voiceNote"),
		("showMain", "Ctrl+Alt+M", "musicMini"),
		("showIsland", "Ctrl+Alt+Space", "musicPlayPause"),
		("pauseWallpaper", "Ctrl+Alt+P", "focus"),
		("surpriseTheme", "Ctrl+Alt+R", "quickReminder")
	};

	// Переносит старые конфликтующие значения на новые умолчания — только если пользователь их не менял
	// и то же сочетание по-прежнему занято действием Плюс. Возвращает число перенесённых действий.
	public static int MigrateLegacyConflicts(Dictionary<string, string> map)
	{
		Dictionary<string, string> defaults = Defaults();
		int moved = 0;
		foreach (var (action, oldGesture, plusAction) in LegacyConflicts)
		{
			if (map.TryGetValue(action, out string current) && SameGesture(current, oldGesture) && map.TryGetValue(plusAction, out string plusGesture) && SameGesture(plusGesture, oldGesture))
			{
				map[action] = defaults[action];
				moved++;
			}
		}
		return moved;
	}

	public static bool SameGesture(string? a, string? b)
	{
		if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b))
		{
			return false;
		}
		if (HotkeyGesture.TryParse(a, out HotkeyGesture ga) && HotkeyGesture.TryParse(b, out HotkeyGesture gb))
		{
			return ga == gb;
		}
		return string.Equals(a.Replace(" ", ""), b.Replace(" ", ""), StringComparison.OrdinalIgnoreCase);
	}

	// Пары действий с одинаковым сочетанием (пустые значения не считаются).
	public static List<(string First, string Second)> FindConflicts(IReadOnlyDictionary<string, string> map)
	{
		List<(string, string)> result = new List<(string, string)>();
		List<KeyValuePair<string, string>> list = map.Where((KeyValuePair<string, string> kv) => !string.IsNullOrWhiteSpace(kv.Value)).ToList();
		for (int i = 0; i < list.Count; i++)
		{
			for (int j = i + 1; j < list.Count; j++)
			{
				if (SameGesture(list[i].Value, list[j].Value))
				{
					result.Add((list[i].Key, list[j].Key));
				}
			}
		}
		return result;
	}

	/// <summary>Человеческие названия действий: окно клавиш, настройки и палитра команд лаунчера.</summary>
	public static readonly IReadOnlyDictionary<string, string> Titles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		["launcher"] = "Лаунчер",
		["toggleDock"] = "Показать/скрыть док",
		["toggleBar"] = "Показать/скрыть панель",
		["nextTheme"] = "Следующая тема",
		["dayNight"] = "День/ночь",
		["showMain"] = "Окно Metamorph",
		["snapLeft"] = "Окно: левая половина",
		["snapRight"] = "Окно: правая половина",
		["snapUp"] = "Окно: верхняя половина",
		["snapDown"] = "Окно: нижняя половина",
		["maximize"] = "Окно: развернуть с отступами",
		["center"] = "Окно: по центру",
		["tileAll"] = "Разложить все окна (мастер + стек)",
		["showIsland"] = "Показать остров",
		["nextWallpaper"] = "Следующие обои",
		["pauseWallpaper"] = "Пауза GIF/видео-обоев",
		["assistant"] = "Помощник Мета",
		["surpriseTheme"] = "Удиви меня (случайная тема)",
		["editDesktop"] = "Редактировать рабочий стол (карточки)",
		["games"] = "Игры с Метой",
		["magnifierLoupe"] = "Экранная лупа",
		["musicPlayPause"] = "Музыка: пауза/продолжить",
		["musicNext"] = "Музыка: следующий трек",
		["musicPrevious"] = "Музыка: предыдущий трек",
		["musicLike"] = "Музыка: лайк треку",
		["musicMini"] = "Музыка: мини-плеер",
		["nowPlaying"] = "Музыка: полноэкранный режим (сейчас играет)",
		["quickReminder"] = "Быстрое напоминание",
		["clipboardHistory"] = "История буфера обмена",
		["focus"] = "Фокус (помодоро)",
		["voiceNote"] = "Голосовая заметка",
		["notificationHistory"] = "История уведомлений",
		["doNotDisturb"] = "Не беспокоить (панель + док + карточки)",
		["quietMode"] = "Тишина (пауза обоев + тихие звуки)"
	};

	public static readonly IReadOnlyList<string> All = Defaults().Keys.ToList();

	/// <summary>Показывать ли действие в палитре лаунчера (оконные действия относятся к активному окну, а из лаунчера это сам лаунчер).</summary>
	public static bool InPalette(string action)
	{
		return !(action is Launcher or SnapLeft or SnapRight or SnapUp or SnapDown or Maximize or Center);
	}

	public static Dictionary<string, string> Defaults()
	{
		return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
		{
			["launcher"] = "Alt+Space",
			["toggleDock"] = "Ctrl+Alt+D",
			["toggleBar"] = "Ctrl+Alt+B",
			["nextTheme"] = "Ctrl+Alt+T",
			["dayNight"] = "Ctrl+Alt+Shift+N",
			["showMain"] = "Ctrl+Alt+Shift+M",
			["snapLeft"] = "Win+Alt+Left",
			["snapRight"] = "Win+Alt+Right",
			["snapUp"] = "Win+Alt+Up",
			["snapDown"] = "Win+Alt+Down",
			["maximize"] = "Win+Alt+F",
			["center"] = "Win+Alt+C",
			["tileAll"] = "Win+Alt+Enter",
			["showIsland"] = "Ctrl+Alt+I",
			["nextWallpaper"] = "Ctrl+Alt+W",
			["pauseWallpaper"] = "Ctrl+Alt+Shift+P",
			["assistant"] = "Ctrl+Alt+A",
			["surpriseTheme"] = "Ctrl+Alt+Shift+R",
			["editDesktop"] = "Ctrl+Alt+E",
			["games"] = "Ctrl+Alt+G",
			["magnifierLoupe"] = "Ctrl+Alt+Z",
			["musicPlayPause"] = "Ctrl+Alt+Space",
			["musicNext"] = "Ctrl+Alt+Right",
			["musicPrevious"] = "Ctrl+Alt+Left",
			["musicLike"] = "Ctrl+Alt+L",
			["musicMini"] = "Ctrl+Alt+M",
			["nowPlaying"] = "Ctrl+Alt+F",
			["quickReminder"] = "Ctrl+Alt+R",
			["clipboardHistory"] = "Ctrl+Alt+V",
			["focus"] = "Ctrl+Alt+P",
			["voiceNote"] = "Ctrl+Alt+N",
			["notificationHistory"] = "Ctrl+Alt+H",
			["doNotDisturb"] = "Ctrl+Alt+Q",
			["quietMode"] = "Ctrl+Alt+S"
		};
	}
}
