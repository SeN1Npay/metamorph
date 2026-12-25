using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Metamorph.App.Infrastructure;

/// <summary>Форма элемента. Все скосы в интерфейсе идут в одну сторону («/») и под одним углом.</summary>
public enum CutShape
{
	/// <summary>Поверхность: прямоугольник со срезанным нижним правым углом.</summary>
	Panel,

	/// <summary>Клинок: ровный левый край, скошенный правый. Главное действие и выбранный раздел.</summary>
	Blade,

	/// <summary>Образец: параллелограмм. Цвета палитры, переключатели, метки.</summary>
	Slant
}

/// <summary>
/// Border со срезом: подпись дизайн-системы. Раскладка, отступы и кисти — как у обычного Border,
/// меняется только контур, поэтому его можно подставлять вместо Border без правки вызывающего кода.
/// </summary>
public class CutBorder : Border
{
	/// <summary>Наклон среза: на сколько пикселей он уходит в сторону на пиксель высоты (около 20°).</summary>
	public const double Slope = 0.36;

	public static readonly DependencyProperty ShapeProperty = DependencyProperty.Register(nameof(Shape), typeof(CutShape), typeof(CutBorder),
		new FrameworkPropertyMetadata(CutShape.Panel, FrameworkPropertyMetadataOptions.AffectsRender));

	public static readonly DependencyProperty CutProperty = DependencyProperty.Register(nameof(Cut), typeof(double), typeof(CutBorder),
		new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.AffectsRender));

	public CutShape Shape
	{
		get => (CutShape)GetValue(ShapeProperty);
		set => SetValue(ShapeProperty, value);
	}

	/// <summary>Ширина среза в пикселях.</summary>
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
		double cut = Math.Min(Cut, w / 2.0);
		StreamGeometry shape = new StreamGeometry();
		using (StreamGeometryContext g = shape.Open())
		{
			switch (Shape)
			{
				case CutShape.Slant:
					g.BeginFigure(new Point(cut + o, o), isFilled: true, isClosed: true);
					g.LineTo(new Point(w - o, o), true, true);
					g.LineTo(new Point(w - cut - o, h - o), true, true);
					g.LineTo(new Point(o, h - o), true, true);
					break;
				case CutShape.Blade:
					g.BeginFigure(new Point(o, o), isFilled: true, isClosed: true);
					g.LineTo(new Point(w - o, o), true, true);
					g.LineTo(new Point(w - cut - o, h - o), true, true);
					g.LineTo(new Point(o, h - o), true, true);
					break;
				default:
					double rise = Math.Min(cut / Slope, h - o);
					g.BeginFigure(new Point(o, o), isFilled: true, isClosed: true);
					g.LineTo(new Point(w - o, o), true, true);
					g.LineTo(new Point(w - o, h - rise), true, true);
					g.LineTo(new Point(w - cut - o, h - o), true, true);
					g.LineTo(new Point(o, h - o), true, true);
					break;
			}
		}
		shape.Freeze();
		dc.DrawGeometry(Background, pen, shape);
	}
}

/// <summary>Заголовок группы над пунктом навигации.</summary>
public static class Nav
{
	public static readonly DependencyProperty GroupProperty = DependencyProperty.RegisterAttached("Group", typeof(string), typeof(Nav), new PropertyMetadata(null));

	public static string? GetGroup(DependencyObject o) => (string?)o.GetValue(GroupProperty);

	public static void SetGroup(DependencyObject o, string? value) => o.SetValue(GroupProperty, value);
}

/// <summary>Главное движение интерфейса: новое содержимое открывается косым срезом, как смена образца.</summary>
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
		double over = h * CutBorder.Slope;
		RectangleGeometry clip = new RectangleGeometry(new Rect(-over, 0.0, 0.0, h)) { Transform = new SkewTransform(-Math.Atan(CutBorder.Slope) * 180.0 / Math.PI, 0.0) };
		RectAnimation open = new RectAnimation(new Rect(0.0, 0.0, 0.0, h), new Rect(0.0, 0.0, w + over + 2.0, h), new Duration(TimeSpan.FromMilliseconds(ms)))
		{
			EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }
		};
		element.Clip = clip;
		open.Completed += delegate
		{
			if (ReferenceEquals(element.Clip, clip))
			{
				element.Clip = null;
			}
		};
		clip.BeginAnimation(RectangleGeometry.RectProperty, open);
	}
}
