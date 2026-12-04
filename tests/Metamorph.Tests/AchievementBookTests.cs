using System;
using System.IO;
using System.Linq;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

public class AchievementBookTests
{
	private static string TempFile()
	{
		string d = Path.Combine(Path.GetTempPath(), "mm-tests", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(d);
		return Path.Combine(d, "user.json");
	}

	[Fact]
	public void UnlockCountsOnceAndOnlyKnownIds()
	{
		UserProfile p = new UserProfile();
		DateTime t = new DateTime(2026, 12, 4, 18, 0, 0);
		Assert.True(AchievementBook.Unlock(p, AchievementBook.Konami, t));
		Assert.False(AchievementBook.Unlock(p, AchievementBook.Konami, t.AddHours(1.0)));
		Assert.Equal(t, p.Achievements[AchievementBook.Konami]);
		Assert.False(AchievementBook.Unlock(p, "no-such-achievement", t));
		Assert.Equal(1, AchievementBook.Count(p));
	}

	[Fact]
	public void EvaluateFollowsProfileAndProgressAndReturnsOnlyNew()
	{
		UserProfile p = new UserProfile();
		DateTime t = new DateTime(2026, 12, 4);
		Assert.Empty(AchievementBook.Evaluate(p, new AchievementFacts(1, 0), t));
		p.Name = "Сергей";
		UserProfileStore.RecordTheme(p, "sakura");
		string[] got = AchievementBook.Evaluate(p, new AchievementFacts(2, 10), t).Select((AchievementInfo a) => a.Id).OrderBy((string x) => x).ToArray();
		string[] expected = new string[] { AchievementBook.Named, AchievementBook.FirstTheme, AchievementBook.PlatformerLevel, AchievementBook.PlatformerStage10 }.OrderBy((string x) => x).ToArray();
		Assert.Equal(expected, got);
		Assert.Empty(AchievementBook.Evaluate(p, new AchievementFacts(2, 10), t));
		Assert.False(AchievementBook.Has(p, AchievementBook.StepBack));
		Assert.False(AchievementBook.Has(p, AchievementBook.Konami));
	}

	[Fact]
	public void CollectorNeedsTenDifferentThemes()
	{
		UserProfile p = new UserProfile();
		for (int i = 0; i < 9; i++)
		{
			UserProfileStore.RecordTheme(p, "theme" + i);
		}
		UserProfileStore.RecordTheme(p, "THEME0");
		Assert.DoesNotContain(AchievementBook.Evaluate(p, new AchievementFacts(1, 0), DateTime.Now), (AchievementInfo a) => a.Id == AchievementBook.TenThemes);
		UserProfileStore.RecordTheme(p, "theme9");
		Assert.Contains(AchievementBook.Evaluate(p, new AchievementFacts(1, 0), DateTime.Now), (AchievementInfo a) => a.Id == AchievementBook.TenThemes);
	}

	[Fact]
	public void OldProfileFilesStillLoadAndAchievementsSurviveSave()
	{
		string file = TempFile();
		File.WriteAllText(file, "{ \"Name\": \"Старый\", \"ThemeHistory\": [\"x\"] }");
		UserProfileStore store = new UserProfileStore(file);
		UserProfile old = store.Load();
		Assert.Equal("Старый", old.Name);
		Assert.NotNull(old.Achievements);
		Assert.Empty(old.Achievements);
		Assert.False(old.WelcomeDone);
		AchievementBook.Unlock(old, AchievementBook.StepBack, new DateTime(2026, 12, 4, 12, 0, 0));
		old.WelcomeDone = true;
		store.Save(old);
		UserProfile again = store.Load();
		Assert.True(AchievementBook.Has(again, AchievementBook.StepBack));
		Assert.Equal(new DateTime(2026, 12, 4, 12, 0, 0), again.Achievements[AchievementBook.StepBack]);
		Assert.True(again.WelcomeDone);
	}

	[Fact]
	public void NullAchievementsInFileAreTolerated()
	{
		string file = TempFile();
		File.WriteAllText(file, "{ \"Achievements\": null }");
		UserProfile p = new UserProfileStore(file).Load();
		Assert.NotNull(p.Achievements);
		Assert.True(AchievementBook.Unlock(p, AchievementBook.Named, DateTime.Now));
	}

	[Fact]
	public void WelcomeOnlyWithoutNameAndOnlyOnce()
	{
		Assert.True(UserProfileStore.NeedsWelcome(new UserProfile()));
		Assert.True(UserProfileStore.NeedsWelcome(new UserProfile { Name = "   " }));
		Assert.False(UserProfileStore.NeedsWelcome(new UserProfile { Name = "Сергей" }));
		Assert.False(UserProfileStore.NeedsWelcome(new UserProfile { WelcomeDone = true }));
	}

	[Fact]
	public void EveryAchievementHasUniqueIdAndTexts()
	{
		Assert.Equal(AchievementBook.All.Count, AchievementBook.All.Select((AchievementInfo a) => a.Id).Distinct().Count());
		Assert.All(AchievementBook.All, delegate(AchievementInfo a)
		{
			Assert.False(string.IsNullOrWhiteSpace(a.Title));
			Assert.False(string.IsNullOrWhiteSpace(a.Description));
			Assert.Same(a, AchievementBook.Find(a.Id));
		});
	}
}
