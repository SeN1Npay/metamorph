using System;
using System.Linq;
using System.Text.Json;
using Metamorph.Core.Cleaner;
using Xunit;

namespace Metamorph.Tests;

public class CleanerExtrasTests
{
	[Fact]
	public void EveryCategoryHasLabelDescriptionAndToggle()
	{
		CleanerSettings s = new CleanerSettings();
		foreach (CleanupCategory c in Enum.GetValues<CleanupCategory>())
		{
			Assert.NotEqual(c.ToString(), CleanupScanner.CategoryLabel(c));
			Assert.False(string.IsNullOrWhiteSpace(CleanupScanner.CategoryDescription(c)));
			CleanupScanner.SetEnabled(s, c, false);
			Assert.False(CleanupScanner.IsEnabled(s, c));
			Assert.DoesNotContain(c, CleanupScanner.EnabledCategories(s));
			CleanupScanner.SetEnabled(s, c, true);
			Assert.True(CleanupScanner.IsEnabled(s, c));
			Assert.Contains(c, CleanupScanner.EnabledCategories(s));
		}
	}

	[Fact]
	public void OldSettingsFileGetsSafeDefaultsForNewCategories()
	{
		CleanerSettings s = JsonSerializer.Deserialize<CleanerSettings>("{\"TempFiles\":false,\"LastFreedBytes\":5}")!;
		Assert.False(s.TempFiles);
		Assert.True(s.ShaderCache);
		Assert.True(s.ErrorReports);
		Assert.True(s.AppCache);
		Assert.False(s.ThumbnailCache);
		Assert.Equal(0, s.CleanupCount);
		Assert.Equal(5L, s.LastFreedBytes);
		Assert.DoesNotContain(CleanupCategory.ThumbnailCache, CleanupScanner.EnabledCategories(s));
		Assert.DoesNotContain(CleanupCategory.TempFiles, CleanupScanner.EnabledCategories(s));
		Assert.Contains(CleanupCategory.ShaderCache, CleanupScanner.EnabledCategories(s));
	}

	[Theory]
	[InlineData("Default", true)]
	[InlineData("Profile 1", true)]
	[InlineData("Profile 12", true)]
	[InlineData("Guest Profile", true)]
	[InlineData("System Profile", false)]
	[InlineData("Crashpad", false)]
	[InlineData("Profile", false)]
	[InlineData("Profile x", false)]
	[InlineData("", false)]
	public void ChromiumProfileDirsAreRecognized(string name, bool expected)
	{
		Assert.Equal(expected, CleanupScanner.IsChromiumProfileDir(name));
	}

	[Fact]
	public void TopBySizeFiltersSortsAndLimits()
	{
		(string Name, long Size)[] items = { ("a", 5L), ("b", 50L), ("c", 500L), ("d", 300L), ("e", 100L) };
		Assert.Equal(new[] { "c", "d" }, CleanupScanner.TopBySize(items, x => x.Size, 100L, 2).Select(x => x.Name));
		Assert.Equal(new[] { "c", "d", "e" }, CleanupScanner.TopBySize(items, x => x.Size, 100L, 10).Select(x => x.Name));
		Assert.Empty(CleanupScanner.TopBySize(items, x => x.Size, 1000L, 10));
	}

	[Fact]
	public void LargestTakesBiggestItems()
	{
		CleanupItem[] items = { new CleanupItem { Path = "s", SizeBytes = 1 }, new CleanupItem { Path = "l", SizeBytes = 100 }, new CleanupItem { Path = "m", SizeBytes = 10 } };
		Assert.Equal(new[] { "l", "m" }, CleanupScanner.Largest(items, 2).Select(i => i.Path));
		Assert.Empty(CleanupScanner.Largest(items, -1));
	}

	[Fact]
	public void UsedFractionIsClamped()
	{
		Assert.Equal(0.0, CleanupScanner.UsedFraction(0L, 0L));
		Assert.Equal(0.75, CleanupScanner.UsedFraction(100L, 25L), 3);
		Assert.Equal(1.0, CleanupScanner.UsedFraction(100L, -5L));
		Assert.Equal(0.0, CleanupScanner.UsedFraction(100L, 500L));
	}
}
