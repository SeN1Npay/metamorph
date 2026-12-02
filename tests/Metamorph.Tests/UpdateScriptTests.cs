using System;
using System.Text;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

public class UpdateScriptTests
{
	private const string Cyr = @"C:\Users\Сергей\AppData\Local\Programs\Metamorph";

	[Fact]
	public void PsQuote_DoublesApostrophe()
	{
		Assert.Equal("'C:\\O''Brien\\x'", UpdateService.PsQuote(@"C:\O'Brien\x"));
	}

	[Fact]
	public void InstallerScript_KeepsCyrillicPath_AndWaitsForProcess()
	{
		string script = UpdateService.InstallerScript(@"C:\Users\Сергей\AppData\Roaming\Metamorph\updates\Metamorph-Setup-1.6.5.exe", Cyr, 4242);
		Assert.Contains("Wait-Process -Id 4242", script);
		Assert.Contains("'C:\\Users\\Сергей\\AppData\\Roaming\\Metamorph\\updates\\Metamorph-Setup-1.6.5.exe'", script);
		Assert.Contains("/SILENT", script);
		Assert.Contains(Cyr + "\\Metamorph.exe", script);
	}

	[Fact]
	public void ReplaceScript_UsesRobocopyWithQuotedPaths()
	{
		string script = UpdateService.ReplaceScript(@"C:\Users\Сергей\AppData\Roaming\Metamorph\updates\1.6.5\", Cyr + "\\", 7);
		Assert.Contains("robocopy 'C:\\Users\\Сергей\\AppData\\Roaming\\Metamorph\\updates\\1.6.5' '" + Cyr + "'", script);
		Assert.Contains("Wait-Process -Id 7", script);
	}

	[Fact]
	public void EncodeCommand_RoundTripsUnicode()
	{
		string script = UpdateService.InstallerScript(@"C:\Users\Сергей\x.exe", Cyr, 1);
		Assert.Equal(script, Encoding.Unicode.GetString(Convert.FromBase64String(UpdateService.EncodeCommand(script))));
	}
}