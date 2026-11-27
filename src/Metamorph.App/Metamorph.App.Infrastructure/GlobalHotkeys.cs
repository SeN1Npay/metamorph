using System;
using System.Collections.Generic;
using System.Windows.Interop;
using Metamorph.Core.Native;
using Metamorph.Core.Services;

namespace Metamorph.App.Infrastructure;

// Глобальные сочетания (работают из любой программы) через невидимое окно-сообщение.
internal sealed class GlobalHotkeys : IDisposable
{
	private readonly HwndSource _source;

	private readonly Dictionary<int, Action> _actions = new Dictionary<int, Action>();

	private int _next = 0xB100;

	public GlobalHotkeys()
	{
		_source = new HwndSource(new HwndSourceParameters("MetamorphPlusHotkeys")
		{
			Width = 0,
			Height = 0,
			WindowStyle = 0,
			ParentWindow = new IntPtr(-3)
		});
		_source.AddHook(WndProc);
	}

	public List<string> Failed { get; } = new List<string>();

	public void Register(uint modifiers, uint key, string name, Action action)
	{
		int id = _next++;
		if (Win32.RegisterHotKey(_source.Handle, id, modifiers | Win32.MOD_NOREPEAT, key))
		{
			_actions[id] = action;
			return;
		}
		Failed.Add(name);
		Log.Warn("Горячая клавиша занята другой программой: " + name);
	}

	private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
	{
		if (msg == Win32.WM_HOTKEY && _actions.TryGetValue(wParam.ToInt32(), out Action? action))
		{
			handled = true;
			try
			{
				action();
			}
			catch (Exception ex)
			{
				Log.Error("Горячая клавиша", ex);
			}
		}
		return IntPtr.Zero;
	}

	public void Dispose()
	{
		foreach (int id in _actions.Keys)
		{
			Win32.UnregisterHotKey(_source.Handle, id);
		}
		_actions.Clear();
		_source.RemoveHook(WndProc);
		_source.Dispose();
	}
}
