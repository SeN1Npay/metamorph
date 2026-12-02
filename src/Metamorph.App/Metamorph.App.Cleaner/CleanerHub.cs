namespace Metamorph.App.Cleaner;

// Единая точка входа для открытия MetaCleaner — используется из командной палитры (LauncherWindow)
// и из любого другого места. Открывает главное окно Metamorph и переключает его на вкладку MetaCleaner
// (сам MetaCleaner живёт как вкладка, а не отдельное окно — список автозагрузки может быть длинным).
internal static class CleanerHub
{
	public static void Show()
	{
		App.Current.ShowCleaner();
	}
}
