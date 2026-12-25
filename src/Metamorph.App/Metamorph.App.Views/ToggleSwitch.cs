using System.Windows.Media.Animation;
using Metamorph.App.Infrastructure;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Metamorph.App.Views;

/// <summary>Переключатель «вкл/выкл» в цветах темы (AccentBrush/CardBrush). Клик или пробел меняют состояние.</summary>
internal sealed class ToggleSwitch : CutBorder
{
	private readonly TranslateTransform _shift = new TranslateTransform();

	private readonly CutBorder _knob = new CutBorder { Shape = CutShape.Slant, Cut = 5.0, Width = 19.0, Height = 14.0, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4.0, 0.0, 0.0, 0.0) };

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
		Width = 46.0;
		Shape = CutShape.Slant;
		Cut = 8.0;
		FocusVisualStyle = null;
		_knob.RenderTransform = _shift;
		Height = 22.0;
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
		IsKeyboardFocusedChanged += delegate
		{
			SetResourceReference(BorderBrushProperty, IsKeyboardFocused ? "TextBrush" : "BorderBrush");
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
		_knob.SetResourceReference(BackgroundProperty, _isOn ? "AccentTextBrush" : "SubTextBrush");
		double to = _isOn ? 17.0 : 0.0;
		if (Motion.Reduced || !IsLoaded)
		{
			_shift.BeginAnimation(TranslateTransform.XProperty, null);
			_shift.X = to;
		}
		else
		{
			_shift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(to, new Duration(TimeSpan.FromMilliseconds(260.0))) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.5 } });
		}
		System.Windows.Automation.AutomationProperties.SetItemStatus(this, _isOn ? "вкл" : "выкл");
	}
}