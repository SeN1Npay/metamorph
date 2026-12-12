using System;
using System.Windows;
using System.Windows.Threading;
using Metamorph.App.Audio;
using Metamorph.App.Desktop;
using Metamorph.Core.Localization;
using Metamorph.Core.Services;
using Microsoft.Win32;

namespace Metamorph.App.Infrastructure;

/// <summary>
/// Режим экономии (1.9): одна служба на всё приложение. «Авто» — включается при работе от батареи, «Вкл» — всегда.
/// Когда режим активен: эффекты рабочего стола, живые обои, GIF и анимации карточек замирают (через общий пульт
/// DesktopActivity — те же паузы, что и при блокировке экрана или экономии заряда Windows), захват звука для
/// визуализаторов (панель, остров, «Музыка», эффекты) останавливается, окно «Музыка» рисует фон без авроры,
/// тема из обложки не перекрашивает панель.
/// Без опроса: батарея отслеживается событием Windows PowerModeChanged, новых таймеров и потоков нет.
/// </summary>
internal static class PowerSaver
{
	private static bool _initialized;
	private static string _mode = PowerSaverPolicy.Auto;
	private static bool _onBattery;
	private static bool _active;

	public static bool Active => _active;

	public static bool OnBattery => _onBattery;

	public static string Mode => _mode;

	/// <summary>Вызывается на UI-потоке после смены режима или питания (только при реальном изменении).</summary>
	public static event Action? Changed;

	public static void Init(AppSettingsStore settings)
	{
		if (_initialized)
		{
			return;
		}
		_initialized = true;
		_mode = PowerSaverPolicy.Normalize(settings.Current.Live?.PowerSaver);
		_onBattery = ReadOnBattery();
		try
		{
			SystemEvents.PowerModeChanged += OnPowerModeChanged;
		}
		catch (Exception ex)
		{
			Log.Warn("Режим экономии: события питания недоступны — " + ex.Message);
		}
		settings.Changed += delegate
		{
			string mode = PowerSaverPolicy.Normalize(settings.Current.Live?.PowerSaver);
			Ui(() => SetMode(mode));
		};
		Update(force: true);
	}

	public static void SetMode(string mode)
	{
		string m = PowerSaverPolicy.Normalize(mode);
		if (m == _mode)
		{
			return;
		}
		_mode = m;
		Update(force: false);
	}

	public static void Shutdown()
	{
		try
		{
			SystemEvents.PowerModeChanged -= OnPowerModeChanged;
		}
		catch
		{
		}
	}

	/// <summary>Строка для «Диагностики»: «включён — работа от батареи», «авто: выключен (питание от сети)» и т. п.</summary>
	public static string Describe()
	{
		string power = _onBattery ? Loc.T("работа от батареи") : Loc.T("питание от сети");
		return _mode switch
		{
			PowerSaverPolicy.On => Loc.T("включён вручную"),
			PowerSaverPolicy.Off => Loc.T("выключен"),
			_ => _active ? Loc.F("авто: включён — {0}", power) : Loc.F("авто: выключен — {0}", power)
		};
	}

	/// <summary>То же для отчёта диагностики (по-английски, как остальные строки system.txt).</summary>
	public static string DescribeInvariant()
	{
		return $"mode={_mode} active={_active} battery={_onBattery}";
	}

	private static void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
	{
		if (e.Mode != PowerModes.StatusChange && e.Mode != PowerModes.Resume)
		{
			return;
		}
		Ui(delegate
		{
			bool battery = ReadOnBattery();
			if (battery == _onBattery)
			{
				return;
			}
			_onBattery = battery;
			Update(force: false);
		});
	}

	private static void Update(bool force)
	{
		bool active = PowerSaverPolicy.IsActive(_mode, _onBattery);
		if (active == _active && !force)
		{
			return;
		}
		bool changed = active != _active;
		_active = active;
		try
		{
			DesktopActivity.SetPowerSaver(active);
			AudioSpectrum.Shared.SetSuspended(active);
		}
		catch (Exception ex)
		{
			Log.Error("Режим экономии: применение", ex);
		}
		if (changed)
		{
			Log.Info("Режим экономии: " + DescribeInvariant());
			try
			{
				Changed?.Invoke();
			}
			catch (Exception ex)
			{
				Log.Error("Режим экономии: подписчик", ex);
			}
		}
	}

	private static bool ReadOnBattery()
	{
		try
		{
			return System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline;
		}
		catch
		{
			return false;
		}
	}

	private static void Ui(Action action)
	{
		Dispatcher? d = Application.Current?.Dispatcher;
		if (d == null || d.CheckAccess())
		{
			action();
			return;
		}
		d.BeginInvoke(action);
	}
}
