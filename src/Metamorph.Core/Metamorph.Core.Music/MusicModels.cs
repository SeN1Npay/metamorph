using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Metamorph.Core.Music;

public sealed class MusicTrack
{
	public string Id { get; init; } = "";
	public string AlbumId { get; init; } = "";
	public string Title { get; init; } = "";
	public string Version { get; init; } = "";
	public IReadOnlyList<string> Artists { get; init; } = Array.Empty<string>();
	// id исполнителей Яндекса в том же порядке, что и Artists. У локальных треков и старых сохранённых записей — пусто,
	// поэтому длина может не совпадать с Artists: id берётся только если он есть для этого индекса.
	public IReadOnlyList<string> ArtistIds { get; init; } = Array.Empty<string>();
	public string AlbumTitle { get; init; } = "";
	public TimeSpan Duration { get; init; }
	public string? CoverUri { get; init; }
	public bool Explicit { get; init; }
	public bool Available { get; init; } = true;
	// Жанр альбома (rock, pop, electronics…) и громкость по EBU R128 (LUFS) — для реакций Меты и выравнивания.
	public string Genre { get; init; } = "";
	public double? Loudness { get; init; }

	public string ArtistText => string.Join(", ", Artists);

	// id исполнителя с номером index или "" — если id неизвестен.
	public string ArtistIdAt(int index) => index >= 0 && index < ArtistIds.Count ? (ArtistIds[index] ?? "") : "";

	public string FullTitle => string.IsNullOrWhiteSpace(Version) ? Title : (Title + " (" + Version + ")");

	// «id:albumId» — формат, который ждут rotor, лайки и download-info.
	public string Key => string.IsNullOrEmpty(AlbumId) ? Id : (Id + ":" + AlbumId);

	public string? Cover(int size) => YandexCovers.Url(CoverUri, size);
}

// Разбиение строки исполнителей из тегов файла («A, B», «A feat. B», «A ft. B», «A (feat. B)», «A; B», «A / B», «A vs. B»)
// на отдельные имена. Яндекс отдаёт исполнителей списком, поэтому для его треков разбиение не нужно.
// «&» и «и» не считаются разделителями: это часть названий групп («Simon & Garfunkel»).
public static class ArtistNames
{
	private static readonly Regex Separators = new Regex(@"\s*[,;]\s*|\s+/\s+|\s*[\(\[]?\s*\b(?:feat|ft|featuring|vs)\b\.?\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	public static IReadOnlyList<string> Split(string? text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return Array.Empty<string>();
		}
		List<string> result = new List<string>();
		foreach (string raw in Separators.Split(text))
		{
			string name = raw.Trim().Trim('(', ')', '[', ']').Trim();
			if (name.Length > 0 && !result.Contains(name, StringComparer.CurrentCultureIgnoreCase))
			{
				result.Add(name);
			}
		}
		if (result.Count == 0)
		{
			result.Add(text.Trim());
		}
		return result;
	}

	// Инициалы для заглушки аватарки, когда у исполнителя нет фото: «seen twice» → «ST», «Кино» → «К», «$uicideboy$» → «U».
	// Без букв и цифр — нота.
	public static string Initials(string? name)
	{
		List<char> letters = new List<char>();
		foreach (string word in (name ?? "").Split(new[] { ' ', '-', '_', '.', '/', '&', ',' }, StringSplitOptions.RemoveEmptyEntries))
		{
			foreach (char ch in word)
			{
				if (char.IsLetterOrDigit(ch))
				{
					letters.Add(char.ToUpper(ch, System.Globalization.CultureInfo.CurrentCulture));
					break;
				}
			}
			if (letters.Count == 2)
			{
				break;
			}
		}
		return letters.Count == 0 ? "♪" : new string(letters.ToArray());
	}
}

public enum CollectionKind
{
	Playlist,
	Album,
	Artist
}

public sealed class MusicCollection
{
	public CollectionKind Kind { get; init; }
	// Альбом и исполнитель — их id; плейлист — kind (номер плейлиста у владельца OwnerUid).
	public string Id { get; init; } = "";
	public string OwnerUid { get; init; } = "";
	public string Title { get; init; } = "";
	public string Subtitle { get; init; } = "";
	public string? CoverUri { get; init; }
	public int TrackCount { get; init; }
	// Только для альбомов: тип релиза Яндекса ("" — обычный альбом, "single", "compilation", "podcast"…) и год.
	public string AlbumType { get; init; } = "";
	public string Year { get; init; } = "";

	public bool IsSingle => Kind == CollectionKind.Album && string.Equals(AlbumType, "single", StringComparison.OrdinalIgnoreCase);

	public string? Cover(int size) => YandexCovers.Url(CoverUri, size);
}

// Страница исполнителя: шапка, популярные треки, альбомы, синглы, сборники с его участием и похожие исполнители.
// Пустые списки — нормальное состояние (Яндекс не прислал раздел): страница просто его не показывает.
public sealed class MusicArtistPage
{
	public MusicCollection? Artist { get; init; }
	public IReadOnlyList<MusicTrack> PopularTracks { get; init; } = Array.Empty<MusicTrack>();
	public IReadOnlyList<MusicCollection> Albums { get; init; } = Array.Empty<MusicCollection>();
	public IReadOnlyList<MusicCollection> Singles { get; init; } = Array.Empty<MusicCollection>();
	public IReadOnlyList<MusicCollection> AlsoAlbums { get; init; } = Array.Empty<MusicCollection>();
	public IReadOnlyList<MusicCollection> Similar { get; init; } = Array.Empty<MusicCollection>();

	public bool IsEmpty => Artist == null && PopularTracks.Count == 0 && Albums.Count == 0 && Singles.Count == 0 && AlsoAlbums.Count == 0 && Similar.Count == 0;

	// Делит релизы на альбомы и синглы, сохраняя исходный порядок (Яндекс уже сортирует по году).
	public static (List<MusicCollection> Albums, List<MusicCollection> Singles) Split(IEnumerable<MusicCollection> releases)
	{
		List<MusicCollection> albums = new List<MusicCollection>();
		List<MusicCollection> singles = new List<MusicCollection>();
		HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
		foreach (MusicCollection c in releases)
		{
			if (c.Id.Length == 0 || !seen.Add(c.Id))
			{
				continue;
			}
			(c.IsSingle ? singles : albums).Add(c);
		}
		return (albums, singles);
	}
}

public sealed class MusicAccount
{
	public string Uid { get; init; } = "";
	public string Login { get; init; } = "";
	public string DisplayName { get; init; } = "";
	public bool HasPlus { get; init; }
}

public sealed class MusicSearchResult
{
	public IReadOnlyList<MusicTrack> Tracks { get; init; } = Array.Empty<MusicTrack>();
	public IReadOnlyList<MusicCollection> Albums { get; init; } = Array.Empty<MusicCollection>();
	public IReadOnlyList<MusicCollection> Artists { get; init; } = Array.Empty<MusicCollection>();
	public IReadOnlyList<MusicCollection> Playlists { get; init; } = Array.Empty<MusicCollection>();
}

public static class YandexCovers
{
	// Яндекс отдаёт «avatars.yandex.net/get-music-content/.../%%» — %% заменяется размером.
	public static string? Url(string? uri, int size)
	{
		if (string.IsNullOrWhiteSpace(uri))
		{
			return null;
		}
		string text = uri.Trim().Replace("%%", size + "x" + size);
		if (text.StartsWith("//", StringComparison.Ordinal))
		{
			return "https:" + text;
		}
		return text.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? text : ("https://" + text);
	}
}
