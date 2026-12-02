using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Colors;
using Metamorph.Core.Models;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// «Витрина рабочего стола»: один скриншот текущего рабочего стола + тонкая рамка в акцентном цвете темы +
// подпись с названием темы и образцами палитры. Без автообновляемой галереи, без публикации и без Reddit —
// только локальный файл PNG и копия в буфер обмена, по минимальной версии, одобренной судом.
internal static class DesktopShowcase
{
	private const int Frame = 18;

	private const int CaptionHeight = 64;

	private const int SwatchSize = 22;

	// Снимает рабочий стол (основной монитор), обводит рамкой и подписывает, сохраняет PNG в %AppData%\Metamorph\showcase
	// и возвращает путь к файлу (или null при ошибке — ошибка пишется в Log, приложение не падает).
	public static string? Capture(ThemeProfile theme)
	{
		try
		{
			Rectangle bounds = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
			using Bitmap desktop = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
			using (Graphics g = Graphics.FromImage(desktop))
			{
				g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
			}
			Color accent = ToGdiColor(theme.Palette.Accent, Color.FromArgb(203, 166, 247));
			using Bitmap framed = Compose(desktop, theme, accent);
			string path = SavePath();
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			framed.Save(path, ImageFormat.Png);
			return path;
		}
		catch (Exception ex)
		{
			Log.Warn("Витрина рабочего стола: " + ex.Message);
			return null;
		}
	}

	// Снимает, сохраняет и дополнительно копирует готовую картинку в буфер обмена — чтобы сразу вставить в Discord/Telegram.
	public static void CaptureAndCopyToClipboard(ThemeProfile? theme)
	{
		if (theme == null)
		{
			return;
		}
		try
		{
			string? path = Capture(theme);
			if (path == null)
			{
				return;
			}
			using Bitmap saved = new Bitmap(path);
			// Копия без удержания файла — Clipboard.SetImage сам владеет переданным Bitmap.
			Clipboard.SetImage(new Bitmap(saved));
			App.Current?.Session?.Announce("📸", "Витрина рабочего стола", "скопирована в буфер обмена");
		}
		catch (Exception ex)
		{
			Log.Warn("Витрина рабочего стола: буфер обмена — " + ex.Message);
		}
	}

	private static Bitmap Compose(Bitmap desktop, ThemeProfile theme, Color accent)
	{
		int width = desktop.Width + Frame * 2;
		int height = desktop.Height + Frame * 2 + CaptionHeight;
		Bitmap canvas = new Bitmap(width, height, PixelFormat.Format32bppArgb);
		using Graphics g = Graphics.FromImage(canvas);
		g.SmoothingMode = SmoothingMode.AntiAlias;
		g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
		using (SolidBrush back = new SolidBrush(Color.FromArgb(255, 18, 18, 24)))
		{
			g.FillRectangle(back, 0, 0, width, height);
		}
		g.DrawImage(desktop, Frame, Frame, desktop.Width, desktop.Height);
		using (Pen border = new Pen(accent, 6.0f))
		{
			g.DrawRectangle(border, Frame - 3, Frame - 3, desktop.Width + 6, desktop.Height + 6);
		}
		int captionTop = Frame * 2 + desktop.Height;
		using (Font nameFont = new Font("Segoe UI", 16.0f, System.Drawing.FontStyle.Bold))
		using (SolidBrush textBrush = new SolidBrush(Color.White))
		{
			g.DrawString(theme.Name.Length > 0 ? theme.Name : "Metamorph", nameFont, textBrush, Frame, captionTop + 12.0f);
		}
		string[] swatches = { theme.Palette.Background, theme.Palette.Accent, theme.Palette.Accent2, theme.Palette.Red, theme.Palette.Green, theme.Palette.Yellow };
		int x = width - Frame - swatches.Length * (SwatchSize + 6);
		int y = captionTop + (CaptionHeight - SwatchSize) / 2;
		foreach (string hex in swatches)
		{
			Color c = ToGdiColor(hex, Color.Gray);
			using (SolidBrush swatchBrush = new SolidBrush(c))
			{
				g.FillEllipse(swatchBrush, x, y, SwatchSize, SwatchSize);
			}
			x += SwatchSize + 6;
		}
		return canvas;
	}

	private static Color ToGdiColor(string? hex, Color fallback)
	{
		if (!Rgba.TryParse(hex, out Rgba c))
		{
			return fallback;
		}
		return Color.FromArgb(c.A, c.R, c.G, c.B);
	}

	// Используем тот же путь по умолчанию, что строит AppPaths (App.Current.Services.Paths.Root доступен только из
	// контекста с готовым App — а этот метод вызывается и из статических мест, поэтому берём общий путь независимо).
	private static string SavePath()
	{
		string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Metamorph", "showcase");
		return Path.Combine(root, "metamorph-showcase-" + DateTime.Now.ToString("yyyy-MM-dd-HHmmss") + ".png");
	}
}
