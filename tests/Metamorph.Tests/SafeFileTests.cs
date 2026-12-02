using System;
using System.IO;
using System.Linq;
using Metamorph.Core.Games;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

/// <summary>Повреждённые файлы данных не затираются молча: копия «.bad-ДАТА» остаётся рядом.</summary>
public class SafeFileTests
{
	private static string NewTempDir()
	{
		string d = Path.Combine(Path.GetTempPath(), "mm-tests", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(d);
		return d;
	}

	[Fact]
	public void Preserve_CopiesFileNextToItAndKeepsOriginal()
	{
		string f = Path.Combine(NewTempDir(), "music.json");
		File.WriteAllText(f, "{ битый");
		string? bad = SafeFile.Preserve(f);
		Assert.NotNull(bad);
		Assert.StartsWith(f + ".bad-", bad);
		Assert.Equal("{ битый", File.ReadAllText(bad!));
		Assert.True(File.Exists(f));
	}

	[Fact]
	public void Preserve_TwiceInSameSecond_DoesNotOverwriteFirstCopy()
	{
		string f = Path.Combine(NewTempDir(), "dock.json");
		File.WriteAllText(f, "1");
		string? a = SafeFile.Preserve(f);
		File.WriteAllText(f, "2");
		string? b = SafeFile.Preserve(f);
		Assert.NotEqual(a, b);
		Assert.Equal("1", File.ReadAllText(a!));
		Assert.Equal("2", File.ReadAllText(b!));
	}

	[Fact]
	public void Preserve_MissingFile_ReturnsNull()
	{
		Assert.Null(SafeFile.Preserve(Path.Combine(NewTempDir(), "нет.json")));
	}

	[Fact]
	public void WriteAtomic_WritesAndLeavesNoTemp()
	{
		string f = Path.Combine(NewTempDir(), "sub", "links.json");
		SafeFile.WriteAtomic(f, "[\"a\"]");
		SafeFile.WriteAtomic(f, "[\"b\"]");
		Assert.Equal("[\"b\"]", File.ReadAllText(f));
		Assert.False(File.Exists(f + ".tmp"));
	}

	[Fact]
	public void CorruptedScores_ArePreservedBeforeReset()
	{
		string dir = NewTempDir();
		string f = Path.Combine(dir, "games.json");
		File.WriteAllText(f, "{ рекорды");
		_ = new GameScores(f);
		Assert.Single(Directory.GetFiles(dir, "games.json.bad-*"));
	}

	[Fact]
	public void CorruptedPlatformerProgress_IsPreserved()
	{
		string dir = NewTempDir();
		string f = Path.Combine(dir, "platformer.json");
		File.WriteAllText(f, "]]");
		_ = new PlatformerProgress(f);
		Assert.Single(Directory.GetFiles(dir, "platformer.json.bad-*"));
	}
}