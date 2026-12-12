using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Metamorph.Core.Localization;
using Metamorph.Core.Services;

namespace Metamorph.App.Infrastructure;

// Окно сообщения в цветах активной темы вместо серого системного MessageBox: те же кнопки и те же ответы,
// поэтому вызовы меняются один в один. Enter — кнопка по умолчанию, Esc — отказ, Ctrl+C — скопировать текст.
// Если своё окно показать не удалось (нет Application, сбой ресурсов) — показывается системное.
internal static class MetaDialog
{
	static MetaDialog()
	{
		Loc.AddEnglish(("Да", "Yes"), ("Нет", "No"), ("Отмена", "Cancel"), ("ОК", "OK"));
	}

	public static MessageBoxResult Show(string message, string caption = "Metamorph", MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage image = MessageBoxImage.None, MessageBoxResult defaultResult = MessageBoxResult.None)
	{
		return Show(null, message, caption, buttons, image, defaultResult);
	}

	public static MessageBoxResult Show(Window? owner, string message, string caption = "Metamorph", MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage image = MessageBoxImage.None, MessageBoxResult defaultResult = MessageBoxResult.None)
	{
		try
		{
			Application? app = Application.Current;
			if (app != null)
			{
				if (owner != null && !owner.CheckAccess())
				{
					owner = null;
				}
				Dispatcher ui = owner?.Dispatcher ?? app.Dispatcher;
				if (ui.CheckAccess())
				{
					return ShowCore(owner, message ?? "", caption ?? "Metamorph", buttons, image, defaultResult);
				}
				return ui.Invoke(() => ShowCore(null, message ?? "", caption ?? "Metamorph", buttons, image, defaultResult));
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Окно сообщения: " + ex.Message);
		}
		return (owner != null && owner.CheckAccess()) ? MessageBox.Show(owner, message, caption, buttons, image, defaultResult) : MessageBox.Show(message, caption, buttons, image, defaultResult);
	}

	private static MessageBoxResult ShowCore(Window? owner, string message, string caption, MessageBoxButton buttons, MessageBoxImage image, MessageBoxResult defaultResult)
	{
		Brush panel = Find("PanelBrush", new SolidColorBrush(Color.FromRgb(36, 37, 54)));
		Brush card = Find("CardBrush", new SolidColorBrush(Color.FromRgb(49, 50, 68)));
		Brush fg = Find("TextBrush", Brushes.Gainsboro);
		Brush sub = Find("SubTextBrush", Brushes.DarkGray);
		Brush border = Find("BorderBrush", Brushes.DimGray);
		Brush accent = Find("AccentBrush", Brushes.MediumPurple);
		Brush accentText = Find("AccentTextBrush", Brushes.White);
		Brush danger = Find("DangerBrush", Brushes.IndianRed);

		// Что вернуть по Esc и по закрытию окна: всегда самый безопасный ответ.
		MessageBoxResult result = buttons switch
		{
			MessageBoxButton.OK => MessageBoxResult.OK,
			MessageBoxButton.YesNo => MessageBoxResult.No,
			_ => MessageBoxResult.Cancel,
		};
		MessageBoxResult escape = result;

		Window window = new Window
		{
			Title = caption,
			WindowStyle = WindowStyle.None,
			AllowsTransparency = true,
			Background = Brushes.Transparent,
			ResizeMode = ResizeMode.NoResize,
			SizeToContent = SizeToContent.WidthAndHeight,
			UseLayoutRounding = true,
			FontSize = 13.0,
			Foreground = fg
		};
		bool owned = owner != null && owner.IsVisible && owner.WindowState != WindowState.Minimized;
		if (owned)
		{
			window.Owner = owner;
			window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
			window.ShowInTaskbar = false;
		}
		else
		{
			window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
			window.ShowInTaskbar = true;
			window.Topmost = true;
		}
		AutomationProperties.SetName(window, caption);
		AutomationProperties.SetHelpText(window, message);

		Rect area = SystemParameters.WorkArea;
		StackPanel body = new StackPanel();

		// Шапка: значок по смыслу сообщения и заголовок.
		DockPanel head = new DockPanel { Margin = new Thickness(0.0, 0.0, 0.0, 12.0) };
		(string glyph, Brush tone) = Icon(image, accent, danger);
		if (glyph.Length > 0)
		{
			Border badge = new Border
			{
				Width = 34.0,
				Height = 34.0,
				CornerRadius = new CornerRadius(17.0),
				Background = Alpha(tone, 0.16),
				Margin = new Thickness(0.0, 0.0, 12.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center,
				Child = new TextBlock
				{
					Text = glyph,
					FontFamily = new FontFamily("Segoe MDL2 Assets"),
					FontSize = 16.0,
					Foreground = tone,
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center
				}
			};
			DockPanel.SetDock(badge, System.Windows.Controls.Dock.Left);
			head.Children.Add(badge);
		}
		head.Children.Add(new TextBlock
		{
			Text = caption,
			FontSize = 15.0,
			FontWeight = FontWeights.SemiBold,
			Foreground = fg,
			TextTrimming = TextTrimming.CharacterEllipsis,
			VerticalAlignment = VerticalAlignment.Center
		});
		body.Children.Add(head);

		// Текст: длинные сообщения (пути, ошибки) прокручиваются, а не выталкивают кнопки за экран.
		body.Children.Add(new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			MaxHeight = Math.Max(120.0, area.Height - 280.0),
			Focusable = false,
			Content = new TextBlock
			{
				Text = message,
				TextWrapping = TextWrapping.Wrap,
				Foreground = Mix(fg, sub),
				LineHeight = 19.0,
				Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
			}
		});

		// Кнопки: порядок как у системного окна, выделена кнопка по умолчанию.
		List<(string Text, MessageBoxResult Value)> set = buttons switch
		{
			MessageBoxButton.OKCancel => new List<(string, MessageBoxResult)> { ("ОК", MessageBoxResult.OK), ("Отмена", MessageBoxResult.Cancel) },
			MessageBoxButton.YesNo => new List<(string, MessageBoxResult)> { ("Да", MessageBoxResult.Yes), ("Нет", MessageBoxResult.No) },
			MessageBoxButton.YesNoCancel => new List<(string, MessageBoxResult)> { ("Да", MessageBoxResult.Yes), ("Нет", MessageBoxResult.No), ("Отмена", MessageBoxResult.Cancel) },
			_ => new List<(string, MessageBoxResult)> { ("ОК", MessageBoxResult.OK) },
		};
		MessageBoxResult preferred = set.Exists(b => b.Value == defaultResult) ? defaultResult : set[0].Value;
		StackPanel row = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 18.0, -4.0, -4.0)
		};
		Button? first = null;
		foreach ((string text, MessageBoxResult value) in set)
		{
			bool primary = value == preferred;
			Button button = MakeButton(Loc.T(text), primary, accent, accentText, card, fg, border);
			button.IsDefault = primary;
			button.IsCancel = value == escape && set.Count > 1;
			MessageBoxResult answer = value;
			button.Click += delegate
			{
				result = answer;
				window.Close();
			};
			if (primary)
			{
				first = button;
			}
			row.Children.Add(button);
		}
		body.Children.Add(row);

		Border frame = new Border
		{
			Margin = new Thickness(22.0),
			Padding = new Thickness(22.0, 20.0, 22.0, 20.0),
			CornerRadius = new CornerRadius(16.0),
			Background = panel,
			BorderBrush = Alpha(accent, 0.45),
			BorderThickness = new Thickness(1.0),
			MinWidth = 340.0,
			MaxWidth = Math.Min(520.0, Math.Max(340.0, area.Width - 80.0)),
			Effect = new DropShadowEffect { BlurRadius = 22.0, ShadowDepth = 4.0, Opacity = 0.45, Color = Colors.Black },
			Child = body,
			Opacity = Motion.Reduced ? 1.0 : 0.0,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = new ScaleTransform(Motion.Reduced ? 1.0 : 0.94, Motion.Reduced ? 1.0 : 0.94)
		};
		window.Content = frame;

		// Окно без системной шапки: перетаскивается за любое пустое место.
		frame.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
		{
			try
			{
				if (e.ButtonState == MouseButtonState.Pressed)
				{
					window.DragMove();
				}
			}
			catch
			{
			}
		};
		window.PreviewKeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				result = escape;
				e.Handled = true;
				window.Close();
			}
			else if (e.Key == Key.C && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
			{
				try
				{
					Clipboard.SetText(caption + Environment.NewLine + Environment.NewLine + message);
				}
				catch
				{
				}
				e.Handled = true;
			}
		};
		window.Loaded += delegate
		{
			Motion.SpringIn(frame);
			window.Activate();
			if (first != null)
			{
				first.Focus();
				Keyboard.Focus(first);
			}
		};
		window.ShowDialog();
		return result;
	}

	private static (string Glyph, Brush Tone) Icon(MessageBoxImage image, Brush accent, Brush danger)
	{
		if (image == MessageBoxImage.Error)
		{
			return ("\uea39", danger);
		}
		if (image == MessageBoxImage.Warning)
		{
			SolidColorBrush amber = new SolidColorBrush(Color.FromRgb(229, 165, 59));
			amber.Freeze();
			return ("\ue7ba", amber);
		}
		if (image == MessageBoxImage.Question)
		{
			return ("\ue897", accent);
		}
		if (image == MessageBoxImage.Information)
		{
			return ("\ue946", accent);
		}
		return ("", accent);
	}

	private static Button MakeButton(string text, bool primary, Brush accent, Brush accentText, Brush card, Brush fg, Brush border)
	{
		// Кольцо вокруг кнопки видно только при фокусе с клавиатуры: понятно, что нажмёт Enter.
		FrameworkElementFactory ring = new FrameworkElementFactory(typeof(Border), "Ring");
		ring.SetValue(Border.BorderThicknessProperty, new Thickness(2.0));
		ring.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
		ring.SetValue(Border.CornerRadiusProperty, new CornerRadius(11.0));
		ring.SetValue(Border.PaddingProperty, new Thickness(2.0));
		FrameworkElementFactory face = new FrameworkElementFactory(typeof(Border), "Bd");
		face.SetValue(Border.BackgroundProperty, primary ? accent : card);
		face.SetValue(Border.BorderBrushProperty, primary ? accent : border);
		face.SetValue(Border.BorderThicknessProperty, new Thickness(1.0));
		face.SetValue(Border.CornerRadiusProperty, new CornerRadius(8.0));
		face.SetValue(Border.PaddingProperty, new Thickness(18.0, 6.0, 18.0, 7.0));
		FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
		presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
		presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		face.AppendChild(presenter);
		ring.AppendChild(face);
		ControlTemplate template = new ControlTemplate(typeof(Button)) { VisualTree = ring };
		Trigger over = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
		over.Setters.Add(new Setter(UIElement.OpacityProperty, 0.86, "Bd"));
		Trigger pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
		pressed.Setters.Add(new Setter(UIElement.OpacityProperty, 0.7, "Bd"));
		Trigger focused = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
		focused.Setters.Add(new Setter(Border.BorderBrushProperty, Alpha(primary ? fg : accent, 0.7), "Ring"));
		template.Triggers.Add(over);
		template.Triggers.Add(pressed);
		template.Triggers.Add(focused);
		return new Button
		{
			Content = text,
			Template = template,
			Foreground = primary ? accentText : fg,
			FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal,
			MinWidth = 96.0,
			Margin = new Thickness(4.0, 0.0, 0.0, 0.0),
			FocusVisualStyle = null,
			Cursor = Cursors.Hand
		};
	}

	private static Brush Find(string key, Brush fallback)
	{
		return (Application.Current?.TryFindResource(key) as Brush) ?? fallback;
	}

	private static Brush Alpha(Brush brush, double opacity)
	{
		Color c = (brush as SolidColorBrush)?.Color ?? Colors.MediumPurple;
		SolidColorBrush result = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255.0 * Math.Clamp(opacity, 0.0, 1.0)), c.R, c.G, c.B));
		result.Freeze();
		return result;
	}

	// Текст сообщения чуть спокойнее заголовка, но заметно ярче подписи: читается на любой палитре.
	private static Brush Mix(Brush main, Brush secondary)
	{
		if (main is not SolidColorBrush a || secondary is not SolidColorBrush b)
		{
			return main;
		}
		SolidColorBrush result = new SolidColorBrush(Color.FromRgb((byte)(a.Color.R + (b.Color.R - a.Color.R) * 0.3), (byte)(a.Color.G + (b.Color.G - a.Color.G) * 0.3), (byte)(a.Color.B + (b.Color.B - a.Color.B) * 0.3)));
		result.Freeze();
		return result;
	}
}
