using System.Collections.Generic;
using System.IO;
using Metamorph.App.Music;
using Metamorph.Core.Security;

namespace Metamorph.App.Guard;

internal static class GuardSettingsStore
{
	private static string FilePath => Path.Combine(MusicSettingsStore.Root, "guard.json");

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
