using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Metamorph.App.Infrastructure;
using Metamorph.App.Music;
using Metamorph.App.Reminders;

namespace Metamorph.App.Plus;

// «Что нового»: один раз после обновления, карточки с функциями и сочетаниями клавиш.
internal sealed class WhatsNewWindow : Window
{
	private static readonly (string Icon, string Title, string Text)[] Items =
	{
		("🎵", "Плеер Яндекс Музыки", "Моя волна, тексты, скорость, таймер сна, статистика. Вкладка «Музыка» или трей."),
		("⛶", "Полноэкранный режим", "Огромная обложка, аврора и текст-караоке. Ctrl+Alt+F. Сам включается, если долго не трогать ПК."),
		("⏰", "Напоминания и будильник", "Баннер под панелью, предупреждение на острове, будильник с волной. Быстрое напоминание: Ctrl+Alt+R."),
		("📋", "История буфера", "Последние 60 фрагментов, поиск и закрепление. Ctrl+Alt+V."),
		("⌨", "Глобальные клавиши", "Ctrl+Alt+Пробел — пауза, Ctrl+Alt+←/→ — треки, Ctrl+Alt+L — лайк, Ctrl+Alt+M — мини-плеер."),
		("🎮", "Discord", "Статус «Слушает…» с обложкой — включается во вкладке «Музыка»."),
		("💾", "Резервная копия", "Все настройки, темы и напоминания в одном файле — для переноса на другой ПК."),
		("✅", "Задачи, заметки, фокус", "Вкладка «✅ Задачи»: дела со сроками, стикеры, помодоро с музыкой (Ctrl+Alt+P)."),
		("💬", "Мета понимает больше", "«Напомни купить хлеб через час», «будильник на 7:30», «добавь задачу…», «запиши…», «фокус» — и из Telegram."),
		("💽", "Музыка с компьютера", "MP3/FLAC/M4A из ваших папок в том же плеере, без входа в Яндекс; текст из .lrc."),
		("🎨", "Тема по времени суток", "День / вечер / ночь с плавным переливом, акцент из обоев, кнопка «Пересобрать и обновить»."),
		("🎚", "Плавные переходы и выравнивание", "Треки перетекают друг в друга (3–10 с), громкие треки чуть тише — в настройках плеера."),
		("💃", "Мета чувствует музыку", "Танцует под электронику, прыгает под рок, иногда комментирует, засыпает в тишине."),
		("🌈", "Подсветка и карточка", "Края экрана светятся под бас; карточка на рабочем столе; модули панели media/focus/reminder."),
		("🎙", "Голосовые заметки", "Ctrl+Alt+N — скажите фразу, Мета запишет. Со сроком — станет задачей с напоминанием."),
		("✨", "Изящность", "Пружинные анимации, тихие звуки, формы Material You, цвет из обложки.")
	};

	public WhatsNewWindow()
	{
		ReminderTheme.Apply(Resources);
		Title = "Metamorph — что нового";
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = true;
		Topmost = true;
		Width = 760.0;
		Height = 900.0;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		Foreground = ReminderTheme.Fg;
		FontSize = 13.0;
		Content = Build();
		PreviewKeyDown += (_, e) =>
		{
			if (e.Key == Key.Escape || e.Key == Key.Return)
			{
				Close();
			}
		};
		MouseLeftButtonDown += delegate
		{
			try
			{
				DragMove();
			}
			catch (InvalidOperationException)
			{
			}
		};
	}

	private UIElement Build()
	{
		StackPanel sp = new StackPanel();
		sp.Children.Add(new TextBlock { Text = "✨  Что нового в Metamorph", FontSize = 26.0, FontWeight = FontWeights.Bold });
		System.Windows.Shapes.Path wave = CoverShapes.Squiggle(70.0, ReminderTheme.Accent);
		wave.Margin = new Thickness(2.0, 4.0, 0.0, 14.0);
		sp.Children.Add(wave);
		WrapPanel cards = new WrapPanel();
		int index = 0;
		foreach ((string icon, string title, string text) in Items)
		{
			StackPanel content = new StackPanel();
			content.Children.Add(new TextBlock { Text = icon, FontSize = 24.0 });
			content.Children.Add(new TextBlock { Text = title, FontSize = 15.0, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0.0, 4.0, 0.0, 2.0) });
			content.Children.Add(new TextBlock { Text = text, Foreground = ReminderTheme.Muted, FontSize = 12.0, TextWrapping = TextWrapping.Wrap });
			Border card = new Border
			{
				Width = 326.0,
				Height = 108.0,
				Margin = new Thickness(0.0, 0.0, 12.0, 12.0),
				Padding = new Thickness(14.0, 10.0, 14.0, 10.0),
				CornerRadius = new CornerRadius(20.0),
				Background = ReminderTheme.Alpha(ReminderTheme.Bg, 0.55),
				Child = content,
				Opacity = 0.0,
				RenderTransform = new TranslateTransform(0.0, 14.0)
			};
			int delay = index++;
			Loaded += delegate
			{
				Motion.RiseIn(card, delay * 0.05);
			};
			cards.Children.Add(card);
		}
		sp.Children.Add(cards);
		StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0.0, 8.0, 0.0, 0.0) };
		Button open = ReminderTheme.Btn("🎵  Открыть плеер", delegate
		{
			Close();
			MusicHub.Show();
		}, accent: true);
		open.Padding = new Thickness(16.0, 8.0, 16.0, 8.0);
		open.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		Button ok = ReminderTheme.Btn("Понятно", Close);
		ok.Padding = new Thickness(16.0, 8.0, 16.0, 8.0);
		buttons.Children.Add(open);
		buttons.Children.Add(ok);
		sp.Children.Add(buttons);
		Border root = new Border
		{
			Margin = new Thickness(16.0),
			CornerRadius = new CornerRadius(28.0),
			Background = ReminderTheme.Alpha(ReminderTheme.Surface, 0.98),
			BorderBrush = ReminderTheme.Alpha(ReminderTheme.Accent, 0.45),
			BorderThickness = new Thickness(1.2),
			Padding = new Thickness(26.0, 22.0, 26.0, 22.0),
			Effect = new DropShadowEffect { BlurRadius = 26.0, ShadowDepth = 4.0, Opacity = 0.45, Color = Colors.Black },
			Child = sp,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = new ScaleTransform(0.94, 0.94),
			Opacity = 0.0
		};
		Loaded += delegate
		{
			Motion.SpringIn(root);
			UiSounds.Chime();
		};
		return root;
	}
}
