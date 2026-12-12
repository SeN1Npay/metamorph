using System.Text.Json;
using Metamorph.Core.Models;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

public class LiveSettingsTests
{
	[Theory]
	[InlineData("auto", true, true)]
	[InlineData("auto", false, false)]
	[InlineData("on", false, true)]
	[InlineData("off", true, false)]
	[InlineData(null, true, true)]
	[InlineData("что-то", false, false)]
	[InlineData(" ON ", false, true)]
	public void PowerSaverRule(string? mode, bool onBattery, bool active)
	{
		Assert.Equal(active, PowerSaverPolicy.IsActive(mode, onBattery));
	}

	[Fact]
	public void DefaultsAreSafe()
	{
		LiveSettings s = new LiveSettings();
		Assert.Equal(PowerSaverPolicy.Auto, s.PowerSaver);
		// Тема из обложки, караоке и обои по мониторам выключены, пока их не включат.
		Assert.False(s.CoverTheme);
		Assert.False(s.CoverThemeBorders);
		Assert.False(s.IslandKaraoke);
		Assert.False(s.WallpaperPerMonitor);
		Assert.False(s.BarAllMonitors);
	}

	[Fact]
	public void OldSettingsWithoutLiveSectionGetDefaults()
	{
		AppSettings s = JsonSerializer.Deserialize<AppSettings>("""{"language":"ru"}""", ThemeJson.Options)!;
		Assert.NotNull(s.Live);
		Assert.Equal(PowerSaverPolicy.Auto, s.Live.PowerSaver);
	}
}
