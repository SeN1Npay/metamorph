using System;
using System.Linq;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

public class UpdateServiceTests
{
	private const string Hash = "f85f07e35734ff180807bc8f69ad625c60ab506bdb2da918e39e93db7dc25c48";

	private static ReleaseInfo Release(params string[] names)
	{
		string assets = string.Join(",", names.Select((string n) => "{\"name\":\"" + n + "\",\"browser_download_url\":\"https://example.com/" + n + "\",\"size\":10}"));
		ReleaseInfo? release = UpdateService.ParseRelease("{\"tag_name\":\"v1.6.3\",\"html_url\":\"https://github.com/SeN1Npay/metamorph/releases/tag/v1.6.3\",\"body\":\"notes\",\"assets\":[" + assets + "]}");
		Assert.NotNull(release);
		return release!;
	}

	[Fact]
	public void EmptyRepositoryFallsBackToProject()
	{
		Assert.Equal("SeN1Npay/metamorph", UpdateService.EffectiveRepository(""));
		Assert.Equal("SeN1Npay/metamorph", UpdateService.EffectiveRepository(null));
		Assert.Equal("SeN1Npay/metamorph", UpdateService.EffectiveRepository("not a repo"));
		Assert.Equal("me/fork", UpdateService.EffectiveRepository("  me/fork "));
	}

	[Fact]
	public void ParsesReleaseAndVersion()
	{
		ReleaseInfo release = Release("Metamorph-Setup-1.6.3.exe");
		Assert.Equal("v1.6.3", release.Tag);
		Assert.Equal(new Version(1, 6, 3), release.Version);
		Assert.True(UpdateService.IsNewer(release.Version, new Version(1, 6, 1)));
		Assert.False(UpdateService.IsNewer(release.Version, new Version(1, 6, 3)));
	}

	[Fact]
	public void PicksZipForInPlaceUpdate()
	{
		ReleaseInfo release = Release("Metamorph-Setup-1.6.3.exe", "Metamorph-Setup-1.6.3.exe.sha256", "Metamorph-1.6.3-standalone-win-x64.zip", "SHA256SUMS.txt");
		Assert.Equal("Metamorph-1.6.3-standalone-win-x64.zip", UpdateService.PickAsset(release, standalone: true)?.Name);
		Assert.Equal("Metamorph-1.6.3-standalone-win-x64.zip", UpdateService.PickAsset(release, standalone: false)?.Name);
	}

	[Fact]
	public void PicksPublicInstallerWhenNoZip()
	{
		ReleaseInfo release = Release("Metamorph-Setup-1.6.3-Full.exe", "Metamorph-Setup-1.6.3.exe", "Metamorph-Setup-1.6.3.exe.sha256");
		Assert.Null(UpdateService.PickAsset(release, standalone: true));
		Assert.Equal("Metamorph-Setup-1.6.3.exe", UpdateService.PickInstaller(release)?.Name);
	}

	[Fact]
	public void InstalledCopyUpdatesViaInstallerPortableViaZip()
	{
		ReleaseInfo release = Release("Metamorph-Setup-1.6.4.exe", "Metamorph-1.6.4-standalone-win-x64.zip", "SHA256SUMS.txt");
		var installed = UpdateService.ChooseUpdate(release, standalone: true, runningFromInstallDir: true);
		Assert.Equal("Metamorph-Setup-1.6.4.exe", installed.Asset?.Name);
		Assert.True(installed.ViaInstaller);
		var portable = UpdateService.ChooseUpdate(release, standalone: true, runningFromInstallDir: false);
		Assert.Equal("Metamorph-1.6.4-standalone-win-x64.zip", portable.Asset?.Name);
		Assert.False(portable.ViaInstaller);
		var onlyZip = UpdateService.ChooseUpdate(Release("Metamorph-1.6.4-standalone-win-x64.zip"), standalone: true, runningFromInstallDir: true);
		Assert.False(onlyZip.ViaInstaller);
		var onlyExe = UpdateService.ChooseUpdate(Release("Metamorph-Setup-1.6.4.exe"), standalone: true, runningFromInstallDir: false);
		Assert.True(onlyExe.ViaInstaller);
		Assert.Null(UpdateService.ChooseUpdate(Release("notes.txt"), standalone: true, runningFromInstallDir: false).Asset);
	}

	[Fact]
	public void ChecksumSourcesPreferSumsThenSidecar()
	{
		ReleaseInfo release = Release("Metamorph-Setup-1.6.3.exe", "Metamorph-Setup-1.6.3.exe.sha256", "SHA256SUMS.txt");
		ReleaseAsset exe = release.Assets.First((ReleaseAsset a) => a.Name.EndsWith(".exe"));
		Assert.Equal(new[] { "SHA256SUMS.txt", "Metamorph-Setup-1.6.3.exe.sha256" }, UpdateService.ChecksumSources(release, exe).Select((ReleaseAsset a) => a.Name).ToArray());
		ReleaseInfo onlySidecar = Release("Metamorph-Setup-1.6.2.exe", "Metamorph-Setup-1.6.2.exe.sha256");
		Assert.Equal("Metamorph-Setup-1.6.2.exe.sha256", UpdateService.ChecksumSources(onlySidecar, onlySidecar.Assets[0]).Single().Name);
	}

	[Fact]
	public void ReadsHashFromSumsAndSidecarFormats()
	{
		Assert.Equal(Hash, UpdateService.FindHashIn(Hash.ToUpperInvariant() + "  Metamorph-Setup-1.6.2.exe\r\n", "Metamorph-Setup-1.6.2.exe"));
		Assert.Equal(Hash, UpdateService.FindHashIn("aaaa  other.zip\n" + Hash + " *Metamorph-1.6.3-standalone-win-x64.zip\n", "Metamorph-1.6.3-standalone-win-x64.zip"));
		Assert.Equal(Hash, UpdateService.FindHashIn(Hash + "\n", "anything.exe"));
		Assert.Null(UpdateService.FindHashIn(Hash + "  other.exe", "Metamorph-Setup-1.6.2.exe"));
	}
}
