using System;
using System.Collections.Generic;

namespace Metamorph.Core.Music;

public sealed class MusicTrack
{
	public string Id { get; init; } = "";
	public string AlbumId { get; init; } = "";
	public string Title { get; init; } = "";
	public string Version { get; init; } = "";
	public IReadOnlyList<string> Artists { get; init; } = Array.Empty<string>();
	public string AlbumTitle { get; init; } = "";
	public TimeSpan Duration { get; init; }
	public string? CoverUri { get; init; }
	public bool Explicit { get; init; }
	public bool Available { get; init; } = true;
	// Жанр альбома (rock, pop, electronics…) и громкость по EBU R128 (LUFS) — для реакций Меты и выравнивания.
	public string Genre { get; init; } = "";
	public double? Loudness { get; init; }

	public string ArtistText => string.Join(", ", Artists);

	public string FullTitle => string.IsNullOrWhiteSpace(Version) ? Title : (Title + " (" + Version + ")");

	// «id:albumId» — формат, который ждут rotor, лайки и download-info.
	public string Key => string.IsNullOrEmpty(AlbumId) ? Id : (Id + ":" + AlbumId);

	public string? Cover(int size) => YandexCovers.Url(CoverUri, size);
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

	public string? Cover(int size) => YandexCovers.Url(CoverUri, size);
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
