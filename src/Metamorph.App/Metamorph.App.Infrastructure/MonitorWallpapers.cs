using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Metamorph.Core.Services;

namespace Metamorph.App.Infrastructure;

/// <summary>
/// «Свои обои на каждом мониторе» (2.0, B3, урезанный вариант — без отдельных тем на монитор).
/// Статичные картинки ставятся через системный IDesktopWallpaper (Windows 8+) поверх обоев темы — после применения
/// темы и по кнопке в «Настройках». Живые обои (видео/GIF) рисуются своим слоем поверх и это не меняют;
/// слайд-шоу темы при смене слайда снова ставит общие обои.
/// Вызывается только по действию (применение темы, смена настройки) — без таймеров и опроса.
/// </summary>
internal static class MonitorWallpapers
{
	[ComImport]
	[Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IDesktopWallpaper
	{
		void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorID, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);

		[return: MarshalAs(UnmanagedType.LPWStr)]
		string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorID);

		[return: MarshalAs(UnmanagedType.LPWStr)]
		string GetMonitorDevicePathAt(uint monitorIndex);

		uint GetMonitorDevicePathCount();

		NativeRect GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitorID);
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct NativeRect
	{
		public int Left;
		public int Top;
		public int Right;
		public int Bottom;
	}

	[ComImport]
	[Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")]
	private class DesktopWallpaperClass
	{
	}

	/// <summary>Путь картинки для монитора из настроек (без учёта регистра имени); null — не задан или файла нет.</summary>
	public static string? PathFor(LiveSettings live, Display display)
	{
		if (live.MonitorWallpapers == null)
		{
			return null;
		}
		foreach (KeyValuePair<string, string> kv in live.MonitorWallpapers)
		{
			if (string.Equals(kv.Key, display.Name, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(kv.Value) && File.Exists(kv.Value) && WallpaperService.IsStaticImage(kv.Value))
			{
				return kv.Value;
			}
		}
		return null;
	}

	/// <summary>Поставить заданные картинки на свои мониторы. Возвращает число мониторов, где обои сменились.</summary>
	public static int Apply(LiveSettings live)
	{
		if (!live.WallpaperPerMonitor)
		{
			return 0;
		}
		IReadOnlyList<Display> displays = Display.All();
		if (!displays.Any(d => PathFor(live, d) != null))
		{
			return 0;
		}
		IDesktopWallpaper? api = null;
		int changed = 0;
		try
		{
			api = (IDesktopWallpaper)new DesktopWallpaperClass();
			uint count = api.GetMonitorDevicePathCount();
			for (uint i = 0; i < count; i++)
			{
				string id = api.GetMonitorDevicePathAt(i);
				NativeRect rect;
				try
				{
					rect = api.GetMonitorRECT(id);
				}
				catch (COMException)
				{
					// Монитор из списка сейчас не подключён.
					continue;
				}
				Display? display = displays.FirstOrDefault(d => d.Bounds.X == rect.Left && d.Bounds.Y == rect.Top);
				string? path = display == null ? null : PathFor(live, display);
				if (path == null)
				{
					continue;
				}
				api.SetWallpaper(id, path);
				changed++;
			}
			if (changed > 0)
			{
				Log.Info("Обои по мониторам: установлено на " + changed);
			}
		}
		catch (Exception ex) when (ex is COMException || ex is InvalidCastException || ex is UnauthorizedAccessException)
		{
			Log.Warn("Обои по мониторам недоступны: " + ex.Message);
		}
		finally
		{
			if (api != null)
			{
				Marshal.ReleaseComObject(api);
			}
		}
		return changed;
	}
}
