using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;
using Metamorph.Core.Services;
using Windows.Media;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage.Streams;

namespace Metamorph.App.Music;

// Движок на Windows.Media.Playback.MediaPlayer. CommandManager регистрирует плеер в системных медиа-элементах
// (SMTC), поэтому остров, модуль media, карточка-плеер и медиаклавиши работают с ним сами.
// Все методы вызываются из UI-потока; события MediaPlayer перебрасываются в него через Dispatcher.
internal sealed partial class MusicPlayer : IDisposable
{
	private readonly MediaPlayer _player;

	private readonly Dispatcher _ui;

	private readonly HashSet<string> _liked = new HashSet<string>();

	private int _loadToken;

	private bool _toppingUp;

	private string _playId = "";

	private bool _disposed;

	public PlayQueue Queue { get; } = new PlayQueue();

	public MusicSettings Settings { get; }

	public YandexMusicClient? Yandex { get; private set; }

	public bool IsWave { get; private set; }

	// Какая волна играет: «Моя волна» (user:onyourwave) или волна по треку (track:<id>).
	public string Station { get; private set; } = YandexMusicClient.WaveStation;

	// Именно «Моя волна» — для главной и раздела «Моя волна»; волна по треку туда не относится.
	public bool IsMyWave => IsWave && Station == YandexMusicClient.WaveStation;

	public bool IsLoading { get; private set; }

	public string SourceTitle { get; private set; } = "";

	public MusicTrack? Current => Queue.Current;

	public bool Shuffle => Settings.Shuffle;

	public bool HasSource => _player.Source != null;

	public bool IsPlaying => _player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing;

	public TimeSpan Position => _player.PlaybackSession.Position;

	public TimeSpan Duration
	{
		get
		{
			TimeSpan d = _player.PlaybackSession.NaturalDuration;
			return d > TimeSpan.Zero ? d : (Current?.Duration ?? TimeSpan.Zero);
		}
	}

	public double Volume
	{
		get => Settings.Volume;
		set
		{
			Settings.Volume = Math.Clamp(value, 0.0, 1.0);
			if (!IsFading)
			{
				SetRawVolume(FadeTarget);
			}
		}
	}

	public event Action? TrackChanged;

	public event Action? StateChanged;

	public event Action? LoginChanged;

	public event Action? LikesChanged;

	public event Action<string>? ErrorOccurred;

	public MusicPlayer()
	{
		_ui = Dispatcher.CurrentDispatcher;
		Settings = MusicSettingsStore.Load();
		Queue.Repeat = Settings.Repeat;
		_player = new MediaPlayer
		{
			AudioCategory = MediaPlayerAudioCategory.Media,
			AutoPlay = false,
			Volume = Math.Clamp(Settings.Volume, 0.0, 1.0)
		};
		MediaPlaybackCommandManager commands = _player.CommandManager;
		// Пока трек не загружен, не регистрируемся в системных медиа-элементах: иначе Windows видит пустую сессию
		// Metamorph.exe, она отвечает 0x80070015 «не готово», а остров и модуль media показывают её вместо настоящего плеера.
		// Включается в LoadAndPlay перед установкой Source, выключается в Stop().
		commands.IsEnabled = false;
		commands.NextBehavior.EnablingRule = MediaCommandEnablingRule.Always;
		commands.PreviousBehavior.EnablingRule = MediaCommandEnablingRule.Always;
		commands.NextReceived += (_, args) =>
		{
			args.Handled = true;
			Ui(() => Fire(NextAsync(userSkip: true)));
		};
		commands.PreviousReceived += (_, args) =>
		{
			args.Handled = true;
			Ui(() => Fire(PreviousAsync()));
		};
		_player.MediaEnded += (_, _) => Ui(() => Fire(NextAsync(userSkip: false)));
		_player.MediaFailed += (_, args) =>
		{
			string message = args.ErrorMessage;
			Ui(() => OnFailed(message));
		};
		_player.PlaybackSession.PlaybackStateChanged += (_, _) => Ui(() => StateChanged?.Invoke());
		string? token = Secrets.Unprotect(Settings.YandexTokenProtected);
		if (token != null)
		{
			Yandex = new YandexMusicClient(token);
		}
		InitExtras();
		InitCrossfade();
	}

	public bool IsLiked(MusicTrack? track) => track != null && (_liked.Contains(track.Id) || (LocalMusic.IsLocal(track) && LocalMusic.IsFavorite(track)));

	public async Task<MusicAccount> LoginAsync(string token)
	{
		YandexMusicClient client = new YandexMusicClient(token);
		MusicAccount account;
		try
		{
			account = await client.GetAccountAsync();
		}
		catch
		{
			client.Dispose();
			throw;
		}
		Yandex?.Dispose();
		Yandex = client;
		Settings.YandexTokenProtected = Secrets.Protect(token);
		SaveSettings();
		Log.Info("Музыка: вход в Яндекс выполнен (" + account.Login + ")");
		LoginChanged?.Invoke();
		return account;
	}

	public void Logout()
	{
		Stop();
		Queue.Clear();
		IsWave = false;
		SourceTitle = "";
		_liked.Clear();
		Yandex?.Dispose();
		Yandex = null;
		Settings.YandexTokenProtected = null;
		Settings.SavedQueue = null;
		SaveSettings();
		TrackChanged?.Invoke();
		LoginChanged?.Invoke();
	}

	public void Stop()
	{
		_loadToken++;
		IsLoading = false;
		try
		{
			_player.Pause();
			_player.Source = null;
			_player.CommandManager.IsEnabled = false;
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка: остановка — " + ex.Message);
		}
		StateChanged?.Invoke();
	}

	public Task PlayListAsync(IReadOnlyList<MusicTrack> tracks, int start, string source, bool shuffle = false)
	{
		if (tracks.Count == 0)
		{
			return Task.CompletedTask;
		}
		ReportCurrentEnd(skipped: true);
		IsWave = false;
		SourceTitle = source;
		if (shuffle && !Settings.Shuffle)
		{
			Settings.Shuffle = true;
		}
		Queue.Set(tracks.ToList(), start, Settings.Shuffle);
		return LoadCurrentAsync(0);
	}

	public Task StartWaveAsync()
	{
		return StartStationAsync(YandexMusicClient.WaveStation, Loc.T("Моя волна"), null);
	}

	// Волна по треку: похожая музыка без конца, начиная с этого трека. Если он уже играет — не перезапускается.
	public Task StartTrackWaveAsync(MusicTrack seed)
	{
		string? station = LocalMusic.IsLocal(seed) ? null : YandexMusicClient.TrackStation(seed);
		if (station == null)
		{
			throw new InvalidOperationException(Loc.T("Волна по треку есть только для треков Яндекс Музыки."));
		}
		return StartStationAsync(station, Loc.F("Волна по треку «{0}»", seed.FullTitle), seed);
	}

	private async Task StartStationAsync(string station, string title, MusicTrack? seed)
	{
		YandexMusicClient y = RequireYandex();
		IsLoading = true;
		StateChanged?.Invoke();
		IReadOnlyList<MusicTrack> tracks;
		try
		{
			tracks = await y.GetStationTracksAsync(station, seed?.Key);
		}
		finally
		{
			IsLoading = false;
			StateChanged?.Invoke();
		}
		if (seed != null)
		{
			tracks = tracks.Where(t => t.Id != seed.Id).ToList();
		}
		if (tracks.Count == 0)
		{
			throw new InvalidOperationException(seed == null ? Loc.T("Волна не вернула треков — попробуйте позже.") : Loc.T("Волна по этому треку не вернула треков — попробуйте позже."));
		}
		// Сид уже играет — оставляем его звучать, волна продолжится после него.
		bool keep = seed != null && Current != null && Current.Id == seed.Id && HasSource;
		if (!keep)
		{
			ReportCurrentEnd(skipped: true);
		}
		IsWave = true;
		Station = station;
		SourceTitle = title;
		List<MusicTrack> list = new List<MusicTrack>(tracks.Count + 1);
		if (seed != null)
		{
			list.Add(keep ? Current! : seed);
		}
		list.AddRange(tracks);
		Queue.Set(list, 0, shuffle: false);
		Background(() => y.StationFeedbackAsync(station, "radioStarted", null, 0.0));
		if (keep)
		{
			TrackChanged?.Invoke();
			StateChanged?.Invoke();
			return;
		}
		await LoadCurrentAsync(0);
	}

	public async Task NextAsync(bool userSkip)
	{
		ReportCurrentEnd(userSkip);
		if (!userSkip && ConsumeSleepAfterTrack())
		{
			Queue.Next(userSkip: false);
			Stop();
			TrackChanged?.Invoke();
			return;
		}
		if (IsWave && Queue.Remaining <= 0)
		{
			await TopUpWaveAsync();
		}
		if (Queue.Next(userSkip) == null)
		{
			try
			{
				_player.Pause();
				if (HasSource)
				{
					_player.PlaybackSession.Position = TimeSpan.Zero;
				}
			}
			catch
			{
			}
			StateChanged?.Invoke();
			return;
		}
		await LoadCurrentAsync(0);
	}

	public async Task PreviousAsync()
	{
		if (HasSource && Position.TotalSeconds > 3.0)
		{
			Seek(TimeSpan.Zero);
			return;
		}
		ReportCurrentEnd(skipped: true);
		if (Queue.Previous() != null)
		{
			await LoadCurrentAsync(0);
		}
	}

	public async Task JumpToAsync(int itemIndex)
	{
		ReportCurrentEnd(skipped: true);
		if (Queue.JumpTo(itemIndex) != null)
		{
			await LoadCurrentAsync(0);
		}
	}

	public void PlayNext(MusicTrack track)
	{
		if (Queue.Count == 0)
		{
			Fire(PlayListAsync(new[] { track }, 0, ""));
			return;
		}
		Queue.PlayNext(track);
	}

	public void TogglePlay()
	{
		if (IsPlaying && !IsFadingOut)
		{
			FadeOutThen(() => _player.Pause());
			return;
		}
		if (IsPlaying)
		{
			CancelFade();
			StartFade(_player.Volume, FadeTarget, null);
			return;
		}
		if (!HasSource)
		{
			if (Queue.Current != null)
			{
				Fire(LoadCurrentAsync(0));
			}
			return;
		}
		FadeIn();
		_player.Play();
	}

	public void Seek(TimeSpan position)
	{
		if (!HasSource)
		{
			return;
		}
		try
		{
			_player.PlaybackSession.Position = position < TimeSpan.Zero ? TimeSpan.Zero : position;
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка: перемотка — " + ex.Message);
		}
	}

	public void SetShuffle(bool on)
	{
		Settings.Shuffle = on;
		if (!IsWave)
		{
			Queue.SetShuffle(on);
		}
		StateChanged?.Invoke();
	}

	public void CycleRepeat()
	{
		Queue.Repeat = Queue.Repeat switch
		{
			RepeatMode.Off => RepeatMode.All,
			RepeatMode.All => RepeatMode.One,
			_ => RepeatMode.Off
		};
		Settings.Repeat = Queue.Repeat;
		StateChanged?.Invoke();
	}

	public void SetQuality(int kbps)
	{
		Settings.PreferredKbps = kbps;
		SaveSettings();
	}

	public void SetReportPlayback(bool on)
	{
		Settings.ReportPlayback = on;
		SaveSettings();
	}

	public void SetLiked(IEnumerable<MusicTrack> tracks)
	{
		_liked.Clear();
		foreach (MusicTrack track in tracks)
		{
			_liked.Add(track.Id);
		}
		LikesChanged?.Invoke();
	}

	public async Task RefreshLikesAsync()
	{
		YandexMusicClient? y = Yandex;
		if (y == null)
		{
			return;
		}
		IReadOnlyList<string> ids = await y.GetLikedTrackIdsAsync();
		_liked.Clear();
		foreach (string id in ids)
		{
			_liked.Add(id);
		}
		LikesChanged?.Invoke();
	}

	public async Task ToggleLikeAsync(MusicTrack track)
	{
		if (LocalMusic.IsLocal(track))
		{
			LocalMusic.ToggleFavorite(track);
			LikesChanged?.Invoke();
			return;
		}
		YandexMusicClient y = RequireYandex();
		bool like = !_liked.Contains(track.Id);
		await y.SetLikeAsync(track, like);
		if (like)
		{
			_liked.Add(track.Id);
		}
		else
		{
			_liked.Remove(track.Id);
		}
		LikesChanged?.Invoke();
	}

	public async Task DislikeCurrentAsync()
	{
		MusicTrack? track = Current;
		if (track == null)
		{
			return;
		}
		if (LocalMusic.IsLocal(track))
		{
			await NextAsync(userSkip: true);
			return;
		}
		YandexMusicClient y = RequireYandex();
		await y.DislikeAsync(track);
		_liked.Remove(track.Id);
		LikesChanged?.Invoke();
		await NextAsync(userSkip: true);
	}

	public void SaveSettings()
	{
		MusicSettingsStore.Save(Settings);
	}

	private YandexMusicClient RequireYandex()
	{
		return Yandex ?? throw new InvalidOperationException(Loc.T("Сначала войдите в Яндекс Музыку."));
	}

	private async Task LoadCurrentAsync(int attempt)
	{
		int token = ++_loadToken;
		MusicTrack? track = Queue.Current;
		TrackChanged?.Invoke();
		if (track == null)
		{
			Stop();
			return;
		}
		YandexMusicClient? y = Yandex;
		if (y == null && !LocalMusic.IsLocal(track))
		{
			ErrorOccurred?.Invoke(Loc.T("Сначала войдите в Яндекс Музыку."));
			return;
		}
		IsLoading = true;
		StateChanged?.Invoke();
		bool retry = false;
		try
		{
			if (!track.Available)
			{
				throw new InvalidOperationException(Loc.T("трек недоступен (регион или подписка)"));
			}
			Uri url = LocalMusic.IsLocal(track) ? LocalMusic.UriOf(track) : await y!.GetStreamUrlAsync(track, Settings.PreferredKbps);
			if (token != _loadToken || _disposed)
			{
				return;
			}
			MediaPlaybackItem item = new MediaPlaybackItem(MediaSource.CreateFromUri(url));
			MediaItemDisplayProperties props = item.GetDisplayProperties();
			props.Type = MediaPlaybackType.Music;
			props.MusicProperties.Title = track.FullTitle;
			props.MusicProperties.Artist = track.ArtistText;
			props.MusicProperties.AlbumTitle = track.AlbumTitle;
			string? cover = track.Cover(400);
			if (cover != null)
			{
				props.Thumbnail = RandomAccessStreamReference.CreateFromUri(new Uri(cover));
			}
			item.ApplyDisplayProperties(props);
			CancelFade();
			if (Settings.SmoothFade)
			{
				SetRawVolume(0.0);
			}
			_player.CommandManager.IsEnabled = true;
			_player.Source = item;
			_player.Play();
			FadeIn();
			OnTrackStarted(track);
			_playId = Guid.NewGuid().ToString();
			if (IsWave && y != null)
			{
				string station = Station;
				Background(() => y.StationFeedbackAsync(station, "trackStarted", track, 0.0));
				if (Queue.Remaining < 2)
				{
					Fire(TopUpWaveAsync());
				}
			}
		}
		catch (YandexAuthException ex)
		{
			if (token == _loadToken)
			{
				ErrorOccurred?.Invoke(ex.Message);
			}
		}
		catch (Exception ex)
		{
			if (token == _loadToken)
			{
				Log.Warn("Музыка: «" + track.FullTitle + "» — " + ex.Message);
				ErrorOccurred?.Invoke(Loc.F("Не удалось включить «{0}»: {1}", track.FullTitle, ex.Message));
				retry = attempt < 5;
			}
		}
		finally
		{
			if (token == _loadToken)
			{
				IsLoading = false;
				StateChanged?.Invoke();
			}
		}
		if (retry && Queue.Next(userSkip: true) != null)
		{
			await LoadCurrentAsync(attempt + 1);
		}
	}

	private async Task TopUpWaveAsync()
	{
		YandexMusicClient? y = Yandex;
		if (_toppingUp || y == null || !IsWave)
		{
			return;
		}
		_toppingUp = true;
		string station = Station;
		try
		{
			IReadOnlyList<MusicTrack> more = await y.GetStationTracksAsync(station, Queue.Current?.Key);
			HashSet<string> upcoming = new HashSet<string>(Queue.UpcomingIndices(500).Select(i => Queue.Items[i].Id));
			// Пока грузилось, могли переключить волну — чужие треки не добавляем.
			if (IsWave && Station == station)
			{
				Queue.Append(more.Where(t => !upcoming.Contains(t.Id)).ToList());
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка: волна — " + ex.Message);
		}
		finally
		{
			_toppingUp = false;
		}
	}

	// Отчёт Яндексу о том, что текущий трек дослушан или пропущен (волна + история).
	private void ReportCurrentEnd(bool skipped)
	{
		YandexMusicClient? y = Yandex;
		MusicTrack? track = Current;
		if (track == null || !HasSource)
		{
			return;
		}
		double played = Position.TotalSeconds;
		if (!skipped && played < 1.0)
		{
			played = track.Duration.TotalSeconds;
		}
		RecordListen(track, played);
		if (IsWave && y != null)
		{
			string type = skipped ? "skip" : "trackFinished";
			string station = Station;
			Background(() => y.StationFeedbackAsync(station, type, track, played));
		}
		if (y != null && Settings.ReportPlayback && played >= 1.0 && !LocalMusic.IsLocal(track))
		{
			string playId = _playId;
			Background(() => y.ReportPlayAsync(track, played, playId));
		}
	}

	private void OnFailed(string message)
	{
		MusicTrack? track = Current;
		Log.Warn("Музыка: ошибка воспроизведения «" + track?.FullTitle + "» — " + message);
		ErrorOccurred?.Invoke(Loc.F("Ошибка воспроизведения: {0}", message));
		if (Queue.Remaining > 0 || IsWave)
		{
			Fire(NextAsync(userSkip: true));
		}
	}

	private static void Background(Func<Task> work)
	{
		Task.Run(async () =>
		{
			try
			{
				await work();
			}
			catch (Exception ex)
			{
				Log.Warn("Музыка: отчёт Яндексу — " + ex.Message);
			}
		});
	}

	private void Fire(Task task)
	{
		task.ContinueWith(t =>
		{
			Exception? ex = t.Exception?.GetBaseException();
			if (ex != null)
			{
				Log.Warn("Музыка: " + ex.Message);
				Ui(() => ErrorOccurred?.Invoke(ex.Message));
			}
		}, TaskContinuationOptions.OnlyOnFaulted);
	}

	private void Ui(Action action)
	{
		if (!_disposed)
		{
			_ui.BeginInvoke(action);
		}
	}

	public void Dispose()
	{
		if (_disposed)
		{
			return;
		}
		CancelFade();
		_sleepTimer?.Stop();
		SaveSession();
		SaveStats();
		_disposed = true;
		SaveSettings();
		try
		{
			_player.Pause();
			_player.Dispose();
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка: закрытие плеера — " + ex.Message);
		}
		Yandex?.Dispose();
	}
}
