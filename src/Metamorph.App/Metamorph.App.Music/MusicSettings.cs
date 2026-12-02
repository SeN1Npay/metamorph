using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Metamorph.Core.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Music;

internal enum MusicBackdrop
{
	Theme,
	Amoled,
	Dark,
	Light
}

// %AppData%\Metamorph\music.json — отдельно от settings.json.
internal sealed class MusicSettings
{
	// Токен Яндекса, зашифрованный DPAPI (Secrets.Protect).
	public string? YandexTokenProtected { get; set; }

	// Воспроизведение
	public int PreferredKbps { get; set; } = 320;
	public bool ReportPlayback { get; set; } = true;
	public double Volume { get; set; } = 0.8;
	public bool Shuffle { get; set; }
	public RepeatMode Repeat { get; set; }
	public double PlaybackRate { get; set; } = 1.0;
	public bool RememberSpeed { get; set; } = true;
	public bool SmoothFade { get; set; } = true;
	public bool ResumeOnStart { get; set; } = true;
	public bool MetaAnnounce { get; set; }

	// Моя волна
	public string WaveMood { get; set; } = "all";
	public string WaveDiversity { get; set; } = "default";

	// Оформление
	public MusicBackdrop Backdrop { get; set; } = MusicBackdrop.Theme;
	public string? AccentHex { get; set; }
	public int CrossfadeSeconds { get; set; }
	public bool Normalize { get; set; }
	public bool BlurCover { get; set; } = true;
	public int CoverRadius { get; set; } = 8;
	public int RowDensity { get; set; } = 1;
	public bool ShowNumbers { get; set; } = true;
	public bool CompactNav { get; set; }
	public double UiScale { get; set; } = 1.0;
	public string CoverShape { get; set; } = "Auto";
	// 0 — нет, 1 — размытая обложка, 2 — аврора, 3 — обложка + аврора
	public int BackdropStyle { get; set; } = 3;
	public bool DynamicColor { get; set; } = true;
	public bool WavyProgress { get; set; } = true;
	public bool Visualizer { get; set; } = true;
	public bool FancyPlay { get; set; } = true;
	public bool FloatingBar { get; set; } = true;

	// Окно и мини-плеер
	public string? LastSection { get; set; }
	public bool QueueOpen { get; set; }
	public string DrawerTab { get; set; } = "queue";
	public double Width { get; set; } = 1240.0;
	public double Height { get; set; } = 800.0;
	public bool MiniTopmost { get; set; } = true;
	public double? MiniLeft { get; set; }
	public double? MiniTop { get; set; }

	// Последняя очередь («продолжить с места»)
	public List<MusicTrackRecord>? SavedQueue { get; set; }
	public double SavedPosition { get; set; }
	public string? SavedSource { get; set; }
}

internal static class MusicSettingsStore
{
	private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
	};

	public static string Root => App.Current.Services.Paths.Root;

	private static string FilePath => Path.Combine(Root, "music.json");

	public static MusicSettings Load()
	{
		return Read<MusicSettings>(FilePath) ?? new MusicSettings();
	}

	public static void Save(MusicSettings settings)
	{
		Write(FilePath, settings);
	}

	public static T? Read<T>(string path) where T : class
	{
		try
		{
			if (File.Exists(path))
			{
				return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка: " + Path.GetFileName(path) + " не прочитан — " + ex.Message);
			SafeFile.Preserve(path);
		}
		return null;
	}

	public static void Write<T>(string path, T value)
	{
		try
		{
			string tmp = path + ".tmp";
			File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options));
			File.Move(tmp, path, overwrite: true);
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка: " + Path.GetFileName(path) + " не сохранён — " + ex.Message);
		}
	}
}
