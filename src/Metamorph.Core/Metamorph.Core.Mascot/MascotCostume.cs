namespace Metamorph.Core.Mascot;

// Временные "костюмы" Меты, не связанные с обычной одеждой профиля (Outfit/OutfitShade) —
// добавочные декоративные элементы поверх обычного рендера, включаются на время действия.
public enum MascotCostume
{
	None,
	Cleaner
}

// Простой статический флаг: кто угодно (MetaCleaner, в будущем — другие фичи) включает костюм
// на время своей операции, MascotWindow читает его каждый кадр и передаёт в MascotRig.Render.
// Не персистится — всегда сбрасывается в None при перезапуске приложения.
public static class MascotCostumeService
{
	public static MascotCostume Current { get; set; } = MascotCostume.None;
}
