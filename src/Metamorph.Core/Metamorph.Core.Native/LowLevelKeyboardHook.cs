using System;
using System.Runtime.InteropServices;

namespace Metamorph.Core.Native;

// Низкоуровневый перехват клавиатуры ТОЛЬКО для наблюдения (никогда не глушит и не подменяет нажатия —
// всегда вызывает CallNextHookEx). Используется для секретных последовательностей (Konami-код и т.п.).
public sealed class LowLevelKeyboardHook : IDisposable
{
	private const int WH_KEYBOARD_LL = 13;

	private const int WM_KEYDOWN = 0x0100;

	private const int WM_SYSKEYDOWN = 0x0104;

	private delegate nint HookProc(int nCode, nint wParam, nint lParam);

	[StructLayout(LayoutKind.Sequential)]
	private struct KBDLLHOOKSTRUCT
	{
		public uint vkCode;
		public uint scanCode;
		public uint flags;
		public uint time;
		public nint dwExtraInfo;
	}

	[DllImport("user32.dll", SetLastError = true)]
	private static extern nint SetWindowsHookEx(int idHook, HookProc lpfn, nint hMod, uint dwThreadId);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool UnhookWindowsHookEx(nint hhk);

	[DllImport("user32.dll")]
	private static extern nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

	[DllImport("kernel32.dll")]
	private static extern nint GetModuleHandle(string? lpModuleName);

	private readonly HookProc _proc;

	private nint _hook;

	// Вызывается на каждое нажатие клавиши (виртуальный код) — только уведомление, поток не блокируется.
	public event Action<int>? KeyDown;

	public LowLevelKeyboardHook()
	{
		_proc = Callback;
		_hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0u);
	}

	private nint Callback(int nCode, nint wParam, nint lParam)
	{
		if (nCode >= 0 && (wParam == WM_KEYDOWN || wParam == WM_SYSKEYDOWN))
		{
			try
			{
				KBDLLHOOKSTRUCT data = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
				KeyDown?.Invoke((int)data.vkCode);
			}
			catch
			{
				// Наблюдатель никогда не должен ломать обработку клавиатуры у других программ.
			}
		}
		// Всегда передаём дальше — это только наблюдение, а не перехват.
		return CallNextHookEx(_hook, nCode, wParam, lParam);
	}

	public void Dispose()
	{
		if (_hook != IntPtr.Zero)
		{
			UnhookWindowsHookEx(_hook);
			_hook = IntPtr.Zero;
		}
	}
}
