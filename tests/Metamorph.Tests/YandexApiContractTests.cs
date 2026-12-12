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

		public FakeApi On(string path, string body, HttpStatusCode code = HttpStatusCode.OK)
		{
			_routes[path] = (code, body);
			return this;
		}

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Requests.Add(request.RequestUri!);
			string path = request.RequestUri!.AbsolutePath;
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

	private static YandexMusicClient Client(FakeApi api) => new YandexMusicClient("test-token-0000000000000000", api);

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
}
