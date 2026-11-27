using System;
using Metamorph.Core.Reminders;
using Xunit;

namespace Metamorph.Tests;

public class ReminderTests
{
	// Воскресенье, 15 ноября 2026, 20:00.
	private static readonly DateTime Now = new DateTime(2026, 11, 15, 20, 0, 0);

	[Theory]
	[InlineData("через 10 мин позвонить маме", 2026, 11, 15, 20, 10, "Позвонить маме")]
	[InlineData("Через 5 минут чай", 2026, 11, 15, 20, 5, "Чай")]
	[InlineData("через час", 2026, 11, 15, 21, 0, "")]
	[InlineData("через полчаса проверить духовку", 2026, 11, 15, 20, 30, "Проверить духовку")]
	[InlineData("через 1,5 часа созвон", 2026, 11, 15, 21, 30, "Созвон")]
	[InlineData("через 2 дня оплатить", 2026, 11, 17, 20, 0, "Оплатить")]
	[InlineData("10м чай", 2026, 11, 15, 20, 10, "Чай")]
	[InlineData("2ч размяться", 2026, 11, 15, 22, 0, "Размяться")]
	[InlineData("в 21 кино", 2026, 11, 15, 21, 0, "Кино")]
	[InlineData("в 18:30 тренировка", 2026, 11, 16, 18, 30, "Тренировка")]
	[InlineData("23:15", 2026, 11, 15, 23, 15, "")]
	[InlineData("завтра в 9 позвонить врачу", 2026, 11, 16, 9, 0, "Позвонить врачу")]
	[InlineData("послезавтра в 7.45 поезд", 2026, 11, 17, 7, 45, "Поезд")]
	[InlineData("завтра купить хлеб", 2026, 11, 16, 9, 0, "Купить хлеб")]
	public void ParsesHumanInput(string input, int y, int mo, int d, int h, int mi, string text)
	{
		Assert.True(ReminderLogic.TryParse(input, Now, out DateTime due, out string parsed));
		Assert.Equal(new DateTime(y, mo, d, h, mi, 0), due);
		Assert.Equal(text, parsed);
	}

	[Theory]
	[InlineData("")]
	[InlineData("купить хлеб")]
	[InlineData("10 отжиманий")]
	[InlineData("в 25:00 что-то")]
	[InlineData("сегодня в 10 уже прошло")]
	public void RejectsWhatIsNotATime(string input)
	{
		Assert.False(ReminderLogic.TryParse(input, Now, out _, out _));
	}

	[Fact]
	public void WeekdaysSkipWeekend()
	{
		DateTime friday = new DateTime(2026, 11, 13, 9, 0, 0);
		Assert.Equal(new DateTime(2026, 11, 16, 9, 0, 0), ReminderLogic.NextAfter(ReminderRepeat.Weekdays, friday, friday.AddHours(1)));
		Assert.Equal(new DateTime(2026, 11, 16, 9, 0, 0), ReminderLogic.NextAfter(ReminderRepeat.Daily, friday, Now));
		Assert.Equal(new DateTime(2026, 11, 20, 9, 0, 0), ReminderLogic.NextAfter(ReminderRepeat.Weekly, friday, Now));
		Assert.Null(ReminderLogic.NextAfter(ReminderRepeat.None, friday, Now));
	}

	[Fact]
	public void DescribesTime()
	{
		Assert.Equal("через 5 мин", ReminderLogic.Describe(Now.AddMinutes(5), Now));
		Assert.Equal("сегодня в 22:30", ReminderLogic.Describe(Now.AddMinutes(150), Now));
		Assert.Equal("завтра в 09:00", ReminderLogic.Describe(new DateTime(2026, 11, 16, 9, 0, 0), Now));
		Assert.Equal("сейчас", ReminderLogic.Describe(Now, Now));
	}
}
