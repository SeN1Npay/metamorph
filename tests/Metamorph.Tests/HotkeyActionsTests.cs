using System.Collections.Generic;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

public class HotkeyActionsTests
{
	[Fact]
	public void Defaults_HaveNoConflicts()
	{
		Assert.Empty(HotkeyActions.FindConflicts(HotkeyActions.Defaults()));
	}

	[Fact]
	public void Defaults_ContainEveryPlusAction()
	{
		Dictionary<string, string> defaults = HotkeyActions.Defaults();
		foreach (string action in HotkeyActions.Plus)
		{
			Assert.True(defaults.ContainsKey(action), action);
			Assert.True(HotkeyActions.IsPlus(action), action);
		}
		Assert.False(HotkeyActions.IsPlus(HotkeyActions.ShowMain));
	}

	[Fact]
	public void Migrate_MovesUntouchedLegacyDefaults()
	{
		Dictionary<string, string> map = HotkeyActions.Defaults();
		map[HotkeyActions.DayNight] = "Ctrl+Alt+N";
		map[HotkeyActions.ShowMain] = "Alt+Ctrl+M";
		map[HotkeyActions.ShowIsland] = "Ctrl+Alt+Space";
		int moved = HotkeyActions.MigrateLegacyConflicts(map);
		Assert.Equal(3, moved);
		Assert.Equal(HotkeyActions.Defaults()[HotkeyActions.DayNight], map[HotkeyActions.DayNight]);
		Assert.Empty(HotkeyActions.FindConflicts(map));
	}

	[Fact]
	public void Migrate_KeepsUserChoice_WhenPlusActionWasRebound()
	{
		Dictionary<string, string> map = HotkeyActions.Defaults();
		map[HotkeyActions.VoiceNote] = "";
		map[HotkeyActions.DayNight] = "Ctrl+Alt+N";
		Assert.Equal(0, HotkeyActions.MigrateLegacyConflicts(map));
		Assert.Equal("Ctrl+Alt+N", map[HotkeyActions.DayNight]);
	}

	[Fact]
	public void FindConflicts_IgnoresModifierOrder_AndEmptyValues()
	{
		Dictionary<string, string> map = new Dictionary<string, string>
		{
			["a"] = "Ctrl+Alt+K",
			["b"] = "Alt+Ctrl+K",
			["c"] = "",
			["d"] = ""
		};
		List<(string First, string Second)> conflicts = HotkeyActions.FindConflicts(map);
		Assert.Single(conflicts);
		Assert.Equal(("a", "b"), conflicts[0]);
	}
}
