using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using Metamorph.App.Music;
using Metamorph.Core.Music;
using Xunit;

namespace Metamorph.UiTests;

// Дымовые проверки плеера: всё, что собирается из XAML-строк в рантайме и поэтому не проверяется компилятором.
public class MusicUiSmokeTests
{
	private static MusicTrack Track(string id = "1") => new MusicTrack
	{
		Id = id,
		AlbumId = "2",
		Title = "silver tears",
		Artists = new[] { "seen twice", "Money Flip" },
		ArtistIds = new[] { "10", "20" },
		AlbumTitle = "silver tears",
		Duration = TimeSpan.FromSeconds(145)
	};

	private static List<Run> Links(TextBlock block) => block.Inlines.OfType<Run>().Where(r => ArtistLinks.IsLink(r)).ToList();

	private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
	{
		foreach (object child in LogicalTreeHelper.GetChildren(root))
		{
			if (child is DependencyObject d)
			{
				yield return d;
				foreach (DependencyObject inner in Descendants(d))
				{
					yield return inner;
				}
			}
		}
	}

	[Fact]
	public void ThemeTemplatesParse()
	{
		UiThread.Run(() =>
		{
			Assert.NotNull(MusicTheme.ButtonStyle);
			Assert.NotNull(MusicTheme.ItemStyle);
			Assert.NotNull(MusicTheme.RowTemplate);
			Assert.NotNull(MusicTheme.RowTemplate.LoadContent());
		});
	}

	[Fact]
	public void RowTemplateSubtitleHasLinkPerArtist()
	{
		UiThread.Run(() =>
		{
			FrameworkElement root = (FrameworkElement)MusicTheme.RowTemplate.LoadContent();
			RowVm row = RowVm.FromTrack(Track(), 1, liked: false);
			root.DataContext = row;
			// Как в списке: разметка и отложенное подключение привязок, затем проверка.
			root.Measure(new Size(600.0, 60.0));
			root.Arrange(new Rect(0.0, 0.0, 600.0, 60.0));
			UiThread.Flush();
			TextBlock subtitle = Descendants(root).OfType<TextBlock>().Single(t => BindingOperations.GetBindingExpression(t, ArtistRowText.RowProperty) != null);
			BindingOperations.GetBindingExpression(subtitle, ArtistRowText.RowProperty)!.UpdateTarget();
			Assert.Same(row, ArtistRowText.GetRow(subtitle));
			List<Run> links = Links(subtitle);
			Assert.Equal(new[] { "seen twice", "Money Flip" }, links.Select(r => r.Text));
			// Альбом — обычный текст после ссылок, как в прежней подписи «Исполнители · Альбом».
			Assert.EndsWith(" · silver tears", string.Concat(subtitle.Inlines.OfType<Run>().Select(r => r.Text)));
			Assert.Equal(TextTrimming.CharacterEllipsis, subtitle.TextTrimming);
		});
	}

	[Fact]
	public void FillDoesNotRebuildForSameTrack()
	{
		UiThread.Run(() =>
		{
			MusicTrack track = Track();
			TextBlock block = new TextBlock();
			ArtistLinks.Fill(block, track, "", MusicTheme.Accent);
			Inline first = block.Inlines.FirstInline;
			// Так зовут мини-плеер (4 раза в секунду), карточка и модуль панели — ссылки не пересобираются.
			ArtistLinks.Fill(block, track, "", MusicTheme.Accent);
			Assert.Same(first, block.Inlines.FirstInline);
			ArtistLinks.Fill(block, Track("2"), "", MusicTheme.Accent);
			Assert.NotSame(first, block.Inlines.FirstInline);
		});
	}

	[Fact]
	public void FillShowsFallbackWithoutTrackAndSetTextResets()
	{
		UiThread.Run(() =>
		{
			TextBlock block = new TextBlock();
			ArtistLinks.Fill(block, null, "Ничего не играет", MusicTheme.Accent);
			Assert.Equal("Ничего не играет", block.Text);
			MusicTrack track = Track();
			ArtistLinks.Fill(block, track, "", MusicTheme.Accent);
			Assert.Equal(2, Links(block).Count);
			ArtistLinks.SetText(block, "♪  другой плеер");
			Assert.Empty(Links(block));
			ArtistLinks.Fill(block, track, "", MusicTheme.Accent);
			Assert.Equal(2, Links(block).Count);
		});
	}

	[Fact]
	public void LocalTrackArtistsAreSplit()
	{
		UiThread.Run(() =>
		{
			MusicTrack local = new MusicTrack { Id = LocalMusic.Prefix + @"C:\Music\a.mp3", Title = "a", Artists = new[] { "A feat. B" } };
			IReadOnlyList<ArtistRef> artists = ArtistLinks.Of(local);
			Assert.Equal(new[] { "A", "B" }, artists.Select(a => a.Name));
			Assert.All(artists, a => Assert.Equal("", a.Id));
		});
	}

	[Fact]
	public void ArtistAvatarPlaceholderShowsInitials()
	{
		UiThread.Run(() =>
		{
			Grid placeholder = Assert.IsType<Grid>(ArtistAvatar.Placeholder("seen twice", 112.0));
			Assert.Equal("ST", Assert.IsType<TextBlock>(Assert.Single(placeholder.Children)).Text);
			Grid noPhoto = Assert.IsType<Grid>(ArtistAvatar.WithPhoto("seen twice", null, 112.0));
			Assert.Single(noPhoto.Children);
		});
	}

	[Fact]
	public void ArtistRowUsesInitialsInsteadOfEmoji()
	{
		UiThread.Run(() =>
		{
			RowVm row = RowVm.FromCollection(new MusicCollection { Kind = CollectionKind.Artist, Id = "1", Title = "Кино" }, "Исполнитель");
			Assert.Equal("К", row.Glyph);
		});
	}
}
