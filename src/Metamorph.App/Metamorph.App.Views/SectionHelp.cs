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
		["themes"] = "Готовые темы оформления. Выберите тему и нажмите «Применить». «Вернуть исходный вид» откатывает Windows к состоянию до Metamorph.\nCtrl+Alt+T — следующая тема, Ctrl+Alt+Shift+R — случайная.",
		["wallpaper"] = "Обои: картинки, GIF и видео, библиотека и расписание по времени суток.\nCtrl+Alt+W — следующие обои, Ctrl+Alt+Shift+P — пауза анимированных обоев.",
		["mascot"] = "Мета-тян: характер, реплики, языковая модель и Telegram-бот.\nCtrl+Alt+A — открыть помощника.",
		["editor"] = "Редактор текущей темы: цвета, панель, док, остров, шрифт, курсор. Изменения видны сразу после «Применить».",
		["gallery"] = "Каталог тем из интернета. Тема проверяется по SHA-256 перед установкой.",
		["music"] = "Яндекс Музыка, локальные файлы и настройки Metamorph Плюс (звуки, история буфера, экран покоя).\nCtrl+Alt+Space — пауза, Ctrl+Alt+Left/Right — треки.",
		["reminders"] = "Напоминания и будильники. Можно писать по-русски: «через 10 минут чай».\nCtrl+Alt+R — быстрое напоминание.",
		["tasks"] = "Список дел. Задачи хранятся только на этом компьютере.",
		["cleaner"] = "MetaCleaner: очистка временных файлов и управление автозагрузкой. Перед удалением показывается список.",
		["settings"] = "Горячие клавиши, автозапуск, обновления, язык, удалённая помощь.\nF1 — все горячие клавиши, Ctrl+K — поиск команд и разделов."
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
		help.Click += delegate
		{
			MessageBox.Show(Window.GetWindow(help), Loc.T(text), Loc.T("Справка") + " — " + Loc.T(TitleOf(tab)), MessageBoxButton.OK, MessageBoxImage.Information);
		};
		grid.Children.Add(help);
		tab.Content = grid;
		tab.Tag = "help";
	}

	private static string TitleOf(TabItem tab)
	{
		return tab.Header?.ToString() ?? "Metamorph";
	}
}