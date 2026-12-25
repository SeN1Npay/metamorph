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
			// Исполнители, затем альбом — тоже ссылка (1.8): подпись по-прежнему «Исполнители · Альбом».
			Assert.Equal(new[] { "seen twice", "Money Flip", "silver tears" }, links.Select(r => r.Text));
			Assert.IsType<AlbumRef>(links[2].Tag);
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
	public void AlbumLinkOnlyForKnownServiceAlbum()
	{
		UiThread.Run(() =>
		{
			MusicTrack track = Track();
			TextBlock block = new TextBlock();
			ArtistLinks.Fill(block, track, "", MusicTheme.Accent, album: true);
			Assert.Single(block.Inlines.OfType<Run>(), r => r.Tag is AlbumRef);
			Inline first = block.Inlines.FirstInline;
			// Тот же трек и тот же режим — без пересборки; другой режим (без альбома) — пересборка.
			ArtistLinks.Fill(block, track, "", MusicTheme.Accent, album: true);
			Assert.Same(first, block.Inlines.FirstInline);
			ArtistLinks.Fill(block, track, "", MusicTheme.Accent);
			Assert.NotSame(first, block.Inlines.FirstInline);
			Assert.DoesNotContain(block.Inlines.OfType<Run>(), r => r.Tag is AlbumRef);
			ArtistLinks.Fill(block, track, "", MusicTheme.Accent, album: true);
			TextBlock noAlbum = new TextBlock();
			ArtistLinks.Fill(noAlbum, new MusicTrack { Id = "5", Title = "x", Artists = new[] { "A" }, ArtistIds = new[] { "1" } }, "", MusicTheme.Accent, album: true);
			Assert.DoesNotContain(noAlbum.Inlines.OfType<Run>(), r => r.Tag is AlbumRef);
			TextBlock local = new TextBlock();
			ArtistLinks.Fill(local, new MusicTrack { Id = LocalMusic.Prefix + @"C:\Music\a.mp3", Title = "a", AlbumId = "x", AlbumTitle = "Альбом", Artists = new[] { "A" } }, "", MusicTheme.Accent, album: true);
			Assert.DoesNotContain(local.Inlines.OfType<Run>(), r => r.Tag is AlbumRef);
			Assert.True(ArtistLinks.IsLink(Assert.Single(block.Inlines.OfType<Run>(), r => r.Tag is AlbumRef)));
		});
	}

	[Fact]
	public void ThemePreviewBuildsFromGalleryColors()
	{
		UiThread.Run(() =>
		{
			Metamorph.Core.Models.Palette p = Metamorph.App.Views.ThemePreview.FromGallery(new[] { "#101010", "#202020", "#FF0000" });
			Assert.Equal("#101010", p.Background);
			Assert.Equal("#FF0000", p.Accent);
			// Недостающие цвета — из палитры по умолчанию, а не пустые строки.
			Assert.False(string.IsNullOrWhiteSpace(p.Foreground));
			FrameworkElement preview = Metamorph.App.Views.ThemePreview.Build(p, null, null, 160.0);
			preview.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
			Assert.Equal(160.0, preview.DesiredSize.Width, 1);
		});
	}

	[Theory]
	[InlineData("#EFF1F5", "#CCD0DA", "#4C4F69", "#8839EF")] // Catppuccin Latte
	[InlineData("#FBF1C7", "#EBDBB2", "#3C3836", "#B57614")] // Gruvbox Light
	[InlineData("#1E1E2E", "#313244", "#CDD6F4", "#CBA6F7")] // Catppuccin Mocha
	public void WindowTextIsReadableInLightAndDarkThemes(string background, string surface, string foreground, string accent)
	{
		UiThread.Run(() =>
		{
			System.Windows.Media.Color C(string hex) => (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
			System.Windows.Media.Color sub = Metamorph.App.Infrastructure.ThemeWindowColors.SubText(C(background), C(surface), C(foreground));
			Assert.True(Metamorph.App.Infrastructure.ThemeWindowColors.Contrast(sub, C(background)) >= 4.5);
			Assert.True(Metamorph.App.Infrastructure.ThemeWindowColors.Contrast(sub, C(surface)) >= 4.5);
			System.Windows.Media.Color onAccent = Metamorph.App.Infrastructure.ThemeWindowColors.TextOn(C(accent));
			Assert.True(Metamorph.App.Infrastructure.ThemeWindowColors.Contrast(onAccent, C(accent)) >= 4.5);
		});
	}

	// Хозяин компонентов без окна: ничего не анимирует, задачи выполняет сразу.
	private sealed class FakeHost : Metamorph.App.Music.Components.IMusicHost
	{
		public System.Windows.Media.Brush LinkHover => MusicTheme.Accent;
		public ScrollViewer Page { get; } = new ScrollViewer();
		public int Hovers;
		public void HoverArt(FrameworkElement art, bool on) => Hovers++;
		public void AddStack(Grid art, CoverShape shape, double size) { }
		public void Run(Func<System.Threading.Tasks.Task> work) => work();
		public void Scroll(ScrollViewer viewer, double to, bool horizontal, double ms) { }
	}

	[Fact]
	public void CardComponentShowsTitleAndArtistLinks()
	{
		UiThread.Run(() =>
		{
			FakeHost host = new FakeHost();
			StackPanel card = Assert.IsType<StackPanel>(Metamorph.App.Music.Components.MusicCard.Build(host, null, "silver tears", "seen twice, Money Flip", "♪", () => { }, null, CoverShape.Squircle, false, Track()));
			Assert.Equal(Metamorph.App.Music.Components.MusicCard.Size, card.Width);
			Assert.Contains(card.Children.OfType<TextBlock>(), t => t.Text == "silver tears");
			TextBlock sub = card.Children.OfType<TextBlock>().Last();
			Assert.Equal(2, Links(sub).Count);
			UIElement shelf = Metamorph.App.Music.Components.MusicCard.Shelf(host, "Альбомы", new List<UIElement> { card });
			Assert.Contains(Descendants(shelf).OfType<TextBlock>(), t => t.Text == "Альбомы");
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
