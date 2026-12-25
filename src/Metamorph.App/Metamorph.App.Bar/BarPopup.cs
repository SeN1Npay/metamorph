using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Models;
using Metamorph.Core.Services;

namespace Metamorph.App.Bar;

internal static class BarPopup
{
	public static Popup Create(UIElement target, BarContext context, UIElement content, double inset = 11.0)
	{
		Popup obj = new Popup
		{
			PlacementTarget = target,
			Placement = ((context.Profile.Bar.Position == BarPosition.Top) ? PlacementMode.Bottom : PlacementMode.Top),
			StaysOpen = false,
			AllowsTransparency = true,
			PopupAnimation = PopupAnimation.Fade,
			Child = new CutBorder
			{
				Cut = 14.0,
				Background = context.Background,
				BorderBrush = context.Surface,
				BorderThickness = new Thickness(1.0),
				Padding = new Thickness(1.0, 8.0, 1.0, 10.0),
				Margin = new Thickness(0.0, 4.0, 0.0, 4.0),
				Child = new Border { Child = content, Padding = new Thickness(Math.Max(0.0, inset), 0.0, Math.Max(0.0, inset), 0.0) }
			}
		};
		TextElement(obj, context);
		return obj;
	}

	private static void TextElement(Popup popup, BarContext context)
	{
		System.Windows.Documents.TextElement.SetForeground(popup.Child, context.Foreground);
		System.Windows.Documents.TextElement.SetFontFamily(popup.Child, new FontFamily(context.Profile.Bar.FontFamily + ", Consolas"));
		System.Windows.Documents.TextElement.SetFontSize(popup.Child, context.Profile.Bar.FontSize);
	}

	public static void ShowMenu(UIElement target, BarContext context, IEnumerable<(string Text, Action Action)> items)
	{
		StackPanel stackPanel = new StackPanel
		{
			MinWidth = 180.0
		};
		Popup popup = null;
		foreach (var item2 in items)
		{
			string text = item2.Text;
			Action item = item2.Action;
			TextBlock label = new TextBlock { Text = text, Foreground = context.Foreground };
			CutBorder row = new CutBorder
			{
				Shape = CutShape.Blade,
				Cut = 10.0,
				Padding = new Thickness(14.0, 7.0, 24.0, 7.0),
				Margin = new Thickness(0.0, 0.0, 6.0, 0.0),
				Background = Brushes.Transparent,
				Cursor = Cursors.Hand,
				Child = label
			};
			row.MouseEnter += delegate
			{
				row.Background = context.Accent;
				label.Foreground = Surfaces.TextOn(context.Accent);
			};
			row.MouseLeave += delegate
			{
				row.Background = Brushes.Transparent;
				label.Foreground = context.Foreground;
			};
			Action act = item;
			row.MouseLeftButtonUp += delegate
			{
				if (popup != null)
				{
					popup.IsOpen = false;
				}
				try
				{
					act();
				}
				catch (Exception ex)
				{
					Log.Error("Меню панели: " + text, ex);
				}
			};
			stackPanel.Children.Add(row);
		}
		popup = Create(target, context, stackPanel, 0.0);
		popup.IsOpen = true;
	}
}
