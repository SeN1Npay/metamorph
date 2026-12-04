using System.Collections.Generic;
using System.IO;
using Metamorph.App.Music;
using Metamorph.Core.Security;
using Metamorph.Core.Services;

namespace Metamorph.App.Guard;

internal static class GuardSettingsStore
{
	// Без MusicSettingsStore.Root: он доступен только после полного запуска приложения, а настройки нужны и в --guard-selftest.
	private static string FilePath => Path.Combine(new AppPaths().Root, "guard.json");

	public static GuardSettings Load()
	{
		GuardSettings s = MusicSettingsStore.Read<GuardSettings>(FilePath) ?? new GuardSettings();
		s.Quarantine ??= new List<QuarantineEntry>();
		s.Ignored ??= new List<string>();
		return s;
	}

	public static void Save(GuardSettings settings)
	{
		MusicSettingsStore.Write(FilePath, settings);
	}
}
