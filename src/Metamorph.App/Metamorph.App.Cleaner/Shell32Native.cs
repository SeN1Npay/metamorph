using System;
using System.Runtime.InteropServices;

namespace Metamorph.App.Cleaner;

// P/Invoke обёртка над shell32.dll для работы с корзиной: узнать её размер и очистить.
// Не требует прав администратора — обычная операция текущего пользователя.
internal static class Shell32Native
{
	private const uint SHERB_NOCONFIRMATION = 0x00000001;
	private const uint SHERB_NOPROGRESSUI = 0x00000002;
	private const uint SHERB_NOSOUND = 0x00000004;

	[StructLayout(LayoutKind.Sequential)]
	private struct SHQUERYRBINFO
	{
		public int cbSize;
		public long i64Size;
		public long i64NumItems;
	}

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern int SHQueryRecycleBinW(string? pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern int SHEmptyRecycleBinW(IntPtr hwnd, string? pszRootPath, uint dwFlags);

	// null в pszRootPath — учитывает корзины на всех дисках, а не только системном.
	public static long QueryRecycleBinSizeBytes()
	{
		SHQUERYRBINFO info = default;
		info.cbSize = Marshal.SizeOf<SHQUERYRBINFO>();
		int hr = SHQueryRecycleBinW(null, ref info);
		return hr == 0 ? info.i64Size : 0L;
	}

	// Пользователь уже подтвердил очистку в окне MetaCleaner — здесь без повторного
	// системного диалога/звука, но с подтверждением, полученным заранее в UI.
	public static void EmptyRecycleBin()
	{
		SHEmptyRecycleBinW(IntPtr.Zero, null, SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND);
	}
}
