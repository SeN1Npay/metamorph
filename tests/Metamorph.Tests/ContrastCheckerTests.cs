using Metamorph.Core.Colors;
using Xunit;

namespace Metamorph.Tests;

public class ContrastCheckerTests
{
	[Fact]
	public void BlackAndWhite_RatioIsAroundMax()
	{
		double ratio = ContrastChecker.ContrastRatio(new Rgba(0, 0, 0), new Rgba(255, 255, 255));
		Assert.InRange(ratio, 20.5, 21.0);
	}

	[Fact]
	public void SameColour_RatioIsOne()
	{
		Rgba c = new Rgba(120, 80, 200);
		double ratio = ContrastChecker.ContrastRatio(c, c);
		Assert.InRange(ratio, 0.99, 1.01);
	}

	[Fact]
	public void KnownAaPassingPair_Passes()
	{
		// Тёмно-синий текст на белом фоне — классическая проходящая AA-пара.
		double ratio = ContrastChecker.ContrastRatio(new Rgba(0, 0, 139), new Rgba(255, 255, 255));
		Assert.True(ContrastChecker.MeetsAA(ratio));
	}

	[Fact]
	public void KnownNearIdenticalPair_Fails()
	{
		double ratio = ContrastChecker.ContrastRatio(new Rgba(200, 200, 200), new Rgba(210, 210, 210));
		Assert.False(ContrastChecker.MeetsAA(ratio));
	}

	[Fact]
	public void RelativeLuminance_WhiteIsOne_BlackIsZero()
	{
		Assert.InRange(ContrastChecker.RelativeLuminance(new Rgba(255, 255, 255)), 0.99, 1.0);
		Assert.InRange(ContrastChecker.RelativeLuminance(new Rgba(0, 0, 0)), 0.0, 0.01);
	}

	[Fact]
	public void MeetsAA_BoundaryAtFourPointFive()
	{
		Assert.True(ContrastChecker.MeetsAA(4.5));
		Assert.False(ContrastChecker.MeetsAA(4.49));
	}
}
