using System;
using Metamorph.App.Music;
using Metamorph.Core.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Island;

/// <summary>
/// Строка караоке на острове (1.9): текущая строка синхронного текста песни встроенного плеера.
/// Включается галочкой «Строка караоке на острове». Проверка идёт на уже существующем тике острова (250 мс) и ничего
/// не выделяет: сравнивается номер строки, текст меняется только при смене строки. Текст песни грузится один раз
/// на трек (кэш плеера), только пока галочка включена и играет встроенный плеер.
/// </summary>
internal sealed class IslandKaraoke
{
	private static readonly TimeSpan Lead = TimeSpan.FromMilliseconds(300.0);

	private string? _trackId;
	private MusicLyrics? _lyrics;
	private int _index = -1;

	/// <summary>Текущая строка или null (нет синхронного текста, пауза, галочка выключена).</summary>
	public string? Line { get; private set; }

	/// <summary>true — строка сменилась, остров должен обновить подписи.</summary>
	public bool Update()
	{
		LiveSettings? live = null;
		try
		{
			live = App.Current?.Services?.Settings.Current.Live;
		}
		catch
		{
		}
		if (live == null || !live.IslandKaraoke || !MusicHub.IsStarted)
		{
			return Hide();
		}
		MusicPlayer player = MusicHub.Player;
		MusicTrack? track = player.Current;
		if (track == null || !player.IsPlaying)
		{
			return Hide();
		}
		if (!string.Equals(track.Id, _trackId, StringComparison.Ordinal))
		{
			_trackId = track.Id;
			_lyrics = null;
			_index = -1;
			Load(player, track);
			return SetLine(null);
		}
		MusicLyrics? lyrics = _lyrics;
		if (lyrics == null || !lyrics.Synced || lyrics.Lines.Count == 0)
		{
			return Hide();
		}
		int index = LyricsParser.IndexAt(lyrics.Lines, player.Position + Lead);
		if (index == _index)
		{
			return false;
		}
		_index = index;
		string? text = index >= 0 && index < lyrics.Lines.Count ? lyrics.Lines[index].Text : null;
		return SetLine(string.IsNullOrWhiteSpace(text) ? null : text);
	}

	private bool SetLine(string? line)
	{
		if (string.Equals(line, Line, StringComparison.Ordinal))
		{
			return false;
		}
		Line = line;
		return true;
	}

	private bool Hide()
	{
		// После паузы или выключения строка пересчитается заново, даже если номер не изменился.
		_index = -1;
		return SetLine(null);
	}

	private async void Load(MusicPlayer player, MusicTrack track)
	{
		string id = track.Id;
		try
		{
			MusicLyrics? lyrics = await player.GetLyricsAsync(track);
			if (string.Equals(_trackId, id, StringComparison.Ordinal))
			{
				_lyrics = lyrics;
			}
		}
		catch (Exception ex)
		{
			// Нет входа, нет сети — строки просто не будет; основной текст песни в окне «Музыка» покажет причину.
			Log.Warn("Остров: текст для караоке — " + ex.Message);
		}
	}
}
