using System;
using System.IO;
using System.Runtime.InteropServices;
using Metamorph.Core.Services;

namespace Metamorph.App.Cleaner;

// Перемещение файла в корзину (SHFileOperation с FOF_ALLOWUNDO): файл можно вернуть из корзины.
// Если файл не помещается в корзину, Windows сама спросит, удалить ли его насовсем.
internal static class RecycleBinNative
{
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct SHFILEOPSTRUCT
	{
		public IntPtr hwnd;

		public uint wFunc;

		public string pFrom;

		public string? pTo;

		public ushort fFlags;

		[MarshalAs(UnmanagedType.Bool)]
		public bool fAnyOperationsAborted;

		public IntPtr hNameMappings;

		public string? lpszProgressTitle;
	}

	private const uint FO_DELETE = 3u;

	private const ushort FOF_SILENT = 0x0004;

	private const ushort FOF_NOCONFIRMATION = 0x0010;

	private const ushort FOF_ALLOWUNDO = 0x0040;

	private const ushort FOF_NOERRORUI = 0x0400;

	private const ushort FOF_WANTNUKEWARNING = 0x4000;

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);

	public static bool SendToRecycleBin(string path)
	{
		try
		{
			string full = Path.GetFullPath(path);
			if (!File.Exists(full))
			{
				return false;
			}
			SHFILEOPSTRUCT op = new SHFILEOPSTRUCT
			{
				wFunc = FO_DELETE,
				pFrom = full + "\0\0",
				fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI | FOF_WANTNUKEWARNING)
			};
			int rc = SHFileOperation(ref op);
			return rc == 0 && !op.fAnyOperationsAborted && !File.Exists(full);
		}
		catch (Exception ex)
		{
			Log.Warn("MetaCleaner: корзина — " + ex.Message);
			return false;
		}
	}
}
