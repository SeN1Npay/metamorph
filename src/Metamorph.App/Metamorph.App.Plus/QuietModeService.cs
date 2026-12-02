using System;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// «Тишина» — один переключатель, комбинирующий уже существующие возможности: ставит анимированные/видео-обои на
// паузу (SessionController.ToggleWallpaperPause, уже умеет это) и выключает тихие звуки интерфейса (UiSounds.Enabled).
// Не трогает интенсивность частиц/визуализатора и прочие тонкие настройки — только то, что явно одобрено как минимум.
internal static class QuietModeService
{
	// true — именно МЫ поставили обои на паузу / выключили звук, значит именно мы и должны это откатить при выходе.
	private static bool _pausedWallpaperByUs;

	private static bool _mutedSoundsByUs;

	public static bool Active { get; private set; }

	public static void Toggle()
	{
		SessionController? session = App.Current?.Session;
		try
		{
			if (!Active)
			{
				if (session != null && !session.IsWallpaperPaused)
				{
					session.ToggleWallpaperPause();
					_pausedWallpaperByUs = true;
				}
				if (UiSounds.Enabled)
				{
					UiSounds.Enabled = false;
					_mutedSoundsByUs = true;
				}
				Active = true;
			}
			else
			{
				if (_pausedWallpaperByUs && session != null && session.IsWallpaperPaused)
				{
					session.ToggleWallpaperPause();
				}
				if (_mutedSoundsByUs)
				{
					UiSounds.Enabled = PlusService.Settings.UiSounds;
				}
				_pausedWallpaperByUs = false;
				_mutedSoundsByUs = false;
				Active = false;
			}
			session?.Announce(Active ? "🌙" : "🔆", Loc.T("Тишина"), Active ? Loc.T("включена") : Loc.T("выключена"));
		}
		catch (Exception ex)
		{
			Log.Warn("Тишина: " + ex.Message);
		}
	}

	private static bool _locReady;

	static QuietModeService()
	{
		RegisterEnglish();
	}

	private static void RegisterEnglish()
	{
		if (_locReady)
		{
			return;
		}
		_locReady = true;
		Loc.AddEnglish(("Тишина", "Quiet mode"), ("включена", "on"), ("выключена", "off"));
	}
}
