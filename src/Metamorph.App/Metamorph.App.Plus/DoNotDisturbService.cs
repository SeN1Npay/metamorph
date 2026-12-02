using System;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// «Не беспокоить» одной кнопкой: прячет панель, док и карточки рабочего стола сразу — без затемнения экрана,
// просто комбинирует уже существующие переключатели видимости (SessionController.ToggleBar/ToggleDock/SetCardsVisible).
// Повторное включение возвращает ровно то, что было видно до этого (а не всё подряд).
internal static class DoNotDisturbService
{
	private static bool _barWasVisible;

	private static bool _dockWasVisible;

	private static bool _cardsWereVisible;

	public static bool Active { get; private set; }

	public static void Toggle()
	{
		SessionController? session = App.Current?.Session;
		if (session == null)
		{
			return;
		}
		try
		{
			if (!Active)
			{
				// Запоминаем, что было видно до «Не беспокоить», чтобы вернуть именно это, а не включить всё обратно.
				_barWasVisible = session.IsBarVisible;
				_dockWasVisible = session.IsDockVisible;
				_cardsWereVisible = session.CardsVisible;
				if (_barWasVisible)
				{
					session.ToggleBar();
				}
				if (_dockWasVisible)
				{
					session.ToggleDock();
				}
				if (_cardsWereVisible)
				{
					session.SetCardsVisible(visible: false);
				}
				Active = true;
			}
			else
			{
				if (_barWasVisible && !session.IsBarVisible)
				{
					session.ToggleBar();
				}
				if (_dockWasVisible && !session.IsDockVisible)
				{
					session.ToggleDock();
				}
				if (_cardsWereVisible)
				{
					session.SetCardsVisible(visible: true);
				}
				Active = false;
			}
			session.Announce(Active ? "🔕" : "🔔", Loc.T("Не беспокоить"), Active ? Loc.T("включено") : Loc.T("выключено"));
		}
		catch (Exception ex)
		{
			Log.Warn("Не беспокоить: " + ex.Message);
		}
	}

	private static bool _locReady;

	static DoNotDisturbService()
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
		Loc.AddEnglish(("Не беспокоить", "Do not disturb"), ("включено", "on"), ("выключено", "off"));
	}
}
