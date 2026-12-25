using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Metamorph.App.Views;

/// <summary>Заголовок вкладки: значок Segoe MDL2 + текст вместо эмодзи. ToString() возвращает текст — поиск по заголовкам продолжает работать.</summary>
internal sealed class IconHeader : StackPanel
{
	public string Text { get; }

	public IconHeader(string glyph, string text)
	{
		Text = text;
		Orientation = Orientation.Horizontal;
		Children.Add(new TextBlock
		{
			Text = glyph,
			FontFamily = new FontFamily("Segoe MDL2 Assets"),
			FontSize = 15.0,
			Width = 27.0,
			Margin = new Thickness(0.0, 1.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		});
		Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
	}

	public override string ToString()
	{
		return Text;
	}

	/// <summary>Ставит значок и id раздела (Uid) на вкладку.</summary>
	public static void Apply(TabItem? tab, string id, string glyph, string text)
	{
		if (tab == null)
		{
			return;
		}
		tab.Uid = id;
		tab.Header = new IconHeader(glyph, text);
		// Экранные дикторы и автоматизация читают название вкладки, а не «TabItem Header».
		System.Windows.Automation.AutomationProperties.SetName(tab, text);
	}
}