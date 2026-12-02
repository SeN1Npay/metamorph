using System;
using System.Linq;
using Metamorph.Core.Remote;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

public class BugReportAndBridgeTests
{
	[Fact]
	public void IssueUrlContainsVersionAndFitsLimit()
	{
		string url = BugReport.BuildIssueUrl("1.6.4", "Public", "Windows 10", "строка 1\nстрока 2");
		Assert.StartsWith("https://github.com/SeN1Npay/metamorph/issues/new?labels=bug", url);
		Assert.Contains(Uri.EscapeDataString("Metamorph 1.6.4 (Public)"), url);
		string huge = string.Join("\n", Enumerable.Range(0, 500).Select((int i) => "line " + i + " " + new string('x', 200)));
		string big = BugReport.BuildIssueUrl("1.6.4", "Public", "Windows 10", huge);
		Assert.True(big.Length <= BugReport.MaxUrlLength);
		Assert.Contains("line%20499", big);
	}

	[Fact]
	public void MasksUserProfile()
	{
		string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		Assert.Equal("%USERPROFILE%\\x.log", BugReport.Mask(profile + "\\x.log"));
	}

	[Fact]
	public void ReadsBearerToken()
	{
		HttpRequest withBearer = new HttpRequest { Headers = { ["Authorization"] = "Bearer abc123" } };
		Assert.Equal("abc123", BridgeRouter.BearerToken(withBearer));
		Assert.Null(BridgeRouter.BearerToken(new HttpRequest()));
		Assert.Null(BridgeRouter.BearerToken(new HttpRequest { Headers = { ["Authorization"] = "Basic abc" } }));
		Assert.Null(BridgeRouter.BearerToken(new HttpRequest { Headers = { ["Authorization"] = "Bearer   " } }));
	}

	[Fact]
	public void LogRotatesWhenLarge()
	{
		string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mm-logtest-" + Guid.NewGuid().ToString("N"));
		System.IO.Directory.CreateDirectory(dir);
		string path = System.IO.Path.Combine(dir, "a.log");
		System.IO.File.WriteAllText(path, new string('x', 2000));
		Assert.False(Log.RotateIfLarge(path, 5000));
		Assert.True(Log.RotateIfLarge(path, 1000));
		Assert.False(System.IO.File.Exists(path));
		Assert.True(System.IO.File.Exists(Log.OldPath(path)));
		System.IO.Directory.Delete(dir, recursive: true);
	}
}
