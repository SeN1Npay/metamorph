using System;
using System.IO;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

public class UserProfileTests
{
	private static string TempFile()
	{
		string d = Path.Combine(Path.GetTempPath(), "mm-tests", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(d);
		return Path.Combine(d, "user.json");
	}

	[Fact]
	public void SaveAndLoad_RoundTrip()
	{
		UserProfileStore store = new UserProfileStore(TempFile());
		UserProfile p = new UserProfile { Name = "Сергей", GreetOnStart = false };
		UserProfileStore.RecordTheme(p, "sakura");
		store.Save(p);
		UserProfile q = store.Load();
		Assert.Equal("Сергей", q.Name);
		Assert.False(q.GreetOnStart);
		Assert.Equal(new[] { "sakura" }, q.ThemeHistory);
	}

	[Fact]
	public void History_NewestFirst_NoDuplicates_Limited()
	{
		UserProfile p = new UserProfile();
		UserProfileStore.RecordTheme(p, "a");
		UserProfileStore.RecordTheme(p, "b");
		UserProfileStore.RecordTheme(p, "A");
		Assert.Equal(new[] { "A", "b" }, p.ThemeHistory);
		Assert.Equal("b", UserProfileStore.PreviousTheme(p));
		for (int i = 0; i < 50; i++)
		{
			UserProfileStore.RecordTheme(p, "t" + i);
		}
		Assert.Equal(UserProfileStore.HistoryLimit, p.ThemeHistory.Count);
		Assert.Equal("t49", p.ThemeHistory[0]);
	}

	[Fact]
	public void PreviousTheme_NullWhenNoHistory()
	{
		UserProfile p = new UserProfile();
		Assert.Null(UserProfileStore.PreviousTheme(p));
		UserProfileStore.RecordTheme(p, "only");
		Assert.Null(UserProfileStore.PreviousTheme(p));
	}

	[Fact]
	public void Corrupted_IsPreservedAndDefaultsReturned()
	{
		string f = TempFile();
		File.WriteAllText(f, "{ нет");
		UserProfile p = new UserProfileStore(f).Load();
		Assert.Equal("", p.Name);
		Assert.Single(Directory.GetFiles(Path.GetDirectoryName(f)!, "user.json.bad-*"));
	}

	[Theory]
	[InlineData(8, "Сергей", "Доброе утро, Сергей!")]
	[InlineData(14, "", "Добрый день!")]
	[InlineData(20, "  Аня ", "Добрый вечер, Аня!")]
	[InlineData(2, null, "Доброй ночи!")]
	public void Greeting_ByTimeOfDay(int hour, string? name, string expected)
	{
		Assert.Equal(expected, UserProfileStore.Greeting(name, new DateTime(2026, 12, 3, hour, 0, 0)));
	}

	[Theory]
	[InlineData("сергей", "С")]
	[InlineData("Сергей Иванов", "СИ")]
	[InlineData("", "?")]
	public void Initials(string name, string expected)
	{
		Assert.Equal(expected, UserProfileStore.Initials(name));
	}

	[Fact]
	public void Favorites_Toggle()
	{
		UserProfile p = new UserProfile();
		Assert.True(UserProfileStore.ToggleFavorite(p, "x"));
		Assert.False(UserProfileStore.ToggleFavorite(p, "X"));
		Assert.Empty(p.FavoriteThemes);
	}
}