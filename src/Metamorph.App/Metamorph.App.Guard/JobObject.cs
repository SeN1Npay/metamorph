using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Metamorph.Core.Services;

namespace Metamorph.App.Guard;

// Job Object для yara64: лимит памяти на процесс, низкий приоритет, процесс умирает вместе с Metamorph
// (KILL_ON_JOB_CLOSE) — даже если Metamorph упадёт, «висящего» сканера не останется.
internal sealed class JobObject : IDisposable
{
	private const int ExtendedLimitInformation = 9;
	private const uint LimitProcessMemory = 0x100;
	private const uint LimitPriorityClass = 0x20;
	private const uint LimitDieOnUnhandledException = 0x400;
	private const uint LimitKillOnJobClose = 0x2000;
	private const uint BelowNormalPriorityClass = 0x4000;

	[StructLayout(LayoutKind.Sequential)]
	private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
	{
		public long PerProcessUserTimeLimit;
		public long PerJobUserTimeLimit;
		public uint LimitFlags;
		public UIntPtr MinimumWorkingSetSize;
		public UIntPtr MaximumWorkingSetSize;
		public uint ActiveProcessLimit;
		public UIntPtr Affinity;
		public uint PriorityClass;
		public uint SchedulingClass;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct IO_COUNTERS
	{
		public ulong ReadOperationCount;
		public ulong WriteOperationCount;
		public ulong OtherOperationCount;
		public ulong ReadTransferCount;
		public ulong WriteTransferCount;
		public ulong OtherTransferCount;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
	{
		public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
		public IO_COUNTERS IoInfo;
		public UIntPtr ProcessMemoryLimit;
		public UIntPtr JobMemoryLimit;
		public UIntPtr PeakProcessMemoryUsed;
		public UIntPtr PeakJobMemoryUsed;
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern IntPtr CreateJobObject(IntPtr attributes, string? name);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref JOBOBJECT_EXTENDED_LIMIT_INFORMATION info, uint length);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool CloseHandle(IntPtr handle);

	private IntPtr _handle;

	public bool Active => _handle != IntPtr.Zero;

	public JobObject(ulong processMemoryLimitBytes)
	{
		_handle = CreateJobObject(IntPtr.Zero, null);
		if (_handle == IntPtr.Zero)
		{
			Log.Warn("Защита: Job Object не создан — " + new Win32Exception(Marshal.GetLastWin32Error()).Message);
			return;
		}
		JOBOBJECT_EXTENDED_LIMIT_INFORMATION info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
		info.BasicLimitInformation.LimitFlags = LimitProcessMemory | LimitPriorityClass | LimitDieOnUnhandledException | LimitKillOnJobClose;
		info.BasicLimitInformation.PriorityClass = BelowNormalPriorityClass;
		info.ProcessMemoryLimit = new UIntPtr(processMemoryLimitBytes);
		if (!SetInformationJobObject(_handle, ExtendedLimitInformation, ref info, (uint)Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>()))
		{
			Log.Warn("Защита: лимиты Job Object не применены — " + new Win32Exception(Marshal.GetLastWin32Error()).Message);
			CloseHandle(_handle);
			_handle = IntPtr.Zero;
		}
	}

	public bool Assign(Process process)
	{
		if (_handle == IntPtr.Zero)
		{
			return false;
		}
		if (AssignProcessToJobObject(_handle, process.Handle))
		{
			return true;
		}
		Log.Warn("Защита: процесс не добавлен в Job Object — " + new Win32Exception(Marshal.GetLastWin32Error()).Message);
		return false;
	}

	public void Dispose()
	{
		if (_handle != IntPtr.Zero)
		{
			CloseHandle(_handle);
			_handle = IntPtr.Zero;
		}
	}
}
