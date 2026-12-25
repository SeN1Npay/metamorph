using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Metamorph.App.Desktop.Effects;
using Metamorph.Core.Models;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.UiTests;

// Визуализатор рабочего стола во всех видах и местах под плотный звук, как у громкой музыки.
// С MM_SHOTS кадры сохраняются как visual-<тема>.jpg, с MM_BG фоном берётся картинка обоев.
public class VisualizerUiSmokeTests
{
	[Theory]
	[InlineData("sakura")]
	[InlineData("gruvbox-light")]
	public void EveryStyleDrawsSoundAndStaysInPlace(string id)
	{
		UiThread.Run(() =>
		{
			DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
			while (dir != null && !File.Exists(Path.Combine(dir.FullName, "themes", id + ".json")))
			{
				dir = dir.Parent;
			}
			ThemeProfile theme = ThemeJson.Deserialize(File.ReadAllText(Path.Combine(dir!.FullName, "themes", id + ".json")));
			EffectColors colors = EffectColors.From(theme.Palette);
			string? picture = Environment.GetEnvironmentVariable("MM_BG");
			Brush back = !string.IsNullOrEmpty(picture) && File.Exists(picture)
				? new ImageBrush(new BitmapImage(new Uri(picture)))
				: new LinearGradientBrush(Color.FromRgb(26, 30, 44), Color.FromRgb(92, 88, 100), 90.0);
			DrawingVisual sheet = new DrawingVisual();
			using (DrawingContext dc = sheet.RenderOpen())
			{
				int n = 0;
				foreach (VisualizerPlacement place in new[] { VisualizerPlacement.Center, VisualizerPlacement.Bottom })
				{
					foreach (VisualizerStyle style in Enum.GetValues<VisualizerStyle>())
					{
						VisualizerPainter painter = new VisualizerPainter(new DesktopVisualizerSettings { Style = style, Placement = place });
						painter.Layout(new Size(1920.0, 1080.0), new Rect(0.0, 0.0, 1920.0, 1000.0), colors);
						Play(painter, 3.0);
						DrawingVisual frame = new DrawingVisual();
						using (DrawingContext f = frame.RenderOpen())
						{
							painter.Draw(f, 1.0);
						}
						Rect box = frame.ContentBounds;
						Assert.True(box.Height > 40.0, $"{id} {style} {place}: звук не нарисован, {box}");
						Assert.True(box.Top > 100.0 && box.Bottom < 1080.0, $"{id} {style} {place}: вышел за экран, {box}");
						// Крупно: кусок экрана вокруг визуализатора.
						double top = place == VisualizerPlacement.Bottom && style != VisualizerStyle.Ring ? 880.0 : 540.0;
						dc.PushTransform(new TranslateTransform(n % 2 * 960.0, n / 2 * 400.0));
						dc.PushClip(new RectangleGeometry(new Rect(0.0, 0.0, 960.0, 400.0)));
						dc.PushTransform(new MatrixTransform(0.8, 0.0, 0.0, 0.8, 480.0 - 960.0 * 0.8, 200.0 - top * 0.8));
						dc.DrawRectangle(back, null, new Rect(0.0, 0.0, 1920.0, 1080.0));
						dc.DrawDrawing(frame.Drawing);
						dc.Pop();
						dc.Pop();
						dc.Pop();
						n++;
					}
				}
			}
			string? folder = Environment.GetEnvironmentVariable("MM_SHOTS");
			if (!string.IsNullOrEmpty(folder))
			{
				RenderTargetBitmap image = new RenderTargetBitmap(1920, 1600, 96.0, 96.0, PixelFormats.Pbgra32);
				image.Render(sheet);
				JpegBitmapEncoder encoder = new JpegBitmapEncoder { QualityLevel = 88 };
				encoder.Frames.Add(BitmapFrame.Create(image));
				using FileStream stream = File.Create(Path.Combine(folder, "visual-" + id + ".jpg"));
				encoder.Save(stream);
			}
		});
	}

	// Громкая музыка: почти ровная полка, на ней бас на каждую долю и плавающие ноты.
	private static void Play(VisualizerPainter painter, double seconds)
	{
		float[] raw = new float[48];
		Random random = new Random(3);
		for (double t = 0.0; t < seconds; t += 1.0 / 30.0)
		{
			double beat = Math.Exp(-(t % 0.48) * 6.0);
			for (int i = 0; i < raw.Length; i++)
			{
				double x = (double)i / raw.Length;
				double note = Math.Exp(-Math.Pow((i - 20.0 - 9.0 * Math.Sin(t * 1.3)) / 1.3, 2.0)) + Math.Exp(-Math.Pow((i - 33.0 + 5.0 * Math.Sin(t * 2.1)) / 1.2, 2.0));
				double v = 0.62 - 0.22 * x + 0.3 * beat * Math.Max(0.0, 1.0 - x * 4.0) + 0.25 * note + (random.NextDouble() - 0.5) * 0.22;
				raw[i] = (float)Math.Clamp(v, 0.0, 1.0);
			}
			painter.Bands.Update(raw, 1.0 / 30.0);
			painter.Advance(1.0 / 30.0);
		}
	}
}
