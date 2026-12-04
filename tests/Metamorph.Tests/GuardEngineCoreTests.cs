using System;
using System.IO;
using System.Linq;
using Metamorph.Core.Security;
using Xunit;

namespace Metamorph.Tests;

public class GuardEngineCoreTests
{
	[Fact]
	public void YaraHitWithMetadataIsParsed()
	{
		YaraHit? h = YaraHitParser.Parse("ELASTIC_Trojan_X [author=\"Elastic, Inc.\",description=\"say \\\"hi\\\", ok\",score=85,quality=70] C:\\Users\\Сергей\\a b\\x.exe");
		Assert.NotNull(h);
		Assert.Equal("ELASTIC_Trojan_X", h!.Rule);
		Assert.Equal(85, h.Score);
		Assert.Equal("Elastic, Inc.", h.Author);
		Assert.Equal("say \"hi\", ok", h.Meta["description"]);
		Assert.Equal("C:\\Users\\Сергей\\a b\\x.exe", h.Path);
		YaraHit? plain = YaraHitParser.Parse("RULE_A C:\\x.dll");
		Assert.Equal("C:\\x.dll", plain!.Path);
		Assert.Null(plain.Score);
		Assert.Null(YaraHitParser.Parse("error scanning C:\\x"));
		Assert.Null(YaraHitParser.Parse("RULE_B [score=1"));
		Assert.Null(YaraHitParser.Parse(""));
	}

	[Theory]
	[InlineData("METAMORPH_EICAR_Test_File", null, SignatureState.None, false, false, GuardSeverity.Info)]
	[InlineData("METAMORPH_Stealer_Staging", null, SignatureState.None, false, false, GuardSeverity.Danger)]
	[InlineData("ELASTIC_Trojan_X", 85, SignatureState.None, false, false, GuardSeverity.Danger)]
	[InlineData("ELASTIC_Trojan_X", 60, SignatureState.None, false, false, GuardSeverity.Warning)]
	[InlineData("ELASTIC_Trojan_X", null, SignatureState.None, false, false, GuardSeverity.Warning)]
	[InlineData("ELASTIC_Trojan_X", 85, SignatureState.Valid, false, false, GuardSeverity.Warning)]
	[InlineData("ELASTIC_Trojan_X", 60, SignatureState.Invalid, false, false, GuardSeverity.Danger)]
	[InlineData("COD3NYM_SUSP_Loader", 90, SignatureState.None, false, false, GuardSeverity.Warning)]
	[InlineData("COD3NYM_SUSP_Loader", 90, SignatureState.Invalid, false, false, GuardSeverity.Warning)]
	[InlineData("MALPEDIA_Win_X_Auto", 95, SignatureState.Valid, false, false, GuardSeverity.Info)]
	[InlineData("ELASTIC_Trojan_X", 90, SignatureState.None, true, true, GuardSeverity.Warning)]
	public void VerdictFollowsTheDesign(string rule, int? score, SignatureState sig, bool dll, bool nearby, GuardSeverity expected)
	{
		Assert.Equal(expected, GuardVerdict.Evaluate(new VerdictInput(rule, score, sig, dll, nearby)));
	}

	[Fact]
	public void CacheHitsOnlyWhenFileAndRulesAreUnchanged()
	{
		ScanCache c = new ScanCache();
		c.Put("C:\\A.exe", 10, 100, "r1", new[] { new CachedHit("R", 80) });
		Assert.True(c.TryGet("c:\\a.exe", 10, 100, "r1", out ScanCacheEntry? e));
		Assert.Equal("R", Assert.Single(e!.Hits).Rule);
		Assert.False(c.TryGet("C:\\A.exe", 11, 100, "r1", out _));
		Assert.False(c.TryGet("C:\\A.exe", 10, 101, "r1", out _));
		Assert.False(c.TryGet("C:\\A.exe", 10, 100, "r2", out _));
		string file = Path.Combine(Path.GetTempPath(), "mm-tests", Guid.NewGuid().ToString("N") + ".json");
		Directory.CreateDirectory(Path.GetDirectoryName(file)!);
		c.Save(file);
		ScanCache loaded = ScanCache.Load(file);
		Assert.True(loaded.TryGet("C:\\a.EXE", 10, 100, "r1", out _));
		Assert.Empty(ScanCache.Load(file + ".missing").Entries);
		File.WriteAllText(file, "{broken");
		Assert.Empty(ScanCache.Load(file).Entries);
	}

	[Fact]
	public void CacheTrimDropsLeastRecentlySeen()
	{
		ScanCache c = new ScanCache();
		for (int i = 0; i < 5; i++)
		{
			c.Put("f" + i, 1, 1, "r", Array.Empty<CachedHit>());
			c.Entries["f" + i].Seen = i;
		}
		c.Trim(2);
		Assert.Equal(new[] { "f3", "f4" }, c.Entries.Keys.OrderBy(k => k).ToArray());
	}

	[Fact]
	public void CloudPlaceholdersAndExecutablesAreRecognized()
	{
		Assert.True(ScanFilter.IsCloudPlaceholder((FileAttributes)0x400000 | FileAttributes.Archive));
		Assert.True(ScanFilter.IsCloudPlaceholder(FileAttributes.Offline));
		Assert.False(ScanFilter.IsCloudPlaceholder(FileAttributes.Archive | FileAttributes.ReadOnly));
		Assert.True(ScanFilter.IsExecutable("a.EXE"));
		Assert.False(ScanFilter.IsExecutable("a.txt"));
	}

	[Fact]
	public void ExclusionsAreValidatedAndApplied()
	{
		string profile = "C:\\Users\\u";
		string windows = "C:\\Windows";
		Assert.NotNull(GuardExclusions.Validate("C:\\", profile, windows));
		Assert.NotNull(GuardExclusions.Validate("D:", profile, windows));
		Assert.NotNull(GuardExclusions.Validate("C:\\Users\\u\\", profile, windows));
		Assert.NotNull(GuardExclusions.Validate("C:\\Users", profile, windows));
		Assert.NotNull(GuardExclusions.Validate("C:\\Windows\\System32", profile, windows));
		Assert.Null(GuardExclusions.Validate("C:\\Users\\u\\Games", profile, windows));
		Assert.True(GuardExclusions.IsExcluded("c:\\users\\u\\games\\x.exe", new[] { "C:\\Users\\u\\Games" }));
		Assert.False(GuardExclusions.IsExcluded("C:\\Users\\u\\GamesOld\\x.exe", new[] { "C:\\Users\\u\\Games" }));
	}

	[Fact]
	public void QuarantinePolicyAsksFirmlyAndForbidsSystemTargets()
	{
		string[] startup = { "C:\\Users\\u\\AppData\\Roaming\\Microsoft\\Windows\\Start Menu\\Programs\\Startup" };
		Assert.True(QuarantinePolicy.NeedsFirmConfirmation("C:\\Users\\u\\Downloads\\GTA_Crack_v2.exe", startup));
		Assert.True(QuarantinePolicy.NeedsFirmConfirmation(startup[0] + "\\a.exe", startup));
		Assert.False(QuarantinePolicy.NeedsFirmConfirmation("C:\\Users\\u\\Downloads\\setup.exe", startup));
		Assert.True(QuarantinePolicy.IsForbiddenTarget("C:\\Windows\\System32\\x.dll", new[] { "C:\\Windows" }));
		Assert.False(QuarantinePolicy.IsForbiddenTarget("C:\\Users\\u\\x.dll", new[] { "C:\\Windows" }));
	}

	[Fact]
	public void RulesValidationRejectsIncludeEmptyAndAcceptsRules()
	{
		Assert.NotNull(RulesValidation.Check(""));
		Assert.NotNull(RulesValidation.Check("include \"other.yar\"\nrule A { condition: true }"));
		Assert.NotNull(RulesValidation.Check("// nothing"));
		Assert.Null(RulesValidation.Check("import \"pe\"\nrule A { condition: true }"));
	}

	[Fact]
	public void ZoneIdentifierGivesDownloadSite()
	{
		Assert.Equal("cdn.example.com", ZoneIdentifier.Site(new[] { "[ZoneTransfer]", "ZoneId=3", "HostUrl=https://cdn.example.com/f.exe" }));
		Assert.Equal("site.ru", ZoneIdentifier.Site(new[] { "ZoneId=3", "ReferrerUrl=https://site.ru/page", "HostUrl=https://cdn.example.com/f.exe" }));
		Assert.Null(ZoneIdentifier.Site(new[] { "ZoneId=3", "HostUrl=about:internet" }));
		Assert.Null(ZoneIdentifier.Site(Array.Empty<string>()));
	}
}
