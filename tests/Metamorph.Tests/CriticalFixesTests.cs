using System;
using System.IO;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

/// <summary>Проверки исправлений из ветки duke/critical: установка, удаление и резервная копия исходного вида.</summary>
public class CriticalFixesTests
{
	private static string NewTempDir()
	{
		string d = Path.Combine(Path.GetTempPath(), "mm-tests", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(d);
		return d;
	}

	[Fact]
	public void Uninstall_RefusesDriveRootAndRelativePaths()
	{
		Assert.False(Installer.IsSafeToRemove(@"C:\"));
		Assert.False(Installer.IsSafeToRemove(""));
		Assert.False(Installer.IsSafeToRemove(@"Metamorph"));
	}

	[Fact]
	public void Uninstall_RefusesUserFolders()
	{
		Assert.False(Installer.IsSafeToRemove(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
		Assert.False(Installer.IsSafeToRemove(Environment.GetFolderPath(Environment.SpecialFolder.Desktop)));
		Assert.False(Installer.IsSafeToRemove(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")));
	}

	[Fact]
	public void Uninstall_RemovesOnlyMetamorphFolders()
	{
		Assert.True(Installer.IsSafeToRemove(Installer.InstallDir));
		Assert.True(Installer.IsSafeToRemove(@"D:\Игры\Metamorph"));
		Assert.False(Installer.IsSafeToRemove(@"D:\Игры\Другое"));
	}

	[Fact]
	public void RemovalScript_UsesLiteralPathAndWaitsForProcess()
	{
		string script = Installer.RemovalScript(new[] { @"C:\Users\Сергей\AppData\Local\Programs\Metamorph", @"C:\100%\Metamorph" }, 4242);
		Assert.Contains("Wait-Process -Id 4242", script);
		Assert.Contains("-LiteralPath 'C:\\Users\\Сергей\\AppData\\Local\\Programs\\Metamorph'", script);
		Assert.Contains("-LiteralPath 'C:\\100%\\Metamorph'", script);
		Assert.DoesNotContain("rmdir", script);
	}

	[Fact]
	public void Install_RefusesSharedSourceFolders()
	{
		string target = Path.Combine(NewTempDir(), "Metamorph");
		Assert.Throws<InvalidOperationException>(() => Installer.EnsureSafeSource(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), target));
		Assert.Throws<InvalidOperationException>(() => Installer.EnsureSafeSource(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), target));
		Assert.Throws<InvalidOperationException>(() => Installer.EnsureSafeSource(@"C:\", target));
	}

	[Fact]
	public void Install_RefusesFolderWithoutMetamorphFiles()
	{
		string src = NewTempDir();
		File.WriteAllText(Path.Combine(src, "чужой.txt"), "x");
		Assert.Throws<InvalidOperationException>(() => Installer.EnsureSafeSource(src, Path.Combine(NewTempDir(), "Metamorph")));
	}

	[Fact]
	public void Install_AcceptsRealBuildFolder_ButNotTargetInsideIt()
	{
		string src = NewTempDir();
		File.WriteAllText(Path.Combine(src, "Metamorph.dll"), "");
		File.WriteAllText(Path.Combine(src, "Metamorph.deps.json"), "{}");
		Installer.EnsureSafeSource(src, Path.Combine(NewTempDir(), "Metamorph"));
		Assert.Throws<InvalidOperationException>(() => Installer.EnsureSafeSource(src, Path.Combine(src, "sub", "Metamorph")));
	}

	[Fact]
	public void CorruptedOriginalBackup_IsKeptAndNotOverwritten()
	{
		AppPaths paths = new AppPaths(NewTempDir(), NewTempDir());
		File.WriteAllText(paths.BackupFile, "{ испорчено");
		SettingsBackup backup = new SettingsBackup(paths);

		Assert.Null(backup.LoadOriginal());
		backup.EnsureExtra("wallpaper", () => "текущее");

		Assert.Equal("{ испорчено", File.ReadAllText(paths.BackupFile));
		Assert.True(File.Exists(paths.BackupFile + ".bad"));
	}
}