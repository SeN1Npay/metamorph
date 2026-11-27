using System;
using System.Windows.Threading;
using Metamorph.App.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Reminders;

// Будильник: запускает «Мою волну» с почти нулевой громкости и за 45 секунд плавно доводит до обычной.
internal static class MusicAlarm
{
	public static async void Start()
	{
		try
		{
			MusicPlayer player = MusicHub.Player;
			if (player.Yandex == null)
			{
				return;
			}
			double target = Math.Max(0.35, player.Volume);
			player.Volume = 0.03;
			await player.StartWaveAsync();
			int step = 0;
			DispatcherTimer ramp = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.0) };
			ramp.Tick += delegate
			{
				step++;
				double k = Math.Min(1.0, step / 45.0);
				player.Volume = 0.03 + (target - 0.03) * k * k;
				if (step >= 45)
				{
					ramp.Stop();
				}
			};
			ramp.Start();
		}
		catch (Exception ex)
		{
			Log.Warn("Будильник: " + ex.Message);
		}
	}
}
