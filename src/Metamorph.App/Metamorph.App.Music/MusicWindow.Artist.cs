using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Metamorph.App.Music.Components;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Music;

// Полная страница исполнителя (1.8): шапка с аватаркой и «♥ Исполнитель», популярные треки, альбомы, синглы,
// сборники с участием и похожие исполнители. Карточки — те же, что на главной (Card/Shelf).
// Плоский список всех треков исполнителя остаётся по кнопке «Все треки».
// Переход к альбому по клику на его название в подписи трека или в нижней панели — тоже здесь.
internal sealed partial class MusicWindow
{
	private const int PopularLimit = 10;

	private (MusicTrack Track, bool Album)? _pendingAlbum;
	private Func<Task>? _albumView;
	private string _albumViewKey = "";
	private Button? _artistLikeButton;
	private string _artistPageId = "";

	// ---------- альбом из подписи трека ----------

	internal void OpenAlbum(MusicTrack track)
	{
		if (!IsLoaded)
		{
			_pendingAlbum = (track, true);
			return;
		}
		if (!ArtistLinks.HasAlbumLink(track))
		{
			return;
		}
		if (_player.Yandex == null)
		{
			Navigate(Section.Login);
			return;
		}
		string key = "album|" + track.AlbumId;
		// Повторный клик по тому же альбому (например, в строке на его же странице) не плодит шаги в «Назад».
		if (_albumView != null && ReferenceEquals(_currentView, _albumView) && key == _albumViewKey)
		{
			return;
		}
		MusicCollection album = new MusicCollection
		{
			Kind = CollectionKind.Album,
			Id = track.AlbumId,
			Title = track.AlbumTitle,
			CoverUri = track.CoverUri
		};
		Func<Task> view = () => LoadCollectionViewAsync(album);
		_albumView = view;
		_albumViewKey = key;
		ShowView(view, push: true);
	}

	// Окно открыли кликом по альбому до его загрузки (из мини-плеера и т. п.).
	private void OpenPendingAlbum()
	{
		if (_pendingAlbum.HasValue)
		{
			MusicTrack track = _pendingAlbum.Value.Track;
			_pendingAlbum = null;
			OpenAlbum(track);
		}
	}

	// ---------- страница исполнителя ----------

	private async Task LoadArtistPageAsync(MusicCollection c)
	{
		YandexMusicClient? y = _player.Yandex;
		if (y == null)
		{
			return;
		}
		StackPanel page = new StackPanel { Margin = new Thickness(12.0, 0.0, 12.0, 28.0) };
		ShowPage(c.Title, Loc.T("Исполнитель"), "🎤", page);
		int token = _viewToken;
		_artistPageId = c.Id;
		SetHeaderCover(c.Title, "🎤", c.Cover(224), avatar: true);
		page.Children.Add(Para(Loc.T("Загрузка…")));
		_headerButtons.Children.Add(Spaced(Btn(Loc.T("☰  Все треки"), () => ShowView(() => LoadCollectionViewAsync(c), push: true))));
		MusicArtistPage data;
		try
		{
			data = await _player.GetArtistPageAsync(c.Id);
		}
		catch (Exception ex) when (ex is not YandexAuthException)
		{
			if (token != _viewToken)
			{
				return;
			}
			Log.Warn("Музыка: страница исполнителя — " + ex.Message);
			page.Children.Clear();
			page.Children.Add(Para(Loc.F("Страница исполнителя не загрузилась: {0}", ex.Message)));
			Button retry = Btn(Loc.T("⟳  Повторить"), Refresh);
			retry.HorizontalAlignment = HorizontalAlignment.Left;
			page.Children.Add(retry);
			return;
		}
		if (token != _viewToken)
		{
			return;
		}
		MusicCollection artist = data.Artist ?? c;
		string name = artist.Title.Length > 0 ? artist.Title : c.Title;
		_headerTitle.Text = name;
		if (string.IsNullOrEmpty(c.CoverUri) && !string.IsNullOrEmpty(artist.CoverUri))
		{
			SetHeaderCover(name, "🎤", artist.Cover(224), avatar: true);
		}
		string genres = c.Subtitle.Length > 0 ? c.Subtitle : artist.Subtitle;
		string sub = Loc.T("Исполнитель") + (genres.Length > 0 ? " · " + genres : "");
		int count = Math.Max(artist.TrackCount, c.TrackCount);
		if (count > 0)
		{
			sub = sub + " · " + MusicFormat.Tracks(count);
		}
		_headerSub.Text = sub;
		BuildArtistButtons(c, name, data.PopularTracks);
		page.Children.Clear();
		if (data.IsEmpty)
		{
			page.Children.Add(Para(Loc.T("Яндекс не прислал данных об исполнителе — откройте «Все треки».")));
			return;
		}
		if (data.PopularTracks.Count > 0)
		{
			StackPanel popularHead = MusicHeader.Section(Loc.T("Популярные треки"), ((IMusicHost)this).LinkHover);
			popularHead.Margin = new Thickness(2.0, 0.0, 0.0, 8.0);
			page.Children.Add(popularHead);
			page.Children.Add(PopularList(data.PopularTracks.Take(PopularLimit).ToList(), name));
		}
		AddShelf(page, Loc.T("Альбомы"), data.Albums);
		AddShelf(page, Loc.T("Синглы и EP"), data.Singles);
		AddShelf(page, Loc.T("Сборники и участие"), data.AlsoAlbums);
		AddShelf(page, Loc.T("Похожие исполнители"), data.Similar);
		// Состояние «♥ Исполнитель» — после первой загрузки списка любимых исполнителей (один запрос за сеанс).
		string id = c.Id;
		Run(async () =>
		{
			await _player.EnsureLikedArtistsAsync();
			if (token == _viewToken && _artistPageId == id)
			{
				UpdateArtistLikeButton(id);
			}
		});
	}

	private void BuildArtistButtons(MusicCollection c, string name, IReadOnlyList<MusicTrack> popular)
	{
		_headerButtons.Children.Clear();
		_headerButtons.Children.Add(Spaced(Btn(Loc.T("▶  Слушать"), () => Run(async () =>
		{
			if (popular.Count > 0)
			{
				await _player.PlayListAsync(popular, 0, name);
				return;
			}
			await PlayCollectionAsync(c);
		}), accent: true)));
		_headerButtons.Children.Add(Spaced(Btn(Loc.T("🔀  Перемешать"), () => Run(async () =>
		{
			YandexMusicClient? y = _player.Yandex;
			if (y == null)
			{
				return;
			}
			IReadOnlyList<MusicTrack> all = await y.GetArtistTracksAsync(c.Id);
			if (all.Count > 0)
			{
				await _player.PlayListAsync(all, Random.Shared.Next(all.Count), name, shuffle: true);
			}
		}))));
		_artistLikeButton = Spaced(Btn("♡  " + Loc.T("Исполнитель"), () => ToggleArtistLike(c.Id, name), tip: Loc.T("Добавить в «Мои исполнители» или убрать оттуда")));
		_headerButtons.Children.Add(_artistLikeButton);
		_headerButtons.Children.Add(Spaced(Btn(Loc.T("☰  Все треки"), () => ShowView(() => LoadCollectionViewAsync(c), push: true))));
		UpdateArtistLikeButton(c.Id);
	}

	private void ToggleArtistLike(string id, string name)
	{
		Button? button = _artistLikeButton;
		if (button != null)
		{
			button.IsEnabled = false;
		}
		Run(async () =>
		{
			try
			{
				bool liked = await _player.ToggleArtistLikeAsync(id);
				Notice(liked ? Loc.F("«{0}» — в «Моих исполнителях»", name) : Loc.F("«{0}» убран из «Моих исполнителей»", name));
			}
			finally
			{
				if (button != null)
				{
					button.IsEnabled = true;
				}
				if (_artistPageId == id)
				{
					UpdateArtistLikeButton(id);
				}
			}
		});
	}

	private void UpdateArtistLikeButton(string id)
	{
		Button? b = _artistLikeButton;
		if (b == null)
		{
			return;
		}
		bool liked = _player.IsArtistLiked(id);
		b.Content = (liked ? "♥  " : "♡  ") + Loc.T("Исполнитель");
		b.Foreground = liked ? MusicTheme.Accent : MusicTheme.Fg;
	}

	// Страница исполнителя собрана на компонентах (2.0, E1): полка и карточки — Components/MusicCard.
	private void AddShelf(Panel page, string title, IReadOnlyList<MusicCollection> items)
	{
		if (items.Count == 0)
		{
			return;
		}
		page.Children.Add(MusicCard.Shelf(this, title, items.Select(x => ArtistPageCard(x)).ToList()));
	}

	private UIElement ArtistPageCard(MusicCollection c)
	{
		string glyph = c.Kind == CollectionKind.Artist ? ArtistNames.Initials(c.Title) : GlyphOf(c);
		string sub = c.Subtitle.Length > 0 ? c.Subtitle : (c.Kind == CollectionKind.Artist ? Loc.T("Исполнитель") : Loc.T("Альбом"));
		return MusicCard.Build(this, c.Cover(400), c.Title, sub, glyph, () => OpenCollection(c), () => PlayCollectionAsync(c), CoverShapes.ForCollection(c.Kind), c.Kind == CollectionKind.Playlist);
	}

	// Популярные треки — тот же шаблон строки, что у списков; прокрутку колёсиком отдаём странице.
	private UIElement PopularList(IReadOnlyList<MusicTrack> tracks, string title)
	{
		ListBox list = new ListBox();
		SetupList(list);
		ScrollViewer.SetVerticalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
		VirtualizingPanel.SetIsVirtualizing(list, false);
		List<RowVm> rows = tracks.Select((t, i) => RowVm.FromTrack(t, i + 1, _player.IsLiked(t))).ToList();
		// Строки страницы — текущие строки окна: подсветка играющего трека и лайки обновляются как у обычных списков.
		_rows = rows;
		_viewTracks = tracks;
		_viewTitle = title;
		MarkCurrent();
		list.ItemsSource = rows;
		list.Margin = new Thickness(0.0, 0.0, 0.0, 22.0);
		list.PreviewMouseWheel += (_, e) =>
		{
			e.Handled = true;
			_page.ScrollToVerticalOffset(_page.VerticalOffset - e.Delta);
		};
		list.MouseDoubleClick += (_, e) =>
		{
			if (ArtistLinks.IsLink(e.OriginalSource))
			{
				return;
			}
			if (RowAt(list, e)?.Track is MusicTrack track)
			{
				PlayFrom(tracks, track, title);
			}
		};
		list.KeyDown += (_, e) =>
		{
			if (e.Key == Key.Return && list.SelectedItem is RowVm row && row.Track is MusicTrack track)
			{
				e.Handled = true;
				PlayFrom(tracks, track, title);
			}
		};
		list.ContextMenu = BuildTrackMenu(list);
		return list;
	}
}
