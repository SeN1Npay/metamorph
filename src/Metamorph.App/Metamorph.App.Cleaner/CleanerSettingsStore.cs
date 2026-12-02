using System.IO;
using Metamorph.App.Music;
using Metamorph.Core.Cleaner;

namespace Metamorph.App.Cleaner;

// Хранилище настроек MetaCleaner — свой JSON-файл, как у CursorCompanion/Scenes
// (MusicSettingsStore — общий сериализатор для всех фич "Плюса", несмотря на namespace).
internal static class CleanerSettingsStore
{
	private static string FilePath => Path.Combine(MusicSettingsStore.Root, "cleaner.json");

	public static CleanerSettings Load()
	{
		return MusicSettingsStore.Read<CleanerSettings>(FilePath) ?? new CleanerSettings();
	}

	public static void Save(CleanerSettings settings)
	{
		MusicSettingsStore.Write(FilePath, settings);
	}
}
