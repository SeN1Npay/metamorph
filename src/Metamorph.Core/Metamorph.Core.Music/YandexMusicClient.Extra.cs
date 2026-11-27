using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Metamorph.Core.Music;

// Главная, тексты песен, настройки волны и добавление в плейлист (неофициальный API, как в открытых клиентах).
public sealed partial class YandexMusicClient
{
	private const string LyricsKey = "p93jhgh689SBReK6ghtw62";

	public async Task<IReadOnlyList<MusicHomeBlock>> GetHomeAsync(CancellationToken ct = default)
	{
		JsonElement r = await GetAsync("/landing3?blocks=personalplaylists,new-releases,chart,new-playlists", ct).ConfigureAwait(false);
		List<MusicHomeBlock> blocks = new List<MusicHomeBlock>();
		foreach (JsonElement block in Arr(r, "blocks"))
		{
			string type = Str(block, "type");
			List<MusicTrack> tracks = new List<MusicTrack>();
			List<MusicCollection> collections = new List<MusicCollection>();
			foreach (JsonElement entity in Arr(block, "entities"))
			{
				JsonElement data = Obj(entity, "data");
				switch (Str(entity, "type"))
				{
				case "personal-playlist":
				{
					JsonElement playlist = Obj(data, "data");
					if (playlist.ValueKind == JsonValueKind.Object)
					{
						collections.Add(ParsePlaylist(playlist));
					}
					break;
				}
				case "playlist":
					collections.Add(ParsePlaylist(data));
					break;
				case "album":
					collections.Add(ParseAlbum(data));
					break;
				case "chart-item":
				{
					JsonElement track = Obj(data, "track");
					if (track.ValueKind == JsonValueKind.Object)
					{
						tracks.Add(ParseTrack(track));
					}
					break;
				}
				}
			}
			tracks.RemoveAll(t => t.Id.Length == 0);
			collections.RemoveAll(c => c.Id.Length == 0);
			if (tracks.Count == 0 && collections.Count == 0)
			{
				continue;
			}
			string title = Str(block, "title");
			blocks.Add(new MusicHomeBlock
			{
				Type = type,
				Title = title.Length > 0 ? title : DefaultTitle(type),
				Tracks = tracks,
				Collections = collections
			});
		}
		return blocks;
	}

	private static string DefaultTitle(string type)
	{
		return type switch
		{
			"personal-playlists" => "Для вас",
			"new-releases" => "Новые релизы",
			"chart" => "Чарт",
			"new-playlists" => "Новые плейлисты",
			_ => "Подборка"
		};
	}

	// Сначала пробуем синхронный текст (LRC), потом обычный. null — текста нет.
	public async Task<MusicLyrics?> GetLyricsAsync(MusicTrack track, CancellationToken ct = default)
	{
		foreach (string format in new[] { "LRC", "TEXT" })
		{
			try
			{
				string ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
				string sign = Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(LyricsKey), Encoding.UTF8.GetBytes(track.Id + ts)));
				JsonElement r = await GetAsync("/tracks/" + Uri.EscapeDataString(track.Id) + "/lyrics?format=" + format + "&timeStamp=" + ts + "&sign=" + Uri.EscapeDataString(sign), ct).ConfigureAwait(false);
				string url = Str(r, "downloadUrl");
				if (url.Length == 0)
				{
					continue;
				}
				string text = await _http.GetStringAsync(url, ct).ConfigureAwait(false);
				MusicLyrics lyrics = LyricsParser.Parse(text, string.Join(", ", Arr(r, "writers").Where(w => w.ValueKind == JsonValueKind.String).Select(w => w.GetString() ?? "")));
				if (lyrics.Lines.Count > 0)
				{
					return lyrics;
				}
			}
			catch (HttpRequestException)
			{
			}
		}
		return null;
	}

	// moodEnergy: all | active | fun | calm | sad; diversity: default | favorite | discover | popular.
	public async Task SetWaveSettingsAsync(string moodEnergy, string diversity, CancellationToken ct = default)
	{
		string json = JsonSerializer.Serialize(new Dictionary<string, string>
		{
			["moodEnergy"] = moodEnergy,
			["diversity"] = diversity,
			["language"] = "any",
			["type"] = "rotor"
		});
		await PostJsonAsync("/rotor/station/" + WaveStation + "/settings3", json, ct).ConfigureAwait(false);
	}

	public async Task AddToPlaylistAsync(MusicCollection playlist, MusicTrack track, CancellationToken ct = default)
	{
		string uid = await UidAsync(ct).ConfigureAwait(false);
		string path = "/users/" + uid + "/playlists/" + Uri.EscapeDataString(playlist.Id);
		JsonElement current = await GetAsync(path, ct).ConfigureAwait(false);
		string revision = Str(current, "revision");
		string diff = JsonSerializer.Serialize(new object[]
		{
			new Dictionary<string, object>
			{
				["op"] = "insert",
				["at"] = 0,
				["tracks"] = new object[] { new Dictionary<string, string> { ["id"] = track.Id, ["albumId"] = track.AlbumId } }
			}
		});
		await PostFormAsync(path + "/change-relative", new[]
		{
			new KeyValuePair<string, string>("diff", diff),
			new KeyValuePair<string, string>("revision", revision.Length > 0 ? revision : "1")
		}, ct).ConfigureAwait(false);
	}
}
