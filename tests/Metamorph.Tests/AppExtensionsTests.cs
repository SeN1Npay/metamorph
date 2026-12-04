using System;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

public class AppExtensionsTests
{
	[Fact]
	public void UnknownCommandIsNotHandled()
	{
		Assert.False(AppExtensions.TryRunCommand("no-such-command-" + Guid.NewGuid().ToString("N")));
		Assert.False(AppExtensions.TryRunCommand(""));
		Assert.False(AppExtensions.TryRunCommand(null));
	}

	[Fact]
	public void OrdinaryArgumentsDoNotTakeOverStartup()
	{
		Assert.False(AppExtensions.HandleStartup(Array.Empty<string>()));
		Assert.False(AppExtensions.HandleStartup(new string[] { "--safe", "--no-such-arg-" + Guid.NewGuid().ToString("N") }));
	}

	[Fact]
	public void RegisteredCommandRunsOnceAndCanBeRemoved()
	{
		string command = "test-" + Guid.NewGuid().ToString("N");
		int runs = 0;
		ExtensionAction action = new ExtensionAction("Тест", delegate
		{
			runs++;
		}, command);
		AppExtensions.AddAction(action);
		try
		{
			Assert.Contains(action, AppExtensions.Actions);
			Assert.True(AppExtensions.TryRunCommand(command));
			Assert.Equal(1, runs);
		}
		finally
		{
			AppExtensions.RemoveAction(action);
		}
		Assert.False(AppExtensions.TryRunCommand(command));
		Assert.Equal(1, runs);
	}

	[Fact]
	public void NullRegistrationsAreRejected()
	{
		Assert.Throws<ArgumentNullException>(() => AppExtensions.AddAction(null!));
		Assert.Throws<ArgumentNullException>(() => AppExtensions.AddShortcut(null!));
		Assert.Throws<ArgumentNullException>(() => AppExtensions.AddStartupHandler(null!));
	}

	[Fact]
	public void ShortcutPathStaysInStartMenuFolder()
	{
		string path = Installer.ExtensionShortcutPath(new ExtensionShortcut("..\\..\\evil.lnk", "", ""));
		Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.Programs), System.IO.Path.GetDirectoryName(path));
		Assert.Equal("evil.lnk", System.IO.Path.GetFileName(path));
	}
}
