using System;
using System.IO;
using System.IO.Compression;
using System.Text.Json.Nodes;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

// Экспорт/импорт сетапа (.mmsetup, 1.9): секреты не уходят из компьютера и не затираются при импорте.
public class SetupPackageTests : IDisposable
{
	private readonly string _dir = Path.Combine(Path.GetTempPath(), "mm-setup-" + Guid.NewGuid().ToString("N"));

	public SetupPackageTests()
	{
		Directory.CreateDirectory(_dir);
	}

	public void Dispose()
	{
		try
		{
			Directory.Delete(_dir, recursive: true);
		}
		catch
		{
		}
	}

	private const string Settings = """
	{"language":"ru","hotkeys":{"nextTheme":"Ctrl+Alt+T"},
	 "assistant":{"llm":{"endpoint":"http://localhost","apiKeyProtected":"AQAAA-secret","maxTokens":400},
	              "telegram":{"enabled":true,"tokenProtected":"AQAAA-tg","ownerId":42}},
	 "live":{"powerSaver":"auto","coverTheme":true}}
	""";

	[Fact]
	public void StripRemovesSecretsButKeepsSettings()
	{
		string clean = SetupPackage.StripSecrets(Settings)!;
		Assert.DoesNotContain("AQAAA", clean);
		Assert.DoesNotContain("ownerId", clean);
		JsonNode root = JsonNode.Parse(clean)!;
		Assert.Equal(400, root["assistant"]!["llm"]!["maxTokens"]!.GetValue<int>());
		Assert.Equal("Ctrl+Alt+T", root["hotkeys"]!["nextTheme"]!.GetValue<string>());
		Assert.True(root["live"]!["coverTheme"]!.GetValue<bool>());
		Assert.Null(SetupPackage.StripSecrets("{ это не json"));
	}

	[Fact]
	public void MusicTokenIsSecret()
	{
		string clean = SetupPackage.StripSecrets("""{"yandexTokenProtected":"AQAAA-ya","volume":0.5,"savedQueue":[{"id":"1"}]}""")!;
		Assert.DoesNotContain("yandexToken", clean);
		Assert.DoesNotContain("savedQueue", clean);
		Assert.Contains("volume", clean);
	}

	[Fact]
	public void MergeKeepsSecretsOfThisComputer()
	{
		string imported = """{"language":"en","assistant":{"telegram":{"enabled":false,"tokenProtected":"чужой"}}}""";
		string current = """{"language":"ru","assistant":{"telegram":{"enabled":true,"tokenProtected":"мой","ownerId":7}}}""";
		JsonNode merged = JsonNode.Parse(SetupPackage.MergeKeepingSecrets(imported, current))!;
		Assert.Equal("en", merged["language"]!.GetValue<string>());
		Assert.False(merged["assistant"]!["telegram"]!["enabled"]!.GetValue<bool>());
		Assert.Equal("мой", merged["assistant"]!["telegram"]!["tokenProtected"]!.GetValue<string>());
		Assert.Equal(7, merged["assistant"]!["telegram"]!["ownerId"]!.GetValue<int>());
	}

	[Theory]
	[InlineData("../evil.json")]
	[InlineData("themes/../../x.json")]
	[InlineData("C:/Windows/x.json")]
	[InlineData("other.json")]
	[InlineData("wallpapers/library/sub/x.png")]
	[InlineData("themes/")]
	public void TargetRejectsForeignEntries(string entry)
	{
		Assert.Null(SetupPackage.TargetFor(_dir, entry));
	}

	[Fact]
	public void TargetAcceptsSetupEntries()
	{
		Assert.Equal(Path.Combine(_dir, "dock.json"), SetupPackage.TargetFor(_dir, "dock.json"));
		Assert.Equal(Path.Combine(_dir, "themes", "my.json"), SetupPackage.TargetFor(_dir, "themes/my.json"));
		Assert.Equal(Path.Combine(_dir, "wallpapers", "library", "a.png"), SetupPackage.TargetFor(_dir, "wallpapers/library/a.png"));
	}

	[Fact]
	public void ExportImportRoundTrip()
	{
		string a = Path.Combine(_dir, "a");
		string b = Path.Combine(_dir, "b");
		Directory.CreateDirectory(Path.Combine(a, "themes"));
		Directory.CreateDirectory(Path.Combine(a, "wallpapers", "library"));
		Directory.CreateDirectory(b);
		File.WriteAllText(Path.Combine(a, "settings.json"), Settings);
		File.WriteAllText(Path.Combine(a, "dock.json"), """{"pins":["notepad"]}""");
		File.WriteAllText(Path.Combine(a, "themes", "my.json"), """{"id":"my","name":"Моя"}""");
		File.WriteAllText(Path.Combine(a, "wallpapers", "library", "links.json"), """["D:\\Pictures"]""");
		File.WriteAllBytes(Path.Combine(a, "wallpapers", "library", "a.png"), new byte[] { 1, 2, 3 });
		File.WriteAllText(Path.Combine(b, "settings.json"), """{"language":"en","assistant":{"telegram":{"tokenProtected":"мой"}}}""");
		string zip = Path.Combine(_dir, "my" + SetupPackage.Extension);

		SetupPackage.Result exported = SetupPackage.Export(a, zip, includeWallpaperFiles: true, "1.9.0");
		Assert.Equal(5, exported.Files);
		using (ZipArchive archive = ZipFile.OpenRead(zip))
		{
			Assert.NotNull(archive.GetEntry(SetupPackage.ManifestName));
			using StreamReader reader = new StreamReader(archive.GetEntry("settings.json")!.Open());
			Assert.DoesNotContain("AQAAA", reader.ReadToEnd());
		}

		SetupPackage.Result imported = SetupPackage.Import(b, zip, Path.Combine(b, "backup"));
		Assert.Equal(5, imported.Files);
		JsonNode settings = JsonNode.Parse(File.ReadAllText(Path.Combine(b, "settings.json")))!;
		Assert.Equal("ru", settings["language"]!.GetValue<string>());
		Assert.Equal("мой", settings["assistant"]!["telegram"]!["tokenProtected"]!.GetValue<string>());
		Assert.True(File.Exists(Path.Combine(b, "themes", "my.json")));
		Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(b, "wallpapers", "library", "a.png")));
		// Перед импортом — копия прежнего settings.json.
		Assert.NotNull(imported.BackupDir);
		Assert.Contains("\"en\"", File.ReadAllText(Path.Combine(imported.BackupDir!, "settings.json")));
	}

	[Fact]
	public void ExportWithoutWallpaperFilesKeepsLinksOnly()
	{
		string a = Path.Combine(_dir, "a2");
		Directory.CreateDirectory(Path.Combine(a, "wallpapers", "library"));
		File.WriteAllText(Path.Combine(a, "wallpapers", "library", "links.json"), "[]");
		File.WriteAllBytes(Path.Combine(a, "wallpapers", "library", "a.png"), new byte[] { 1 });
		string zip = Path.Combine(_dir, "nofiles" + SetupPackage.Extension);
		SetupPackage.Export(a, zip, includeWallpaperFiles: false, "1.9.0");
		using ZipArchive archive = ZipFile.OpenRead(zip);
		Assert.NotNull(archive.GetEntry("wallpapers/library/links.json"));
		Assert.Null(archive.GetEntry("wallpapers/library/a.png"));
	}

	[Fact]
	public void StagedImportAppliesOnceAtNextStart()
	{
		string a = Path.Combine(_dir, "a3");
		string b = Path.Combine(_dir, "b3");
		Directory.CreateDirectory(a);
		Directory.CreateDirectory(b);
		File.WriteAllText(Path.Combine(a, "dock.json"), """{"pins":["calc"]}""");
		string zip = Path.Combine(_dir, "staged" + SetupPackage.Extension);
		SetupPackage.Export(a, zip, includeWallpaperFiles: false, "1.9.0");
		SetupPackage.Stage(b, zip);
		Assert.True(File.Exists(SetupPackage.PendingPath(b)));
		SetupPackage.Result? applied = SetupPackage.ApplyPending(b);
		Assert.NotNull(applied);
		Assert.Contains("calc", File.ReadAllText(Path.Combine(b, "dock.json")));
		Assert.False(File.Exists(SetupPackage.PendingPath(b)));
		Assert.Null(SetupPackage.ApplyPending(b));
	}

	[Fact]
	public void ImportRejectsForeignZip()
	{
		string zip = Path.Combine(_dir, "foreign.zip");
		using (ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Create))
		{
			archive.CreateEntry("readme.txt");
		}
		Assert.Throws<InvalidDataException>(() => SetupPackage.Import(_dir, zip, Path.Combine(_dir, "backup")));
	}
}
