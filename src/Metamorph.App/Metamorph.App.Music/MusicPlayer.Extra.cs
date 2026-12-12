using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using Metamorph.Core.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Music;

// Скорость, таймер сна, статистика и история, «продолжить с места», тексты, настройки волны, плейлисты.
internal sealed partial class MusicPlayer
{
	private readonly Dictionary<string, MusicLyrics?> _lyricsCache = new Dictionary<string, MusicLyrics?>();

	private IReadOnlyList<MusicCollection>? _playlistsCache;

	private DateTime _playlistsAt;

	private DispatcherTimer? _sleepTimer;

	private DateTime? _sleepAt;

	private bool _sleepAfterTrack;

	private TimeSpan? _pendingSeek;

	private int _unsavedListens;

	public MusicStats Stats { get; private set; } = new MusicStats();

	public double Rate => Settings.PlaybackRate;

	public DateTime? SleepAt => _sleepAt;

	public bool SleepAfterTrack => _sleepAfterTrack;

	public event Action? SleepChanged;

	public event Action? RateChanged;

	private static string StatsPath => Path.Combine(MusicSettingsStore.Root, "music-stats.json");

	private void InitExtras()
	{
		Stats = MusicSettingsStore.Read<MusicStats>(StatsPath) ?? new MusicStats();
		if (!Settings.RememberSpeed)
		{
			Settings.PlaybackRate = 1.0;
		}
		Settings.PlaybackRate = SpeedPresets.Clamp(Settings.PlaybackRate);
		_player.MediaOpened += (_, _) => Ui(OnMediaOpened);
		if (Settings.ResumeOnStart)
		{
			RestoreSession();
		}
	}

	// ---------- скорость ----------

	public void SetRate(double rate)
	{
		Settings.PlaybackRate = SpeedPresets.Clamp(rate);
		ApplyRate();
		SaveSettings();
		RateChanged?.Invoke();
	}

	private void ApplyRate()
	{
		if (_disposed || !HasSource)
		{
			return;
		}
		try
		{
			_player.PlaybackSession.PlaybackRate = Settings.PlaybackRate;
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка: скорость — " + ex.Message);
		}
	}

	private void OnMediaOpened()
	{
		ApplyRate();
		if (_pendingSeek.HasValue)
		{
			TimeSpan target = _pendingSeek.Value;
			_pendingSeek = null;
			Seek(target);
		}
	}

	// ---------- таймер сна ----------

	public void SetSleepTimer(TimeSpan after)
	{
		_sleepAfterTrack = false;
		_sleepAt = DateTime.Now + after;
		if (_sleepTimer == null)
		{
			_sleepTimer = new DispatcherTimer(DispatcherPriority.Background, _ui)
			{
				Interval = TimeSpan.FromSeconds(1.0)
			};
			_sleepTimer.Tick += OnSleepTick;
		}
		_sleepTimer.Start();
		SleepChanged?.Invoke();
	}

	public void SetSleepAfterTrack()
	{
		_sleepTimer?.Stop();
		_sleepAt = null;
		_sleepAfterTrack = true;
		SleepChanged?.Invoke();
	}

	public void CancelSleep()
	{
		_sleepTimer?.Stop();
		_sleepAt = null;
		_sleepAfterTrack = false;
		SleepChanged?.Invoke();
	}

	private void OnSleepTick(object? sender, EventArgs e)
	{
		if (!_sleepAt.HasValue)
		{
			_sleepTimer?.Stop();
			return;
		}
		SleepChanged?.Invoke();
		if (DateTime.Now < _sleepAt.Value)
		{
			return;
		}
		_sleepAt = null;
		_sleepTimer?.Stop();
		SleepChanged?.Invoke();
		if (IsPlaying)
		{
			// Засыпание — долгое затухание, чтобы не разбудить тишиной.
			FadeOutThen(() => _player.Pause(), 4000.0);
		}
	}

	private bool ConsumeSleepAfterTrack()
	{
		if (!_sleepAfterTrack)
		{
			return false;
		}
		_sleepAfterTrack = false;
		SleepChanged?.Invoke();
		return true;
	}

	// ---------- статистика и история ----------

	public void SaveStats()
	{
		MusicSettingsStore.Write(StatsPath, Stats);
	}

	private void RecordListen(MusicTrack track, double seconds)
	{
		Stats.AddListen(track, seconds / Math.Max(0.5, Settings.PlaybackRate));
		if (++_unsavedListens >= 5)
		{
			_unsavedListens = 0;
			SaveStats();
		}
	}

	public void ClearHistory()
	{
		Stats.History.Clear();
		SaveStats();
	}

	public void ResetStats()
	{
		Stats.Reset();
		SaveStats();
	}

	private void OnTrackStarted(MusicTrack track)
	{
		ApplyRate();
		Stats.PushHistory(track);
		SaveSession();
		if (Settings.MetaAnnounce)
		{
			try
			{
				App.Current.MascotSay("🎵 " + track.ArtistText + " — " + track.FullTitle);
			}
			catch (Exception ex)
			{
				Log.Warn("Музыка: Мета — " + ex.Message);
			}
		}
	}

	// ---------- «продолжить с места» ----------

	public void SaveSession()
	{
		try
		{
			IReadOnlyList<int> upcoming = Queue.UpcomingIndices(300);
			Settings.SavedQueue = upcoming.Count == 0 ? null : upcoming.Select(i => MusicTrackRecord.From(Queue.Items[i])).ToList();
			Settings.SavedPosition = HasSource ? Position.TotalSeconds : (_pendingSeek?.TotalSeconds ?? 0.0);
			Settings.SavedSource = SourceTitle;
			SaveSettings();
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка: сохранение очереди — " + ex.Message);
		}
	}

	private void RestoreSession()
	{
		List<MusicTrackRecord>? saved = Settings.SavedQueue;
		if (saved == null || saved.Count == 0 || Yandex == null)
		{
			return;
		}
		List<MusicTrack> tracks = saved.Select(r => r.ToTrack()).Where(t => t.Id.Length > 0).ToList();
		if (tracks.Count == 0)
		{
			return;
		}
		Queue.Set(tracks, 0, shuffle: false);
		SourceTitle = Settings.SavedSource ?? "";
		if (Settings.SavedPosition > 2.0)
		{
			_pendingSeek = TimeSpan.FromSeconds(Settings.SavedPosition);
		}
	}

	// ---------- тексты, плейлисты, волна ----------

	public async Task<MusicLyrics?> GetLyricsAsync(MusicTrack track)
	{
		if (LocalMusic.IsLocal(track))
		{
			return LocalMusic.LyricsFor(track);
		}
		if (_lyricsCache.TryGetValue(track.Id, out MusicLyrics? cached))
		{
			return cached;
		}
		MusicLyrics? lyrics = await RequireYandex().GetLyricsAsync(track);
		_lyricsCache[track.Id] = lyrics;
		return lyrics;
	}

	public async Task<IReadOnlyList<MusicCollection>> GetMyPlaylistsAsync()
	{
		if (_playlistsCache != null && DateTime.Now - _playlistsAt < TimeSpan.FromMinutes(2.0))
		{
			return _playlistsCache;
		}
		_playlistsCache = await RequireYandex().GetMyPlaylistsAsync();
		_playlistsAt = DateTime.Now;
		return _playlistsCache;
	}

	public async Task AddToPlaylistAsync(MusicCollection playlist, MusicTrack track)
	{
		await RequireYandex().AddToPlaylistAsync(playlist, track);
		_playlistsCache = null;
	}

	public async Task SetWaveOptionsAsync(string mood, string diversity)
	{
		Settings.WaveMood = mood;
		Settings.WaveDiversity = diversity;
		SaveSettings();
		await RequireYandex().SetWaveSettingsAsync(mood, diversity);
		// Настроение относится только к «Моей волне»: волну по треку не перезапускаем.
		if (IsMyWave)
		{
			await StartWaveAsync();
		}
	}
}
