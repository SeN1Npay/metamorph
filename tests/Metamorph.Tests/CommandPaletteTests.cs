using System.Linq;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

/// <summary>Палитра лаунчера строится из HotkeyActions: у каждого действия должно быть название.</summary>
public class CommandPaletteTests
{
	[Fact]
	public void EveryHotkeyAction_HasTitle()
	{
		string[] missing = HotkeyActions.All.Where(a => !HotkeyActions.Titles.ContainsKey(a)).ToArray();
		Assert.Empty(missing);
	}

	[Fact]
	public void Titles_HaveNoOrphans()
	{
		string[] orphans = HotkeyActions.Titles.Keys.Where(k => !HotkeyActions.All.Contains(k)).ToArray();
		Assert.Empty(orphans);
	}

	[Fact]
	public void Palette_ExcludesWindowActionsAndLauncher_IncludesTheRest()
	{
		Assert.False(HotkeyActions.InPalette(HotkeyActions.Launcher));
		Assert.False(HotkeyActions.InPalette(HotkeyActions.SnapLeft));
		Assert.False(HotkeyActions.InPalette(HotkeyActions.Center));
		Assert.True(HotkeyActions.InPalette(HotkeyActions.DoNotDisturb));
		Assert.True(HotkeyActions.InPalette(HotkeyActions.MusicLike));
		Assert.True(HotkeyActions.All.Count(HotkeyActions.InPalette) >= 25);
	}
}