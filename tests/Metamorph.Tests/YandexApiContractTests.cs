using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Metamorph.Core.Music;
using Xunit;

namespace Metamorph.Tests;

// Контрактные тесты клиента Яндекс Музыки без сети: ответы API подставляются подменённым HttpMessageHandler.
// Фикстуры повторяют формат, который разбирает клиент (поля и вложенность ответов api.music.yandex.net).
// Если Яндекс поменяет формат, правится YandexMusicClient и фикстура здесь — а не окна плеера.
public class YandexApiContractTests
{
	private sealed class FakeApi : HttpMessageHandler
	{
		private readonly Dictionary<string, (HttpStatusCode Code, string Body)> _routes = new Dictionary<string, (HttpStatusCode, string)>();

		public List<Uri> Requests { get; } = new List<Uri>();

		// Тела запросов (для POST-форм) по пути — проверяем, что клиент отправляет нужные поля.
		public List<(string Method, string Path, string Body)> Calls { get; } = new List<(string, string, string)>();

		public FakeApi On(string path, string body, HttpStatusCode code = HttpStatusCode.OK)
		{
			_routes[path] = (code, body);
			return this;
		}

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Requests.Add(request.RequestUri!);
			string path = request.RequestUri!.AbsolutePath;
			string body = request.Content == null ? "" : request.Content.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult();
			Calls.Add((request.Method.Method, path, WebUtility.UrlDecode(body)));
			HttpResponseMessage response = _routes.TryGetValue(path, out var r)
				? new HttpResponseMessage(r.Code) { Content = new StringContent(r.Body, Encoding.UTF8, "application/json") }
				: new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("{\"error\":\"not found\"}") };
			return Task.FromResult(response);
		}
	}

	private const string Account = """
	{"invocationInfo":{"req-id":"x"},"result":{"account":{"uid":777,"login":"user","displayName":"Сергей"},"plus":{"hasPlus":true}}}
	""";

	private const string ArtistTracks = """
	{"result":{"pager":{"page":0,"perPage":100,"total":3},"tracks":[
	  {"id":101,"title":"silver tears","durationMs":145000,"artists":[{"id":10,"name":"seen twice"},{"id":20,"name":"Money Flip"}],
	   "albums":[{"id":555,"title":"silver tears","coverUri":"avatars.yandex.net/get-music-content/1/a/%%","genre":"rap"}]},
	  {"id":102,"title":"y2k","durationMs":132000,"available":false,"artists":[{"id":10,"name":"seen twice"}],"albums":[]},
	  "garbage", null, {"title":"без id"}
	]}}
	""";

	private const string BriefInfo = """
	{"result":{"artist":{"id":10,"name":"seen twice","genres":["rap","phonk"],"ogImage":"avatars.yandex.net/get-music-content/9/b/%%","counts":{"tracks":100}},"albums":[],"popularTracks":[]}}
	""";

	private const string AlbumWithTracks = """
	{"result":{"id":555,"title":"silver tears","volumes":[
	  [{"id":101,"title":"silver tears","artists":[{"id":10,"name":"seen twice"}],"albums":[{"id":555}]}],
	  [{"id":103,"title":"bonus","artists":[{"id":10,"name":"seen twice"}],"albums":[{"id":555}]}],
	  "not a volume"
	]}}
	""";

	private const string Search = """
	{"result":{
	  "tracks":{"total":1,"results":[{"id":101,"title":"silver tears","artists":[{"id":10,"name":"seen twice"}],"albums":[{"id":555}]}]},
	  "artists":{"total":1,"results":[{"id":10,"name":"seen twice","cover":{"uri":"avatars.yandex.net/get-music-content/2/c/%%"}}]},
	  "albums":{"total":1,"results":[{"id":555,"title":"silver tears","year":2024,"artists":[{"name":"seen twice"}]}]},
	  "playlists":{"total":0,"results":[]}
	}}
	""";

	private const string LikedArtists = """
	{"result":[{"id":10,"name":"seen twice"},{"artist":{"id":30,"name":"Кино"}},{"name":"без id"}]}
	""";

	private const string ArtistPage = """
	{"result":{"artist":{"id":10,"name":"seen twice","genres":["rap"],"cover":{"uri":"avatars.yandex.net/get-music-content/3/d/%%"}},
	  "popularTracks":[{"id":101,"title":"silver tears","artists":[{"id":10,"name":"seen twice"}],"albums":[{"id":555,"title":"silver tears"}]},{"title":"без id"}],
	  "albums":[{"id":555,"title":"silver tears","year":2024}],
	  "alsoAlbums":[{"id":555,"title":"дубль своего альбома"},{"id":900,"title":"Сборник","type":"compilation","artists":[{"name":"Разные"}]}],
	  "similarArtists":[{"id":20,"name":"Money Flip"},{"id":10,"name":"сам себе не похож"},{"name":"без id"}]}}
	""";

	private const string DirectAlbums = """
	{"result":{"pager":{"page":0,"perPage":50,"total":3},"albums":[
	  {"id":777,"title":"новый сингл","type":"single","year":2025,"artists":[{"name":"seen twice"}]},
	  {"id":555,"title":"silver tears","year":2024,"artists":[{"name":"seen twice"}]},
	  {"id":555,"title":"повтор"},
	  {"id":444,"title":"старый альбом","year":2020}
	]}}
	""";

	private const string CreatedPlaylist = """
	{"result":{"kind":1042,"title":"Очередь","revision":3,"owner":{"uid":777,"name":"Сергей"},"trackCount":0}}
	""";

	private static YandexMusicClient Client(FakeApi api) => new YandexMusicClient("test-token-0000000000000000", api);

	[Fact]
	public async Task ArtistPageParsesSectionsAndSplitsSingles()
	{
		FakeApi api = new FakeApi().On("/artists/10/brief-info", ArtistPage).On("/artists/10/direct-albums", DirectAlbums);
		using YandexMusicClient y = Client(api);
		MusicArtistPage page = await y.GetArtistPageAsync("10");
		Assert.Equal("seen twice", page.Artist!.Title);
		Assert.Equal("https://avatars.yandex.net/get-music-content/3/d/100x100", page.Artist.Cover(100));
		Assert.Equal(new[] { "101" }, page.PopularTracks.Select(t => t.Id));
		// Дискография из direct-albums: повтор id отброшен, сингл отделён от альбомов, порядок Яндекса сохранён.
		Assert.Equal(new[] { "555", "444" }, page.Albums.Select(a => a.Id));
		Assert.Equal(new[] { "777" }, page.Singles.Select(a => a.Id));
		Assert.Equal("2025", page.Singles[0].Year);
		// Свой альбом в «с участием» не дублируется, сам исполнитель и записи без id — не «похожие».
		Assert.Equal(new[] { "900" }, page.AlsoAlbums.Select(a => a.Id));
		Assert.Equal(new[] { "20" }, page.Similar.Select(a => a.Id));
		Assert.Contains(api.Requests, u => u.AbsolutePath == "/artists/10/direct-albums" && u.Query.Contains("page-size=50") && u.Query.Contains("sort-by=year"));
	}

	[Fact]
	public async Task ArtistPageFallsBackToBriefAlbumsWithoutDiscography()
	{
		// direct-albums не ответил (404 у FakeApi) — страница строится из альбомов brief-info.
		using YandexMusicClient y = Client(new FakeApi().On("/artists/10/brief-info", ArtistPage));
		MusicArtistPage page = await y.GetArtistPageAsync("10");
		Assert.Equal(new[] { "555" }, page.Albums.Select(a => a.Id));
		Assert.Empty(page.Singles);
		Assert.False(page.IsEmpty);
	}

	[Fact]
	public async Task ArtistPageWithChangedFormatIsEmptyNotCrash()
	{
		using YandexMusicClient y = Client(new FakeApi().On("/artists/10/brief-info", """{"result":{"artist":"x","popularTracks":{},"similarArtists":null}}"""));
		MusicArtistPage page = await y.GetArtistPageAsync("10");
		Assert.True(page.IsEmpty);
	}

	[Fact]
	public async Task ArtistLikeAddPostsArtistId()
	{
		FakeApi api = new FakeApi().On("/account/status", Account).On("/users/777/likes/artists/add", """{"result":"ok"}""");
		using YandexMusicClient y = Client(api);
		await y.SetArtistLikeAsync("10", like: true);
		(string Method, string Path, string Body) call = api.Calls.Last();
		Assert.Equal("POST", call.Method);
		Assert.Equal("/users/777/likes/artists/add", call.Path);
		Assert.Equal("artist-id=10", call.Body);
	}

	[Fact]
	public async Task ArtistLikeFallsBackToAddMultiple()
	{
		FakeApi api = new FakeApi().On("/account/status", Account).On("/users/777/likes/artists/add-multiple", """{"result":{"revision":5}}""");
		using YandexMusicClient y = Client(api);
		await y.SetArtistLikeAsync("10", like: true);
		Assert.Equal("/users/777/likes/artists/add-multiple", api.Calls.Last().Path);
		Assert.Equal("artist-ids=10", api.Calls.Last().Body);
	}

	[Fact]
	public async Task ArtistLikeRemove()
	{
		FakeApi api = new FakeApi().On("/account/status", Account).On("/users/777/likes/artists/remove", """{"result":"ok"}""");
		using YandexMusicClient y = Client(api);
		await y.SetArtistLikeAsync("10", like: false);
		Assert.Equal("/users/777/likes/artists/remove", api.Calls.Last().Path);
		Assert.Contains("artist-id=10", api.Calls.Last().Body);
	}

	[Fact]
	public async Task CreatePlaylistCreatesPrivateThenInsertsTracks()
	{
		FakeApi api = new FakeApi().On("/account/status", Account)
			.On("/users/777/playlists/create", CreatedPlaylist)
			.On("/users/777/playlists/1042/change-relative", """{"result":{"kind":1042,"revision":4}}""");
		using YandexMusicClient y = Client(api);
		MusicTrack[] tracks =
		{
			new MusicTrack { Id = "101", AlbumId = "555" },
			new MusicTrack { Id = "local:C:/music/a.mp3" },
			new MusicTrack { Id = "102", AlbumId = "556" }
		};
		MusicCollection p = await y.CreatePlaylistAsync("Очередь", tracks);
		Assert.Equal("1042", p.Id);
		Assert.Equal("777", p.OwnerUid);
		Assert.Equal(2, p.TrackCount);
		(string Method, string Path, string Body) create = api.Calls.Single(c => c.Path.EndsWith("/create", StringComparison.Ordinal));
		Assert.Contains("title=Очередь", create.Body);
		Assert.Contains("visibility=private", create.Body);
		(string Method, string Path, string Body) change = api.Calls.Single(c => c.Path.EndsWith("/change-relative", StringComparison.Ordinal));
		Assert.Contains("revision=3", change.Body);
		Assert.Contains("\"op\":\"insert\"", change.Body);
		Assert.Contains("{\"id\":\"101\",\"albumId\":\"555\"},{\"id\":\"102\",\"albumId\":\"556\"}", change.Body);
		Assert.DoesNotContain("local:", change.Body);
	}

	[Fact]
	public async Task CreatePlaylistWithoutKindIsError()
	{
		FakeApi api = new FakeApi().On("/account/status", Account).On("/users/777/playlists/create", """{"result":{}}""");
		using YandexMusicClient y = Client(api);
		await Assert.ThrowsAsync<HttpRequestException>(() => y.CreatePlaylistAsync("x", new[] { new MusicTrack { Id = "1", AlbumId = "2" } }));
		Assert.DoesNotContain(api.Calls, c => c.Path.EndsWith("/change-relative", StringComparison.Ordinal));
	}

	[Fact]
	public void PlaylistDiffKeepsOrder()
	{
		string diff = YandexMusicClient.PlaylistInsertDiff(new[] { new MusicTrack { Id = "1", AlbumId = "9" }, new MusicTrack { Id = "2", AlbumId = "8" } }, 0);
		Assert.Equal("[{\"op\":\"insert\",\"at\":0,\"tracks\":[{\"id\":\"1\",\"albumId\":\"9\"},{\"id\":\"2\",\"albumId\":\"8\"}]}]", diff);
	}

	[Fact]
	public async Task ParsesAccount()
	{
		using YandexMusicClient y = Client(new FakeApi().On("/account/status", Account));
		MusicAccount a = await y.GetAccountAsync();
		Assert.Equal("777", a.Uid);
		Assert.Equal("Сергей", a.DisplayName);
		Assert.True(a.HasPlus);
	}

	[Fact]
	public async Task AccountWithoutUidIsAuthError()
	{
		using YandexMusicClient y = Client(new FakeApi().On("/account/status", """{"result":{"account":{}}}"""));
		await Assert.ThrowsAsync<YandexAuthException>(() => y.GetAccountAsync());
	}

	[Fact]
	public async Task ArtistTracksKeepIdsAndSkipBrokenItems()
	{
		FakeApi api = new FakeApi().On("/artists/10/tracks", ArtistTracks);
		using YandexMusicClient y = Client(api);
		IReadOnlyList<MusicTrack> tracks = await y.GetArtistTracksAsync("10");
		Assert.Equal(new[] { "101", "102" }, tracks.Select(t => t.Id));
		Assert.Equal(new[] { "10", "20" }, tracks[0].ArtistIds);
		Assert.Equal("101:555", tracks[0].Key);
		Assert.Equal("rap", tracks[0].Genre);
		Assert.False(tracks[1].Available);
		Assert.Equal("page=0&page-size=100", api.Requests.Single().Query.TrimStart('?'));
	}

	[Fact]
	public async Task ArtistBriefInfoGivesPhotoAndGenres()
	{
		using YandexMusicClient y = Client(new FakeApi().On("/artists/10/brief-info", BriefInfo));
		MusicCollection? a = await y.GetArtistAsync("10");
		Assert.NotNull(a);
		Assert.Equal("seen twice", a!.Title);
		Assert.Equal("rap, phonk", a.Subtitle);
		Assert.Equal(100, a.TrackCount);
		Assert.Equal("https://avatars.yandex.net/get-music-content/9/b/200x200", a.Cover(200));
	}

	[Fact]
	public async Task ArtistBriefInfoWithoutArtistIsNull()
	{
		using YandexMusicClient y = Client(new FakeApi().On("/artists/10/brief-info", """{"result":{"albums":[]}}"""));
		Assert.Null(await y.GetArtistAsync("10"));
	}

	[Fact]
	public async Task AlbumJoinsVolumes()
	{
		using YandexMusicClient y = Client(new FakeApi().On("/albums/555/with-tracks", AlbumWithTracks));
		IReadOnlyList<MusicTrack> tracks = await y.GetAlbumTracksAsync("555");
		Assert.Equal(new[] { "101", "103" }, tracks.Select(t => t.Id));
	}

	[Fact]
	public async Task SearchParsesAllSections()
	{
		using YandexMusicClient y = Client(new FakeApi().On("/search", Search));
		MusicSearchResult r = await y.SearchAsync("seen twice");
		Assert.Single(r.Tracks);
		Assert.Equal("https://avatars.yandex.net/get-music-content/2/c/100x100", Assert.Single(r.Artists).Cover(100));
		Assert.Equal("seen twice · 2024", Assert.Single(r.Albums).Subtitle);
		Assert.Empty(r.Playlists);
	}

	[Fact]
	public async Task SearchWithChangedFormatIsEmptyNotCrash()
	{
		// Разделы пришли не объектами {results:[…]}, а в другом виде — плеер покажет «Ничего не нашлось.», а не упадёт.
		using YandexMusicClient y = Client(new FakeApi().On("/search", """{"result":{"tracks":[1,2],"artists":"x","albums":null}}"""));
		MusicSearchResult r = await y.SearchAsync("x");
		Assert.Empty(r.Tracks);
		Assert.Empty(r.Artists);
		Assert.Empty(r.Albums);
		Assert.Empty(r.Playlists);
	}

	[Fact]
	public async Task LikedArtistsAcceptBothShapes()
	{
		FakeApi api = new FakeApi().On("/account/status", Account).On("/users/777/likes/artists", LikedArtists);
		using YandexMusicClient y = Client(api);
		IReadOnlyList<MusicCollection> list = await y.GetLikedArtistsAsync();
		Assert.Equal(new[] { "seen twice", "Кино" }, list.Select(a => a.Title));
	}

	[Fact]
	public async Task UnauthorizedIsAuthError()
	{
		using YandexMusicClient y = Client(new FakeApi().On("/artists/10/tracks", "{}", HttpStatusCode.Unauthorized));
		await Assert.ThrowsAsync<YandexAuthException>(() => y.GetArtistTracksAsync("10"));
	}

	[Fact]
	public async Task ServerErrorIsHttpError()
	{
		using YandexMusicClient y = Client(new FakeApi().On("/artists/10/tracks", "Internal error", HttpStatusCode.InternalServerError));
		HttpRequestException e = await Assert.ThrowsAsync<HttpRequestException>(() => y.GetArtistTracksAsync("10"));
		Assert.Contains("500", e.Message);
	}

	[Fact]
	public async Task HtmlInsteadOfJsonIsClearError()
	{
		using YandexMusicClient y = Client(new FakeApi().On("/artists/10/tracks", "<html><body>captcha</body></html>"));
		HttpRequestException e = await Assert.ThrowsAsync<HttpRequestException>(() => y.GetArtistTracksAsync("10"));
		Assert.Contains("неожиданном формате", e.Message);
	}

	[Fact]
	public async Task EmptyBodyGivesEmptyList()
	{
		using YandexMusicClient y = Client(new FakeApi().On("/artists/10/tracks", ""));
		Assert.Empty(await y.GetArtistTracksAsync("10"));
	}

	[Fact]
	public async Task ArtistIdIsEscapedInPath()
	{
		FakeApi api = new FakeApi();
		using YandexMusicClient y = Client(api);
		await Assert.ThrowsAsync<HttpRequestException>(() => y.GetArtistTracksAsync("a/b"));
		Assert.Contains("/artists/a%2Fb/tracks", api.Requests.Single().AbsoluteUri);
	}

	[Fact]
	public void TrackStationOnlyForYandexIds()
	{
		Assert.Equal("track:101", YandexMusicClient.TrackStation(new MusicTrack { Id = "101" }));
		Assert.Null(YandexMusicClient.TrackStation(new MusicTrack { Id = @"local:C:\Music\a.mp3" }));
		Assert.Null(YandexMusicClient.TrackStation(new MusicTrack { Id = "" }));
		Assert.Null(YandexMusicClient.TrackStation(null));
	}

	[Fact]
	public async Task TrackWaveUsesOwnStationAndBatch()
	{
		FakeApi api = new FakeApi()
			.On("/rotor/station/track:101/tracks", """{"result":{"batchId":"b1","sequence":[{"track":{"id":201,"title":"x","artists":[{"id":1,"name":"A"}],"albums":[{"id":9}]}},{"type":"ad"}]}}""")
			.On("/rotor/station/track:101/feedback", """{"result":"ok"}""")
			.On("/rotor/station/user:onyourwave/feedback", """{"result":"ok"}""");
		using YandexMusicClient y = Client(api);
		IReadOnlyList<MusicTrack> tracks = await y.GetStationTracksAsync("track:101", "101:555");
		Assert.Equal(new[] { "201" }, tracks.Select(t => t.Id));
		Assert.Contains("queue=101%3A555", api.Requests[0].Query);
		await y.StationFeedbackAsync("track:101", "radioStarted", null, 0.0);
		Assert.Contains("batch-id=b1", api.Requests[1].Query);
		// batch-id волны по треку не уходит в отзывы «Моей волны».
		await y.WaveFeedbackAsync("radioStarted", null, 0.0);
		Assert.DoesNotContain("batch-id", api.Requests[2].Query);
	}

	[Fact]
	public async Task MyWaveStillUsesUserStation()
	{
		FakeApi api = new FakeApi().On("/rotor/station/user:onyourwave/tracks", """{"result":{"sequence":[]}}""");
		using YandexMusicClient y = Client(api);
		Assert.Empty(await y.GetWaveTracksAsync(null));
		Assert.Equal("/rotor/station/user:onyourwave/tracks", api.Requests.Single().AbsolutePath);
	}
}
