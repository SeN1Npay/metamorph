using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Metamorph.App.Views;

/// <summary>Переключатель «вкл/выкл» в цветах темы (AccentBrush/CardBrush). Клик или пробел меняют состояние.</summary>
internal sealed class ToggleSwitch : Border
{
	private readonly Border _knob = new Border { Width = 16.0, Height = 16.0, CornerRadius = new CornerRadius(8.0), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(3.0, 0.0, 3.0, 0.0) };

	private bool _isOn;

	public event Action<bool>? Toggled;

	public bool IsOn
	{
		get => _isOn;
		set
		{
			_isOn = value;
			Render();
		}
	}

	public ToggleSwitch(bool isOn)
	{
		Width = 42.0;
		Height = 22.0;
		CornerRadius = new CornerRadius(11.0);
		BorderThickness = new Thickness(1.0);
		Cursor = Cursors.Hand;
		Focusable = true;
		VerticalAlignment = VerticalAlignment.Center;
		Child = _knob;
		SetResourceReference(BorderBrushProperty, "BorderBrush");
		MouseLeftButtonUp += delegate(object _, MouseButtonEventArgs e)
		{
			Flip();
			e.Handled = true;
		};
		KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Space || e.Key == Key.Enter)
			{
				Flip();
				e.Handled = true;
			}
		};
		IsOn = isOn;
	}

	private void Flip()
	{
		IsOn = !IsOn;
		Toggled?.Invoke(IsOn);
	}

	private void Render()
	{
		SetResourceReference(BackgroundProperty, _isOn ? "AccentBrush" : "CardBrush");
		_knob.HorizontalAlignment = _isOn ? HorizontalAlignment.Right : HorizontalAlignment.Left;
		System.Windows.Automation.AutomationProperties.SetItemStatus(this, _isOn ? "вкл" : "выкл");
	}
}