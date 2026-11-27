using System;
using System.Reflection;
using Metamorph.Core.Music;

namespace Metamorph.App.Music;

// Жанр и громкость трека читаются через отражение: сборка не ломается, даже если файлы
// Metamorph.Core.Music (MusicModels.cs / YandexMusicClient.cs) ещё старые — тогда просто нет жанра и выравнивания.
internal static class TrackInfo
{
	private static readonly PropertyInfo? GenreProp = typeof(MusicTrack).GetProperty("Genre");

	private static readonly PropertyInfo? LoudnessProp = typeof(MusicTrack).GetProperty("Loudness");

	public static bool Supported => GenreProp != null && LoudnessProp != null;

	public static string Genre(MusicTrack? track)
	{
		try
		{
			return track == null ? "" : GenreProp?.GetValue(track) as string ?? "";
		}
		catch (Exception)
		{
			return "";
		}
	}

	public static double? Loudness(MusicTrack? track)
	{
		try
		{
			return track == null ? null : LoudnessProp?.GetValue(track) as double?;
		}
		catch (Exception)
		{
			return null;
		}
	}
}
