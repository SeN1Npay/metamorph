using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Metamorph.Core.Music;
using Xunit;

namespace Metamorph.Tests;

public class MusicQueueTests
{
	private static MusicTrack[] Tracks(int n) => Enumerable.Range(1, n).Select(i => new MusicTrack { Id = i.ToString(), Title = "T" + i }).ToArray();

	[Fact]
	public void PlaysInOrderAndStopsAtEnd()
	{
		PlayQueue q = new PlayQueue();
		q.Set(Tracks(3), 1);
		Assert.Equal("2", q.Current!.Id);
		Assert.Equal("3", q.Next(userSkip: false)!.Id);
		Assert.Null(q.Next(userSkip: false));
		Assert.Equal("3", q.Current!.Id);
	}

	[Fact]
	public void RepeatAllWrapsBothWays()
	{
		PlayQueue q = new PlayQueue { Repeat = RepeatMode.All };
		q.Set(Tracks(2), 1);
		Assert.Equal("1", q.Next(userSkip: false)!.Id);
		Assert.Equal("2", q.Previous()!.Id);
	}

	[Fact]
	public void RepeatOneHoldsOnlyAutomaticAdvance()
	{
		PlayQueue q = new PlayQueue { Repeat = RepeatMode.One };
		q.Set(Tracks(3));
		Assert.Equal("1", q.Next(userSkip: false)!.Id);
		Assert.Equal("2", q.Next(userSkip: true)!.Id);
	}

	[Fact]
	public void ShuffleKeepsStartTrackFirstAndAllTracks()
	{
		PlayQueue q = new PlayQueue(new Random(42));
		q.Set(Tracks(20), 7, shuffle: true);
		Assert.Equal("8", q.Current!.Id);
		var order = q.UpcomingIndices(100);
		Assert.Equal(20, order.Count);
		Assert.Equal(20, order.Distinct().Count());
		q.SetShuffle(false);
		Assert.Equal("8", q.Current!.Id);
		Assert.Equal("9", q.Next(userSkip: true)!.Id);
	}

	[Fact]
	public void PlayNextAndAppend()
	{
		PlayQueue q = new PlayQueue();
		q.Set(Tracks(2));
		q.PlayNext(new MusicTrack { Id = "x" });
		q.Append(new[] { new MusicTrack { Id = "y" } });
		Assert.Equal(3, q.Remaining);
		Assert.Equal("x", q.Next(userSkip: true)!.Id);
		Assert.Equal("2", q.Next(userSkip: true)!.Id);
		Assert.Equal("y", q.Next(userSkip: true)!.Id);
	}

	[Fact]
	public void JumpToMovesCurrent()
	{
		PlayQueue q = new PlayQueue();
		q.Set(Tracks(5));
		Assert.Equal("4", q.JumpTo(3)!.Id);
		Assert.Equal(1, q.Remaining);
	}

	private static string Order(PlayQueue q) => string.Join(",", q.InPlayOrder().Select(t => t.Id));

	[Fact]
	public void MoveKeepsCurrentTrack()
	{
		PlayQueue q = new PlayQueue();
		q.Set(Tracks(5), 2);
		// Перенос трека из-за текущего вперёд: текущий сдвигается на одну позицию дальше, но остаётся «3».
		Assert.True(q.Move(4, 0));
		Assert.Equal("5,1,2,3,4", Order(q));
		Assert.Equal("3", q.Current!.Id);
		Assert.Equal(3, q.CurrentPosition);
		// Перенос трека из-до текущего в конец: позиция текущего уменьшается.
		Assert.True(q.Move(0, 4));
		Assert.Equal("1,2,3,4,5", Order(q));
		Assert.Equal(2, q.CurrentPosition);
		Assert.Equal("4", q.Next(userSkip: true)!.Id);
	}

	[Fact]
	public void MoveCurrentTrackItself()
	{
		PlayQueue q = new PlayQueue();
		q.Set(Tracks(4), 0);
		Assert.True(q.Move(0, 3));
		Assert.Equal("2,3,4,1", Order(q));
		Assert.Equal("1", q.Current!.Id);
		Assert.Equal(0, q.Remaining);
		Assert.Equal("4", q.Previous()!.Id);
	}

	[Fact]
	public void MoveOutOfRangeDoesNothing()
	{
		PlayQueue q = new PlayQueue();
		q.Set(Tracks(3), 1);
		int changes = 0;
		q.Changed += () => changes++;
		Assert.False(q.Move(1, 1));
		Assert.False(q.Move(-1, 0));
		Assert.False(q.Move(0, 3));
		Assert.Equal(0, changes);
		Assert.Equal("1,2,3", Order(q));
	}

	[Fact]
	public void RemoveBeforeAndAfterCurrent()
	{
		PlayQueue q = new PlayQueue();
		q.Set(Tracks(5), 2);
		Assert.False(q.RemoveAt(0));
		Assert.Equal("2,3,4,5", Order(q));
		Assert.Equal("3", q.Current!.Id);
		Assert.Equal(1, q.CurrentPosition);
		Assert.False(q.RemoveAt(3));
		Assert.Equal("2,3,4", Order(q));
		Assert.Equal(3, q.Count);
		Assert.Equal("4", q.Next(userSkip: true)!.Id);
	}

	[Fact]
	public void RemoveCurrentSelectsNextOrPrevious()
	{
		PlayQueue q = new PlayQueue();
		q.Set(Tracks(3), 1);
		Assert.True(q.RemoveAt(1));
		Assert.Equal("3", q.Current!.Id);
		Assert.True(q.RemoveAt(1));
		Assert.Equal("1", q.Current!.Id);
		Assert.True(q.RemoveAt(0));
		Assert.Null(q.Current);
		Assert.Equal(-1, q.CurrentPosition);
		Assert.Equal(0, q.Count);
	}

	[Fact]
	public void RemoveKeepsShuffledOrderConsistent()
	{
		PlayQueue q = new PlayQueue(new Random(7));
		q.Set(Tracks(10), 4, shuffle: true);
		string current = q.Current!.Id;
		int pos = q.PositionOf(q.CurrentIndex);
		Assert.False(q.RemoveAt(pos + 1 < q.Count ? pos + 1 : pos - 1));
		Assert.Equal(current, q.Current!.Id);
		Assert.Equal(9, q.Count);
		// Каждый оставшийся трек встречается в порядке ровно один раз, индексы не выходят за Items.
		IReadOnlyList<int> all = Enumerable.Range(0, q.Count).Select(q.ItemAt).ToList();
		Assert.Equal(9, all.Distinct().Count());
		Assert.All(all, i => Assert.InRange(i, 0, q.Count - 1));
	}

	[Fact]
	public void PositionOfFollowsPlayNext()
	{
		PlayQueue q = new PlayQueue();
		q.Set(Tracks(3));
		q.PlayNext(new MusicTrack { Id = "x" });
		Assert.Equal(1, q.PositionOf(3));
		Assert.Equal(3, q.ItemAt(1));
		Assert.Equal(-1, q.ItemAt(10));
	}
}

public class YandexMusicClientTests
{
	[Theory]
	[InlineData("https://music.yandex.ru/#access_token=y0_AgAAAABCDEFGHIJKLMNOPQRSTUV&token_type=bearer&expires_in=31536000", "y0_AgAAAABCDEFGHIJKLMNOPQRSTUV")]
	[InlineData("  y0_AgAAAABCDEFGHIJKLMNOPQRSTUV  ", "y0_AgAAAABCDEFGHIJKLMNOPQRSTUV")]
	public void ExtractsToken(string input, string expected)
	{
		Assert.Equal(expected, YandexMusicClient.ExtractToken(input));
	}

	[Theory]
	[InlineData("")]
	[InlineData("short")]
	[InlineData("https://music.yandex.ru/home")]
	public void RejectsGarbage(string input)
	{
		Assert.Null(YandexMusicClient.ExtractToken(input));
	}

	[Fact]
	public void PicksBestMp3NotAbovePreferred()
	{
		var opts = new[] { ("aac", 256, "a"), ("mp3", 320, "b"), ("mp3", 192, "c"), ("mp3", 128, "d") };
		Assert.Equal("b", YandexMusicClient.PickQuality(opts, 320)!.Value.Url);
		Assert.Equal("c", YandexMusicClient.PickQuality(opts, 192)!.Value.Url);
		Assert.Equal("d", YandexMusicClient.PickQuality(opts, 64)!.Value.Url);
		Assert.Null(YandexMusicClient.PickQuality(Array.Empty<(string, int, string)>(), 320));
	}

	[Fact]
	public void SignIsStableLowercaseMd5()
	{
		string a = YandexMusicClient.SignPath("/rmusic/U2FsdGVk/abc", "s1");
		Assert.Equal(a, YandexMusicClient.SignPath("/rmusic/U2FsdGVk/abc", "s1"));
		Assert.Matches("^[0-9a-f]{32}$", a);
		Assert.NotEqual(a, YandexMusicClient.SignPath("/rmusic/U2FsdGVk/abc", "s2"));
	}

	[Fact]
	public void BuildsDirectUrl()
	{
		Uri u = YandexMusicClient.BuildDirectUrl("<?xml version=\"1.0\"?><download-info><host>s1.storage.yandex.net</host><path>/rmusic/abc</path><ts>0005</ts><region>-1</region><s>xyz</s></download-info>");
		Assert.StartsWith("https://s1.storage.yandex.net/get-mp3/", u.ToString());
		Assert.EndsWith("/0005/rmusic/abc", u.ToString());
	}

	[Fact]
	public void ParsesTrackJson()
	{
		using JsonDocument d = JsonDocument.Parse("{\"id\":12345,\"title\":\"Song\",\"version\":\"Remix\",\"durationMs\":185000,\"contentWarning\":\"explicit\",\"artists\":[{\"name\":\"A\"},{\"name\":\"B\"}],\"albums\":[{\"id\":777,\"title\":\"Album\",\"coverUri\":\"avatars.yandex.net/get-music-content/1/2/%%\"}]}");
		MusicTrack t = YandexMusicClient.ParseTrack(d.RootElement);
		Assert.Equal("12345", t.Id);
		Assert.Equal("12345:777", t.Key);
		Assert.Equal("Song (Remix)", t.FullTitle);
		Assert.Equal("A, B", t.ArtistText);
		Assert.Equal(TimeSpan.FromSeconds(185), t.Duration);
		Assert.True(t.Explicit);
		Assert.True(t.Available);
		Assert.Equal("https://avatars.yandex.net/get-music-content/1/2/200x200", t.Cover(200));
	}

	[Fact]
	public void ParsesMissingFieldsSafely()
	{
		using JsonDocument d = JsonDocument.Parse("{\"id\":\"5\",\"available\":false}");
		MusicTrack t = YandexMusicClient.ParseTrack(d.RootElement);
		Assert.Equal("5", t.Key);
		Assert.False(t.Available);
		Assert.Null(t.Cover(100));
	}

	[Fact]
	public void ParsesArtistIdsInSameOrderAsNames()
	{
		using JsonDocument d = JsonDocument.Parse("{\"id\":1,\"title\":\"S\",\"artists\":[{\"id\":41,\"name\":\"A\"},{\"id\":\"42\",\"name\":\"B\"},{\"id\":43,\"name\":\"\"},{\"name\":\"C\"}]}");
		MusicTrack t = YandexMusicClient.ParseTrack(d.RootElement);
		Assert.Equal(new[] { "A", "B", "C" }, t.Artists);
		Assert.Equal(new[] { "41", "42", "" }, t.ArtistIds);
		Assert.Equal("41", t.ArtistIdAt(0));
		Assert.Equal("", t.ArtistIdAt(2));
		Assert.Equal("", t.ArtistIdAt(5));
	}

	[Fact]
	public void ArtistIdsSurviveRecordRoundTrip()
	{
		MusicTrack t = new MusicTrack { Id = "1", Artists = new[] { "A", "B" }, ArtistIds = new[] { "10", "20" } };
		MusicTrack back = MusicTrackRecord.From(t).ToTrack();
		Assert.Equal(new[] { "10", "20" }, back.ArtistIds);
		// Запись из старого файла без поля ArtistIds.
		MusicTrack old = new MusicTrackRecord { Id = "2", Artists = new List<string> { "A" }, ArtistIds = null! }.ToTrack();
		Assert.Empty(old.ArtistIds);
		Assert.Equal("", old.ArtistIdAt(0));
	}

	[Theory]
	[InlineData("A, B", new[] { "A", "B" })]
	[InlineData("A feat. B", new[] { "A", "B" })]
	[InlineData("A ft. B & C", new[] { "A", "B & C" })]
	[InlineData("A (feat. B)", new[] { "A", "B" })]
	[InlineData("A; B / C", new[] { "A", "B", "C" })]
	[InlineData("A Featuring B, A", new[] { "A", "B" })]
	[InlineData("AC/DC", new[] { "AC/DC" })]
	[InlineData("Simon & Garfunkel", new[] { "Simon & Garfunkel" })]
	[InlineData("Daft Punk", new[] { "Daft Punk" })]
	[InlineData("Кино", new[] { "Кино" })]
	public void SplitsLocalArtistNames(string text, string[] expected)
	{
		Assert.Equal(expected, ArtistNames.Split(text));
	}

	[Fact]
	public void SplitsEmptyArtistText()
	{
		Assert.Empty(ArtistNames.Split(""));
		Assert.Empty(ArtistNames.Split(null));
	}

	[Theory]
	[InlineData("seen twice", "ST")]
	[InlineData("Кино", "К")]
	[InlineData("$uicideboy$", "U")]
	[InlineData("Simon & Garfunkel", "SG")]
	[InlineData("The Prodigy Band", "TP")]
	[InlineData("", "♪")]
	[InlineData("!!!", "♪")]
	public void ArtistInitials(string name, string expected)
	{
		Assert.Equal(expected, ArtistNames.Initials(name));
	}

	[Fact]
	public void ParsesArtistCoverWithOgImageFallback()
	{
		using JsonDocument d = JsonDocument.Parse("{\"id\":5,\"name\":\"A\",\"ogImage\":\"avatars.yandex.net/get-music-content/9/%%\"}");
		MusicCollection a = YandexMusicClient.ParseArtist(d.RootElement);
		Assert.Equal("https://avatars.yandex.net/get-music-content/9/200x200", a.Cover(200));
	}
}
