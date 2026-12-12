using Metamorph.Core.Localization;

namespace Metamorph.App.Music;

// Английские переводы строк версий 1.8–2.0 (часть C): страница исполнителя, переход к альбому, правка очереди,
// караоке-строка на острове, тема из обложки.
internal static class MusicStringsC
{
	private static bool _done;

	public static void Ensure()
	{
		if (_done)
		{
			return;
		}
		_done = true;
		Loc.AddEnglish(
			("🌊  Волна по треку", "🌊  Track radio"),
			("Волна по треку «{0}»", "Track radio: “{0}”"),
			("Волна по текущему треку — похожая музыка без конца", "Radio from the current track — endless similar music"),
			("Волна по треку есть только для треков Яндекс Музыки.", "Track radio works only for Yandex Music tracks."),
			("Волна по этому треку не вернула треков — попробуйте позже.", "Track radio returned no tracks — try again later."),
			("☰  Все треки", "☰  All tracks"),
			("Страница исполнителя не загрузилась: {0}", "Artist page failed to load: {0}"),
			("Яндекс не прислал данных об исполнителе — откройте «Все треки».", "Yandex sent no artist details — open “All tracks”."),
			("Популярные треки", "Popular tracks"),
			("Альбомы", "Albums"),
			("Синглы и EP", "Singles and EPs"),
			("Сборники и участие", "Compilations and appearances"),
			("Похожие исполнители", "Similar artists"),
			("Добавить в «Мои исполнители» или убрать оттуда", "Add to or remove from “My artists”"),
			("«{0}» — в «Моих исполнителях»", "“{0}” added to “My artists”"),
			("«{0}» убран из «Моих исполнителей»", "“{0}” removed from “My artists”"),
			("💾  Сохранить как плейлист", "💾  Save as playlist"),
			("Новый приватный плейлист в Яндекс Музыке из треков очереди", "New private Yandex Music playlist from the queue"),
			("Сохранить", "Save"),
			("💾  Сохранить очередь как плейлист…", "💾  Save queue as playlist…"),
			("✕  Убрать из очереди", "✕  Remove from queue"),
			("💿  Альбом «{0}»", "💿  Album “{0}”"),
			("Очередь пуста — сохранять нечего.", "The queue is empty — nothing to save."),
			("Плейлист «{0}» сохранён: {1}", "Playlist “{0}” saved: {1}"),
			("Плейлист «{0}» создан пустым: в очереди только файлы с компьютера", "Playlist “{0}” created empty: the queue has only local files"));
	}
}
