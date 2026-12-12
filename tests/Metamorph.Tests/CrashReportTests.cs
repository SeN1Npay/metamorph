using System;
using System.IO;
using System.Linq;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

// «Сообщить о сбое» (2.0, E5): в отчёт не попадают токены, e-mail и имя пользователя из путей.
public class CrashReportTests
{
	[Theory]
	[InlineData(@"C:\Users\Сергей\Desktop\a.txt", @"%USERPROFILE%\Desktop\a.txt")]
	[InlineData(@"d:/users/bob/AppData/x", @"%USERPROFILE%/AppData/x")]
	[InlineData("почта me.name+x@example.com тут", "почта <e-mail> тут")]
	[InlineData("https://oauth.yandex.ru/#access_token=y0_AgAAAAB12345678901234567890&token_type=bearer", "https://oauth.yandex.ru/#access_token=***&token_type=bearer")]
	[InlineData("Authorization: OAuth y0_AgAAAAB12345678901234567890", "Authorization: OAuth ***")]
	[InlineData("bot 1234567890:AAH5v9xYz_abcdefghijklmnopqrstuvwxyz12 ok", "bot *** ok")]
	[InlineData("key sk-proj-abcdefghijklmnop1234", "key ***")]
	[InlineData("{\"tokenProtected\":\"AQAAAxyz\",\"maxTokens\":400}", "{\"tokenProtected\":\"***\",\"maxTokens\":400}")]
	public void MasksSecrets(string input, string expected)
	{
		Assert.Equal(expected, BugReport.MaskSecrets(input));
	}

	[Fact]
	public void LongRandomStringsAreMasked()
	{
		string blob = new string('A', 20) + "bcdefghij0123456789+/==";
		Assert.Equal("x *** y", BugReport.MaskSecrets("x " + blob + " y"));
	}

	[Fact]
	public void CrashReportHasEnvironmentAndCrashAndIsMasked()
	{
		(string title, string body) = BugReport.BuildCrashReport("2.0.0", "Public", "Windows 11", @"line C:\Users\bob\x.log", "2026-12-12 10:00:00 System.InvalidOperationException: сломалось\n   at A.B()");
		Assert.Equal("Сбой: System.InvalidOperationException: сломалось", title);
		Assert.Contains("Metamorph 2.0.0 (Public)", body);
		Assert.Contains("### Сбой", body);
		Assert.Contains(@"%USERPROFILE%\x.log", body);
		Assert.DoesNotContain("bob", body);
	}

	[Fact]
	public void IssueUrlFitsLimitAndKeepsNewestLogLines()
	{
		string log = string.Join("\n", Enumerable.Range(0, 400).Select(i => "line " + i + " " + new string('x', 30)));
		(string title, string body) = BugReport.BuildCrashReport("2.0.0", "Public", "Windows 10", log, null);
		string url = BugReport.BuildIssueUrl(title, body);
		Assert.StartsWith("https://github.com/SeN1Npay/metamorph/issues/new?labels=bug&title=", url);
		Assert.True(url.Length <= BugReport.MaxUrlLength);
		Assert.Contains("line%20399", url);
		Assert.DoesNotContain("line%200%20", url);
	}

	[Fact]
	public void IssueUrlWithoutLogIsCutToLimit()
	{
		string url = BugReport.BuildIssueUrl("t", new string('я', 20000));
		Assert.True(url.Length <= BugReport.MaxUrlLength);
	}

	[Fact]
	public void CrashMarkerIsReadOnce()
	{
		string dir = Path.Combine(Path.GetTempPath(), "mm-crash-" + Guid.NewGuid().ToString("N"));
		try
		{
			BugReport.MarkCrash(dir, new InvalidOperationException("token=abc123 сломалось"));
			string? crash = BugReport.TakeCrash(dir);
			Assert.NotNull(crash);
			Assert.Contains("InvalidOperationException", crash);
			Assert.DoesNotContain("abc123", crash);
			Assert.Null(BugReport.TakeCrash(dir));
		}
		finally
		{
			if (Directory.Exists(dir))
			{
				Directory.Delete(dir, recursive: true);
			}
		}
	}
}
