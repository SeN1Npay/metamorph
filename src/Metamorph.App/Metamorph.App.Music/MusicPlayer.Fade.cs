using System;
using System.Windows.Threading;

namespace Metamorph.App.Music;

// Мягкие старт и пауза: громкость плавно нарастает и спадает вместо резкого щелчка.
internal sealed partial class MusicPlayer
{
	private const double FadeInMs = 260.0;

	private const double FadeOutMs = 180.0;

	private DispatcherTimer? _fadeTimer;

	private Action? _fadeDone;

	private double _fadeFrom;

	private double _fadeTo;

	private double _fadeMs = FadeInMs;

	private DateTime _fadeStart;

	private bool IsFading => _fadeTimer != null && _fadeTimer.IsEnabled;

	private bool IsFadingOut => IsFading && _fadeDone != null;

	private double FadeTarget => Math.Clamp(Settings.Volume * LoudnessGain, 0.0, 1.0);

	private void FadeIn()
	{
		bool crossfade = _xfArmed;
		_xfArmed = false;
		if (!Settings.SmoothFade && !crossfade)
		{
			CancelFade();
			SetRawVolume(FadeTarget);
			return;
		}
		StartFade(0.0, FadeTarget, null, crossfade ? Math.Max(FadeInMs, Settings.CrossfadeSeconds * 450.0) : FadeInMs);
	}

	private void FadeOutThen(Action done, double ms = FadeOutMs)
	{
		if (!Settings.SmoothFade && ms < 1000.0)
		{
			CancelFade();
			done();
			return;
		}
		StartFade(_player.Volume, 0.0, () =>
		{
			done();
			SetRawVolume(FadeTarget);
		}, ms);
	}

	private void StartFade(double from, double to, Action? done, double ms = FadeInMs)
	{
		if (_disposed)
		{
			return;
		}
		if (_fadeTimer == null)
		{
			_fadeTimer = new DispatcherTimer(DispatcherPriority.Render, _ui)
			{
				Interval = TimeSpan.FromMilliseconds(15.0)
			};
			_fadeTimer.Tick += OnFadeTick;
		}
		_fadeFrom = from;
		_fadeTo = to;
		_fadeMs = Math.Max(1.0, ms);
		_fadeDone = done;
		_fadeStart = DateTime.UtcNow;
		SetRawVolume(from);
		_fadeTimer.Start();
	}

	private void CancelFade()
	{
		_fadeTimer?.Stop();
		_fadeDone = null;
	}

	private void OnFadeTick(object? sender, EventArgs e)
	{
		double k = Math.Min(1.0, (DateTime.UtcNow - _fadeStart).TotalMilliseconds / _fadeMs);
		double eased = k * k * (3.0 - 2.0 * k);
		double to = _fadeTo > 0.0 ? FadeTarget : 0.0;
		SetRawVolume(_fadeFrom + (to - _fadeFrom) * eased);
		if (k < 1.0)
		{
			return;
		}
		_fadeTimer?.Stop();
		Action? done = _fadeDone;
		_fadeDone = null;
		done?.Invoke();
	}

	private void SetRawVolume(double volume)
	{
		if (_disposed)
		{
			return;
		}
		try
		{
			_player.Volume = Math.Clamp(volume, 0.0, 1.0);
		}
		catch (Exception)
		{
		}
	}
}
