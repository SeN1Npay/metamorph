using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;

namespace Metamorph.App.Music;

// Исполнитель трека для ссылки: имя и id Яндекса ("" — id неизвестен: локальный файл или старая запись истории).
internal readonly record struct ArtistRef(string Name, string Id);

// Альбом трека для ссылки «· Альбом» в подписи строки и в нижней панели: id и название альбома Яндекса.
internal readonly record struct AlbumRef(string Id, string Title);

// Кликабельные имена исполнителей: каждое имя — отдельный Run внутри того же TextBlock,
// поэтому обрезка многоточием (TextTrimming) и вёрстка остаются прежними.
// Клик ведёт на страницу исполнителя (MusicHub.ShowArtist), не трогая воспроизведение.
internal static class ArtistLinks
{
	private static bool _registered;

	// Что сейчас показано в TextBlock — чтобы не пересобирать ссылки на каждом тике/смене паузы.
	// Что сейчас показано в TextBlock. Сравнение по ссылке на трек (MusicTrack неизменяемый) и по строкам —
	// без выделений памяти: мини-плеер зовёт Fill 4 раза в секунду, карточка и модуль панели — раз в секунду.
	private sealed class Shown
	{
		public MusicTrack? Track;
		public string Fallback = "", Prefix = "", Suffix = "";
		public Brush? Hover;
		public bool Album;
	}

	private static readonly DependencyProperty ShownProperty = DependencyProperty.RegisterAttached("ArtistLinksShown", typeof(Shown), typeof(ArtistLinks), new PropertyMetadata(null));

	private static void Ensure()
	{
		if (_registered)
		{
			return;
		}
		_registered = true;
		Loc.AddEnglish(
			("Перейти к исполнителю «{0}»", "Go to artist “{0}”"),
			("Показать треки «{0}» на компьютере", "Show tracks by “{0}” on this computer"),
			("Найти «{0}» в Яндекс Музыке", "Find “{0}” on Yandex Music"),
			("Исполнитель · на компьютере", "Artist · on this computer"),
			("Открыть альбом «{0}»", "Open album “{0}”"));
	}

	public static IReadOnlyList<ArtistRef> Of(MusicTrack? track)
	{
		List<ArtistRef> result = new List<ArtistRef>();
		if (track == null)
		{
			return result;
		}
		bool local = LocalMusic.IsLocal(track);
		for (int i = 0; i < track.Artists.Count; i++)
		{
			string name = (track.Artists[i] ?? "").Trim();
			if (name.Length == 0)
			{
				continue;
			}
			if (!local)
			{
				// Яндекс уже отдаёт исполнителей списком — имя не делим (иначе сломается «Tyler, The Creator»).
				result.Add(new ArtistRef(name, track.ArtistIdAt(i)));
				continue;
			}
			// В тегах файла все исполнители часто лежат одной строкой: «A feat. B», «A, B».
			foreach (string part in ArtistNames.Split(name))
			{
				if (!result.Exists(r => string.Equals(r.Name, part, StringComparison.CurrentCultureIgnoreCase)))
				{
					result.Add(new ArtistRef(part, ""));
				}
			}
		}
		return result;
	}

	// Источник события мыши — ссылка на исполнителя или альбом (для двойного клика по строке, который не должен включать трек).
	public static bool IsLink(object? source) => source is Run { Tag: ArtistRef } || source is Run { Tag: AlbumRef };

	// У трека есть страница альбома в Яндексе: id и название известны, это не локальный файл.
	public static bool HasAlbumLink(MusicTrack? track) => track != null && track.AlbumId.Length > 0 && track.AlbumTitle.Length > 0 && !LocalMusic.IsLocal(track);

	// Обычный текст без ссылок в поле, которое в другие моменты заполняется через Fill
	// (например, модуль панели показывает трек из другого плеера). Сбрасывает запомненное содержимое,
	// чтобы следующий Fill точно пересобрал ссылки.
	public static void SetText(TextBlock block, string text)
	{
		block.ClearValue(ShownProperty);
		block.Text = text;
	}

	// Заполняет TextBlock: имена — ссылки через «, », prefix/suffix — обычный текст до и после
	// (например «недоступен · » и « · Альбом»). Нет трека или исполнителей — показывается fallback, как раньше.
	// before — действие перед переходом (полноэкранный режим перед этим закрывается).
	// album — после имён добавить « · Альбом» ссылкой на страницу альбома (если у трека он есть), затем suffix.
	public static void Fill(TextBlock block, MusicTrack? track, string fallback, Brush hover, string prefix = "", string suffix = "", Action? before = null, bool album = false)
	{
		Shown? shown = (Shown?)block.GetValue(ShownProperty);
		if (shown != null && ReferenceEquals(shown.Track, track) && ReferenceEquals(shown.Hover, hover) && shown.Album == album
			&& string.Equals(shown.Prefix, prefix, StringComparison.Ordinal) && string.Equals(shown.Suffix, suffix, StringComparison.Ordinal)
			&& (track != null || string.Equals(shown.Fallback, fallback, StringComparison.Ordinal)))
		{
			// Тот же трек и тот же текст вокруг — ничего не пересобираем.
			return;
		}
		Ensure();
		IReadOnlyList<ArtistRef> artists = Of(track);
		block.SetValue(ShownProperty, new Shown { Track = track, Fallback = fallback, Prefix = prefix, Suffix = suffix, Hover = hover, Album = album });
		if (artists.Count == 0)
		{
			block.Text = fallback;
			return;
		}
		block.Inlines.Clear();
		if (prefix.Length > 0)
		{
			block.Inlines.Add(new Run(prefix));
		}
		for (int i = 0; i < artists.Count; i++)
		{
			if (i > 0)
			{
				block.Inlines.Add(new Run(", "));
			}
			block.Inlines.Add(Link(track!, artists[i], hover, before));
		}
		if (album && HasAlbumLink(track))
		{
			block.Inlines.Add(new Run(" · "));
			block.Inlines.Add(AlbumLink(track!, hover, before));
		}
		if (suffix.Length > 0)
		{
			block.Inlines.Add(new Run(suffix));
		}
	}

	private static Run Link(MusicTrack track, ArtistRef artist, Brush hover, Action? before)
	{
		Run run = new Run(artist.Name)
		{
			Tag = artist,
			Cursor = Cursors.Hand,
			ToolTip = Tip(track, artist)
		};
		run.MouseEnter += delegate
		{
			run.Foreground = hover;
			run.TextDecorations = TextDecorations.Underline;
		};
		run.MouseLeave += delegate
		{
			run.ClearValue(TextElement.ForegroundProperty);
			run.TextDecorations = null;
		};
		// Нажатие гасим сразу: иначе мини-плеер начнёт перетаскиваться, строка списка — выделяться,
		// а карточка «Недавно играло» — включать трек (у неё обработчик на отпускание кнопки).
		run.MouseLeftButtonDown += (_, e) =>
		{
			e.Handled = true;
		};
		run.MouseLeftButtonUp += (_, e) =>
		{
			e.Handled = true;
			before?.Invoke();
			MusicHub.ShowArtist(track, artist);
		};
		return run;
	}

	// Ссылка на альбом — по образцу ссылки на исполнителя: нажатие гасится, переход — на отпускании.
	private static Run AlbumLink(MusicTrack track, Brush hover, Action? before)
	{
		AlbumRef album = new AlbumRef(track.AlbumId, track.AlbumTitle);
		Run run = new Run(track.AlbumTitle)
		{
			Tag = album,
			Cursor = Cursors.Hand,
			ToolTip = Loc.F("Открыть альбом «{0}»", track.AlbumTitle)
		};
		run.MouseEnter += delegate
		{
			run.Foreground = hover;
			run.TextDecorations = TextDecorations.Underline;
		};
		run.MouseLeave += delegate
		{
			run.ClearValue(TextElement.ForegroundProperty);
			run.TextDecorations = null;
		};
		run.MouseLeftButtonDown += (_, e) =>
		{
			e.Handled = true;
		};
		run.MouseLeftButtonUp += (_, e) =>
		{
			e.Handled = true;
			before?.Invoke();
			MusicHub.ShowAlbum(track);
		};
		return run;
	}

	private static string Tip(MusicTrack track, ArtistRef artist)
	{
		if (LocalMusic.IsLocal(track))
		{
			return Loc.F("Показать треки «{0}» на компьютере", artist.Name);
		}
		return artist.Id.Length > 0 ? Loc.F("Перейти к исполнителю «{0}»", artist.Name) : Loc.F("Найти «{0}» в Яндекс Музыке", artist.Name);
	}
}

// Заглушка аватарки исполнителя без фото: круг в цвете акцента с инициалами (вместо эмодзи-микрофона).
// Фото, когда оно загрузится, кладётся поверх и полностью её закрывает.
internal static class ArtistAvatar
{
	public static UIElement Placeholder(string name, double size)
	{
		Color accent = MusicTheme.Accent.Color;
		Color deep = Color.FromRgb((byte)(accent.R * 0.55), (byte)(accent.G * 0.55), (byte)(accent.B * 0.55));
		LinearGradientBrush fill = new LinearGradientBrush(accent, deep, 45.0);
		fill.Freeze();
		Grid g = new Grid
		{
			Background = fill
		};
		g.Children.Add(new TextBlock
		{
			Text = ArtistNames.Initials(name),
			FontSize = Math.Max(10.0, size * 0.36),
			FontWeight = FontWeights.SemiBold,
			Foreground = MusicTheme.OnAccent,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		});
		return g;
	}

	// Фото исполнителя поверх заглушки; без адреса — только заглушка.
	public static UIElement WithPhoto(string name, string? coverUrl, double size)
	{
		Grid g = new Grid();
		g.Children.Add(Placeholder(name, size));
		ImageSource? image = CoverCache.Get(coverUrl, (int)Math.Round(size * 2.0));
		if (image != null)
		{
			g.Children.Add(new Image { Source = image, Stretch = Stretch.UniformToFill });
		}
		return g;
	}
}

// Подпись строки списка (RowTemplate в MusicTheme): исполнители — ссылками, альбом — обычным текстом.
// Класс публичный: шаблон собирается XamlReader'ом, а он находит только публичные типы.
public static class ArtistRowText
{
	public static readonly DependencyProperty RowProperty = DependencyProperty.RegisterAttached("Row", typeof(object), typeof(ArtistRowText), new PropertyMetadata(null, OnRowChanged));

	public static object GetRow(DependencyObject d) => d.GetValue(RowProperty);

	public static void SetRow(DependencyObject d, object value) => d.SetValue(RowProperty, value);

	private static void OnRowChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		if (d is not TextBlock block)
		{
			return;
		}
		if (e.NewValue is not RowVm row)
		{
			ArtistLinks.Fill(block, null, "", MusicTheme.Accent);
			return;
		}
		MusicTrack? t = row.Track;
		if (t == null)
		{
			ArtistLinks.Fill(block, null, row.Subtitle, MusicTheme.Accent);
			return;
		}
		// Тот же текст, что собирает RowVm.FromTrack: «[недоступен · ]Исполнители[ · Альбом]».
		// Альбом Яндекса — ссылка на его страницу; у локальных файлов и записей без id альбома — обычный текст.
		string prefix = t.Available ? "" : Loc.T("недоступен") + " · ";
		if (ArtistLinks.HasAlbumLink(t))
		{
			ArtistLinks.Fill(block, t, row.Subtitle, MusicTheme.Accent, prefix, album: true);
			return;
		}
		string suffix = t.AlbumTitle.Length > 0 ? " · " + t.AlbumTitle : "";
		ArtistLinks.Fill(block, t, row.Subtitle, MusicTheme.Accent, prefix, suffix);
	}
}
