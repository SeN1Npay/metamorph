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

// Кликабельные имена исполнителей: каждое имя — отдельный Run внутри того же TextBlock,
// поэтому обрезка многоточием (TextTrimming) и вёрстка остаются прежними.
// Клик ведёт на страницу исполнителя (MusicHub.ShowArtist), не трогая воспроизведение.
internal static class ArtistLinks
{
	private static bool _registered;

	// Что сейчас показано в TextBlock — чтобы не пересобирать ссылки на каждом тике/смене паузы.
	private static readonly DependencyProperty SignatureProperty = DependencyProperty.RegisterAttached("ArtistLinksSignature", typeof(string), typeof(ArtistLinks), new PropertyMetadata(null));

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
			("Исполнитель · на компьютере", "Artist · on this computer"));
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

	// Источник события мыши — ссылка на исполнителя (для двойного клика по строке, который не должен включать трек).
	public static bool IsLink(object? source) => source is Run { Tag: ArtistRef };

	// Обычный текст без ссылок в поле, которое в другие моменты заполняется через Fill
	// (например, модуль панели показывает трек из другого плеера). Сбрасывает запомненное содержимое,
	// чтобы следующий Fill точно пересобрал ссылки.
	public static void SetText(TextBlock block, string text)
	{
		block.SetValue(SignatureProperty, null);
		block.Text = text;
	}

	// Заполняет TextBlock: имена — ссылки через «, », prefix/suffix — обычный текст до и после
	// (например «недоступен · » и « · Альбом»). Нет трека или исполнителей — показывается fallback, как раньше.
	// before — действие перед переходом (полноэкранный режим перед этим закрывается).
	public static void Fill(TextBlock block, MusicTrack? track, string fallback, Brush hover, string prefix = "", string suffix = "", Action? before = null)
	{
		Ensure();
		IReadOnlyList<ArtistRef> artists = Of(track);
		string signature = artists.Count == 0
			? "\u0001" + fallback
			: track!.Key + "\u0001" + prefix + "\u0001" + suffix + "\u0001" + string.Join("\u0002", artists.Select(a => a.Name + "\u0003" + a.Id));
		if ((string?)block.GetValue(SignatureProperty) == signature)
		{
			return;
		}
		block.SetValue(SignatureProperty, signature);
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

	private static string Tip(MusicTrack track, ArtistRef artist)
	{
		if (LocalMusic.IsLocal(track))
		{
			return Loc.F("Показать треки «{0}» на компьютере", artist.Name);
		}
		return artist.Id.Length > 0 ? Loc.F("Перейти к исполнителю «{0}»", artist.Name) : Loc.F("Найти «{0}» в Яндекс Музыке", artist.Name);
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
		string prefix = t.Available ? "" : Loc.T("недоступен") + " · ";
		string suffix = t.AlbumTitle.Length > 0 ? " · " + t.AlbumTitle : "";
		ArtistLinks.Fill(block, t, row.Subtitle, MusicTheme.Accent, prefix, suffix);
	}
}
