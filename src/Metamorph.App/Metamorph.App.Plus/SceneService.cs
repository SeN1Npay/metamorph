using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Forms;
using Metamorph.App.Infrastructure;
using Metamorph.App.Music;
using Metamorph.Core.Localization;
using Metamorph.Core.Models;
using Metamorph.Core.Native;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// «Контекстные сцены»: правило (активное приложение / время суток / питание) → профиль настроек
// Metamorph (тема, видимость панели/дока, пауза живых обоев). По вердикту суда объединяет идеи
// 7, 11, 18, 23, 53, 54, 76 («авто-тема под приложение», «контекстные режимы», «профили окружения»,
// «игровой режим», «телепортация между райсами» и т.п.) в один механизм вместо шести похожих реализаций.
// Никогда не запускает, не завершает и не настраивает сторонние процессы — только собственные окна и тему Metamorph.
internal static class SceneService
{
	private const uint EventSystemForeground = 3u;

	// Защита от «дребезга» при быстром Alt+Tab между окнами — не переключаемся чаще этого интервала.
	private static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(1.5);

	private sealed class Baseline
	{
		public string? ThemeName;
		public bool BarVisible;
		public bool DockVisible;
		public bool EffectsPaused;
	}

	private static SceneSettings _settings = new SceneSettings();

	private static Win32.WinEventProc? _proc;

	private static nint _hook;

	private static uint _ownPid;

	private static string? _activeRuleId;

	private static Baseline? _baseline;

	private static DateTime _lastApply = DateTime.MinValue;

	private static bool _started;

	private static bool _busy;

	private static bool _locReady;

	public static SceneSettings Settings => _settings;

	private static string FilePath => Path.Combine(MusicSettingsStore.Root, "scenes.json");

	public static void Start()
	{
		if (_started)
		{
			return;
		}
		_started = true;
		RegisterEnglish();
		_ownPid = (uint)Environment.ProcessId;
		_settings = MusicSettingsStore.Read<SceneSettings>(FilePath) ?? new SceneSettings();
		try
		{
			_proc = OnForegroundChanged;
			_hook = Win32.SetWinEventHook(EventSystemForeground, EventSystemForeground, IntPtr.Zero, _proc, 0u, 0u, 0u);
		}
		catch (Exception ex)
		{
			Log.Warn("Сцены: не удалось поставить хук переднего окна — " + ex.Message);
		}
		if (System.Windows.Application.Current != null)
		{
			System.Windows.Application.Current.Exit += delegate
			{
				Stop();
			};
		}
		Evaluate();
	}

	public static void Stop()
	{
		if (_hook != IntPtr.Zero)
		{
			Win32.UnhookWinEvent(_hook);
			_hook = IntPtr.Zero;
		}
	}

	public static void Save()
	{
		MusicSettingsStore.Write(FilePath, _settings);
		Evaluate();
	}

	// Вызывается из общего тика «Плюс» (раз в ~2 секунды) — покрывает время суток и питание;
	// смена активного приложения реагирует мгновенно через хук выше, без опроса.
	public static void Tick()
	{
		if (_started)
		{
			Evaluate();
		}
	}

	private static void OnForegroundChanged(nint hook, uint eventType, nint hwnd, int idObject, int idChild, uint thread, uint time)
	{
		Evaluate();
	}

	private static string? ForegroundProcessName()
	{
		try
		{
			nint hwnd = Win32.GetForegroundWindow();
			if (hwnd == IntPtr.Zero)
			{
				return null;
			}
			Win32.GetWindowThreadProcessId(hwnd, out uint pid);
			if (pid == 0 || pid == _ownPid)
			{
				return null;
			}
			return Process.GetProcessById((int)pid).ProcessName;
		}
		catch
		{
			// Процесс мог уже закрыться между GetWindowThreadProcessId и GetProcessById — не критично, просто нет контекста сейчас.
			return null;
		}
	}

	private static SceneContext BuildContext()
	{
		PowerStatus power = SystemInformation.PowerStatus;
		bool hasBattery = !power.BatteryChargeStatus.HasFlag(BatteryChargeStatus.NoSystemBattery);
		bool onBattery = power.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline;
		return new SceneContext(DateTime.Now, ForegroundProcessName(), hasBattery, onBattery, power.BatteryLifePercent * 100.0);
	}

	private static void Evaluate()
	{
		if (_busy)
		{
			return;
		}
		try
		{
			SceneRule? rule = SceneEngine.Match(_settings, BuildContext());
			string? id = rule?.Id;
			if (id == _activeRuleId)
			{
				return;
			}
			if (DateTime.UtcNow - _lastApply < MinInterval)
			{
				return;
			}
			_lastApply = DateTime.UtcNow;
			_busy = true;
			try
			{
				SessionController? session = App.Current?.Session;
				if (session != null)
				{
					if (rule != null)
					{
						Apply(session, rule);
					}
					else
					{
						Revert(session);
					}
				}
				_activeRuleId = id;
			}
			finally
			{
				_busy = false;
			}
		}
		catch (Exception ex)
		{
			Log.Error("Сцены", ex);
		}
	}

	private static void Apply(SessionController session, SceneRule rule)
	{
		if (_baseline == null)
		{
			// Запоминаем состояние «до сцен» только при первом входе — чтобы вернуться именно к нему,
			// а не к промежуточному состоянию предыдущей сцены (если сцены сменяют друг друга без паузы).
			_baseline = new Baseline
			{
				ThemeName = AppBridge.NameOf(AppBridge.ActiveProfile),
				BarVisible = session.IsBarVisible,
				DockVisible = session.IsDockVisible,
				EffectsPaused = session.IsWallpaperPaused
			};
		}
		ApplyAspects(session, rule.ThemeName, rule.BarVisible, rule.DockVisible, rule.EffectsPaused);
		session.Announce("🎬", Loc.T("Сцена"), rule.Name.Trim().Length > 0 ? rule.Name : Loc.T("включена"));
	}

	private static void Revert(SessionController session)
	{
		Baseline? baseline = _baseline;
		_baseline = null;
		if (baseline == null)
		{
			return;
		}
		ApplyAspects(session, baseline.ThemeName, baseline.BarVisible, baseline.DockVisible, baseline.EffectsPaused);
	}

	private static void ApplyAspects(SessionController session, string? themeName, bool? barVisible, bool? dockVisible, bool? effectsPaused)
	{
		if (!string.IsNullOrWhiteSpace(themeName) && !string.Equals(AppBridge.NameOf(AppBridge.ActiveProfile), themeName, StringComparison.CurrentCultureIgnoreCase))
		{
			object? profile = AppBridge.Themes().FirstOrDefault(t => string.Equals(t.Name, themeName, StringComparison.CurrentCultureIgnoreCase)).Profile;
			if (profile != null)
			{
				_ = AppBridge.ApplyAsync(profile);
			}
			else
			{
				Log.Warn("Сцены: тема «" + themeName + "» не найдена");
			}
		}
		if (barVisible.HasValue && barVisible.Value != session.IsBarVisible)
		{
			session.ToggleBar();
		}
		if (dockVisible.HasValue && dockVisible.Value != session.IsDockVisible)
		{
			session.ToggleDock();
		}
		if (effectsPaused.HasValue && effectsPaused.Value != session.IsWallpaperPaused)
		{
			session.ToggleWallpaperPause();
		}
	}

	private static void RegisterEnglish()
	{
		if (_locReady)
		{
			return;
		}
		_locReady = true;
		Loc.AddEnglish(("Сцена", "Scene"), ("включена", "on"));
	}
}
