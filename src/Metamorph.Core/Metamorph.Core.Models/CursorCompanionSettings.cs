namespace Metamorph.Core.Models;

// Лёгкий декоративный эффект у системного курсора: короткий след искр в акцентном цвете темы.
// Это не замена курсора Windows и не отдельные файлы .cur — просто прозрачный оверлей поверх рабочего стола.
public sealed class CursorCompanionSettings
{
	public bool Enabled { get; set; }

	// В версии 1 реализован только "sparkle" — поле просто готовит формат JSON на будущее.
	public string Style { get; set; } = "sparkle";
}
