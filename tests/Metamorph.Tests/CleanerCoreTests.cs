using System.Collections.Generic;
using Metamorph.Core.Cleaner;
using Xunit;

namespace Metamorph.Tests;

public class CleanupScannerTests
{
	[Fact]
	public void FormatSize_PicksRightUnit()
	{
		Assert.Equal("0 Б", CleanupScanner.FormatSize(0));
		Assert.Equal("512 Б", CleanupScanner.FormatSize(512));
		Assert.Equal("1.0 КБ", CleanupScanner.FormatSize(1024));
		Assert.Equal("3.4 МБ", CleanupScanner.FormatSize(3 * 1024 * 1024 + 400 * 1024));
		Assert.Equal("2.0 ГБ", CleanupScanner.FormatSize(2L * 1024 * 1024 * 1024));
	}

	[Fact]
	public void TotalAndSelectedBytes_SumCorrectly()
	{
		List<CleanupItem> items = new List<CleanupItem>
		{
			new CleanupItem { Category = CleanupCategory.TempFiles, SizeBytes = 100, Selected = true },
			new CleanupItem { Category = CleanupCategory.TempFiles, SizeBytes = 50, Selected = false },
			new CleanupItem { Category = CleanupCategory.RecycleBin, SizeBytes = 200, Selected = true }
		};
		Assert.Equal(350, CleanupScanner.TotalBytes(items));
		Assert.Equal(300, CleanupScanner.SelectedBytes(items));
		Assert.Equal(2, CleanupScanner.SelectedCount(items));
	}

	[Fact]
	public void ByCategory_GroupsAndSums()
	{
		List<CleanupItem> items = new List<CleanupItem>
		{
			new CleanupItem { Category = CleanupCategory.BrowserCache, SizeBytes = 10 },
			new CleanupItem { Category = CleanupCategory.BrowserCache, SizeBytes = 20 },
			new CleanupItem { Category = CleanupCategory.MetamorphLogs, SizeBytes = 5 }
		};
		IReadOnlyDictionary<CleanupCategory, long> byCategory = CleanupScanner.ByCategory(items);
		Assert.Equal(30, byCategory[CleanupCategory.BrowserCache]);
		Assert.Equal(5, byCategory[CleanupCategory.MetamorphLogs]);
	}

	[Fact]
	public void IsEnabled_ReadsMatchingSettingsFlag()
	{
		CleanerSettings settings = new CleanerSettings { TempFiles = true, RecycleBin = false };
		Assert.True(CleanupScanner.IsEnabled(settings, CleanupCategory.TempFiles));
		Assert.False(CleanupScanner.IsEnabled(settings, CleanupCategory.RecycleBin));
	}
}

public class StartupEntryToolsTests
{
	[Fact]
	public void IsMetamorphEntry_MatchesByValueNameOrExePath()
	{
		Assert.True(StartupEntryTools.IsMetamorphEntry("Metamorph", "\"C:\\Apps\\Metamorph.exe\" --minimized"));
		Assert.True(StartupEntryTools.IsMetamorphEntry("metamorph", "anything"));
		Assert.True(StartupEntryTools.IsMetamorphEntry("SomeOtherName", "\"C:\\Apps\\Metamorph.exe\""));
		Assert.False(StartupEntryTools.IsMetamorphEntry("Discord", "\"C:\\Apps\\Discord.exe\" --start-minimized"));
	}

	[Theory]
	[InlineData("\"C:\\Program Files\\App\\app.exe\" --flag", "app")]
	[InlineData("C:\\Tools\\thing.exe -silent", "thing")]
	[InlineData("C:\\Tools\\other.exe", "other")]
	public void DisplayName_ExtractsFileNameWithoutExtension(string command, string expected)
	{
		Assert.Equal(expected, StartupEntryTools.DisplayName(command));
	}

	[Fact]
	public void DisplayName_EmptyCommand_ReturnsPlaceholder()
	{
		Assert.Equal("(пусто)", StartupEntryTools.DisplayName(""));
	}
}
