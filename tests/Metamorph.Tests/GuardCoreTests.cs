using System;
using System.Globalization;
using System.Linq;
using Metamorph.Core.Security;
using Xunit;

namespace Metamorph.Tests;

public class GuardCoreTests
{
	[Fact]
	public void YaraOutputLinesAreParsed()
	{
		YaraMatch? m = YaraOutput.ParseLine("MALPEDIA_Win_Cactus_Auto C:\\Users\\Сергей\\Downloads\\a b\\lib.dll");
		Assert.NotNull(m);
		Assert.Equal("MALPEDIA_Win_Cactus_Auto", m!.Rule);
		Assert.Equal("C:\\Users\\Сергей\\Downloads\\a b\\lib.dll", m.Path);
		Assert.Null(YaraOutput.ParseLine("error scanning C:\\x: could not open file"));
		Assert.Null(YaraOutput.ParseLine("warning: rule x is slow"));
		Assert.Null(YaraOutput.ParseLine(""));
		Assert.Null(YaraOutput.ParseLine("JustRule"));
		Assert.Null(YaraOutput.ParseLine("bad-rule C:\\x"));
	}

	[Fact]
	public void SeverityDependsOnRuleKindAndSignature()
	{
		Assert.Equal(GuardSeverity.Info, YaraRules.Severity(YaraRules.EicarRule));
		Assert.Equal(GuardSeverity.Warning, YaraRules.Severity("COD3NYM_SUSP_NET_Shellcode_Loader_Indicators_Jan24"));
		Assert.Equal(GuardSeverity.Warning, YaraRules.Severity("MALPEDIA_Win_Cactus_Auto"));
		Assert.Equal(GuardSeverity.Warning, YaraRules.Severity("SIGNATURE_BASE_HKTL_Mimikatz"));
		Assert.Equal(GuardSeverity.Danger, YaraRules.Severity("ELASTIC_Windows_Trojan_Redline_123"));
		Assert.Equal(GuardSeverity.Warning, YaraRules.Downgrade(GuardSeverity.Danger));
		Assert.Equal(GuardSeverity.Info, YaraRules.Downgrade(GuardSeverity.Warning));
		Assert.Equal(GuardSeverity.Info, YaraRules.Downgrade(GuardSeverity.Info));
	}

	[Fact]
	public void RulesAreCountedAndVersionFormatted()
	{
		string text = "rule A { condition: true }\nprivate rule B { condition: true }\n  global private rule C_1 { condition: true }\n// rule D\nimport \"pe\"";
		Assert.Equal(3, YaraRules.CountRules(text));
		Assert.Equal("29.11.2026", YaraRules.FormatRulesVersion("20261129", CultureInfo.GetCultureInfo("ru-RU")));
		Assert.Equal("v2", YaraRules.FormatRulesVersion("v2", CultureInfo.InvariantCulture));
	}

	[Fact]
	public void DefenderStatusIsParsed()
	{
		DefenderStatus on = DefenderStatusParser.Parse(new[] { "Service=Running", "AntivirusEnabled=True", "RTP=False", "SigVersion=1.421.5.0", "SigAge=3", "QuickScanEnd=2026-12-01T10:00:00.0000000+07:00", "AV=Windows Defender|397568", "AV=Kaspersky|266240" });
		Assert.True(on.Usable);
		Assert.False(on.RealTime);
		Assert.Equal(3, on.SignatureAgeDays);
		Assert.Equal("1.421.5.0", on.SignatureVersion);
		Assert.NotNull(on.QuickScanEnd);
		Assert.Equal(2, on.Products.Count);
		Assert.Equal("Kaspersky", Assert.Single(on.OtherProducts).Name);
		DefenderStatus off = DefenderStatusParser.Parse(new[] { "Service=Stopped", "MpError=Произошла общая ошибка" });
		Assert.False(off.Usable);
		Assert.Equal("Произошла общая ошибка", off.Error);
		Assert.False(DefenderStatusParser.Parse(new[] { "Service=Running", "AntivirusEnabled=False" }).Usable);
		Assert.False(DefenderStatusParser.Parse(Array.Empty<string>()).Usable);
	}

	[Fact]
	public void ProductStateBitsAreDecoded()
	{
		Assert.True(DefenderStatusParser.ProductEnabled(0x61100));
		Assert.True(DefenderStatusParser.ProductUpToDate(0x61100));
		Assert.False(DefenderStatusParser.ProductEnabled(0x60100));
		Assert.False(DefenderStatusParser.ProductUpToDate(0x61110));
	}

	[Fact]
	public void DefenderScanOutputIsParsed()
	{
		DefenderScanResult clean = DefenderScanResult.Parse(0, "Scan starting...\nScan finished.\nScanning C:\\x found no threats.");
		Assert.Equal(DefenderScanOutcome.Clean, clean.Outcome);
		DefenderScanResult threats = DefenderScanResult.Parse(2, "Scan starting...\nScan finished.\nScanning C:\\x found 2 threats.\nThreat                  : Virus:DOS/EICAR_Test_File\nThreat : Trojan:Win32/Wacatac");
		Assert.Equal(DefenderScanOutcome.Threats, threats.Outcome);
		Assert.Equal(2, threats.ThreatCount);
		Assert.Equal(new[] { "Virus:DOS/EICAR_Test_File", "Trojan:Win32/Wacatac" }, threats.ThreatNames);
		DefenderScanResult failed = DefenderScanResult.Parse(2, "CmdTool: Failed with hr = 0x80004005. Check log");
		Assert.Equal(DefenderScanOutcome.Failed, failed.Outcome);
		Assert.Contains("0x80004005", failed.Message);
	}

	[Fact]
	public void HostsBlocksAndRedirectsAreSeparated()
	{
		HostsReport r = HostsAnalysis.Analyze(new[]
		{
			"# comment 1.2.3.4 google.com",
			"127.0.0.1 localhost",
			"0.0.0.0 telemetry.microsoft.com vortex.data.microsoft.com",
			"127.0.0.1 ads.example.com # blocked",
			"::1 tracker.example.com",
			"185.10.10.10 vk.com www.vk.com",
			"not-an-ip host"
		});
		Assert.Equal(4, r.BlockedCount);
		Assert.Equal(new[] { ("vk.com", "185.10.10.10"), ("www.vk.com", "185.10.10.10") }, r.Redirects.ToArray());
	}

	[Fact]
	public void SuspiciousLocationsAreDetected()
	{
		string[] roots = { "C:\\Users\\u\\AppData\\Local\\Temp", "C:\\Users\\u\\Downloads\\", "C:\\Users\\Public" };
		Assert.True(GuardPaths.IsSuspiciousLocation("C:\\Users\\u\\AppData\\Local\\Temp\\x\\a.exe", roots));
		Assert.True(GuardPaths.IsSuspiciousLocation("c:\\users\\U\\downloads\\setup.exe", roots));
		Assert.True(GuardPaths.IsSuspiciousLocation("C:\\$Recycle.Bin\\S-1\\a.exe", roots));
		Assert.False(GuardPaths.IsSuspiciousLocation("C:\\Users\\u\\AppData\\Local\\TempData\\a.exe", roots));
		Assert.False(GuardPaths.IsSuspiciousLocation("C:\\Program Files\\App\\a.exe", roots));
		Assert.False(GuardPaths.IsSuspiciousLocation("", roots));
	}

	[Theory]
	[InlineData("\"C:\\Program Files\\App\\app.exe\" --minimized", "C:\\Program Files\\App\\app.exe")]
	[InlineData("C:\\Program Files\\App\\app.exe /background", "C:\\Program Files\\App\\app.exe")]
	[InlineData("C:\\Tools\\tool.exe", "C:\\Tools\\tool.exe")]
	[InlineData("rundll32.exe \"C:\\Users\\u\\AppData\\x.dll\",Start", "C:\\Users\\u\\AppData\\x.dll")]
	[InlineData("C:\\Windows\\System32\\rundll32.exe C:\\x\\y.dll,Entry arg", "C:\\x\\y.dll")]
	[InlineData("", "")]
	public void ExecutablePathIsExtracted(string command, string expected)
	{
		Assert.Equal(expected, GuardPaths.ExecutablePath(command));
	}

	[Fact]
	public void IgnoredFindingsMatchCaseInsensitivePath()
	{
		GuardSettings s = new GuardSettings();
		s.Ignored.Add(GuardIgnore.Key("RULE_X", "C:\\Users\\U\\a.exe"));
		Assert.True(GuardIgnore.IsIgnored(s, "RULE_X", "c:\\users\\u\\A.EXE"));
		Assert.False(GuardIgnore.IsIgnored(s, "RULE_Y", "C:\\Users\\U\\a.exe"));
	}
}
