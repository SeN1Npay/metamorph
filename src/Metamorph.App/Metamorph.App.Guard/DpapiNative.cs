using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Metamorph.App.Guard;

// DPAPI текущего пользователя (CryptProtectData): ключи карантина нельзя прочитать под другой учётной записью.
internal static class DpapiNative
{
	[StructLayout(LayoutKind.Sequential)]
	private struct DATA_BLOB
	{
		public int cbData;
		public IntPtr pbData;
	}

	[DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
	private static extern bool CryptProtectData(ref DATA_BLOB dataIn, string? description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out DATA_BLOB dataOut);

	[DllImport("crypt32.dll", SetLastError = true)]
	private static extern bool CryptUnprotectData(ref DATA_BLOB dataIn, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out DATA_BLOB dataOut);

	[DllImport("kernel32.dll")]
	private static extern IntPtr LocalFree(IntPtr mem);

	private const int UiForbidden = 0x1;

	public static byte[] Protect(byte[] data)
	{
		return Run(data, protect: true);
	}

	public static byte[] Unprotect(byte[] data)
	{
		return Run(data, protect: false);
	}

	private static byte[] Run(byte[] data, bool protect)
	{
		DATA_BLOB input = new DATA_BLOB { cbData = data.Length, pbData = Marshal.AllocHGlobal(Math.Max(1, data.Length)) };
		try
		{
			Marshal.Copy(data, 0, input.pbData, data.Length);
			bool ok = protect ? CryptProtectData(ref input, "Metamorph", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, UiForbidden, out DATA_BLOB output) : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, UiForbidden, out output);
			if (!ok)
			{
				throw new Win32Exception(Marshal.GetLastWin32Error());
			}
			try
			{
				byte[] result = new byte[output.cbData];
				Marshal.Copy(output.pbData, result, 0, output.cbData);
				return result;
			}
			finally
			{
				LocalFree(output.pbData);
			}
		}
		finally
		{
			Marshal.FreeHGlobal(input.pbData);
		}
	}
}
