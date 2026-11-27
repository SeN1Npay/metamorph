using System;
using System.Linq;
using System.Reflection;
using Metamorph.App.Music;
using Metamorph.Core.Mascot;
using Metamorph.Core.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// Мета-тян чувствует музыку: на новом треке реагирует по жанру (танец, прыжок, «любовь»),
// иногда комментирует, а после долгой тишины засыпает.
internal static class MetaVibe
{
	private static readonly Random Rnd = new Random();

	private static MusicPlayer? _attached;

	private static string? _lastKey;

	private static DateTime _lastSpoke = DateTime.MinValue;

	private static DateTime _silentSince = DateTime.UtcNow;

	private static bool _slept;

	public static bool Enabled { get; set; } = true;

	public static void Tick()
	{
		if (!Enabled || !MusicHub.IsStarted)
		{
			return;
		}
		MusicPlayer player = MusicHub.Player;
		if (_attached != player)
		{
			_attached = player;
			player.StateChanged += OnState;
		}
		if (player.IsPlaying)
		{
			_silentSince = DateTime.UtcNow;
			_slept = false;
		}
		else if (!_slept && player.Current != null && (DateTime.UtcNow - _silentSince).TotalMinutes > 10.0)
		{
			_slept = true;
			Act(MascotAction.Sleep);
		}
	}

	private static void OnState()
	{
		if (!Enabled || _attached == null || !_attached.IsPlaying)
		{
			return;
		}
		MusicTrack? track = _attached.Current;
		if (track == null || track.Key == _lastKey)
		{
			return;
		}
		_lastKey = track.Key;
		(MascotAction action, string[] lines) = React(TrackInfo.Genre(track));
		Act(action);
		if ((DateTime.UtcNow - _lastSpoke).TotalMinutes >= 4.0 && Rnd.Next(3) == 0)
		{
			_lastSpoke = DateTime.UtcNow;
			try
			{
				App.Current.MascotSay(lines[Rnd.Next(lines.Length)]);
			}
			catch
			{
			}
		}
	}

	public static (MascotAction, string[]) React(string genre)
	{
		string g = (genre ?? "").ToLowerInvariant();
		if (Has(g, "dance", "electr", "house", "techno", "edm", "dnb", "drum", "dubstep", "trance", "disco", "club"))
		{
			return (MascotAction.Dance, new[] { "Этот бит! Не могу усидеть 💃", "Танцуем-танцуем!", "Вот это раскачка~" });
		}
		if (Has(g, "rap", "hip", "phonk", "trap", "grime"))
		{
			return (MascotAction.Dance, new[] { "Йо! Киваю в такт 🎤", "Бит серьёзный, уважаю.", "Это трек для главного героя — то есть тебя!" });
		}
		if (Has(g, "rock", "metal", "punk", "alternative", "grunge", "indie"))
		{
			return (MascotAction.Jump, new[] { "Рок! Качаю головой 🤘", "Гитары — моё всё!", "Громче! Или нет, соседи…" });
		}
		if (Has(g, "lounge", "ambient", "classic", "jazz", "relax", "meditat", "soundtrack", "newage", "chill", "lofi", "blues"))
		{
			return (MascotAction.Love, new[] { "Какая спокойная музыка~ обожаю", "Под такое хорошо думается ☕", "Ммм… уютно." });
		}
		return (MascotAction.Happy, new[] { "О, приятный трек!", "Нравится, как ты выбираешь музыку ♪", "Подпеваю про себя~" });
	}

	private static bool Has(string g, params string[] keys) => g.Length > 0 && keys.Any(g.Contains);

	// App реализует IAssistantHost.Mascot(MascotAction) — вызываем через отражение, чтобы не зависеть от способа реализации.
	private static void Act(MascotAction action)
	{
		try
		{
			MethodInfo? method = typeof(App).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).FirstOrDefault(m => (m.Name == "Mascot" || m.Name.EndsWith(".Mascot", StringComparison.Ordinal)) && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(MascotAction));
			method?.Invoke(App.Current, new object[] { action });
		}
		catch (Exception ex)
		{
			Log.Warn("Мета и музыка: " + ex.Message);
		}
	}
}
