using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Interop;
using System.Windows.Threading;
using Metamorph.Core.Input;
using Metamorph.Core.Localization;
using Metamorph.Core.Native;
using Metamorph.Core.Services;

namespace Metamorph.App.Infrastructure;

// Единый реестр глобальных сочетаний Metamorph (основные действия + Metamorph Плюс).
// - два действия с одинаковым сочетанием больше не «воюют» молча: второе получает ошибку «уже назначено на …»;
// - если сочетание занято (часто — предыдущим экземпляром Metamorph, который ещё не успел выйти при перезапуске),
//   пробуем ещё несколько раз с паузой и только потом считаем его занятым другой программой;
// - предупреждение в журнал пишется только когда список проблем изменился (раньше — при каждом применении темы).
public sealed class HotkeyManager : IDisposable
{
	private const int MaxRetries = 3;

	private readonly HwndSource _source;

	private readonly Dictionary<int, string> _actions = new Dictionary<int, string>();

	private readonly Action<string> _handler;

	private readonly DispatcherTimer _retry;

	private List<(string Action, HotkeyGesture Gesture)> _pending = new List<(string, HotkeyGesture)>();

	private int _attempt;

	private int _nextId = 1;

	private string _lastLogged = "";

	public List<string> Failures { get; } = new List<string>();

	public HotkeyManager(Action<string> handler)
	{
		_handler = handler;
		_source = new HwndSource(new HwndSourceParameters("Metamorph.Hotkeys")
		{
			WindowStyle = 0,
			ParentWindow = new IntPtr(-3)
		});
		_source.AddHook(WndProc);
		_retry = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(1.5)
		};
		_retry.Tick += delegate
		{
			RetryPending();
		};
	}

	public void Apply(IReadOnlyDictionary<string, string> map)
	{
		_retry.Stop();
		UnregisterAll();
		Failures.Clear();
		_pending = new List<(string, HotkeyGesture)>();
		_attempt = 0;
		Dictionary<HotkeyGesture, string> used = new Dictionary<HotkeyGesture, string>();
		foreach (var (action, text) in map)
		{
			if (string.IsNullOrWhiteSpace(text))
			{
				continue;
			}
			if (!HotkeyGesture.TryParse(text, out HotkeyGesture gesture))
			{
				Failures.Add(Loc.F("{0}: не понял сочетание «{1}»", action, text));
				continue;
			}
			if (used.TryGetValue(gesture, out string other))
			{
				Failures.Add(Loc.F("{0}: «{1}» уже назначено на {2}", action, gesture, other));
				continue;
			}
			used[gesture] = action;
			if (!TryRegister(action, gesture))
			{
				_pending.Add((action, gesture));
			}
		}
		FinishOrScheduleRetry();
	}

	private bool TryRegister(string action, HotkeyGesture gesture)
	{
		int id = _nextId++;
		if (Win32.RegisterHotKey(_source.Handle, id, gesture.Modifiers | 0x4000u, gesture.Key))
		{
			_actions[id] = action;
			return true;
		}
		return false;
	}

	private void RetryPending()
	{
		_retry.Stop();
		_attempt++;
		_pending = _pending.Where(p => !TryRegister(p.Action, p.Gesture)).ToList();
		FinishOrScheduleRetry();
	}

	private void FinishOrScheduleRetry()
	{
		if (_pending.Count > 0 && _attempt < MaxRetries)
		{
			_retry.Start();
			return;
		}
		foreach (var (action, gesture) in _pending)
		{
			Failures.Add(Loc.F("{0}: «{1}» уже занято другой программой", action, gesture));
		}
		_pending.Clear();
		string text = string.Join("; ", Failures);
		if (text != _lastLogged)
		{
			_lastLogged = text;
			if (text.Length > 0)
			{
				Log.Warn("Горячие клавиши: " + text);
			}
		}
	}

	private void UnregisterAll()
	{
		foreach (int key in _actions.Keys)
		{
			Win32.UnregisterHotKey(_source.Handle, key);
		}
		_actions.Clear();
	}

	private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
	{
		if (msg == 786 && _actions.TryGetValue(((IntPtr)wParam).ToInt32(), out string value))
		{
			handled = true;
			try
			{
				_handler(value);
			}
			catch (Exception ex)
			{
				Log.Error("Горячая клавиша " + value, ex);
			}
		}
		return IntPtr.Zero;
	}

	public void Dispose()
	{
		_retry.Stop();
		UnregisterAll();
		_source.RemoveHook(WndProc);
		_source.Dispose();
	}
}
