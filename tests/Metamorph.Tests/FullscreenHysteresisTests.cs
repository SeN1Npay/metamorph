using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

public class FullscreenHysteresisTests
{
	[Fact]
	public void EntersOnlyAfterDelay()
	{
		FullscreenHysteresis h = new FullscreenHysteresis();
		Assert.Null(h.Update(true, 10.0));
		Assert.Null(h.Update(true, 10.5));
		Assert.Equal(true, h.Update(true, 10.7));
		Assert.True(h.State);
	}

	[Fact]
	public void ShortBlipsAreIgnored()
	{
		FullscreenHysteresis h = new FullscreenHysteresis();
		for (double t = 0.0; t < 30.0; t += 1.0)
		{
			// окно на весь экран мелькает на один замер из двух
			Assert.Null(h.Update(t % 2.0 == 0.0, t));
		}
		Assert.False(h.State);
	}

	[Fact]
	public void ExitNeedsLongerDelayAndDwell()
	{
		FullscreenHysteresis h = new FullscreenHysteresis(initial: true);
		Assert.Null(h.Update(false, 100.0));
		Assert.Null(h.Update(false, 101.0));
		Assert.Equal(false, h.Update(false, 101.6));
		Assert.Null(h.Update(true, 102.0));
		Assert.Null(h.Update(true, 103.0));
		Assert.Equal(true, h.Update(true, 103.7));
	}

	[Fact]
	public void ReturningToStateCancelsCandidate()
	{
		FullscreenHysteresis h = new FullscreenHysteresis();
		Assert.Null(h.Update(true, 0.0));
		Assert.Null(h.Update(false, 0.3));
		Assert.Null(h.Update(true, 0.5));
		Assert.Null(h.Update(true, 1.0));
		Assert.Equal(true, h.Update(true, 1.2));
	}
}
