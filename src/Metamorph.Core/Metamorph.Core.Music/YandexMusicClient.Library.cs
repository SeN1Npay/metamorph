using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Metamorph.Core.Music;

// Страница исполнителя, лайк исполнителя и сохранение очереди как плейлиста (неофициальный API, формат как в открытых клиентах).
public sealed partial class YandexMusicClient
{
	// brief-info: шапка, популярные треки, альбомы (первые), сборники с участием и похожие исполнители.
	// direct-albums: полная дискография по годам — если запрос не прошёл, берём альбомы из brief-info.
	public async Task<MusicArtistPage> GetArtistPageAsync(string artistId, CancellationToken ct = default)
	{
		Task<IReadOnlyList<MusicCollection>?> discography = TryGetArtistAlbumsAsync(artistId, ct);
		JsonElement r = await GetAsync("/artists/" + Uri.EscapeDataString(artistId) + "/brief-info", ct).ConfigureAwait(false);
		JsonElement a = Obj(r, "artist");
		MusicCollection? artist = a.ValueKind == JsonValueKind.Object ? ParseArtist(a) : null;
		if (artist != null && artist.Id.Length == 0)
		{
			artist = null;
		}
		IReadOnlyList<MusicCollection> releases = await discography.ConfigureAwait(false)
			?? Arr(r, "albums").Select(ParseAlbum).Where(x => x.Id.Length > 0).ToList();
		(List<MusicCollection> albums, List<MusicCollection> singles) = MusicArtistPage.Split(releases);
		HashSet<string> own = new HashSet<string>(releases.Select(x => x.Id), StringComparer.Ordinal);
		return new MusicArtistPage
		{
			Artist = artist,
			PopularTracks = Arr(r, "popularTracks").Select(ParseTrack).Where(t => t.Id.Length > 0).ToList(),
			Albums = albums,
			Singles = singles,
			// Сборники и чужие релизы с участием исполнителя; свои релизы второй раз не показываем.
			AlsoAlbums = Arr(r, "alsoAlbums").Select(ParseAlbum).Where(x => x.Id.Length > 0 && !own.Contains(x.Id)).ToList(),
			Similar = Arr(r, "similarArtists").Select(ParseArtist).Where(x => x.Id.Length > 0 && x.Id != artistId).ToList()
		};
	}

	public async Task<IReadOnlyList<MusicCollection>> GetArtistAlbumsAsync(string artistId, CancellationToken ct = default)
	{
		JsonElement r = await GetAsync("/artists/" + Uri.EscapeDataString(artistId) + "/direct-albums?page=0&page-size=50&sort-by=year", ct).ConfigureAwait(false);
		return Arr(r, "albums").Select(ParseAlbum).Where(x => x.Id.Length > 0).ToList();
	}

	private async Task<IReadOnlyList<MusicCollection>?> TryGetArtistAlbumsAsync(string artistId, CancellationToken ct)
	{
		try
		{
			return await GetArtistAlbumsAsync(artistId, ct).ConfigureAwait(false);
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			// Дискография — дополнение к странице: без неё покажем альбомы из brief-info
			// (ошибку входа всё равно покажет основной запрос brief-info).
			return null;
		}
	}

	public async Task<IReadOnlyList<string>> GetLikedArtistIdsAsync(CancellationToken ct = default)
	{
		return (await GetLikedArtistsAsync(ct).ConfigureAwait(false)).Select(a => a.Id).ToList();
	}

	// Лайк исполнителя: POST /users/{uid}/likes/artists/add (artist-id). Старые сборки API принимают только
	// add-multiple с artist-ids — на ошибку запроса (не авторизации) пробуем его.
	public async Task SetArtistLikeAsync(string artistId, bool like, CancellationToken ct = default)
	{
		string uid = await UidAsync(ct).ConfigureAwait(false);
		string basePath = "/users/" + uid + "/likes/artists/";
		if (!like)
		{
			await PostFormAsync(basePath + "remove", new[]
			{
				new KeyValuePair<string, string>("artist-id", artistId),
				new KeyValuePair<string, string>("artist-ids", artistId)
			}, ct).ConfigureAwait(false);
			return;
		}
		try
		{
			await PostFormAsync(basePath + "add", new[]
			{
				new KeyValuePair<string, string>("artist-id", artistId)
			}, ct).ConfigureAwait(false);
		}
		catch (HttpRequestException)
		{
			await PostFormAsync(basePath + "add-multiple", new[]
			{
				new KeyValuePair<string, string>("artist-ids", artistId)
			}, ct).ConfigureAwait(false);
		}
	}

	// Новый приватный плейлист из треков (очередь → «Сохранить как плейлист»). Локальные файлы и треки без id пропускаются.
	// Возвращает созданный плейлист; треки добавляются одним diff'ом в начало в исходном порядке.
	public async Task<MusicCollection> CreatePlaylistAsync(string title, IReadOnlyList<MusicTrack> tracks, CancellationToken ct = default)
	{
		string uid = await UidAsync(ct).ConfigureAwait(false);
		string name = string.IsNullOrWhiteSpace(title) ? "Metamorph" : title.Trim();
		JsonElement created = await PostFormAsync("/users/" + uid + "/playlists/create", new[]
		{
			new KeyValuePair<string, string>("title", name),
			new KeyValuePair<string, string>("visibility", "private")
		}, ct).ConfigureAwait(false);
		MusicCollection playlist = ParsePlaylist(created);
		if (playlist.Id.Length == 0)
		{
			throw new HttpRequestException("Яндекс Музыка не вернула созданный плейлист.");
		}
		List<MusicTrack> list = tracks.Where(IsServiceTrack).ToList();
		if (list.Count == 0)
		{
			return playlist;
		}
		string revision = Str(created, "revision");
		string diff = PlaylistInsertDiff(list, 0);
		await PostFormAsync("/users/" + uid + "/playlists/" + Uri.EscapeDataString(playlist.Id) + "/change-relative", new[]
		{
			new KeyValuePair<string, string>("kind", playlist.Id),
			new KeyValuePair<string, string>("diff", diff),
			new KeyValuePair<string, string>("revision", revision.Length > 0 ? revision : "1")
		}, ct).ConfigureAwait(false);
		return new MusicCollection
		{
			Kind = CollectionKind.Playlist,
			Id = playlist.Id,
			OwnerUid = playlist.OwnerUid.Length > 0 ? playlist.OwnerUid : uid,
			Title = playlist.Title.Length > 0 ? playlist.Title : name,
			Subtitle = playlist.Subtitle,
			CoverUri = playlist.CoverUri,
			TrackCount = list.Count
		};
	}

	// diff для change-relative: [{"op":"insert","at":0,"tracks":[{"id":"…","albumId":"…"}, …]}].
	public static string PlaylistInsertDiff(IReadOnlyList<MusicTrack> tracks, int at)
	{
		return JsonSerializer.Serialize(new object[]
		{
			new Dictionary<string, object>
			{
				["op"] = "insert",
				["at"] = at,
				["tracks"] = tracks.Select(t => new Dictionary<string, string> { ["id"] = t.Id, ["albumId"] = t.AlbumId }).ToArray()
			}
		});
	}

	// Трек Яндекса: числовой id и альбом. У локальных файлов id начинается с «local:», у старых записей нет альбома.
	public static bool IsServiceTrack(MusicTrack t)
	{
		return t.Id.Length > 0 && t.AlbumId.Length > 0 && t.Id.All(char.IsDigit);
	}
}
