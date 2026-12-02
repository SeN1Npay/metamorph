using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// «Мастер-выключатель перегруза» (Calm Mode / «Тишина»): один переключатель, который сразу
// глушит визуальный и звуковой шум приложения — для нейроотличных пользователей и для слабых ПК.
//
// ВАЖНО (см. отчёт tmp/feature_calmmode.md): этот класс может переключать ТОЛЬКО то, что уже
// предоставляет публичный/internal API в чужих файлах. Он ничего не трогает через reflection
// и не лезет в приватные поля. Если у какой-то подсистемы такого API нет (сейчас — у
// EffectsController: частицы/визуализатор/параллакс/тонировка по времени суток), Calm Mode эту
// подсистему просто не трогает — это сознательно урезанная, но надёжная реализация.
//
// Централизованное подключение (кто-то другой должен сделать это в настройках/трее):
//   CalmMode.Toggle();
internal static class CalmMode
{
	// Снимок состояния переключателей на момент включения Calm Mode — чтобы Disable() вернул
	// всё ровно так, как было, а не просто "включил всё".
	private sealed class Snapshot
	{
		public bool UiSoundsWereEnabled { get; set; } = true;
		public bool MascotWasVisible { get; set; }
		public bool WallpaperWasPaused { get; set; }

		// Что из этого реально относится к текущему запуску (а не восстановлено из файла после
		// перезапуска приложения, когда App.Current ещё могла не проинициализировать Session/Mascot).
		public bool HasMascotInfo { get; set; }
		public bool HasWallpaperInfo { get; set; }
	}

	private static Snapshot? _saved;

	public static bool IsActive { get; private set; }

	// ---------- Публичное API ----------

	public static void Enable()
	{
		if (IsActive)
		{
			return;
		}
		Snapshot snapshot = new Snapshot();

		// 1) Звуки интерфейса — Metamorph.App.Infrastructure.UiSounds.Enabled (public static bool).
		try
		{
			snapshot.UiSoundsWereEnabled = UiSounds.Enabled;
			UiSounds.Enabled = false;
		}
		catch (Exception ex)
		{
			Log.Error("CalmMode: звуки интерфейса", ex);
		}

		// 2) Маскот — App.ToggleMascot() публичный метод на App, App.Current публичный статический
		//    доступ к текущему приложению (обычный паттерн WPF, App.Current объявлен как
		//    `public new static App Current`).
		try
		{
			App app = App.Current;
			if (app != null)
			{
				bool visible = app.IsMascotVisible;
				snapshot.MascotWasVisible = visible;
				snapshot.HasMascotInfo = true;
				if (visible)
				{
					app.ToggleMascot();
				}
			}
		}
		catch (Exception ex)
		{
			Log.Error("CalmMode: маскот", ex);
		}

		// 3) Анимация GIF/видео обоев — SessionController.ToggleWallpaperPause() (public) +
		//    SessionController.IsWallpaperPaused (public bool get), доступные через App.Current.Session
		//    (App.Session — публичное свойство).
		try
		{
			App app = App.Current;
			SessionController? session = app?.Session;
			if (session != null)
			{
				bool paused = session.IsWallpaperPaused;
				snapshot.WallpaperWasPaused = paused;
				snapshot.HasWallpaperInfo = true;
				if (!paused)
				{
					session.ToggleWallpaperPause();
				}
			}
		}
		catch (Exception ex)
		{
			Log.Error("CalmMode: пауза анимации обоев", ex);
		}

		// 4) Частицы / визуализатор / параллакс / тонировка по времени суток (EffectsController,
		//    Metamorph.App.Desktop.Effects) — СОЗНАТЕЛЬНО НЕ ТРОГАЕМ. EffectsController не
		//    предоставляет ни публичного, ни internal метода SetEnabled(bool)/Pause(), и его
		//    настройки (_settings) захватываются один раз в конструкторе из ThemeProfile — запись
		//    в EffectsSettings после старта ни на что не влияет, а SessionController.Activate()/
		//    Deactivate() — слишком грубый рычаг (закрывает бары/док/окна целиком).
		//    См. раздел «Что не удалось» в tmp/feature_calmmode.md.

		_saved = snapshot;
		IsActive = true;
		SaveState();
		Log.Info("CalmMode: включено (\"Тишина\")");
	}

	public static void Disable()
	{
		if (!IsActive)
		{
			return;
		}
		Snapshot snapshot = _saved ?? new Snapshot();

		try
		{
			UiSounds.Enabled = snapshot.UiSoundsWereEnabled;
		}
		catch (Exception ex)
		{
			Log.Error("CalmMode: восстановление звуков интерфейса", ex);
		}

		try
		{
			App app = App.Current;
			if (app != null && snapshot.HasMascotInfo)
			{
				if (app.IsMascotVisible != snapshot.MascotWasVisible)
				{
					app.ToggleMascot();
				}
			}
		}
		catch (Exception ex)
		{
			Log.Error("CalmMode: восстановление маскота", ex);
		}

		try
		{
			App app = App.Current;
			SessionController? session = app?.Session;
			if (session != null && snapshot.HasWallpaperInfo)
			{
				if (session.IsWallpaperPaused != snapshot.WallpaperWasPaused)
				{
					session.ToggleWallpaperPause();
				}
			}
		}
		catch (Exception ex)
		{
			Log.Error("CalmMode: восстановление паузы анимации обоев", ex);
		}

		_saved = null;
		IsActive = false;
		SaveState();
		Log.Info("CalmMode: выключено");
	}

	public static void Toggle()
	{
		if (IsActive)
		{
			Disable();
		}
		else
		{
			Enable();
		}
	}

	// ---------- Персистентность собственного маленького JSON-файла ----------
	// Паттерн пути скопирован с MusicSettingsStore/PlusService: %AppData%\Metamorph\<file>.json,
	// корень берём из App.Current.Services.Paths.Root (публичное свойство AppPaths.Root),
	// без обращения к приватным полям других классов.

	private sealed class CalmModeState
	{
		public bool IsActive { get; set; }
	}

	private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase
	};

	private static string? FilePath
	{
		get
		{
			try
			{
				string root = App.Current?.Services?.Paths?.Root ?? "";
				if (string.IsNullOrEmpty(root))
				{
					return null;
				}
				return Path.Combine(root, "calm-mode.json");
			}
			catch (Exception ex)
			{
				Log.Error("CalmMode: путь к calm-mode.json", ex);
				return null;
			}
		}
	}

	private static void SaveState()
	{
		string? path = FilePath;
		if (path == null)
		{
			return;
		}
		try
		{
			string tmp = path + ".tmp";
			File.WriteAllText(tmp, JsonSerializer.Serialize(new CalmModeState { IsActive = IsActive }, JsonOptions));
			File.Move(tmp, path, overwrite: true);
		}
		catch (Exception ex)
		{
			Log.Warn("CalmMode: calm-mode.json не сохранён — " + ex.Message);
		}
	}

	// Подхватить сохранённое состояние после перезапуска приложения. Намеренно НЕ вызывается
	// автоматически из статического конструктора (порядок инициализации App/Services не
	// гарантирован на этой стадии) — централизующий код должен вызвать это явно после старта
	// приложения, например из App, один раз, если решит включать Calm Mode автоматически.
	public static void LoadPersistedStateAndApplyIfActive()
	{
		string? path = FilePath;
		if (path == null || !File.Exists(path))
		{
			return;
		}
		try
		{
			CalmModeState? state = JsonSerializer.Deserialize<CalmModeState>(File.ReadAllText(path), JsonOptions);
			if (state != null && state.IsActive && !IsActive)
			{
				Enable();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("CalmMode: calm-mode.json не прочитан — " + ex.Message);
		}
	}
}
