using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Metamorph.Core.Models;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

public class GalleryTests
{
	private static string GalleryDir => Path.Combine(TestPaths.Root, "gallery");

	private static string IndexFile => Path.Combine(GalleryDir, "index.json");

	[Fact]
	public void DefaultIndexUrlPointsToProjectGallery()
	{
		AppSettings settings = new AppSettings();
		Assert.Equal(GalleryService.DefaultIndexUrl, GalleryService.ResolveIndexUrl(settings));
		Assert.EndsWith("/main/gallery/index.json", GalleryService.DefaultIndexUrl);
		settings.Gallery.IndexUrl = "  C:\\my\\index.json ";
		Assert.Equal("C:\\my\\index.json", GalleryService.ResolveIndexUrl(settings));
	}

	[Fact]
	public void RelativeEntryUrlResolvesAgainstIndex()
	{
		Assert.Equal("https://raw.githubusercontent.com/SeN1Npay/metamorph/main/gallery/themes/nord-x.json", GalleryService.ResolveUrl(GalleryService.DefaultIndexUrl, "themes/nord-x.json"));
	}

	[Fact]
	public void IndexMatchesGalleryFiles()
	{
		GalleryIndex index = GalleryService.Parse(File.ReadAllText(IndexFile));
		Assert.NotEmpty(index.Themes);
		var builtIn = Directory.GetFiles(TestPaths.Themes, "*.json").Select(f => ThemeJson.Deserialize(File.ReadAllText(f))!.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
		int files = Directory.GetFiles(Path.Combine(GalleryDir, "themes"), "*.json").Length;
		string packages = Path.Combine(GalleryDir, "packages");
		if (Directory.Exists(packages))
		{
			files += Directory.GetFiles(packages, "*.mmtheme").Length;
		}
		Assert.Equal(files, index.Themes.Count);
		Assert.Equal(index.Themes.Count, index.Themes.Select(t => t.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
		foreach (GalleryEntry entry in index.Themes.Where(e => e.Url.EndsWith(".json", StringComparison.OrdinalIgnoreCase)))
		{
			string file = Path.Combine(GalleryDir, entry.Url.Replace('/', Path.DirectorySeparatorChar));
			Assert.True(File.Exists(file), entry.Url);
			Assert.Equal(UpdateService.Sha256(file), entry.Sha256, ignoreCase: true);
			ThemeProfile theme = ThemeJson.Deserialize(File.ReadAllText(file))!;
			Assert.Equal(entry.Id, theme.Id);
			Assert.Equal(entry.Name, theme.Name);
			Assert.DoesNotContain(theme.Id, builtIn);
			Assert.NotEmpty(entry.Preview);
			IReadOnlyList<string> errors = ThemeValidator.Validate(theme);
			Assert.True(errors.Count == 0, entry.Id + ": " + string.Join("; ", errors));
		}
	}

	[Fact]
	public async Task InstallsJsonThemeFromLocalGallery()
	{
		string root = Path.Combine(Path.GetTempPath(), "mm-gallery-" + Guid.NewGuid().ToString("N"));
		try
		{
			AppPaths paths = new AppPaths(root, TestPaths.Themes);
			ProfileStore store = new ProfileStore(paths);
			GalleryService gallery = new GalleryService(paths, store);
			GalleryIndex index = await gallery.LoadAsync(IndexFile);
			foreach (GalleryEntry entry in index.Themes)
			{
				ThemeProfile installed = await gallery.InstallAsync(IndexFile, entry);
				Assert.Equal(entry.Id, installed.Id);
			}
			var user = store.LoadAll().Where(p => !p.IsBuiltIn).Select(p => p.Id).ToHashSet();
			Assert.All(index.Themes, e => Assert.Contains(e.Id, user));
		}
		finally
		{
			try { Directory.Delete(root, recursive: true); } catch { }
		}
	}

	[Fact]
	public async Task RejectsThemeWithWrongChecksum()
	{
		string root = Path.Combine(Path.GetTempPath(), "mm-gallery-" + Guid.NewGuid().ToString("N"));
		try
		{
			GalleryIndex source = GalleryService.Parse(File.ReadAllText(IndexFile));
			GalleryEntry entry = source.Themes.First(e => e.Url.EndsWith(".json", StringComparison.OrdinalIgnoreCase));
			string galleryCopy = Path.Combine(root, "gallery");
			Directory.CreateDirectory(Path.Combine(galleryCopy, "themes"));
			string themeCopy = Path.Combine(galleryCopy, entry.Url.Replace('/', Path.DirectorySeparatorChar));
			File.WriteAllText(themeCopy, File.ReadAllText(Path.Combine(GalleryDir, entry.Url.Replace('/', Path.DirectorySeparatorChar))).Replace("\"name\"", "\"name\" "));
			string indexCopy = Path.Combine(galleryCopy, "index.json");
			File.Copy(IndexFile, indexCopy);
			AppPaths paths = new AppPaths(Path.Combine(root, "data"), TestPaths.Themes);
			GalleryService gallery = new GalleryService(paths, new ProfileStore(paths));
			await Assert.ThrowsAsync<InvalidDataException>(() => gallery.InstallAsync(indexCopy, entry));
		}
		finally
		{
			try { Directory.Delete(root, recursive: true); } catch { }
		}
	}

	[Fact]
	public async Task RejectsInvalidJsonTheme()
	{
		string root = Path.Combine(Path.GetTempPath(), "mm-gallery-" + Guid.NewGuid().ToString("N"));
		try
		{
			Directory.CreateDirectory(root);
			File.WriteAllText(Path.Combine(root, "bad.json"), "{ \"id\": \"Bad Id!\", \"name\": \"\" }");
			string indexFile = Path.Combine(root, "index.json");
			File.WriteAllText(indexFile, "{ \"version\": 1, \"themes\": [ { \"id\": \"bad\", \"name\": \"Bad\", \"url\": \"bad.json\" } ] }");
			AppPaths paths = new AppPaths(Path.Combine(root, "data"), TestPaths.Themes);
			GalleryService gallery = new GalleryService(paths, new ProfileStore(paths));
			GalleryIndex index = await gallery.LoadAsync(indexFile);
			await Assert.ThrowsAsync<InvalidDataException>(() => gallery.InstallAsync(indexFile, index.Themes[0]));
			Assert.DoesNotContain(new ProfileStore(paths).LoadAll(), p => !p.IsBuiltIn);
		}
		finally
		{
			try { Directory.Delete(root, recursive: true); } catch { }
		}
	}
}

