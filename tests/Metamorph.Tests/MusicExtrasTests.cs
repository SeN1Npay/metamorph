using System;
using System.Linq;
using Metamorph.Core.Music;
using Xunit;

namespace Metamorph.Tests;

public class MusicExtrasTests
{
	[Fact]
	public void ParsesLrcWithSeveralTagsAndMeta()
	{
		MusicLyrics l = LyricsParser.Parse("[ar:Someone]\n[00:12.50]First\n[00:05.1][00:20.00]Chorus\n\n[01:02]Last");
		Assert.True(l.Synced);
		Assert.Equal(new[] { "Chorus", "First", "Chorus", "Last" }, l.Lines.Select(x => x.Text).ToArray());
		Assert.Equal(TimeSpan.FromMilliseconds(5100), l.Lines[0].Time);
		Assert.Equal(TimeSpan.FromSeconds(62), l.Lines[3].Time);
	}

	[Fact]
	public void ParsesPlainText()
	{
		MusicLyrics l = LyricsParser.Parse("\n\nLine one\r\n\r\nLine two\n\n");
		Assert.False(l.Synced);
		Assert.Equal(new[] { "Line one", "", "Line two" }, l.Lines.Select(x => x.Text).ToArray());
	}

	[Fact]
	public void FindsCurrentLine()
	{
		MusicLyrics l = LyricsParser.Parse("[00:01.00]a\n[00:03.00]b\n[00:05.00]c");
		Assert.Equal(-1, LyricsParser.IndexAt(l.Lines, TimeSpan.FromSeconds(0.5)));
		Assert.Equal(0, LyricsParser.IndexAt(l.Lines, TimeSpan.FromSeconds(2.9)));
		Assert.Equal(2, LyricsParser.IndexAt(l.Lines, TimeSpan.FromSeconds(60)));
	}

	[Fact]
	public void CountsPlaysAfterHalfOrThirtySeconds()
	{
		MusicStats s = new MusicStats();
		MusicTrack shortTrack = new MusicTrack { Id = "1", Title = "A", Artists = new[] { "X" }, Duration = TimeSpan.FromSeconds(40) };
		MusicTrack longTrack = new MusicTrack { Id = "2", Title = "B", Artists = new[] { "X", "Y" }, Duration = TimeSpan.FromSeconds(300) };
		Assert.False(s.AddListen(shortTrack, 10));
		Assert.True(s.AddListen(shortTrack, 20));
		Assert.True(s.AddListen(longTrack, 31));
		Assert.Equal(2, s.Plays);
		Assert.Equal(61, s.TotalSeconds, 3);
		Assert.Equal("X", s.TopArtists(1)[0].Key);
		Assert.Equal("2", s.TopTracks(1)[0].Id);
	}

	[Fact]
	public void HistoryMovesRepeatsToTopAndIsCapped()
	{
		MusicStats s = new MusicStats();
		for (int i = 0; i < MusicStats.HistoryLimit + 5; i++)
		{
			s.PushHistory(new MusicTrack { Id = i.ToString() });
		}
		s.PushHistory(new MusicTrack { Id = "10" });
		Assert.Equal(MusicStats.HistoryLimit, s.History.Count);
		Assert.Equal("10", s.History[0].Id);
		Assert.Single(s.History, r => r.Id == "10");
	}

	[Fact]
	public void TrackRecordRoundTrips()
	{
		MusicTrack t = new MusicTrack { Id = "7", AlbumId = "8", Title = "T", Version = "V", Artists = new[] { "A" }, Duration = TimeSpan.FromSeconds(99), CoverUri = "c/%%", Explicit = true };
		MusicTrack back = MusicTrackRecord.From(t).ToTrack();
		Assert.Equal(t.Key, back.Key);
		Assert.Equal(t.FullTitle, back.FullTitle);
		Assert.Equal(t.Duration, back.Duration);
		Assert.True(back.Explicit);
	}

	[Fact]
	public void DescribesSpeed()
	{
		Assert.Equal("Slowed", SpeedPresets.Describe(0.85));
		Assert.Equal("1×", SpeedPresets.Describe(1.0));
		Assert.Equal("1.4×", SpeedPresets.Describe(1.4));
		Assert.Equal(2.0, SpeedPresets.Clamp(5));
	}
}
