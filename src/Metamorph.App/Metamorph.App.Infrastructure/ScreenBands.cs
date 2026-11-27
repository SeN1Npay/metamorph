using System;
using System.Windows;

namespace Metamorph.App.Infrastructure;

// Сколько места сверху и снизу занято панелью, островом и доком Metamorph: панель не всегда резервирует
// рабочую область Windows, поэтому смотрим на её настоящие окна.
internal static class ScreenBands
{
	public static double TopInset(bool includeIsland)
	{
		Rect area = SystemParameters.WorkArea;
		double top = area.Top;
		if (Application.Current == null)
		{
			return top;
		}
		foreach (Window w in Application.Current.Windows)
		{
			if (!w.IsVisible || double.IsNaN(w.Top))
			{
				continue;
			}
			string name = w.GetType().Name;
			if (name == "BarWindow" && w.Top < area.Top + 150.0 && w.ActualHeight < 220.0)
			{
				top = Math.Max(top, w.Top + w.ActualHeight);
			}
			else if (includeIsland && name == "IslandWindow" && w.Top < area.Top + 220.0)
			{
				top = Math.Max(top, w.Top + Math.Min(w.ActualHeight, 64.0));
			}
		}
		return top;
	}

	public static double BottomInset()
	{
		Rect area = SystemParameters.WorkArea;
		double bottom = area.Bottom;
		if (Application.Current == null)
		{
			return bottom;
		}
		foreach (Window w in Application.Current.Windows)
		{
			if (!w.IsVisible || double.IsNaN(w.Top))
			{
				continue;
			}
			string name = w.GetType().Name;
			if (name == "DockWindow" && w.Top > area.Top + area.Height / 2.0)
			{
				bottom = Math.Min(bottom, w.Top + w.ActualHeight - 104.0);
			}
			else if (name == "BarWindow" && w.Top > area.Top + area.Height / 2.0)
			{
				bottom = Math.Min(bottom, w.Top);
			}
		}
		return bottom;
	}
}
