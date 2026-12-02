using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using Metamorph.App.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

internal sealed class DyslexiaFontSettings
{
	public bool Enabled { get; set; }
}

// Переключатель «шрифт для дислексии»: подменяет общий ключ ресурса AppFontFamily (его слушает каждый TextBlock/Control
// через DynamicResource — см. ThemeFontResources.cs) на widely-доступный системный шрифт без засечек с крупным
// расстоянием между буквами. Никакого ИИ и оверлея строки — просто подмена шрифта текста самого Metamorph.
internal static class DyslexiaFontService
{
	// Готового OpenDyslexic на диске пользователя обычно нет — а эта гарнитура у всех уже стоит в Windows
	// и заметно легче читается, чем узкая Segoe UI.
	private const string DyslexiaFont = "Comic Sans MS";

	private static DyslexiaFontSettings _settings = new DyslexiaFontSettings();

	private static object? _previousFont;

	private static bool _applied;

	private static string FilePath => Path.Combine(MusicSettingsStore.Root, "dyslexia-font.json");

	public static bool Enabled => _settings.Enabled;

	/// <summary>Шрифт для дислексии сейчас стоит в AppFontFamily.</summary>
	public static bool IsApplied => _applied && _settings.Enabled;

	/// <summary>Тема сменила свой шрифт, пока включён шрифт для дислексии: запоминаем его, чтобы вернуть при выключении.</summary>
	public static void RememberUnderlyingFont(object font)
	{
		_previousFont = font;
	}

	public static void Start()
	{
		_settings = MusicSettingsStore.Read<DyslexiaFontSettings>(FilePath) ?? new DyslexiaFontSettings();
		if (_settings.Enabled)
		{
			ApplyFont(DyslexiaFont);
		}
	}

	public static void SetEnabled(bool enabled)
	{
		if (enabled == _settings.Enabled)
		{
			return;
		}
		_settings.Enabled = enabled;
		MusicSettingsStore.Write(FilePath, _settings);
		if (enabled)
		{
			ApplyFont(DyslexiaFont);
		}
		else
		{
			Restore();
		}
	}

	private static void ApplyFont(string fontName)
	{
		try
		{
			ResourceDictionary? resources = Application.Current?.Resources;
			if (resources == null)
			{
				return;
			}
			if (!_applied)
			{
				// Запоминаем, что было до нас (чужое значение — возможно, глобальная тема шрифта), чтобы вернуть его при выключении.
				_previousFont = resources.Contains("AppFontFamily") ? resources["AppFontFamily"] : null;
				_applied = true;
			}
			resources["AppFontFamily"] = new FontFamily(fontName);
		}
		catch (Exception ex)
		{
			Log.Warn("Шрифт для дислексии: не удалось применить — " + ex.Message);
		}
	}

	private static void Restore()
	{
		try
		{
			ResourceDictionary? resources = Application.Current?.Resources;
			if (resources == null)
			{
				return;
			}
			resources["AppFontFamily"] = _previousFont ?? new FontFamily("Segoe UI");
			_applied = false;
			_previousFont = null;
		}
		catch (Exception ex)
		{
			Log.Warn("Шрифт для дислексии: не удалось вернуть прежний шрифт — " + ex.Message);
		}
	}
}
