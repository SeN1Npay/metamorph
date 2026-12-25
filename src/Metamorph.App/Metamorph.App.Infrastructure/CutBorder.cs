using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Metamorph.App.Infrastructure;

/// <summary>Форма элемента. Углы мягкие, контур без срезов.</summary>
public enum CutShape
{
	/// <summary>Поверхность: мягкий прямоугольник.</summary>
	Panel,

	/// <summary>Главное действие и выбранный раздел: капсула.</summary>
	Blade,

	/// <summary>Цвета палитры, переключатели, метки: круг или капсула.</summary>
	Slant
}

/// <summary>Border, который сам выбирает скругление по роли и высоте. Cut задаёт мягкость угла поверхности.</summary>
public class CutBorder : Border
{
	public static readonly DependencyProperty ShapeProperty = DependencyProperty.Register(nameof(Shape), typeof(CutShape), typeof(CutBorder),
		new FrameworkPropertyMetadata(CutShape.Panel, FrameworkPropertyMetadataOptions.AffectsRender));

	public static readonly DependencyProperty CutProperty = DependencyProperty.Register(nameof(Cut), typeof(double), typeof(CutBorder),
		new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.AffectsRender));

	public CutShape Shape
	{
		get => (CutShape)GetValue(ShapeProperty);
		set => SetValue(ShapeProperty, value);
	}

	/// <summary>Мягкость угла в пикселях.</summary>
	public double Cut
	{
		get => (double)GetValue(CutProperty);
		set => SetValue(CutProperty, value);
	}

	protected override void OnRender(DrawingContext dc)
	{
		double w = RenderSize.Width;
		double h = RenderSize.Height;
		if (w <= 0.0 || h <= 0.0)
		{
			return;
		}
		double line = BorderBrush == null ? 0.0 : BorderThickness.Left;
		Pen? pen = null;
		if (line > 0.0)
		{
			pen = new Pen(BorderBrush, line) { LineJoin = PenLineJoin.Round };
			if (pen.CanFreeze)
			{
				pen.Freeze();
			}
		}
		double o = line / 2.0;
		double r = Math.Min(Shape == CutShape.Panel ? Cut * 1.25 : 24.0, Math.Min(w, h) / 2.0);
		dc.DrawRoundedRectangle(Background, pen, new Rect(o, o, Math.Max(0.0, w - line), Math.Max(0.0, h - line)), r, r);
	}
}

/// <summary>Та же форма для кода, который рисует сам (игры): панель со срезанным нижним правым углом.</summary>
internal static class CutDraw
{
	public static void Panel(DrawingContext dc, Brush? fill, Pen? edge, Rect r, double cut)
	{
		double soft = Math.Min(cut * 1.25, Math.Min(r.Width, r.Height) / 2.0);
		dc.DrawRoundedRectangle(fill, edge, r, soft, soft);
	}
}

/// <summary>Заголовок группы над пунктом навигации.</summary>
public static class Nav
{
	public static readonly DependencyProperty GroupProperty = DependencyProperty.RegisterAttached("Group", typeof(string), typeof(Nav), new PropertyMetadata(null));

	public static string? GetGroup(DependencyObject o) => (string?)o.GetValue(GroupProperty);

	public static void SetGroup(DependencyObject o, string? value) => o.SetValue(GroupProperty, value);
}

/// <summary>Главное движение интерфейса: новое содержимое открывается кругом, как капля краски.</summary>
internal static class Reveal
{
	public static void Wipe(FrameworkElement? element, double ms = 320.0)
	{
		if (element == null || Motion.Reduced || element.ActualWidth < 1.0 || element.ActualHeight < 1.0)
		{
			return;
		}
		double w = element.ActualWidth;
		double h = element.ActualHeight;
		// Новое содержимое расходится кругом, как капля краски.
		double full = Math.Sqrt(w * w / 4.0 + h * h) + 4.0;
		EllipseGeometry clip = new EllipseGeometry(new Point(w / 2.0, h), 0.0, 0.0);
		DoubleAnimation open = new DoubleAnimation(h * 0.35, full, new Duration(TimeSpan.FromMilliseconds(ms))) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
		element.Clip = clip;
		open.Completed += delegate
		{
			if (ReferenceEquals(element.Clip, clip))
			{
				element.Clip = null;
			}
		};
		clip.BeginAnimation(EllipseGeometry.RadiusXProperty, open);
		clip.BeginAnimation(EllipseGeometry.RadiusYProperty, open);
	}
}
