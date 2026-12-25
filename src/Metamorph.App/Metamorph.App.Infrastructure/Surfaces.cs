using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace Metamorph.App.Infrastructure;

/// <summary>Плавающие поверхности «Сцены»: диалог, лаунчер, чат и мелкие детали панели, дока и острова.</summary>
internal static class Surfaces
{
	/// <summary>Шрифт заголовков для кода, где нет словаря ресурсов (панель, док, остров).</summary>
	public static readonly FontFamily Display = new FontFamily(new System.Uri("pack://application:,,,/"), "/Metamorph;component/fonts/#Dela Gothic One, Bahnschrift, Segoe UI");

	/// <summary>
	/// Поверхность с тенью. Тень рисует отдельный слой под ней: текст не проходит через эффект и остаётся чётким.
	/// </summary>
	public static Grid Raised(UIElement content, double cut, Thickness padding)
	{
		CutBorder shadow = new CutBorder
		{
			Cut = cut,
			IsHitTestVisible = false,
			Effect = new DropShadowEffect { BlurRadius = 24.0, ShadowDepth = 5.0, Direction = 270.0, Opacity = 0.45, Color = Colors.Black }
		};
		shadow.SetResourceReference(Border.BackgroundProperty, "BaseBrush");
		CutBorder face = new CutBorder { Cut = cut, BorderThickness = new Thickness(1.0), Padding = padding, Child = content };
		face.SetResourceReference(Border.BackgroundProperty, "BaseBrush");
		face.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
		return new Grid { Children = { shadow, face } };
	}

	/// <summary>Открыть поверхность кругом; тень проявляется, когда срез уже прошёл.</summary>
	public static void Open(Grid raised, double ms = 280.0)
	{
		if (raised.Children.Count < 2 || Motion.Reduced)
		{
			return;
		}
		raised.UpdateLayout();
		raised.Children[0].BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, new Duration(TimeSpan.FromMilliseconds(160.0)))
		{
			BeginTime = TimeSpan.FromMilliseconds(ms * 0.6),
			FillBehavior = FillBehavior.HoldEnd
		});
		raised.Children[0].Opacity = 0.0;
		Reveal.Wipe(raised.Children[1] as FrameworkElement, ms);
	}

	public static TextBlock Glyph(string code, double size)
	{
		return new TextBlock
		{
			Text = code,
			FontFamily = new FontFamily("Segoe MDL2 Assets"),
			FontSize = size,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
	}

	/// <summary>Значок внутри кнопки: шрифт задан ему самому (общий стиль текста перебил бы шрифт кнопки), цвет берёт у кнопки.</summary>
	public static TextBlock ButtonGlyph(string code, double size)
	{
		TextBlock glyph = Glyph(code, size);
		glyph.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground")
		{
			RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Button), 1)
		});
		return glyph;
	}

	/// <summary>Кнопка со значком без подписи: подпись уходит в подсказку и имя для экранного диктора.</summary>
	public static Button IconButton(string code, string tip, Action click)
	{
		Button button = new Button { Content = ButtonGlyph(code, 14.0), ToolTip = tip };
		System.Windows.Automation.AutomationProperties.SetName(button, tip);
		if (Application.Current?.TryFindResource("QuietButton") is Style style)
		{
			button.Style = style;
		}
		button.Click += delegate { click(); };
		return button;
	}

	/// <summary>Чёрный или белый текст поверх заливки.</summary>
	public static Brush TextOn(Brush fill)
	{
		Color c = (fill as SolidColorBrush)?.Color ?? Colors.MediumPurple;
		return (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) > 140.0 ? new SolidColorBrush(Color.FromRgb(24, 22, 30)) : Brushes.White;
	}
}
