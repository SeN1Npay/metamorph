using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using Metamorph.Core.Security;

namespace Metamorph.App.Guard;

// Проверка цифровой подписи файла (WinVerifyTrust, без обращения к сети) и имя издателя из сертификата.
internal static class AuthenticodeNative
{
	private static readonly Guid GenericVerifyV2 = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct WINTRUST_FILE_INFO
	{
		public uint cbStruct;

		[MarshalAs(UnmanagedType.LPWStr)]
		public string pcwszFilePath;

		public IntPtr hFile;

		public IntPtr pgKnownSubject;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct WINTRUST_DATA
	{
		public uint cbStruct;
		public IntPtr pPolicyCallbackData;
		public IntPtr pSIPClientData;
		public uint dwUIChoice;
		public uint fdwRevocationChecks;
		public uint dwUnionChoice;
		public IntPtr pFile;
		public uint dwStateAction;
		public IntPtr hWVTStateData;
		public IntPtr pwszURLReference;
		public uint dwProvFlags;
		public uint dwUIContext;
		public IntPtr pSignatureSettings;
	}

	[DllImport("wintrust.dll", ExactSpelling = true)]
	private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid action, ref WINTRUST_DATA data);

	// Имя издателя, если подпись действительна; иначе null.
	public static string? TrustedSigner(string path)
	{
		(SignatureState state, string? signer) = Check(path);
		return state == SignatureState.Valid ? signer : null;
	}

	// Нет подписи / действительна / недействительна (испорчена, отозвана, недоверенный корень).
	public static (SignatureState State, string? Signer) Check(string path)
	{
		try
		{
			if (!File.Exists(path))
			{
				return (SignatureState.None, null);
			}
			WINTRUST_FILE_INFO info = new WINTRUST_FILE_INFO { cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(), pcwszFilePath = path };
			IntPtr pFile = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
			Marshal.StructureToPtr(info, pFile, fDeleteOld: false);
			int rc;
			try
			{
				WINTRUST_DATA data = new WINTRUST_DATA
				{
					cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(),
					dwUIChoice = 2u,
					fdwRevocationChecks = 0u,
					dwUnionChoice = 1u,
					pFile = pFile,
					dwStateAction = 0u,
					dwProvFlags = 0x1000u | 0x10u
				};
				Guid action = GenericVerifyV2;
				rc = WinVerifyTrust(IntPtr.Zero, ref action, ref data);
			}
			finally
			{
				Marshal.DestroyStructure<WINTRUST_FILE_INFO>(pFile);
				Marshal.FreeHGlobal(pFile);
			}
			if (rc == 0)
			{
				return (SignatureState.Valid, CommonName(X509Certificate.CreateFromSignedFile(path).Subject));
			}
			uint code = unchecked((uint)rc);
			if (code == 0x800B0100u || code == 0x800B0003u || code == 0x800B0001u || code == 0x800B0002u || code == 0x80092003u)
			{
				return (SignatureState.None, null);
			}
			return (SignatureState.Invalid, null);
		}
		catch (Exception)
		{
			return (SignatureState.None, null);
		}
	}

	internal static string CommonName(string subject)
	{
		int i = subject.IndexOf("CN=", StringComparison.Ordinal);
		if (i < 0)
		{
			return subject;
		}
		string rest = subject.Substring(i + 3);
		if (rest.StartsWith("\"", StringComparison.Ordinal))
		{
			int end = rest.IndexOf('"', 1);
			return end > 0 ? rest.Substring(1, end - 1) : rest.Trim('"');
		}
		int comma = rest.IndexOf(',');
		return (comma >= 0 ? rest.Substring(0, comma) : rest).Trim();
	}
}
