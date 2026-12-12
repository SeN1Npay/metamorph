using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace Metamorph.Core.Music;

public sealed class YandexAuthException : Exception
{
	public YandexAuthException(string message)
		: base(message)
	{
	}
}

// Клиент неофициального API Яндекс Музыки (api.music.yandex.net) — формат запросов как в открытых
// клиентах. Всё, что может сломаться при изменениях на стороне Яндекса, — здесь.
public sealed partial class YandexMusicClient : IDisposable
{
	public const string ApiBase = "https://api.music.yandex.net";

	// client_id приложения Яндекс Музыки, которым пользуются открытые клиенты для входа по OAuth.
	public const string OAuthClientId = "23cabbbdc6cd418abb4b39c32c41195d";

	public const string WaveStation = "user:onyourwave";

	private const string SignSalt = "XGRlBW9FXlekgbPrRHuSiA";

	private const string From = "desktop_win-home-playlist_of_the_day-playlist-default";

	private readonly HttpClient _http;

	private string? _waveBatchId;

	public static string OAuthUrl => "https://oauth.yandex.ru/authorize?response_type=token&client_id=" + OAuthClientId;

	public MusicAccount? Account { get; private set; }

	public YandexMusicClient(string token, HttpMessageHandler? handler = null)
	{
		_http = handler == null ? new HttpClient() : new HttpClient(handler);
		_http.Timeout = TimeSpan.FromSeconds(20.0);
		_http.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "OAuth " + token.Trim());
		_http.DefaultRequestHeaders.TryAddWithoutValidation("X-Yandex-Music-Client", "YandexMusicAndroid/24023621");
		_http.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "ru");
		_http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Yandex-Music-API");
	}

	// Принимает и сам токен, и адрес страницы после входа («...#access_token=...&token_type=...»).
	public static string? ExtractToken(string? input)
	{
		if (string.IsNullOrWhiteSpace(input))
		{
			return null;
		}
		string text = input.Trim();
		const string marker = "access_token=";
		int i = text.IndexOf(marker, StringComparison.Ordinal);
		if (i >= 0)
		{
			text = text.Substring(i + marker.Length);
			int end = text.IndexOfAny(new[] { '&', '#' });
			if (end >= 0)
			{
				text = text.Substring(0, end);
			}
		}
		text = Uri.UnescapeDataString(text).Trim();
		if (text.Length < 20 || text.Any(char.IsWhiteSpace) || text.Contains('/') || text.Contains(':'))
		{
			return null;
		}
		return text;
	}

	public async Task<MusicAccount> GetAccountAsync(CancellationToken ct = default)
	{
		JsonElement r = await GetAsync("/account/status", ct).ConfigureAwait(false);
		JsonElement acc = Obj(r, "account");
		string login = Str(acc, "login");
		string name = Str(acc, "displayName");
		MusicAccount account = new MusicAccount
		{
			Uid = Str(acc, "uid"),
			Login = login,
			DisplayName = name.Length > 0 ? name : login,
			HasPlus = Bool(Obj(r, "plus"), "hasPlus")
		};
		if (account.Uid.Length == 0)
		{
			throw new YandexAuthException("Яндекс не принял токен — войдите заново.");
		}
		Account = account;
		return account;
	}

	public async Task<IReadOnlyList<string>> GetLikedTrackIdsAsync(CancellationToken ct = default)
	{
		return (await GetLikedKeysAsync(ct).ConfigureAwait(false)).Select(k => k.Split(':')[0]).ToList();
	}

	public async Task<IReadOnlyList<MusicTrack>> GetLikedTracksAsync(CancellationToken ct = default)
	{
		List<string> keys = await GetLikedKeysAsync(ct).ConfigureAwait(false);
		return await GetTracksAsync(keys, ct).ConfigureAwait(false);
	}

	private async Task<List<string>> GetLikedKeysAsync(CancellationToken ct)
	{
		string uid = await UidAsync(ct).ConfigureAwait(false);
		JsonElement r = await GetAsync("/users/" + uid + "/likes/tracks", ct).ConfigureAwait(false);
		return Arr(Obj(r, "library"), "tracks").Select(t => IdKey(Str(t, "id"), Str(t, "albumId"))).Where(k => k.Length > 0).ToList();
	}

	public async Task<IReadOnlyList<MusicTrack>> GetTracksAsync(IReadOnlyList<string> keys, CancellationToken ct = default)
	{
		List<MusicTrack> list = new List<MusicTrack>(keys.Count);
		for (int i = 0; i < keys.Count; i += 250)
		{
			string ids = string.Join(",", keys.Skip(i).Take(250));
			JsonElement r = await PostFormAsync("/tracks", new[]
			{
				new KeyValuePair<string, string>("track-ids", ids),
				new KeyValuePair<string, string>("with-positions", "false")
			}, ct).ConfigureAwait(false);
			if (r.ValueKind == JsonValueKind.Array)
			{
				list.AddRange(r.EnumerateArray().Select(ParseTrack).Where(t => t.Id.Length > 0));
			}
		}
		return list;
	}

	public async Task<IReadOnlyList<MusicCollection>> GetMyPlaylistsAsync(CancellationToken ct = default)
	{
		string uid = await UidAsync(ct).ConfigureAwait(false);
		JsonElement r = await GetAsync("/users/" + uid + "/playlists/list", ct).ConfigureAwait(false);
		return Items(r).Select(ParsePlaylist).Where(p => p.Id.Length > 0).ToList();
	}

	public async Task<IReadOnlyList<MusicCollection>> GetLikedPlaylistsAsync(CancellationToken ct = default)
	{
		string uid = await UidAsync(ct).ConfigureAwait(false);
		JsonElement r = await GetAsync("/users/" + uid + "/likes/playlists", ct).ConfigureAwait(false);
		return Items(r).Select(x => ParsePlaylist(Obj(x, "playlist"))).Where(p => p.Id.Length > 0).ToList();
	}

	public async Task<IReadOnlyList<MusicTrack>> GetPlaylistTracksAsync(string ownerUid, string kind, CancellationToken ct = default)
	{
		if (ownerUid.Length == 0)
		{
			ownerUid = await UidAsync(ct).ConfigureAwait(false);
		}
		JsonElement r = await GetAsync("/users/" + Uri.EscapeDataString(ownerUid) + "/playlists/" + Uri.EscapeDataString(kind), ct).ConfigureAwait(false);
		List<JsonElement> items = Arr(r, "tracks").ToList();
		List<MusicTrack> full = items.Where(x => Obj(x, "track").ValueKind == JsonValueKind.Object).Select(x => ParseTrack(Obj(x, "track"))).ToList();
		if (full.Count > 0 || items.Count == 0)
		{
			return full;
		}
		// Иногда плейлист приходит только с id треков — догружаем.
		List<string> keys = items.Select(x => IdKey(Str(x, "id"), Str(x, "albumId"))).Where(k => k.Length > 0).ToList();
		return await GetTracksAsync(keys, ct).ConfigureAwait(false);
	}

	public async Task<IReadOnlyList<MusicCollection>> GetLikedAlbumsAsync(CancellationToken ct = default)
	{
		string uid = await UidAsync(ct).ConfigureAwait(false);
		JsonElement r = await GetAsync("/users/" + uid + "/likes/albums?rich=true", ct).ConfigureAwait(false);
		return Items(r).Select(x => ParseAlbum(Obj(x, "album"))).Where(a => a.Id.Length > 0).ToList();
	}

	public async Task<IReadOnlyList<MusicTrack>> GetAlbumTracksAsync(string albumId, CancellationToken ct = default)
	{
		JsonElement r = await GetAsync("/albums/" + Uri.EscapeDataString(albumId) + "/with-tracks", ct).ConfigureAwait(false);
		return Arr(r, "volumes").Where(v => v.ValueKind == JsonValueKind.Array).SelectMany(v => v.EnumerateArray().ToList()).Select(ParseTrack).Where(t => t.Id.Length > 0).ToList();
	}

	public async Task<IReadOnlyList<MusicCollection>> GetLikedArtistsAsync(CancellationToken ct = default)
	{
		string uid = await UidAsync(ct).ConfigureAwait(false);
		JsonElement r = await GetAsync("/users/" + uid + "/likes/artists?with-timestamps=false", ct).ConfigureAwait(false);
		return Items(r).Select(x =>
		{
			JsonElement inner = Obj(x, "artist");
			return ParseArtist(inner.ValueKind == JsonValueKind.Object ? inner : x);
		}).Where(a => a.Id.Length > 0).ToList();
	}

	public async Task<IReadOnlyList<MusicTrack>> GetArtistTracksAsync(string artistId, CancellationToken ct = default)
	{
		JsonElement r = await GetAsync("/artists/" + Uri.EscapeDataString(artistId) + "/tracks?page=0&page-size=100", ct).ConfigureAwait(false);
		return Arr(r, "tracks").Select(ParseTrack).Where(t => t.Id.Length > 0).ToList();
	}

	// Карточка исполнителя (имя, жанры, фото) — для шапки страницы, когда её открыли по клику на имя в треке:
	// у трека есть только имя и id исполнителя, без фото.
	public async Task<MusicCollection?> GetArtistAsync(string artistId, CancellationToken ct = default)
	{
		JsonElement r = await GetAsync("/artists/" + Uri.EscapeDataString(artistId) + "/brief-info", ct).ConfigureAwait(false);
		JsonElement a = Obj(r, "artist");
		if (a.ValueKind != JsonValueKind.Object)
		{
			return null;
		}
		MusicCollection c = ParseArtist(a);
		return c.Id.Length > 0 ? c : null;
	}

	public async Task<MusicSearchResult> SearchAsync(string text, CancellationToken ct = default)
	{
		JsonElement r = await GetAsync("/search?type=all&page=0&nocorrect=false&text=" + Uri.EscapeDataString(text.Trim()), ct).ConfigureAwait(false);
		return new MusicSearchResult
		{
			Tracks = Arr(Obj(r, "tracks"), "results").Select(ParseTrack).Where(t => t.Id.Length > 0).ToList(),
			Albums = Arr(Obj(r, "albums"), "results").Select(ParseAlbum).Where(a => a.Id.Length > 0).ToList(),
			Artists = Arr(Obj(r, "artists"), "results").Select(ParseArtist).Where(a => a.Id.Length > 0).ToList(),
			Playlists = Arr(Obj(r, "playlists"), "results").Select(ParsePlaylist).Where(p => p.Id.Length > 0).ToList()
		};
	}

	public async Task SetLikeAsync(MusicTrack track, bool like, CancellationToken ct = default)
	{
		string uid = await UidAsync(ct).ConfigureAwait(false);
		await PostFormAsync("/users/" + uid + "/likes/tracks/" + (like ? "add-multiple" : "remove"), new[]
		{
			new KeyValuePair<string, string>("track-ids", track.Key)
		}, ct).ConfigureAwait(false);
	}

	public async Task DislikeAsync(MusicTrack track, CancellationToken ct = default)
	{
		string uid = await UidAsync(ct).ConfigureAwait(false);
		await PostFormAsync("/users/" + uid + "/dislikes/tracks/add-multiple", new[]
		{
			new KeyValuePair<string, string>("track-ids", track.Key)
		}, ct).ConfigureAwait(false);
	}

	// «Моя волна»: следующая порция треков. lastTrackKey — последний сыгранный трек («id:albumId»).
	public Task<IReadOnlyList<MusicTrack>> GetWaveTracksAsync(string? lastTrackKey, CancellationToken ct = default)
	{
		return GetStationTracksAsync(WaveStation, lastTrackKey, ct);
	}

	// Станция волны по треку: «track:<id>». Только для треков Яндекса с числовым id; иначе null.
	public static string? TrackStation(MusicTrack? track)
	{
		string id = track?.Id ?? "";
		return id.Length > 0 && id.All(char.IsAsciiDigit) ? "track:" + id : null;
	}

	// Порция треков любой станции rotor («user:onyourwave», «track:123»). batchId запоминается вместе со станцией,
	// чтобы отзывы одной волны не уходили с batch-id другой.
	public async Task<IReadOnlyList<MusicTrack>> GetStationTracksAsync(string station, string? lastTrackKey, CancellationToken ct = default)
	{
		string path = "/rotor/station/" + station + "/tracks?settings2=true" + (lastTrackKey != null ? "&queue=" + Uri.EscapeDataString(lastTrackKey) : "");
		JsonElement r = await GetAsync(path, ct).ConfigureAwait(false);
		string batch = Str(r, "batchId");
		if (batch.Length > 0)
		{
			_waveBatchId = batch;
			_waveBatchStation = station;
		}
		return Arr(r, "sequence").Select(x => ParseTrack(Obj(x, "track"))).Where(t => t.Id.Length > 0).ToList();
	}

	private string? _waveBatchStation;

	// type: radioStarted | trackStarted | trackFinished | skip. Без отзывов волна не подстраивается под вкус.
	public Task WaveFeedbackAsync(string type, MusicTrack? track, double playedSeconds, CancellationToken ct = default)
	{
		return StationFeedbackAsync(WaveStation, type, track, playedSeconds, ct);
	}

	public async Task StationFeedbackAsync(string station, string type, MusicTrack? track, double playedSeconds, CancellationToken ct = default)
	{
		Dictionary<string, object> body = new Dictionary<string, object>
		{
			["type"] = type,
			["timestamp"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
			["from"] = From
		};
		if (track != null)
		{
			body["trackId"] = track.Key;
			body["totalPlayedSeconds"] = Math.Round(Math.Max(0.0, playedSeconds), 1);
		}
		string? batch = station == _waveBatchStation ? _waveBatchId : null;
		string path = "/rotor/station/" + station + "/feedback" + (string.IsNullOrEmpty(batch) ? "" : "?batch-id=" + Uri.EscapeDataString(batch));
		await PostJsonAsync(path, JsonSerializer.Serialize(body), ct).ConfigureAwait(false);
	}

	// История прослушиваний и рекомендации вне волны.
	public async Task ReportPlayAsync(MusicTrack track, double playedSeconds, string playId, CancellationToken ct = default)
	{
		string uid = await UidAsync(ct).ConfigureAwait(false);
		string now = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
		string played = Math.Round(Math.Max(0.0, playedSeconds), 1).ToString(CultureInfo.InvariantCulture);
		await PostFormAsync("/play-audio", new[]
		{
			new KeyValuePair<string, string>("track-id", track.Id),
			new KeyValuePair<string, string>("album-id", track.AlbumId),
			new KeyValuePair<string, string>("from", "desktop_win-metamorph"),
			new KeyValuePair<string, string>("from-cache", "false"),
			new KeyValuePair<string, string>("play-id", playId),
			new KeyValuePair<string, string>("uid", uid),
			new KeyValuePair<string, string>("timestamp", now),
			new KeyValuePair<string, string>("client-now", now),
			new KeyValuePair<string, string>("total-played-seconds", played),
			new KeyValuePair<string, string>("end-position-seconds", played),
			new KeyValuePair<string, string>("track-length-seconds", Math.Round(track.Duration.TotalSeconds, 1).ToString(CultureInfo.InvariantCulture))
		}, ct).ConfigureAwait(false);
	}

	// Прямая ссылка на MP3: download-info → XML (host, path, ts, s) → подпись md5(соль + path[1:] + s).
	public async Task<Uri> GetStreamUrlAsync(MusicTrack track, int preferredKbps, CancellationToken ct = default)
	{
		JsonElement r = await GetAsync("/tracks/" + Uri.EscapeDataString(track.Key) + "/download-info", ct).ConfigureAwait(false);
		List<(string Codec, int Kbps, string Url)> options = Items(r).Select(o => (Str(o, "codec"), Int(o, "bitrateInKbps"), Str(o, "downloadInfoUrl"))).ToList();
		(string Codec, int Kbps, string Url)? pick = PickQuality(options, preferredKbps);
		if (pick == null)
		{
			throw new InvalidOperationException("трек недоступен для воспроизведения");
		}
		using HttpResponseMessage resp = await _http.GetAsync(pick.Value.Url, ct).ConfigureAwait(false);
		string xml = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
		if (!resp.IsSuccessStatusCode)
		{
			throw new HttpRequestException("Яндекс Музыка: ссылка на трек — " + (int)resp.StatusCode);
		}
		return BuildDirectUrl(xml);
	}

	public static (string Codec, int Kbps, string Url)? PickQuality(IEnumerable<(string Codec, int Kbps, string Url)> options, int preferredKbps)
	{
		List<(string Codec, int Kbps, string Url)> all = options.Where(o => !string.IsNullOrEmpty(o.Url)).ToList();
		List<(string Codec, int Kbps, string Url)> mp3 = all.Where(o => string.Equals(o.Codec, "mp3", StringComparison.OrdinalIgnoreCase)).ToList();
		List<(string Codec, int Kbps, string Url)> pool = mp3.Count > 0 ? mp3 : all;
		if (pool.Count == 0)
		{
			return null;
		}
		List<(string Codec, int Kbps, string Url)> below = pool.Where(o => o.Kbps <= preferredKbps).OrderByDescending(o => o.Kbps).ToList();
		return below.Count > 0 ? below[0] : pool.OrderBy(o => o.Kbps).First();
	}

	public static Uri BuildDirectUrl(string xml)
	{
		XElement root = XDocument.Parse(xml).Root ?? throw new InvalidOperationException("пустой ответ download-info");
		string host = root.Element("host")?.Value ?? "";
		string path = root.Element("path")?.Value ?? "";
		string ts = root.Element("ts")?.Value ?? "";
		string s = root.Element("s")?.Value ?? "";
		if (host.Length == 0 || path.Length < 2)
		{
			throw new InvalidOperationException("неожиданный ответ download-info");
		}
		return new Uri("https://" + host + "/get-mp3/" + SignPath(path, s) + "/" + ts + path);
	}

	public static string SignPath(string path, string s)
	{
		byte[] hash = MD5.HashData(Encoding.UTF8.GetBytes(SignSalt + path.Substring(1) + s));
		return Convert.ToHexString(hash).ToLowerInvariant();
	}

	public static MusicTrack ParseTrack(JsonElement t)
	{
		List<JsonElement> albums = Arr(t, "albums").ToList();
		JsonElement album = albums.Count > 0 ? albums[0] : default;
		// Имена и id исполнителей берутся из одних и тех же узлов, чтобы порядок совпадал.
		List<JsonElement> artists = Arr(t, "artists").Where(a => Str(a, "name").Length > 0).ToList();
		long ms = long.TryParse(Str(t, "durationMs"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : 0;
		return new MusicTrack
		{
			Id = Str(t, "id"),
			AlbumId = Str(album, "id"),
			Title = Str(t, "title"),
			Version = Str(t, "version"),
			Artists = artists.Select(a => Str(a, "name")).ToArray(),
			ArtistIds = artists.Select(a => Str(a, "id")).ToArray(),
			AlbumTitle = Str(album, "title"),
			Duration = TimeSpan.FromMilliseconds(ms),
			CoverUri = NullIfEmpty(Str(t, "coverUri")) ?? NullIfEmpty(Str(album, "coverUri")),
			Explicit = Str(t, "contentWarning") == "explicit" || Str(album, "contentWarning") == "explicit",
			Available = !t.TryGetPropertySafe("available", out JsonElement av) || av.ValueKind != JsonValueKind.False,
			Genre = Str(album, "genre"),
			Loudness = t.TryGetPropertySafe("r128", out JsonElement r128) && r128.ValueKind == JsonValueKind.Object && r128.TryGetProperty("i", out JsonElement li) && li.ValueKind == JsonValueKind.Number ? li.GetDouble() : null
		};
	}

	public static MusicCollection ParseAlbum(JsonElement a)
	{
		string artists = string.Join(", ", Arr(a, "artists").Select(x => Str(x, "name")).Where(n => n.Length > 0));
		string year = Str(a, "year");
		return new MusicCollection
		{
			Kind = CollectionKind.Album,
			Id = Str(a, "id"),
			Title = Str(a, "title"),
			Subtitle = year.Length == 0 ? artists : (artists.Length == 0 ? year : artists + " · " + year),
			CoverUri = NullIfEmpty(Str(a, "coverUri")),
			TrackCount = Int(a, "trackCount"),
			AlbumType = Str(a, "type"),
			Year = year
		};
	}

	public static MusicCollection ParseArtist(JsonElement a)
	{
		return new MusicCollection
		{
			Kind = CollectionKind.Artist,
			Id = Str(a, "id"),
			Title = Str(a, "name"),
			Subtitle = string.Join(", ", Arr(a, "genres").Where(g => g.ValueKind == JsonValueKind.String).Select(g => g.GetString() ?? "")),
			// Фото исполнителя; если его нет — картинка для соцсетей (ogImage), она есть почти у всех.
			CoverUri = NullIfEmpty(Str(Obj(a, "cover"), "uri")) ?? NullIfEmpty(Str(a, "ogImage")),
			TrackCount = Int(Obj(a, "counts"), "tracks")
		};
	}

	public static MusicCollection ParsePlaylist(JsonElement p)
	{
		JsonElement owner = Obj(p, "owner");
		JsonElement cover = Obj(p, "cover");
		string? coverUri = NullIfEmpty(Str(cover, "uri"))
			?? Arr(cover, "itemsUri").Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()).FirstOrDefault(x => !string.IsNullOrEmpty(x))
			?? NullIfEmpty(Str(p, "ogImage"));
		return new MusicCollection
		{
			Kind = CollectionKind.Playlist,
			Id = Str(p, "kind"),
			OwnerUid = Str(owner, "uid"),
			Title = Str(p, "title"),
			Subtitle = Str(owner, "name"),
			CoverUri = coverUri,
			TrackCount = Int(p, "trackCount")
		};
	}

	private async Task<string> UidAsync(CancellationToken ct)
	{
		MusicAccount? account = Account;
		if (account != null)
		{
			return account.Uid;
		}
		return (await GetAccountAsync(ct).ConfigureAwait(false)).Uid;
	}

	private async Task<JsonElement> GetAsync(string path, CancellationToken ct)
	{
		using HttpResponseMessage resp = await _http.GetAsync(ApiBase + path, ct).ConfigureAwait(false);
		return await ReadAsync(resp, ct).ConfigureAwait(false);
	}

	private async Task<JsonElement> PostFormAsync(string path, IEnumerable<KeyValuePair<string, string>> form, CancellationToken ct)
	{
		using FormUrlEncodedContent content = new FormUrlEncodedContent(form);
		using HttpResponseMessage resp = await _http.PostAsync(ApiBase + path, content, ct).ConfigureAwait(false);
		return await ReadAsync(resp, ct).ConfigureAwait(false);
	}

	private async Task<JsonElement> PostJsonAsync(string path, string json, CancellationToken ct)
	{
		using StringContent content = new StringContent(json, Encoding.UTF8, "application/json");
		using HttpResponseMessage resp = await _http.PostAsync(ApiBase + path, content, ct).ConfigureAwait(false);
		return await ReadAsync(resp, ct).ConfigureAwait(false);
	}

	private static async Task<JsonElement> ReadAsync(HttpResponseMessage resp, CancellationToken ct)
	{
		string body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
		if (resp.StatusCode == HttpStatusCode.Unauthorized)
		{
			throw new YandexAuthException("Сессия Яндекса недействительна — войдите заново.");
		}
		if (!resp.IsSuccessStatusCode)
		{
			string snippet = body.Length > 160 ? body.Substring(0, 160) : body;
			throw new HttpRequestException("Яндекс Музыка: " + (int)resp.StatusCode + " " + snippet);
		}
		if (string.IsNullOrWhiteSpace(body))
		{
			return default;
		}
		// Вместо JSON может прийти страница капчи или заглушка прокси — понятная ошибка вместо «'<' is an invalid start of a value».
		try
		{
			using JsonDocument doc = JsonDocument.Parse(body);
			return doc.RootElement.TryGetPropertySafe("result", out JsonElement result) ? result.Clone() : doc.RootElement.Clone();
		}
		catch (JsonException)
		{
			throw new HttpRequestException("Яндекс Музыка вернула ответ в неожиданном формате — попробуйте позже.");
		}
	}

	private static IEnumerable<JsonElement> Items(JsonElement e)
	{
		return e.ValueKind == JsonValueKind.Array ? e.EnumerateArray().ToList() : new List<JsonElement>();
	}

	private static string IdKey(string id, string albumId)
	{
		if (id.Length == 0)
		{
			return "";
		}
		return albumId.Length > 0 ? id + ":" + albumId : id;
	}

	private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;

	internal static JsonElement Obj(JsonElement e, string name)
	{
		return e.TryGetPropertySafe(name, out JsonElement v) && v.ValueKind == JsonValueKind.Object ? v : default;
	}

	internal static IEnumerable<JsonElement> Arr(JsonElement e, string name)
	{
		return e.TryGetPropertySafe(name, out JsonElement v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().ToList() : new List<JsonElement>();
	}

	internal static string Str(JsonElement e, string name)
	{
		if (!e.TryGetPropertySafe(name, out JsonElement v))
		{
			return "";
		}
		return v.ValueKind switch
		{
			JsonValueKind.String => v.GetString() ?? "",
			JsonValueKind.Number => v.GetRawText(),
			JsonValueKind.True => "true",
			JsonValueKind.False => "false",
			_ => ""
		};
	}

	internal static int Int(JsonElement e, string name)
	{
		return int.TryParse(Str(e, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;
	}

	internal static bool Bool(JsonElement e, string name)
	{
		return e.TryGetPropertySafe(name, out JsonElement v) && v.ValueKind == JsonValueKind.True;
	}

	public void Dispose()
	{
		_http.Dispose();
	}
}

internal static class JsonElementExtensions
{
	// JsonElement.TryGetProperty бросает исключение, если элемент не объект (например, default); эта версия — нет.
	public static bool TryGetPropertySafe(this JsonElement e, string name, out JsonElement value)
	{
		if (e.ValueKind == JsonValueKind.Object)
		{
			return e.TryGetProperty(name, out value);
		}
		value = default;
		return false;
	}
}
