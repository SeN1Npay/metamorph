using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Metamorph.Core.Music;

// Блок главной: «Для вас», «Новые релизы», «Чарт» и т. д.
public sealed class MusicHomeBlock
{
	public string Type { get; init; } = "";

	public string Title { get; init; } = "";

	public IReadOnlyList<MusicTrack> Tracks { get; init; } = Array.Empty<MusicTrack>();

	public IReadOnlyList<MusicCollection> Collections { get; init; } = Array.Empty<MusicCollection>();
}

public readonly record struct LyricLine(TimeSpan? Time, string Text);

public sealed class MusicLyrics
{
	public bool Synced { get; init; }

	public IReadOnlyList<LyricLine> Lines { get; init; } = Array.Empty<LyricLine>();

	public string Source { get; init; } = "";
}

// Разбор LRC («[01:23.45] текст») и обычного текста.
public static class LyricsParser
{
	private static readonly Regex TimeTag = new Regex("\\[(\\d{1,3}):(\\d{1,2})(?:[.:](\\d{1,3}))?\\]", RegexOptions.Compiled);

	private static readonly Regex MetaTag = new Regex("^\\[[A-Za-z#]+:.*\\]$", RegexOptions.Compiled);

	public static MusicLyrics Parse(string? text, string source = "")
	{
		List<LyricLine> lines = new List<LyricLine>();
		bool synced = false;
		foreach (string raw in (text ?? "").Replace("\r", "").Split('\n'))
		{
			string line = raw.Trim();
			MatchCollection tags = TimeTag.Matches(line);
			if (tags.Count > 0 && tags[0].Index == 0)
			{
				string body = TimeTag.Replace(line, "").Trim();
				foreach (Match m in tags)
				{
					lines.Add(new LyricLine(ToTime(m), body));
				}
				synced = true;
				continue;
			}
			if (MetaTag.IsMatch(line))
			{
				continue;
			}
			lines.Add(new LyricLine(null, line));
		}
		if (synced)
		{
			lines = lines.Where(l => l.Time.HasValue).OrderBy(l => l.Time.GetValueOrDefault()).ToList();
		}
		while (lines.Count > 0 && lines[0].Text.Length == 0)
		{
			lines.RemoveAt(0);
		}
		while (lines.Count > 0 && lines[lines.Count - 1].Text.Length == 0)
		{
			lines.RemoveAt(lines.Count - 1);
		}
		return new MusicLyrics { Synced = synced, Lines = lines, Source = source };
	}

	private static TimeSpan ToTime(Match m)
	{
		int min = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
		int sec = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
		int ms = 0;
		if (m.Groups[3].Success)
		{
			ms = int.Parse(m.Groups[3].Value.PadRight(3, '0').Substring(0, 3), CultureInfo.InvariantCulture);
		}
		return new TimeSpan(0, 0, min, sec, ms);
	}

	// Индекс строки, которая звучит в момент position (-1 — ещё не началась).
	public static int IndexAt(IReadOnlyList<LyricLine> lines, TimeSpan position)
	{
		int found = -1;
		for (int i = 0; i < lines.Count; i++)
		{
			TimeSpan? time = lines[i].Time;
			if (!time.HasValue)
			{
				continue;
			}
			if (time.Value > position)
			{
				break;
			}
			found = i;
		}
		return found;
	}
}

// Трек для сохранения в JSON (история, восстановление очереди).
public sealed class MusicTrackRecord
{
	public string Id { get; set; } = "";

	public string AlbumId { get; set; } = "";

	public string Title { get; set; } = "";

	public string Version { get; set; } = "";

	public List<string> Artists { get; set; } = new List<string>();

	// В старых файлах поля нет — тогда список пустой, и клик по исполнителю ищет его по имени.
	public List<string> ArtistIds { get; set; } = new List<string>();

	public string AlbumTitle { get; set; } = "";

	public long DurationMs { get; set; }

	public string? CoverUri { get; set; }

	public bool Explicit { get; set; }

	public static MusicTrackRecord From(MusicTrack t)
	{
		return new MusicTrackRecord
		{
			Id = t.Id,
			AlbumId = t.AlbumId,
			Title = t.Title,
			Version = t.Version,
			Artists = t.Artists.ToList(),
			ArtistIds = t.ArtistIds.ToList(),
			AlbumTitle = t.AlbumTitle,
			DurationMs = (long)t.Duration.TotalMilliseconds,
			CoverUri = t.CoverUri,
			Explicit = t.Explicit
		};
	}

	public MusicTrack ToTrack()
	{
		return new MusicTrack
		{
			Id = Id,
			AlbumId = AlbumId,
			Title = Title,
			Version = Version,
			Artists = (Artists ?? new List<string>()).ToArray(),
			ArtistIds = (ArtistIds ?? new List<string>()).ToArray(),
			AlbumTitle = AlbumTitle,
			Duration = TimeSpan.FromMilliseconds(DurationMs),
			CoverUri = CoverUri,
			Explicit = Explicit
		};
	}
}

public sealed class TrackStat
{
	public string Id { get; set; } = "";

	public string Title { get; set; } = "";

	public string Artist { get; set; } = "";

	public string? CoverUri { get; set; }

	public double Seconds { get; set; }

	public int Plays { get; set; }
}

// Локальная статистика прослушиваний и история (никуда не отправляется).
public sealed class MusicStats
{
	public const int HistoryLimit = 200;

	public double TotalSeconds { get; set; }

	public int Plays { get; set; }

	public DateTime Since { get; set; } = DateTime.Now;

	public Dictionary<string, double> ArtistSeconds { get; set; } = new Dictionary<string, double>();

	public Dictionary<string, TrackStat> Tracks { get; set; } = new Dictionary<string, TrackStat>();

	public List<MusicTrackRecord> History { get; set; } = new List<MusicTrackRecord>();

	// Прослушивание засчитывается, если сыграло не меньше половины трека или 30 секунд.
	public bool AddListen(MusicTrack t, double seconds)
	{
		if (double.IsNaN(seconds) || seconds < 1.0 || t.Id.Length == 0)
		{
			return false;
		}
		seconds = Math.Min(seconds, 3600.0);
		TotalSeconds += seconds;
		foreach (string artist in t.Artists.Where(a => a.Length > 0).Distinct())
		{
			ArtistSeconds[artist] = (ArtistSeconds.TryGetValue(artist, out double s) ? s : 0.0) + seconds;
		}
		if (!Tracks.TryGetValue(t.Id, out TrackStat? stat))
		{
			stat = new TrackStat { Id = t.Id };
			Tracks[t.Id] = stat;
		}
		stat.Title = t.FullTitle;
		stat.Artist = t.ArtistText;
		stat.CoverUri = t.CoverUri;
		stat.Seconds += seconds;
		double need = t.Duration > TimeSpan.Zero ? Math.Min(30.0, t.Duration.TotalSeconds * 0.5) : 30.0;
		if (seconds + 0.5 >= need)
		{
			stat.Plays++;
			Plays++;
			return true;
		}
		return false;
	}

	public void PushHistory(MusicTrack t)
	{
		if (t.Id.Length == 0)
		{
			return;
		}
		History.RemoveAll(r => r.Id == t.Id);
		History.Insert(0, MusicTrackRecord.From(t));
		if (History.Count > HistoryLimit)
		{
			History.RemoveRange(HistoryLimit, History.Count - HistoryLimit);
		}
	}

	public IReadOnlyList<KeyValuePair<string, double>> TopArtists(int count)
	{
		return ArtistSeconds.OrderByDescending(kv => kv.Value).Take(count).ToList();
	}

	public IReadOnlyList<TrackStat> TopTracks(int count)
	{
		return Tracks.Values.OrderByDescending(s => s.Plays).ThenByDescending(s => s.Seconds).Take(count).ToList();
	}

	public void Reset()
	{
		TotalSeconds = 0.0;
		Plays = 0;
		Since = DateTime.Now;
		ArtistSeconds.Clear();
		Tracks.Clear();
	}
}

// Варианты настроек «Моей волны» (ключ API → подпись).
public static class WaveOptions
{
	public static readonly (string Key, string Label)[] Moods =
	{
		("all", "Обычная"),
		("active", "Бодрая"),
		("fun", "Весёлая"),
		("calm", "Спокойная"),
		("sad", "Грустная")
	};

	public static readonly (string Key, string Label)[] Diversity =
	{
		("default", "Любая"),
		("favorite", "Любимое"),
		("discover", "Незнакомое"),
		("popular", "Популярное")
	};

	public static string LabelOf((string Key, string Label)[] options, string? key)
	{
		foreach ((string Key, string Label) o in options)
		{
			if (o.Key == key)
			{
				return o.Label;
			}
		}
		return options[0].Label;
	}
}

// Пресеты скорости воспроизведения.
public static class SpeedPresets
{
	public static readonly (string Name, double Rate)[] All =
	{
		("Daycore", 0.8),
		("Slowed", 0.85),
		("Обычно", 1.0),
		("Speed up", 1.15),
		("Nightcore", 1.25)
	};

	public static string Describe(double rate)
	{
		foreach ((string Name, double Rate) p in All)
		{
			if (Math.Abs(p.Rate - rate) < 0.004)
			{
				return p.Rate == 1.0 ? "1×" : p.Name;
			}
		}
		return rate.ToString("0.##", CultureInfo.InvariantCulture) + "×";
	}

	public static double Clamp(double rate) => Math.Round(Math.Clamp(rate, 0.5, 2.0), 2);
}
