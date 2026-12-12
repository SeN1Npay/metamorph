using Metamorph.Core.Localization;

namespace Metamorph.App.Plus;

// Английские тексты окон «Резервная копия» и «Пересобрать из исходников»: раньше эти сообщения
// показывались только по-русски при любом языке интерфейса.
internal static class PlusDialogStrings
{
	private static bool _registered;

	public static void Ensure()
	{
		if (_registered)
		{
			return;
		}
		_registered = true;
		Loc.AddEnglish(
			("Не нашла исходники Metamorph рядом с программой. Кнопка работает, когда Metamorph запущен из папки artifacts внутри проекта.", "Couldn't find the Metamorph sources next to the app. This button works when Metamorph runs from the artifacts folder inside the project."),
			("Metamorph закроется, соберётся из исходников в:\n{0}\nи запустится снова (обычно 30–90 секунд). Продолжить?", "Metamorph will close, rebuild from the sources in:\n{0}\nand start again (usually 30–90 seconds). Continue?"),
			("Не удалось запустить обновление: ", "Could not start the update: "),
			("Резервная копия сохранена (файлов: {0}).\nВнутри настройки, темы, док, напоминания и настройки музыки. Токен Яндекса зашифрован для этого ПК — на другом придётся войти заново.", "Backup saved (files: {0}).\nIt holds settings, themes, the dock, reminders and music settings. The Yandex token is encrypted for this PC, so you will have to sign in again on another one."),
			("Не удалось сохранить: ", "Could not save: "),
			("Текущие настройки будут заменены файлами из архива. Продолжить?", "Current settings will be replaced with the files from the archive. Continue?"),
			("Готово. Перезапустите Metamorph, чтобы применить восстановленные настройки.", "Done. Restart Metamorph to apply the restored settings."),
			("Не удалось восстановить: ", "Could not restore: "));
	}
}
