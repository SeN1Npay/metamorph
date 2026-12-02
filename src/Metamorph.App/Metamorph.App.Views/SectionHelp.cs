using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Metamorph.Core.Localization;

namespace Metamorph.App.Views;

/// <summary>
/// Кнопка «?» в правом верхнем углу вкладки: 2–3 строки о том, что здесь есть и какие клавиши работают.
/// Без туров и всплывающих подсказок поверх других окон — справка только по нажатию.
/// </summary>
internal static class SectionHelp
{
	public static readonly IReadOnlyDictionary<string, string> Texts = new Dictionary<string, string>
	{
		["home"] = "Главная: приветствие, текущая тема и быстрые переключатели. Имя задаётся в «Настройки» → «Профиль».\nAlt+Space — лаунчер, F1 — все горячие клавиши.",		["themes"] = "Готовые темы оформления. Выберите тему и нажмите «Применить». «Вернуть исходный вид» откатывает Windows к состоянию до Metamorph.\nCtrl+Alt+T — следующая тема, Ctrl+Alt+Shift+R — случайная.",
		["wallpaper"] = "Обои: картинки, GIF и видео, библиотека и расписание по времени суток.\nCtrl+Alt+W — следующие обои, Ctrl+Alt+Shift+P — пауза анимированных обоев.",
		["mascot"] = "Мета-тян: характер, реплики, языковая модель и Telegram-бот.\nCtrl+Alt+A — открыть помощника.",
		["editor"] = "Редактор текущей темы: цвета, панель, док, остров, шрифт, курсор. Изменения видны сразу после «Применить».",
		["gallery"] = "Каталог тем из интернета. Тема проверяется по SHA-256 перед установкой.",
		["music"] = "Яндекс Музыка, локальные файлы и настройки Metamorph Плюс (звуки, история буфера, экран покоя).\nCtrl+Alt+Space — пауза, Ctrl+Alt+Left/Right — треки.",
		["reminders"] = "Напоминания и будильники. Можно писать по-русски: «через 10 минут чай».\nCtrl+Alt+R — быстрое напоминание.",
		["tasks"] = "Список дел. Задачи хранятся только на этом компьютере.",
		["cleaner"] = "MetaCleaner: очистка временных файлов и управление автозагрузкой. Перед удалением показывается список.",
		["settings"] = "Горячие клавиши, автозапуск, обновления, язык, удалённая помощь.\nF1 — все горячие клавиши, Alt+Space — поиск команд и разделов."
	};

	/// <summary>Оборачивает содержимое вкладки в сетку с кнопкой «?» поверх, в правом верхнем углу.</summary>
	public static void Attach(TabItem? tab, string id)
	{
		if (tab == null || !Texts.TryGetValue(id, out string? text) || tab.Content is not UIElement content || tab.Tag as string == "help")
		{
			return;
		}
		tab.Content = null;
		Grid grid = new Grid();
		grid.Children.Add(content);
		Button help = new Button
		{
			Content = "?",
			Width = 26.0,
			Height = 26.0,
			Padding = new Thickness(0.0),
			FontWeight = FontWeights.Bold,
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0.0, 6.0, 10.0, 0.0),
			Cursor = System.Windows.Input.Cursors.Hand,
			ToolTip = Loc.T(text)
		};
		help.SetResourceReference(Control.BackgroundProperty, "CardBrush");
		help.SetResourceReference(Control.ForegroundProperty, "TextBrush");
		help.SetResourceReference(Control.BorderBrushProperty, "AccentBrush");
		// Справка — всплывающая карточка прямо под кнопкой (не отдельное окно): закрывается кликом мимо или Esc.
		TextBlock body = new TextBlock { Text = Loc.T(text), TextWrapping = TextWrapping.Wrap, MaxWidth = 360.0 };
		body.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		TextBlock head = new TextBlock { Text = Loc.T("Справка") + " — " + TitleOf(tab), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0.0, 0.0, 0.0, 6.0) };
		head.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
		StackPanel panel = new StackPanel();
		panel.Children.Add(head);
		panel.Children.Add(body);
		Border card = new Border { Child = panel, Padding = new Thickness(14.0, 10.0, 14.0, 12.0), CornerRadius = new CornerRadius(8.0), BorderThickness = new Thickness(1.0) };
		card.SetResourceReference(Border.BackgroundProperty, "CardBrush");
		card.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
		System.Windows.Controls.Primitives.Popup popup = new System.Windows.Controls.Primitives.Popup
		{
			Child = card,
			PlacementTarget = help,
			Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
			HorizontalOffset = -330.0,
			VerticalOffset = 4.0,
			StaysOpen = false,
			AllowsTransparency = true
		};
		help.Click += delegate
		{
			popup.IsOpen = !popup.IsOpen;
		};
		System.Windows.Automation.AutomationProperties.SetName(help, Loc.T("Справка"));
		grid.Children.Add(help);
		tab.Content = grid;
		tab.Tag = "help";
	}

	private static string TitleOf(TabItem tab)
	{
		return tab.Header is IconHeader ih ? ih.Text : tab.Header?.ToString() ?? "Metamorph";
	}
}