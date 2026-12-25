using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Metamorph.App.Infrastructure;
using Metamorph.App.Views;
using Metamorph.Core.Models;
using Xunit;

namespace Metamorph.UiTests;

// Сцена и стили окна в палитре каждой встроенной темы. С переменной MM_SHOTS картинки сохраняются в эту папку.
public class StageUiSmokeTests
{
	private static string ThemesFolder()
	{
		DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
		while (dir != null && !File.Exists(Path.Combine(dir.FullName, "themes", "sakura.json")))
		{
			dir = dir.Parent;
		}
		return Path.Combine(dir!.FullName, "themes");
	}

	[Fact]
	public void StageDrawsInEveryTheme()
	{
		UiThread.Run(() =>
		{
			Application app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
			ResourceDictionary styles = ModernStyles.Create();
			app.Resources.MergedDictionaries.Add(styles);
			try
			{
				foreach (string file in Directory.GetFiles(ThemesFolder(), "*.json").OrderBy(f => f))
				{
					ThemeProfile theme = ThemeJson.Deserialize(File.ReadAllText(file));
					ThemeWindowColors.Apply(theme.Palette);
					Grid page = Page(theme);
					page.Measure(new Size(900.0, 560.0));
					page.Arrange(new Rect(0.0, 0.0, 900.0, 560.0));
					UiThread.Flush();
					page.UpdateLayout();
					RenderTargetBitmap image = new RenderTargetBitmap(900, 560, 96.0, 96.0, PixelFormats.Pbgra32);
					image.Render(page);
					byte[] pixel = new byte[4];
					image.CopyPixels(new Int32Rect(450, 100, 1, 1), pixel, 4, 0);
					Assert.True(pixel[3] == 255, theme.Id + ": сцена не нарисована");
					Save(image, theme.Id);
				}
			}
			finally
			{
				ThemeWindowColors.Apply(null);
				app.Resources.MergedDictionaries.Remove(styles);
			}
		});
	}

	private static Grid Page(ThemeProfile theme)
	{
		Grid page = new Grid { Width = 900.0, Height = 560.0 };
		StageBackdrop stage = new StageBackdrop();
		stage.Show(theme);
		page.Children.Add(stage);
		StackPanel poster = new StackPanel { Margin = new Thickness(30.0, 24.0, 0.0, 0.0) };
		TextBlock name = new TextBlock { Text = theme.Name, FontSize = 54.0 };
		name.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
		name.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		TextBlock quiet = new TextBlock { Text = "Внешний вид", FontSize = 18.0 };
		quiet.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
		quiet.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
		poster.Children.Add(quiet);
		poster.Children.Add(name);
		page.Children.Add(poster);
		StackPanel content = new StackPanel { Margin = new Thickness(30.0, 22.0, 30.0, 0.0) };
		content.Children.Add(Ui.Hint("Подпись на листе: второстепенный текст должен читаться."));
		WrapPanel row = new WrapPanel { Margin = new Thickness(0.0, 12.0, 0.0, 12.0) };
		row.Children.Add(Ui.Button("Применить тему", () => { }, primary: true));
		row.Children.Add(Ui.Button("Удиви меня", () => { }));
		CheckBox check = new CheckBox { Content = "Показывать док", IsChecked = true, VerticalAlignment = VerticalAlignment.Center };
		row.Children.Add(check);
		content.Children.Add(row);
		content.Children.Add(Ui.Tile(Ui.Hint("Плитка на листе")));
		Border sheet = new Border { CornerRadius = new CornerRadius(26.0, 26.0, 0.0, 0.0), Margin = new Thickness(0.0, 330.0, 0.0, 0.0), Child = content };
		sheet.SetResourceReference(Border.BackgroundProperty, "PanelBrush");
		page.Children.Add(sheet);
		return page;
	}

	private static void Save(BitmapSource image, string id)
	{
		string? folder = Environment.GetEnvironmentVariable("MM_SHOTS");
		if (string.IsNullOrEmpty(folder))
		{
			return;
		}
		JpegBitmapEncoder encoder = new JpegBitmapEncoder { QualityLevel = 85 };
		encoder.Frames.Add(BitmapFrame.Create(image));
		using FileStream stream = File.Create(Path.Combine(folder, id + ".jpg"));
		encoder.Save(stream);
	}
}
