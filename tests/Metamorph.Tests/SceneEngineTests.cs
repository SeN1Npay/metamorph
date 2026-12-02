using System;
using Metamorph.Core.Models;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

public class SceneEngineTests
{
	private static SceneContext Ctx(DateTime now, string? process = null, bool hasBattery = true, bool onBattery = true, double percent = 100.0)
	{
		return new SceneContext(now, process, hasBattery, onBattery, percent);
	}

	[Theory]
	[InlineData("eldenring", "eldenring", true)]
	[InlineData("eldenring.exe", "eldenring", true)]
	[InlineData("eldenring", "eldenring.exe", true)]
	[InlineData("ELDENRING", "eldenring", true)]
	[InlineData("wow, eldenring, csgo", "csgo", true)]
	[InlineData("code", "eldenring", false)]
	[InlineData("", "eldenring", false)]
	public void MatchesProcess(string names, string foreground, bool expected)
	{
		Assert.Equal(expected, SceneEngine.MatchesProcess(names, foreground));
	}

	[Fact]
	public void MatchesProcess_NullForeground_NeverMatches()
	{
		Assert.False(SceneEngine.MatchesProcess("code", null));
	}

	[Theory]
	[InlineData("09:00", "18:00", "12:00", true)]
	[InlineData("09:00", "18:00", "08:59", false)]
	[InlineData("09:00", "18:00", "18:00", false)]
	[InlineData("22:00", "06:00", "23:30", true)]
	[InlineData("22:00", "06:00", "02:00", true)]
	[InlineData("22:00", "06:00", "12:00", false)]
	public void MatchesTime(string from, string to, string nowText, bool expected)
	{
		TimeSpan now = TimeSpan.Parse(nowText);
		Assert.Equal(expected, SceneEngine.MatchesTime(from, to, now));
	}

	[Fact]
	public void MatchesTime_EqualBounds_NeverMatches()
	{
		Assert.False(SceneEngine.MatchesTime("09:00", "09:00", TimeSpan.Parse("09:00")));
	}

	[Fact]
	public void MatchesPower_OnBattery()
	{
		SceneRule rule = new SceneRule { Trigger = SceneTrigger.Power, Power = ScenePower.OnBattery };
		Assert.True(SceneEngine.MatchesPower(rule, Ctx(DateTime.Now, onBattery: true)));
		Assert.False(SceneEngine.MatchesPower(rule, Ctx(DateTime.Now, onBattery: false)));
	}

	[Fact]
	public void MatchesPower_Charging()
	{
		SceneRule rule = new SceneRule { Trigger = SceneTrigger.Power, Power = ScenePower.Charging };
		Assert.True(SceneEngine.MatchesPower(rule, Ctx(DateTime.Now, onBattery: false)));
		Assert.False(SceneEngine.MatchesPower(rule, Ctx(DateTime.Now, onBattery: true)));
	}

	[Fact]
	public void MatchesPower_LowBattery_RequiresOnBatteryAndThreshold()
	{
		SceneRule rule = new SceneRule { Trigger = SceneTrigger.Power, Power = ScenePower.LowBattery, LowBatteryPercent = 20 };
		Assert.True(SceneEngine.MatchesPower(rule, Ctx(DateTime.Now, onBattery: true, percent: 15)));
		Assert.False(SceneEngine.MatchesPower(rule, Ctx(DateTime.Now, onBattery: true, percent: 50)));
		// Заряжается — уже не "низкий заряд", даже если процент низкий.
		Assert.False(SceneEngine.MatchesPower(rule, Ctx(DateTime.Now, onBattery: false, percent: 5)));
	}

	[Fact]
	public void MatchesPower_NoBattery_NeverMatches()
	{
		SceneRule rule = new SceneRule { Trigger = SceneTrigger.Power, Power = ScenePower.OnBattery };
		Assert.False(SceneEngine.MatchesPower(rule, Ctx(DateTime.Now, hasBattery: false, onBattery: true)));
	}

	[Fact]
	public void Match_FirstEnabledRuleWins_OrderIsPriority()
	{
		SceneSettings settings = new SceneSettings
		{
			Enabled = true,
			Rules =
			{
				new SceneRule { Name = "A", Trigger = SceneTrigger.Process, ProcessNames = "code", ThemeName = "theme-a" },
				new SceneRule { Name = "B", Trigger = SceneTrigger.Process, ProcessNames = "code", ThemeName = "theme-b" }
			}
		};
		SceneRule? match = SceneEngine.Match(settings, Ctx(DateTime.Now, "code"));
		Assert.NotNull(match);
		Assert.Equal("A", match!.Name);
	}

	[Fact]
	public void Match_DisabledRule_IsSkipped()
	{
		SceneSettings settings = new SceneSettings
		{
			Enabled = true,
			Rules =
			{
				new SceneRule { Name = "A", Enabled = false, Trigger = SceneTrigger.Process, ProcessNames = "code" },
				new SceneRule { Name = "B", Trigger = SceneTrigger.Process, ProcessNames = "code" }
			}
		};
		SceneRule? match = SceneEngine.Match(settings, Ctx(DateTime.Now, "code"));
		Assert.Equal("B", match!.Name);
	}

	[Fact]
	public void Match_GloballyDisabled_ReturnsNull()
	{
		SceneSettings settings = new SceneSettings
		{
			Enabled = false,
			Rules = { new SceneRule { Trigger = SceneTrigger.Process, ProcessNames = "code" } }
		};
		Assert.Null(SceneEngine.Match(settings, Ctx(DateTime.Now, "code")));
	}

	[Fact]
	public void Match_NoRuleMatches_ReturnsNull()
	{
		SceneSettings settings = new SceneSettings
		{
			Enabled = true,
			Rules = { new SceneRule { Trigger = SceneTrigger.Process, ProcessNames = "code" } }
		};
		Assert.Null(SceneEngine.Match(settings, Ctx(DateTime.Now, "explorer")));
	}
}
