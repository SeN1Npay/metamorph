using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;
using Metamorph.Core.Services;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace Metamorph.App.Music;

internal sealed class LocalTrackRecord
{
	public string Path { get; set; } = "";
	public string Title { get; set; } = "";
	public string Artist { get; set; } = "";
	public string Album { get; set; } = "";
	public double Seconds { get; set; }
}

internal sealed class LocalMusicStore
{
	public List<string> Folders { get; set; } = new List<string>();
	public List<LocalTrackRecord> Tracks { get; set; } = new List<LocalTrackRecord>();
	public List<string> Favorites { get; set; } = new List<string>();
}

// Музыка с компьютера: папки с MP3/FLAC/M4A/WAV/OGG/OPUS, теги через Windows, текст из .lrc рядом с файлом.
// Треки играют в том же плеере и без входа в Яндекс; «лайки» хранятся локально.
internal static class LocalMusic
{
	public const string Prefix = "local:";

	private static readonly HashSet<string> Extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mp3", ".flac", ".m4a", ".aac", ".wav", ".ogg", ".opus", ".wma" };

	private static LocalMusicStore? _store;

	private static List<MusicTrack>? _tracks;

	private static string FilePath => System.IO.Path.Combine(MusicSettingsStore.Root, "local-music.json");

	private static LocalMusicStore Store => _store ??= MusicSettingsStore.Read<LocalMusicStore>(FilePath) ?? new LocalMusicStore();

	public static IReadOnlyList<string> Folders => Store.Folders;

	public static IReadOnlyList<MusicTrack> Tracks => _tracks ??= Store.Tracks.Select(ToTrack).ToList();

	public static bool IsScanning { get; private set; }

	public static bool IsLocal(MusicTrack? track) => track != null && track.Id.StartsWith(Prefix, StringComparison.Ordinal);

	public static string PathOf(MusicTrack track) => track.Id.Substring(Prefix.Length);

	public static Uri UriOf(MusicTrack track) => new Uri(PathOf(track));

	private static MusicTrack ToTrack(LocalTrackRecord r) => new MusicTrack
	{
		Id = Prefix + r.Path,
		Title = r.Title,
		Artists = r.Artist.Length > 0 ? new[] { r.Artist } : Array.Empty<string>(),
		AlbumTitle = r.Album,
		Duration = TimeSpan.FromSeconds(Math.Max(0.0, r.Seconds)),
		Available = true
	};

	public static bool IsFavorite(MusicTrack track) => Store.Favorites.Contains(PathOf(track), StringComparer.OrdinalIgnoreCase);

	public static void ToggleFavorite(MusicTrack track)
	{
		string path = PathOf(track);
		if (Store.Favorites.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase)) == 0)
		{
			Store.Favorites.Add(path);
		}
		Save();
	}

	public static MusicLyrics? LyricsFor(MusicTrack track)
	{
		try
		{
			string path = PathOf(track);
			foreach (string ext in new[] { ".lrc", ".txt" })
			{
				string candidate = System.IO.Path.ChangeExtension(path, ext);
				if (File.Exists(candidate))
				{
					return LyricsParser.Parse(File.ReadAllText(candidate), Loc.T("Файл рядом с треком"));
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Локальная музыка: текст — " + ex.Message);
		}
		return null;
	}

	public static void AddFolder(string folder)
	{
		if (!Store.Folders.Contains(folder, StringComparer.OrdinalIgnoreCase))
		{
			Store.Folders.Add(folder);
			Save();
		}
	}

	public static void ClearFolders()
	{
		Store.Folders.Clear();
		Store.Tracks.Clear();
		_tracks = null;
		Save();
	}

	public static async Task<int> RescanAsync()
	{
		if (IsScanning)
		{
			return Store.Tracks.Count;
		}
		IsScanning = true;
		try
		{
			List<string> folders = Store.Folders.ToList();
			Dictionary<string, LocalTrackRecord> known = new Dictionary<string, LocalTrackRecord>(StringComparer.OrdinalIgnoreCase);
			foreach (LocalTrackRecord r in Store.Tracks)
			{
				known[r.Path] = r;
			}
			List<string> files = await Task.Run(() => folders.Where(Directory.Exists).SelectMany(f => Directory.EnumerateFiles(f, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })).Where(p => Extensions.Contains(System.IO.Path.GetExtension(p))).Distinct(StringComparer.OrdinalIgnoreCase).Take(20000).ToList());
			List<LocalTrackRecord> result = new List<LocalTrackRecord>();
			int tagged = 0;
			foreach (string path in files)
			{
				if (known.TryGetValue(path, out LocalTrackRecord? existing))
				{
					result.Add(existing);
					continue;
				}
				LocalTrackRecord record = FromName(path);
				if (tagged++ < 4000)
				{
					await ReadTagsAsync(record);
				}
				result.Add(record);
			}
			Store.Tracks = result.OrderBy(r => r.Artist, StringComparer.CurrentCultureIgnoreCase).ThenBy(r => r.Album, StringComparer.CurrentCultureIgnoreCase).ThenBy(r => r.Path, StringComparer.CurrentCultureIgnoreCase).ToList();
			_tracks = null;
			Save();
			Log.Info("Локальная музыка: " + result.Count + " треков");
			return result.Count;
		}
		finally
		{
			IsScanning = false;
		}
	}

	private static async Task ReadTagsAsync(LocalTrackRecord record)
	{
		try
		{
			StorageFile file = await StorageFile.GetFileFromPathAsync(record.Path).AsTask().ConfigureAwait(false);
			MusicProperties props = await file.Properties.GetMusicPropertiesAsync().AsTask().ConfigureAwait(false);
			if (!string.IsNullOrWhiteSpace(props.Title))
			{
				record.Title = props.Title.Trim();
			}
			if (!string.IsNullOrWhiteSpace(props.Artist))
			{
				record.Artist = props.Artist.Trim();
			}
			if (!string.IsNullOrWhiteSpace(props.Album))
			{
				record.Album = props.Album.Trim();
			}
			record.Seconds = props.Duration.TotalSeconds;
		}
		catch (Exception)
		{
		}
	}

	// «03 - Artist - Title.mp3» → Artist / Title; альбом — имя папки.
	private static LocalTrackRecord FromName(string path)
	{
		string name = Regex.Replace(System.IO.Path.GetFileNameWithoutExtension(path), "^\\s*\\d{1,3}\\s*[-._)]\\s*", "").Replace('_', ' ').Trim();
		string artist = "";
		int dash = name.IndexOf(" - ", StringComparison.Ordinal);
		if (dash > 0)
		{
			artist = name.Substring(0, dash).Trim();
			name = name.Substring(dash + 3).Trim();
		}
		return new LocalTrackRecord
		{
			Path = path,
			Title = name.Length > 0 ? name : System.IO.Path.GetFileName(path),
			Artist = artist,
			Album = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(path)) ?? ""
		};
	}

	private static void Save()
	{
		MusicSettingsStore.Write(FilePath, Store);
	}
}
