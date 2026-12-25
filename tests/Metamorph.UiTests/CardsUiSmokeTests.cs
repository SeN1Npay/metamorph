using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Metamorph.App.Desktop.Cards;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Desktop;
using Metamorph.Core.Models;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.UiTests;

// Все карточки рабочего стола на одном листе в каждой теме. С переменной MM_SHOTS лист сохраняется как cards-<тема>.png.
public class CardsUiSmokeTests
{
	[Fact]
	public void CardsBuildAndDrawInEveryTheme()
	{
		UiThread.Run(() =>
		{
			_ = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
			DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
			while (dir != null && !File.Exists(Path.Combine(dir.FullName, "themes", "sakura.json")))
			{
				dir = dir.Parent;
			}
			string temp = Path.Combine(Path.GetTempPath(), "mm-cards-" + Guid.NewGuid().ToString("N") + ".json");
			try
			{
				foreach (string file in Directory.GetFiles(Path.Combine(dir!.FullName, "themes"), "*.json").OrderBy(f => f))
				{
					ThemeProfile theme = ThemeJson.Deserialize(File.ReadAllText(file));
					Sheet(theme, new CardDataStore(temp));
				}
			}
			finally
			{
				File.Delete(temp);
			}
		});
	}

	private static void Sheet(ThemeProfile profile, CardDataStore data)
	{
		CardTheme theme = new CardTheme(profile);
		CardContext context = new CardContext(theme, profile, null!, data);
		WrapPanel page = new WrapPanel { Width = 1230.0, Background = new LinearGradientBrush(Color.FromRgb(60, 70, 90), Color.FromRgb(20, 22, 30), 60.0) };
		string[] kinds = { "clock", "weather", "system", "media", "quote", "weather", "calendar", "pomodoro", "pomodoro", "todo", "todo", "note", "media" };
		for (int i = 0; i < kinds.Length; i++)
		{
			CardSettings settings = new CardSettings { Kind = kinds[i] };
			settings.Options["seconds"] = "true";
			settings.Options["id"] = "t" + i;
			if (i == 10)
			{
				data.SetTodos(CardDataStore.KeyOf(settings), new[] { ("Купить билеты", true), ("Позвонить маме", true), ("Дописать отчёт", false), ("Полить цветы", false) }.Select(t => new CardTodo { Text = t.Item1, Done = t.Item2 }).ToList());
			}
			if (i == 11)
			{
				data.SetNote(CardDataStore.KeyOf(settings), "Код от домофона у соседей\nЗабрать посылку до пятницы");
			}
			(double w, double h) = CardLayout.DefaultSize(kinds[i]);
			CardView view = CardView.Create(kinds[i], context, settings);
			FrameworkElement content = view.Build(w, h);
			switch (view)
			{
			case WeatherCard weather:
				weather.Preview(i == 1 ? new WeatherNow(-8.0, 73, 20.0, false, "Кемерово") : new WeatherNow(21.0, 2, 8.0, false, "Кемерово"));
				break;
			case MediaCard media when i == 12:
				// Яркая обложка, длинное название, пауза в начале трека.
				media.Preview(new MediaDetails("LUNATIC (Ultra Slowed + Reverb) [Extended Mix]", "Casap", "LUNATIC", false, "y", TimeSpan.FromSeconds(10.0), TimeSpan.FromSeconds(187.0)), Cover(bright: true));
				break;
			case MediaCard media:
				media.Preview(new MediaDetails("Лютики (Remix)", "Луна, Izzamuzzic", "Ночь", true, "x", TimeSpan.FromSeconds(84.0), TimeSpan.FromSeconds(200.0)), Cover());
				break;
			case SystemCard system:
				for (int k = 0; k < 50; k++)
				{
					system.Apply(new SensorSnapshot(18.0 + 14.0 * Math.Sin(k * 0.5) + k % 7, 30.0 + 25.0 * Math.Sin(k * 0.21), 11.8, 32.0, (uint)(48 + k / 8), 18000.0, 3000.0, null, false, DateTime.Now));
				}
				break;
			case PomodoroCard pomodoro when i == 8:
				pomodoro.Preview(0.55, rest: false);
				break;
			}
			page.Children.Add(new Border
			{
				Width = w,
				Height = h,
				Margin = new Thickness(8.0),
				Background = theme.Surface,
				Child = content,
				Clip = new RectangleGeometry(new Rect(0.0, 0.0, w, h), theme.Radius, theme.Radius)
			});
		}
		page.Measure(new Size(1230.0, 1300.0));
		page.Arrange(new Rect(0.0, 0.0, 1230.0, page.DesiredSize.Height));
		UiThread.Flush();
		page.UpdateLayout();
		RenderTargetBitmap image = new RenderTargetBitmap(1230, (int)page.ActualHeight, 96.0, 96.0, PixelFormats.Pbgra32);
		image.Render(page);
		byte[] a = new byte[4];
		byte[] b = new byte[4];
		image.CopyPixels(new Int32Rect(40, 20, 1, 1), a, 4, 0);
		image.CopyPixels(new Int32Rect(40, 190, 1, 1), b, 4, 0);
		Assert.False(a.SequenceEqual(b), profile.Id + ": подложка часов не нарисована");
		string? folder = Environment.GetEnvironmentVariable("MM_SHOTS");
		if (!string.IsNullOrEmpty(folder))
		{
			JpegBitmapEncoder encoder = new JpegBitmapEncoder { QualityLevel = 90 };
			encoder.Frames.Add(BitmapFrame.Create(image));
			using FileStream stream = File.Create(Path.Combine(folder, "cards-" + profile.Id + ".jpg"));
			encoder.Save(stream);
		}
	}

	private static BitmapSource Cover(bool bright = false)
	{
		DrawingVisual v = new DrawingVisual();
		using (DrawingContext dc = v.RenderOpen())
		{
			dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(20, 60, 190), Color.FromRgb(120, 190, 255), 50.0), null, new Rect(0.0, 0.0, 200.0, 200.0));
			dc.DrawEllipse(Brushes.White, null, new Point(120.0, 90.0), 40.0, 52.0);
			for (int i = 0; bright && i < 12; i++)
			{
				dc.DrawRectangle(i % 2 == 0 ? Brushes.Cyan : Brushes.White, null, new Rect(i * 17.0, 20.0 + i % 3 * 20.0, 11.0, 150.0));
			}
		}
		RenderTargetBitmap b = new RenderTargetBitmap(200, 200, 96.0, 96.0, PixelFormats.Pbgra32);
		b.Render(v);
		b.Freeze();
		return b;
	}
}
