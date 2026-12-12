using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;

namespace Metamorph.App.Views;

internal static class Ui
{
	// Английские переводы строк, добавленных во вкладки поверх общего словаря (регистрируются один раз).
	static Ui()
	{
		Loc.AddEnglish(
			("Внешность", "Appearance"),
			("🎮 Игры с Метой", "🎮 Games with Meta"),
			("🧩 Редактировать рабочий стол (карточки)", "🧩 Edit desktop (cards)"),
			("Отвязать владельца Telegram? Бот перестанет отвечать вам, пока вы не привяжете его заново кодом.", "Unlink the Telegram owner? The bot will stop answering you until you pair it again with a code."),
			("Владелец Telegram отвязан", "Telegram owner unlinked"),
			("Введите адрес галереи (index.json) или выберите файл кнопкой «Файл…».", "Enter the gallery address (index.json) or pick a file with \"File…\"."),
			("Тема «{0}» уже сохранена. Перезаписать её?", "Theme \"{0}\" is already saved. Overwrite it?"),
			("Да — перезаписать, Нет — сохранить копией, Отмена — ничего не делать.", "Yes — overwrite, No — save as a copy, Cancel — do nothing."),
			("Идентификатор задаётся автоматически. Чтобы получить новую тему, нажмите «Сохранить как свою» → «Нет» (сохранить копией).", "The ID is assigned automatically. To get a new theme, click \"Save as my own\" → \"No\" (save as a copy)."),
			("В редакторе есть несохранённые правки. Открыть импортированную тему и потерять их?", "The editor has unsaved changes. Open the imported theme and lose them?"),
			("Убрать «{0}» из «Моих обоев»?", "Remove \"{0}\" from \"My wallpapers\"?"),
			("Копия файла в библиотеке Metamorph будет удалена.", "The copy in the Metamorph library will be deleted."),
			("Сам файл на диске останется.", "The original file on disk stays."),
			("Не удалось открыть папку: ", "Could not open the folder: "),
			("Не удалось показать в проводнике: ", "Could not show in Explorer: "));
	}

	public static Brush Res(string key)
	{
		return (Brush)Application.Current.FindResource(key);
	}

	public static TextBlock Header(string text)
	{
		return new TextBlock
		{
			Text = Loc.T(text),
			Style = (Style)Application.Current.FindResource("SectionHeader")
		};
	}

	public static TextBlock Hint(string text)
	{
		return new TextBlock
		{
			Text = Loc.T(text),
			Foreground = Res("SubTextBrush"),
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 2.0, 0.0, 6.0)
		};
	}

	public static TextBlock Label(string text, double width = 220.0)
	{
		return new TextBlock
		{
			Text = Loc.T(text),
			Width = width,
			VerticalAlignment = VerticalAlignment.Center,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 0.0, 10.0, 0.0)
		};
	}

	public static Button Button(string text, Action click, bool primary = false)
	{
		Action click2 = click;
		Button button = new Button
		{
			Content = Loc.T(text),
			Margin = new Thickness(0.0, 0.0, 8.0, 8.0)
		};
		if (primary)
		{
			button.Style = (Style)Application.Current.FindResource("PrimaryButton");
		}
		button.Click += delegate
		{
			click2();
		};
		return button;
	}

	public static DockPanel Row(string label, UIElement editor, string? tooltip = null, double labelWidth = 220.0)
	{
		DockPanel obj = new DockPanel
		{
			Margin = new Thickness(0.0, 3.0, 0.0, 3.0),
			LastChildFill = true
		};
		TextBlock textBlock = Label(label, labelWidth);
		if (tooltip != null)
		{
			textBlock.ToolTip = Loc.T(tooltip);
		}
		DockPanel.SetDock(textBlock, System.Windows.Controls.Dock.Left);
		obj.Children.Add(textBlock);
		obj.Children.Add(editor);
		return obj;
	}

	/// <summary>Строка настройки: заголовок, пояснение мелким текстом и переключатель справа.</summary>
	public static DockPanel SettingRow(string title, string? hint, bool value, Action<bool> changed)
	{
		ToggleSwitch sw = new ToggleSwitch(value);
		sw.Toggled += changed;
		System.Windows.Automation.AutomationProperties.SetName(sw, Loc.T(title));
		DockPanel row = new DockPanel { Margin = new Thickness(0.0, 4.0, 0.0, 8.0), LastChildFill = true };
		DockPanel.SetDock(sw, System.Windows.Controls.Dock.Right);
		row.Children.Add(sw);
		StackPanel texts = new StackPanel { Margin = new Thickness(0.0, 0.0, 12.0, 0.0) };
		TextBlock t = new TextBlock { Text = Loc.T(title), TextWrapping = TextWrapping.Wrap };
		t.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		texts.Children.Add(t);
		if (!string.IsNullOrWhiteSpace(hint))
		{
			TextBlock h = new TextBlock { Text = Loc.T(hint), TextWrapping = TextWrapping.Wrap, FontSize = 11.5 };
			h.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
			texts.Children.Add(h);
		}
		row.Children.Add(texts);
		return row;
	}
	public static Border Card(UIElement child)
	{
		return new Border
		{
			Background = Res("PanelBrush"),
			CornerRadius = new CornerRadius(14.0),
			Padding = new Thickness(20.0),
			Child = child
		};
	}

	public static TextBox TextBox(string? text, double width = double.NaN)
	{
		return new TextBox
		{
			Text = (text ?? ""),
			Width = width,
			HorizontalAlignment = (double.IsNaN(width) ? HorizontalAlignment.Stretch : HorizontalAlignment.Left)
		};
	}

	// Подтверждение необратимого действия: «Да/Нет», по умолчанию «Нет». Владелец — окно, в котором лежит элемент.
	// Текст передаётся уже локализованным (Loc.T/Loc.F на стороне вызывающего).
	public static bool Confirm(DependencyObject? owner, string message)
	{
		Window? window = ((owner != null) ? Window.GetWindow(owner) : null);
		MessageBoxResult result = ((window != null) ? MetaDialog.Show(window, message, "Metamorph", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) : MetaDialog.Show(message, "Metamorph", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No));
		return result == MessageBoxResult.Yes;
	}

	// Сворачиваемый раздел: заголовок в стиле SectionHeader, цвета — из ресурсов окна (тема Expander по умолчанию — чёрный текст).
	public static Expander Section(string header, UIElement content, bool expanded = false)
	{
		return new Expander
		{
			Header = Ui.Header(header),
			Content = content,
			IsExpanded = expanded,
			Foreground = Res("TextBrush"),
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
	}

	// Подпись для CheckBox.Content с переносом длинного текста.
	public static TextBlock WrapText(string text)
	{
		return new TextBlock
		{
			Text = Loc.T(text),
			TextWrapping = TextWrapping.Wrap
		};
	}
}
