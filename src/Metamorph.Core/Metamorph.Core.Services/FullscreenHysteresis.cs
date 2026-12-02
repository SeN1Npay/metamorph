namespace Metamorph.Core.Services;

/// <summary>
/// Гистерезис для «полноэкранного» состояния панели: новое состояние принимается, только если наблюдается
/// дольше порога (вход — EnterSeconds, выход — ExitSeconds), и не чаще раза в MinDwellSeconds.
/// Так короткие переключения окон не дёргают z-order панели и паузу видеообоев.
/// </summary>
public sealed class FullscreenHysteresis
{
	private bool? _candidate;

	private double _candidateSince;

	private double _lastChange = double.NegativeInfinity;

	public double EnterSeconds { get; init; } = 0.6;

	public double ExitSeconds { get; init; } = 1.5;

	public double MinDwellSeconds { get; init; } = 2.0;

	public bool State { get; private set; }

	public FullscreenHysteresis(bool initial = false)
	{
		State = initial;
	}

	/// <summary>Новый замер. Возвращает новое состояние, если оно сменилось, иначе null.</summary>
	public bool? Update(bool observed, double nowSeconds)
	{
		if (observed == State)
		{
			_candidate = null;
			return null;
		}
		if (_candidate != observed)
		{
			_candidate = observed;
			_candidateSince = nowSeconds;
		}
		double need = observed ? EnterSeconds : ExitSeconds;
		if (nowSeconds - _candidateSince < need || nowSeconds - _lastChange < MinDwellSeconds)
		{
			return null;
		}
		State = observed;
		_candidate = null;
		_lastChange = nowSeconds;
		return observed;
	}
}
