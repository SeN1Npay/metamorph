using Metamorph.Core.Assistant;
using Metamorph.Core.Launcher;
using Xunit;

namespace Metamorph.Tests;

public class SafetyDefaultsTests
{
	[Fact]
	public void Telegram_CommandsAreOffByDefault()
	{
		Assert.False(new TelegramSettings().AllowCommands);
	}

	[Fact]
	public void Calculator_DeepNesting_ReturnsFalseInsteadOfCrashing()
	{
		Assert.False(Calculator.TryEvaluate(new string('(', 5000) + "1" + new string(')', 5000), out _));
		Assert.False(Calculator.TryEvaluate(new string('-', 5000) + "1", out _));
		Assert.False(Calculator.TryEvaluate("2" + string.Concat(System.Linq.Enumerable.Repeat("^2", 3000)), out _));
	}

	[Fact]
	public void Calculator_NormalNestingStillWorks()
	{
		Assert.True(Calculator.TryEvaluate("((2+3)*(4-1))^2", out double v));
		Assert.Equal(225, v);
		Assert.True(Calculator.TryEvaluate("--5", out double w));
		Assert.Equal(5, w);
	}
}