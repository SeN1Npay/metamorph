using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Metamorph.Core.Music;

namespace Metamorph.App.Music;

// Страница исполнителя (лайк исполнителя) и правка очереди: перетаскивание, «Убрать», «Сохранить как плейлист».
// Сеть — только по действию пользователя: список любимых исполнителей грузится один раз при первом открытии страницы.
internal sealed partial class MusicPlayer
{
	private readonly HashSet<string> _likedArtists = new HashSet<string>(StringComparer.Ordinal);

	// Для какого клиента загружен список любимых исполнителей: после выхода/входа под другим аккаунтом — заново.
	private YandexMusicClient? _likedArtistsFor;

	public event Action? ArtistLikesChanged;

	public bool IsArtistLiked(string artistId) => artistId.Length > 0 && ReferenceEquals(_likedArtistsFor, Yandex) && _likedArtists.Contains(artistId);

	public async Task EnsureLikedArtistsAsync()
	{
		YandexMusicClient? y = Yandex;
		if (y == null || ReferenceEquals(_likedArtistsFor, y))
		{
			return;
		}
		IReadOnlyList<string> ids = await y.GetLikedArtistIdsAsync();
		_likedArtists.Clear();
		foreach (string id in ids)
		{
			_likedArtists.Add(id);
		}
		_likedArtistsFor = y;
		ArtistLikesChanged?.Invoke();
	}

	// true — исполнитель теперь в «Моих исполнителях».
	public async Task<bool> ToggleArtistLikeAsync(string artistId)
	{
		YandexMusicClient y = RequireYandex();
		await EnsureLikedArtistsAsync();
		bool like = !_likedArtists.Contains(artistId);
		await y.SetArtistLikeAsync(artistId, like);
		if (like)
		{
			_likedArtists.Add(artistId);
		}
		else
		{
			_likedArtists.Remove(artistId);
		}
		ArtistLikesChanged?.Invoke();
		return like;
	}

	public Task<MusicArtistPage> GetArtistPageAsync(string artistId)
	{
		return RequireYandex().GetArtistPageAsync(artistId);
	}

	// Перетаскивание в очереди (позиции — в порядке проигрывания). Играющий трек не перезапускается.
	public bool MoveInQueue(int from, int to)
	{
		return Queue.Move(from, to);
	}

	// «Убрать из очереди». Если убрали играющий трек — включается следующий (или музыка останавливается, если очередь опустела).
	public async Task RemoveFromQueueAsync(int position)
	{
		if (position == Queue.CurrentPosition)
		{
			ReportCurrentEnd(skipped: true);
		}
		if (!Queue.RemoveAt(position))
		{
			return;
		}
		if (Queue.Current == null)
		{
			Stop();
			TrackChanged?.Invoke();
			return;
		}
		await LoadCurrentAsync(0);
	}

	// Очередь (в порядке проигрывания) → новый приватный плейлист в Яндекс Музыке.
	public async Task<MusicCollection> SaveQueueAsPlaylistAsync(string title)
	{
		MusicCollection playlist = await RequireYandex().CreatePlaylistAsync(title, Queue.InPlayOrder());
		_playlistsCache = null;
		return playlist;
	}
}
