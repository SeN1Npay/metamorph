using System;
using Metamorph.Core.Reminders;
using Xunit;

namespace Metamorph.Tests;

public class ProductivityTests
{
	private static readonly DateTime Now = new DateTime(2026, 11, 15, 20, 0, 0);

	[Theory]
	[InlineData("купить хлеб через час", 21, 0, "Купить хлеб")]
	[InlineData("купить хлеб в магазине через 30 минут", 20, 30, "Купить хлеб в магазине")]
	[InlineData("позвонить маме в 21:15", 21, 15, "Позвонить маме")]
	[InlineData("через 10 мин чай", 20, 10, "Чай")]
	public void ParsesTimeAnywhere(string input, int h, int m, string text)
	{
		Assert.True(ReminderLogic.TryParseFree(input, Now, out DateTime due, out string parsed));
		Assert.Equal(new DateTime(2026, 11, 15, h, m, 0), due);
		Assert.Equal(text, parsed);
	}

	[Fact]
	public void ParsesTomorrowAtTheEnd()
	{
		Assert.True(ReminderLogic.TryParseFree("сдать отчёт завтра в 10", Now, out DateTime due, out string text));
		Assert.Equal(new DateTime(2026, 11, 16, 10, 0, 0), due);
		Assert.Equal("Сдать отчёт", text);
	}

	[Fact]
	public void RejectsTextWithoutTime()
	{
		Assert.False(ReminderLogic.TryParseFree("купить хлеб в магазине", Now, out _, out _));
	}

	[Fact]
	public void EveryFourthBreakIsLong()
	{
		Assert.Equal(TimeSpan.FromMinutes(5), FocusPlan.BreakAfter(1, 5));
		Assert.Equal(TimeSpan.FromMinutes(15), FocusPlan.BreakAfter(4, 5));
		Assert.Equal("24:59", FocusPlan.Clock(TimeSpan.FromSeconds(24 * 60 + 59)));
	}
}
