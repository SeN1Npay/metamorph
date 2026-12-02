using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Metamorph.App.Music;
using Metamorph.Core.Native;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

internal sealed class ClipEntry
{
	public string Text { get; set; } = "";

	public bool Pinned { get; set; }

	public DateTime At { get; set; } = DateTime.Now;
}

// История буфера обмена (только текст): последние 60 записей + закреплённые. По умолчанию хранится
// только в памяти; «сохранять между запусками» — по желанию (в clipboard.json).
internal static class ClipboardHistory
{
	private const int WmClipboardUpdate = 0x031D;

	private const int Limit = 60;

	private static readonly List<ClipEntry> _items = new List<ClipEntry>();

	private static HwndSource? _source;

	private static bool _persist;

	public static event Action? Changed;

	public static IReadOnlyList<ClipEntry> Items => _items;

	public static bool Enabled => _source != null;

	private static string FilePath => Path.Combine(MusicSettingsStore.Root, "clipboard.json");

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool AddClipboardFormatListener(IntPtr hwnd);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

	public static void SetEnabled(bool on, bool persist)
	{
		_persist = persist;
		if (on && _source == null)
		{
			if (persist && _items.Count == 0)
			{
				_items.AddRange(MusicSettingsStore.Read<List<ClipEntry>>(FilePath) ?? new List<ClipEntry>());
			}
			_source = new HwndSource(new HwndSourceParameters("MetamorphClipboard")
			{
				Width = 0,
				Height = 0,
				WindowStyle = 0,
				ParentWindow = new IntPtr(-3)
			});
			_source.AddHook(WndProc);
			AddClipboardFormatListener(_source.Handle);
		}
		else if (!on && _source != null)
		{
			RemoveClipboardFormatListener(_source.Handle);
			_source.RemoveHook(WndProc);
			_source.Dispose();
			_source = null;
		}
		Save();
	}

	private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
	{
		if (msg == WmClipboardUpdate)
		{
			Application.Current?.Dispatcher.BeginInvoke(new Action(Capture), DispatcherPriority.Background);
		}
		return IntPtr.Zero;
	}

	private static void Capture()
	{
		string? text = null;
		for (int attempt = 0; attempt < 4; attempt++)
		{
			try
			{
				// Менеджеры паролей (KeePass, 1Password, Bitwarden) помечают скопированный пароль этим форматом — не запоминаем.
				if (Clipboard.ContainsData("ExcludeClipboardContentFromMonitorProcessing") || Clipboard.ContainsData("Clipboard Viewer Ignore"))
				{
					return;
				}
				if (Clipboard.ContainsText())
				{
					text = Clipboard.GetText();
				}
				break;
			}
			catch (COMException)
			{
				Thread.Sleep(40);
			}
			catch (Exception)
			{
				break;
			}
		}
		if (string.IsNullOrWhiteSpace(text) || text.Length > 20000)
		{
			return;
		}
		ClipEntry? existing = _items.FirstOrDefault(e => e.Text == text);
		if (existing != null)
		{
			_items.Remove(existing);
		}
		_items.Insert(0, new ClipEntry { Text = text, Pinned = existing?.Pinned ?? false, At = DateTime.Now });
		while (_items.Count(e => !e.Pinned) > Limit)
		{
			_items.Remove(_items.Last(e => !e.Pinned));
		}
		Save();
		Changed?.Invoke();
	}

	public static void TogglePin(ClipEntry entry)
	{
		entry.Pinned = !entry.Pinned;
		Save();
		Changed?.Invoke();
	}

	public static void Remove(ClipEntry entry)
	{
		_items.Remove(entry);
		Save();
		Changed?.Invoke();
	}

	public static void ClearUnpinned()
	{
		_items.RemoveAll(e => !e.Pinned);
		Save();
		Changed?.Invoke();
	}

	// Кладём текст в буфер, возвращаем фокус прежнему окну и вставляем (Ctrl+V).
	public static async void PasteInto(ClipEntry entry, nint target)
	{
		try
		{
			Clipboard.SetText(entry.Text);
		}
		catch (Exception ex)
		{
			Log.Warn("Буфер: " + ex.Message);
			return;
		}
		if (target == IntPtr.Zero)
		{
			return;
		}
		Win32.SetForegroundWindow(target);
		await Task.Delay(90);
		Win32.SendChord(Win32.VK_CONTROL, 0x56);
	}

	private static void Save()
	{
		if (_persist)
		{
			MusicSettingsStore.Write(FilePath, _items);
		}
		else
		{
			try
			{
				if (File.Exists(FilePath))
				{
					File.Delete(FilePath);
				}
			}
			catch
			{
			}
		}
	}
}
