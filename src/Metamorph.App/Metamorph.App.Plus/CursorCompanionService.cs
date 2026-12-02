using System;
using System.IO;
using System.Windows.Media;
using Metamorph.App.Music;
using Metamorph.Core.Models;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// Хранит включённость курсор-компаньона и управляет жизненным циклом окна CursorCompanion.
// Настройки — свой JSON-файл, как у SceneService (MusicSettingsStore — общий для всех фич Плюс).
internal static class CursorCompanionService
{
	private static CursorCompanionSettings _settings = new CursorCompanionSettings();

	private static CursorCompanion? _window;

	private static string FilePath => Path.Combine(MusicSettingsStore.Root, "cursor-companion.json");

	public static CursorCompanionSettings Settings => _settings;

	public static void Start()
	{
		_settings = MusicSettingsStore.Read<CursorCompanionSettings>(FilePath) ?? new CursorCompanionSettings();
		Apply();
	}

	public static void Save()
	{
		MusicSettingsStore.Write(FilePath, _settings);
		Apply();
	}

	// Акцент меняется редко (при смене темы) — достаточно обновлять раз в тик «Плюс» (~2 с), без отдельного хука.
	public static void Tick()
	{
		if (_window != null)
		{
			_window.Accent = CurrentAccent();
		}
	}

	public static void Stop()
	{
		_window?.StopAndClose();
		_window = null;
	}

	private static void Apply()
	{
		if (_settings.Enabled && _window == null)
		{
			try
			{
				_window = new CursorCompanion { Accent = CurrentAccent() };
				_window.Start();
			}
			catch (Exception ex)
			{
				Log.Error("Курсор-компаньон", ex);
				_window = null;
			}
		}
		else if (!_settings.Enabled && _window != null)
		{
			_window.StopAndClose();
			_window = null;
		}
	}

	private static Color CurrentAccent()
	{
		try
		{
			ThemeProfile? active = App.Current?.Session?.Active;
			if (active != null)
			{
				return (Color)ColorConverter.ConvertFromString(active.Palette.Accent);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Курсор-компаньон: цвет акцента — " + ex.Message);
		}
		return Color.FromRgb(203, 166, 247);
	}
}
