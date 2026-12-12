using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Metamorph.Core.Localization;

namespace Metamorph.App.Views;

/// <summary>
/// Поиск по настройкам (2.0, D3). Вкладка — длинный столбец: заголовок раздела (стиль SectionHeader) и элементы до
/// следующего заголовка. Раздел виден, если запрос есть в его заголовке или в подписях (тексты, галочки, кнопки, списки);
/// заголовок совпавшего раздела подсвечивается, свёрнутые подразделы с совпадением раскрываются.
/// Тексты собираются один раз после построения вкладки, на нажатие клавиши — только сравнение строк.
/// </summary>
internal static class SettingsSearch
{
	internal sealed class Section
	{
		public TextBlock? Header;
		public readonly List<UIElement> Members = new List<UIElement>();
		public readonly List<(Expander Expander, string Text)> Expanders = new List<(Expander, string)>();
		public string Text = "";
	}

	private static bool _strings;

	private static Brush? _highlight;

	public static void EnsureStrings()
	{
		if (_strings)
		{
			return;
		}
		_strings = true;
		Loc.AddEnglish(
			("🔍 Поиск по настройкам", "🔍 Search settings"),
			("Показывает только разделы, где заголовок или подпись содержит текст", "Shows only the sections whose title or labels contain the text"));
	}

	/// <summary>Разбить вкладку на разделы. skip — сколько первых элементов (строка поиска, кнопка «Сохранить») не трогать.</summary>
	public static Section[] Collect(Panel root, int skip)
	{
		List<Section> list = new List<Section>();
		Section current = new Section();
		StringBuilder text = new StringBuilder();
		void Close()
		{
			current.Text = text.ToString().ToLower(CultureInfo.CurrentCulture);
			list.Add(current);
			text.Clear();
		}
		void Visit(UIElement element)
		{
			if (IsHeader(element))
			{
				Close();
				current = new Section { Header = (TextBlock)element };
				text.Append(' ').Append(((TextBlock)element).Text);
				return;
			}
			// Разделы «Плюс», «Режим экономии» и т. п. приходят одной панелью со своими заголовками — раскрываем её.
			if (element is StackPanel panel && panel.Children.OfType<UIElement>().Any(IsHeader))
			{
				foreach (UIElement child in panel.Children.OfType<UIElement>().ToList())
				{
					Visit(child);
				}
				return;
			}
			current.Members.Add(element);
			AppendText(element, text);
			CollectExpanders(element, current);
		}
		List<UIElement> items = root.Children.OfType<UIElement>().ToList();
		for (int i = Math.Max(0, skip); i < items.Count; i++)
		{
			Visit(items[i]);
		}
		Close();
		return list.Where(s => s.Header != null || s.Members.Count > 0).ToArray();
	}

	public static void Filter(Section[] sections, string query)
	{
		string q = (query ?? "").Trim().ToLower(CultureInfo.CurrentCulture);
		bool searching = q.Length > 0;
		foreach (Section s in sections)
		{
			// Вводный текст до первого заголовка при поиске прячется, совпадения ищутся по разделам.
			bool visible = !searching || (s.Header != null && s.Text.Contains(q, StringComparison.Ordinal));
			Visibility v = visible ? Visibility.Visible : Visibility.Collapsed;
			if (s.Header != null)
			{
				s.Header.Visibility = v;
				if (searching && visible)
				{
					s.Header.Background = Highlight();
				}
				else
				{
					s.Header.ClearValue(TextBlock.BackgroundProperty);
				}
			}
			foreach (UIElement member in s.Members)
			{
				member.Visibility = v;
			}
			if (searching && visible)
			{
				foreach ((Expander expander, string text) in s.Expanders)
				{
					if (text.Contains(q, StringComparison.Ordinal))
					{
						expander.IsExpanded = true;
					}
				}
			}
		}
	}

	private static bool IsHeader(UIElement element)
	{
		if (element is not TextBlock t || t.Style == null)
		{
			return false;
		}
		return ReferenceEquals(t.Style, Application.Current?.TryFindResource("SectionHeader"));
	}

	private static void CollectExpanders(DependencyObject node, Section section)
	{
		if (node is Expander expander)
		{
			StringBuilder sb = new StringBuilder();
			AppendText(expander, sb);
			section.Expanders.Add((expander, sb.ToString().ToLower(CultureInfo.CurrentCulture)));
		}
		foreach (object child in LogicalTreeHelper.GetChildren(node))
		{
			if (child is DependencyObject d)
			{
				CollectExpanders(d, section);
			}
		}
	}

	// Подписи: TextBlock, строковое содержимое кнопок/галочек, заголовки разделов-раскрывашек, пункты списков.
	// Введённые пользователем значения (TextBox) не ищем.
	private static void AppendText(object node, StringBuilder sb)
	{
		switch (node)
		{
		case string s:
			sb.Append(' ').Append(s);
			return;
		case TextBox:
			return;
		case TextBlock t:
			sb.Append(' ').Append(t.Text);
			break;
		}
		if (node is FrameworkElement fe && fe.ToolTip is string tip)
		{
			sb.Append(' ').Append(tip);
		}
		if (node is DependencyObject d)
		{
			foreach (object child in LogicalTreeHelper.GetChildren(d))
			{
				AppendText(child, sb);
			}
		}
	}

	private static Brush Highlight()
	{
		if (_highlight != null)
		{
			return _highlight;
		}
		Color c = Colors.MediumPurple;
		if (Application.Current?.TryFindResource("AccentBrush") is SolidColorBrush accent)
		{
			c = accent.Color;
		}
		SolidColorBrush b = new SolidColorBrush(Color.FromArgb(0x40, c.R, c.G, c.B));
		b.Freeze();
		_highlight = b;
		return b;
	}
}
