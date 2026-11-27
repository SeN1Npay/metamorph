using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Metamorph.App.Infrastructure;

// Единый «язык движения»: пружинное появление, всплытие снизу, «чпок» и покачивание «нет».
// Если в Windows выключены анимации («уменьшить движение») — всё появляется сразу.
internal static class Motion
{
	public static bool Reduced => !SystemParameters.ClientAreaAnimation;

	private static IEasingFunction Spring() => new ElasticEase { EasingMode = EasingMode.EaseOut, Oscillations = 1, Springiness = 7.0 };

	private static IEasingFunction Out() => new CubicEase { EasingMode = EasingMode.EaseOut };

	public static void SpringIn(UIElement element, double delay = 0.0)
	{
		ScaleTransform? scale = element.RenderTransform as ScaleTransform;
		if (Reduced)
		{
			element.Opacity = 1.0;
			if (scale != null && !scale.IsFrozen)
			{
				scale.ScaleX = 1.0;
				scale.ScaleY = 1.0;
			}
			return;
		}
		TimeSpan begin = TimeSpan.FromSeconds(delay);
		element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1.0, new Duration(TimeSpan.FromMilliseconds(180.0))) { BeginTime = begin });
		if (scale != null && !scale.IsFrozen)
		{
			DoubleAnimation grow = new DoubleAnimation(1.0, new Duration(TimeSpan.FromMilliseconds(520.0))) { EasingFunction = Spring(), BeginTime = begin };
			scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
			scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
		}
	}

	public static void RiseIn(UIElement element, double delay = 0.0)
	{
		TranslateTransform? move = element.RenderTransform as TranslateTransform;
		if (Reduced)
		{
			element.Opacity = 1.0;
			if (move != null && !move.IsFrozen)
			{
				move.Y = 0.0;
			}
			return;
		}
		TimeSpan begin = TimeSpan.FromSeconds(delay);
		element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1.0, new Duration(TimeSpan.FromMilliseconds(260.0))) { BeginTime = begin });
		move?.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0, new Duration(TimeSpan.FromMilliseconds(420.0))) { BeginTime = begin, EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.45 } });
	}

	// «Чпок»: быстро увеличить и с пружинкой вернуть (лайк, готово).
	public static void Pop(UIElement element, double peak = 1.35)
	{
		if (Reduced)
		{
			return;
		}
		if (element.RenderTransform is not ScaleTransform scale || scale.IsFrozen)
		{
			scale = new ScaleTransform(1.0, 1.0);
			element.RenderTransformOrigin = new Point(0.5, 0.5);
			element.RenderTransform = scale;
		}
		DoubleAnimation pop = new DoubleAnimation(peak, 1.0, new Duration(TimeSpan.FromMilliseconds(560.0))) { EasingFunction = Spring() };
		scale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
		scale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
	}

	// Покачивание «нет» — когда ввод не понят.
	public static void Shake(UIElement element)
	{
		if (Reduced)
		{
			return;
		}
		if (element.RenderTransform is not TranslateTransform move || move.IsFrozen)
		{
			move = new TranslateTransform();
			element.RenderTransform = move;
		}
		DoubleAnimationUsingKeyFrames shake = new DoubleAnimationUsingKeyFrames { Duration = new Duration(TimeSpan.FromMilliseconds(420.0)) };
		double[] offsets = { 0.0, -10.0, 9.0, -6.0, 4.0, -2.0, 0.0 };
		for (int i = 0; i < offsets.Length; i++)
		{
			shake.KeyFrames.Add(new EasingDoubleKeyFrame(offsets[i], KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(70.0 * i))));
		}
		move.BeginAnimation(TranslateTransform.XProperty, shake);
	}
}
