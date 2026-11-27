using System;
using System.Windows.Threading;
using Metamorph.Core.Music;

namespace Metamorph.App.Music;

// Плавный переход между треками: за N секунд до конца трек мягко затухает, следующий плавно нарастает.
// Выравнивание громкости: громкие треки (по данным R128 от Яндекса) чуть приглушаются до уровня ≈ −11 LUFS.
internal sealed partial class MusicPlayer
{
	private const double TargetLufs = -11.0;

	private DispatcherTimer? _xfTimer;

	private bool _xfArmed;

	private string? _xfKey;

	private double LoudnessGain
	{
		get
		{
			if (!Settings.Normalize || TrackInfo.Loudness(Current) is not double lufs)
			{
				return 1.0;
			}
			return Math.Clamp(Math.Pow(10.0, (TargetLufs - lufs) / 20.0), 0.3, 1.0);
		}
	}

	private void InitCrossfade()
	{
		_xfTimer = new DispatcherTimer(DispatcherPriority.Background, _ui) { Interval = TimeSpan.FromMilliseconds(250.0) };
		_xfTimer.Tick += delegate
		{
			CrossfadeTick();
		};
		_xfTimer.Start();
	}

	private void CrossfadeTick()
	{
		int seconds = Settings.CrossfadeSeconds;
		MusicTrack? track = Current;
		if (_disposed || seconds <= 0 || track == null || !IsPlaying)
		{
			return;
		}
		TimeSpan duration = Duration;
		if (duration.TotalSeconds < seconds * 3 + 10)
		{
			return;
		}
		double left = (duration - Position).TotalSeconds / Math.Max(0.25, Settings.PlaybackRate);
		if (_xfKey == track.Key)
		{
			// Перемотали назад после начала затухания — вернуть громкость.
			if (left > seconds + 1.5)
			{
				_xfKey = null;
				_xfArmed = false;
				StartFade(_player.Volume, FadeTarget, null, 400.0);
			}
			return;
		}
		if (left > seconds || left <= 0.3 || IsFading)
		{
			return;
		}
		_xfKey = track.Key;
		_xfArmed = true;
		StartFade(_player.Volume, 0.0, null, left * 1000.0);
	}
}
