using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

public class SecretSequenceMatcherTests
{
	private static readonly int[] Konami = { 0x26, 0x26, 0x28, 0x28, 0x25, 0x27, 0x25, 0x27, 0x42, 0x41 };

	[Fact]
	public void MatchesKonamiCode()
	{
		SecretSequenceMatcher m = new SecretSequenceMatcher();
		m.Register("konami", Konami);
		string? result = null;
		foreach (int vk in Konami)
		{
			result = m.Push(vk);
		}
		Assert.Equal("konami", result);
	}

	[Fact]
	public void WrongKeyResetsProgressWithoutMatching()
	{
		SecretSequenceMatcher m = new SecretSequenceMatcher();
		m.Register("konami", Konami);
		foreach (int vk in Konami.AsSpan(0, Konami.Length - 1).ToArray())
		{
			Assert.Null(m.Push(vk));
		}
		Assert.Null(m.Push(0x51)); // Q — не финальная клавиша последовательности.
	}

	[Fact]
	public void MatchingIsOrderSensitive()
	{
		SecretSequenceMatcher m = new SecretSequenceMatcher();
		m.Register("konami", Konami);
		int[] reversed = (int[])Konami.Clone();
		System.Array.Reverse(reversed);
		string? result = null;
		foreach (int vk in reversed)
		{
			result = m.Push(vk);
		}
		Assert.Null(result);
	}
}
