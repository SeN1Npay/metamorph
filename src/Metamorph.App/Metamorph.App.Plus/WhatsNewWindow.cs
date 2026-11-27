using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Metamorph.App.Infrastructure;
using Metamorph.App.Music;
using Metamorph.App.Reminders;
using Metamorph.Core.Localization;

namespace Metamorph.App.Plus;

// «Что нового»: один раз после обновления, карточки с функциями и сочетаниями клавиш.
// Окно подстраивается под высоту экрана, карточки прокручиваются, крестик и кнопки всегда видны.
internal sealed class WhatsNewWindow : Window
{
	private static readonly (string Icon, string Title, string Text)[] Items =
	{
		("🍄", "Мета-платформер", "Третья игра: 4 мира, босс-слайм и бесконечный режим. Игры с Метой → клавиша 3 или «платформер» в чате."),
		("📊", "Визуализатор без «сплошного блока»", "Полосы cava подстраиваются под громкость трека и больше не упираются в потолок."),
		("🌤", "Погода без настройки", "Если город не задан, место определяется по IP. Отключается параметром bar.weather.autoLocate."),
		("🎵", "Плеер Яндекс Музыки", "Моя волна, тексты, скорость, таймер сна, статистика. Вкладка «Музыка» или трей."),
		("⛶", "Полноэкранный режим", "Огромная обложка, аврора и текст-караоке. Ctrl+Alt+F. Сам включается, если долго не трогать ПК."),
		("⏰", "Напоминания и будильник", "Баннер под панелью, предупреждение на острове, будильник с волной. Быстрое напоминание: Ctrl+Alt+R."),
		("📋", "История буфера", "Последние 60 фрагментов, поиск и закрепление. Ctrl+Alt+V."),
		("⌨", "Глобальные клавиши", "Ctrl+Alt+Пробел — пауза, Ctrl+Alt+←/→ — треки, Ctrl+Alt+L — лайк, Ctrl+Alt+M — мини-плеер."),
		("🎮", "Discord", "Статус «Слушает…» с обложкой — включается в «Настройках» → «Metamorph Плюс»."),
		("💾", "Резервная копия", "Все настройки, темы и напоминания в одном файле — для переноса на другой ПК. «Настройки» → «Metamorph Плюс»."),
		("✅", "Задачи, заметки, фокус", "Вкладка «✅ Задачи»: дела со сроками, стикеры, помодоро с музыкой (Ctrl+Alt+P)."),
		("💬", "Мета понимает больше", "«Напомни купить хлеб через час», «будильник на 7:30», «добавь задачу…», «запиши…», «фокус» — и из Telegram."),
		("💽", "Музыка с компьютера", "MP3/FLAC/M4A из ваших папок в том же плеере, без входа в Яндекс; текст из .lrc."),
		("🎨", "Тема по времени суток", "День / вечер / ночь с плавным переливом и акцент из обоев — во вкладке «Настройки»."),
		("🎚", "Плавные переходы и выравнивание", "Треки перетекают друг в друга (3–10 с), громкие треки чуть тише — в настройках плеера."),
		("💃", "Мета чувствует музыку", "Танцует под электронику, прыгает под рок, иногда комментирует, засыпает в тишине."),
		("🌈", "Подсветка и карточка", "Края экрана светятся под бас; карточка на рабочем столе; модули панели media/focus/reminder."),
		("🎙", "Голосовые заметки", "Ctrl+Alt+N — скажите фразу, Мета запишет. Со сроком — станет задачей с напоминанием."),
		("✨", "Изящность", "Пружинные анимации, тихие звуки, формы Material You, цвет из обложки.")
	};

	private static WhatsNewWindow? _open;

	private static bool _registered;

	// Одно окно на всё приложение: повторный вызов поднимает уже открытое.
	public static void ShowSingle()
	{
		if (_open != null)
		{
			_open.Activate();
			return;
		}
		_open = new WhatsNewWindow();
		_open.Closed += delegate
		{
			_open = null;
		};
		_open.Show();
	}

	public WhatsNewWindow()
	{
		RegisterEnglish();
		ReminderTheme.Apply(Resources);
		Title = Loc.T("Metamorph — что нового");
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = true;
		Rect work = SystemParameters.WorkArea;
		Width = Math.Min(760.0, work.Width - 24.0);
		Height = Math.Min(900.0, work.Height - 24.0);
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
		Grid layout = new Grid();
		layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
		layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

		// Шапка: заголовок слева, крестик справа.
		DockPanel header = new DockPanel { LastChildFill = true };
		Button close = ReminderTheme.Btn("✕", Close, transparent: true, tip: Loc.T("Закрыть (Esc)"));
		close.FontSize = 16.0;
		close.Width = 36.0;
		close.Height = 36.0;
		close.Padding = new Thickness(0.0);
		close.HorizontalContentAlignment = HorizontalAlignment.Center;
		close.VerticalAlignment = VerticalAlignment.Top;
		DockPanel.SetDock(close, System.Windows.Controls.Dock.Right);
		header.Children.Add(close);
		StackPanel titleBox = new StackPanel();
		titleBox.Children.Add(new TextBlock { Text = "✨  " + Loc.T("Что нового в Metamorph"), FontSize = 26.0, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap });
		System.Windows.Shapes.Path wave = CoverShapes.Squiggle(70.0, ReminderTheme.Accent);
		wave.Margin = new Thickness(2.0, 4.0, 0.0, 14.0);
		wave.HorizontalAlignment = HorizontalAlignment.Left;
		titleBox.Children.Add(wave);
		header.Children.Add(titleBox);
		Grid.SetRow(header, 0);
		layout.Children.Add(header);

		// Карточки прокручиваются, если не влезают по высоте.
		WrapPanel cards = new WrapPanel();
		int index = 0;
		foreach ((string icon, string title, string text) in Items)
		{
			StackPanel content = new StackPanel();
			content.Children.Add(new TextBlock { Text = icon, FontSize = 24.0 });
			content.Children.Add(new TextBlock { Text = Loc.T(title), FontSize = 15.0, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0.0, 4.0, 0.0, 2.0) });
			content.Children.Add(new TextBlock { Text = Loc.T(text), Foreground = ReminderTheme.Muted, FontSize = 12.0, TextWrapping = TextWrapping.Wrap });
			Border card = new Border
			{
				Width = 316.0,
				MinHeight = 108.0,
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
				Motion.RiseIn(card, delay * 0.04);
			};
			cards.Children.Add(card);
		}
		ScrollViewer scroll = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Content = cards
		};
		Grid.SetRow(scroll, 1);
		layout.Children.Add(scroll);

		// Кнопки всегда внизу окна, вне прокрутки.
		DockPanel footer = new DockPanel { Margin = new Thickness(0.0, 12.0, 0.0, 0.0), LastChildFill = false };
		Button open = ReminderTheme.Btn("🎵  " + Loc.T("Открыть плеер"), delegate
		{
			Close();
			MusicHub.Show();
		}, accent: true);
		open.Padding = new Thickness(16.0, 8.0, 16.0, 8.0);
		open.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		Button ok = ReminderTheme.Btn(Loc.T("Понятно"), Close);
		ok.Padding = new Thickness(16.0, 8.0, 16.0, 8.0);
		footer.Children.Add(open);
		footer.Children.Add(ok);
		TextBlock hint = new TextBlock
		{
			Text = Loc.T("Esc — закрыть"),
			Foreground = ReminderTheme.Muted,
			FontSize = 12.0,
			VerticalAlignment = VerticalAlignment.Center
		};
		DockPanel.SetDock(hint, System.Windows.Controls.Dock.Right);
		footer.Children.Add(hint);
		Grid.SetRow(footer, 2);
		layout.Children.Add(footer);

		Border root = new Border
		{
			Margin = new Thickness(12.0),
			CornerRadius = new CornerRadius(28.0),
			Background = ReminderTheme.Alpha(ReminderTheme.Surface, 0.98),
			BorderBrush = ReminderTheme.Alpha(ReminderTheme.Accent, 0.45),
			BorderThickness = new Thickness(1.2),
			Padding = new Thickness(26.0, 18.0, 18.0, 20.0),
			Effect = new DropShadowEffect { BlurRadius = 26.0, ShadowDepth = 4.0, Opacity = 0.45, Color = Colors.Black },
			Child = layout,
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

	private static void RegisterEnglish()
	{
		if (_registered)
		{
			return;
		}
		_registered = true;
		Loc.AddEnglish(
			("Metamorph — что нового", "Metamorph — what's new"),
			("Что нового в Metamorph", "What's new in Metamorph"),
			("Закрыть (Esc)", "Close (Esc)"),
			("Открыть плеер", "Open player"),
			("Понятно", "Got it"),
			("Esc — закрыть", "Esc — close"),
			("Мета-платформер", "Meta platformer"),
			("Третья игра: 4 мира, босс-слайм и бесконечный режим. Игры с Метой → клавиша 3 или «платформер» в чате.", "Third game: 4 worlds, a slime boss and an endless mode. Games with Meta → key 3, or say \"platformer\" in chat."),
			("Визуализатор без «сплошного блока»", "Visualizer without the \"solid block\""),
			("Полосы cava подстраиваются под громкость трека и больше не упираются в потолок.", "cava bars adapt to the track's loudness and no longer hit the ceiling."),
			("Погода без настройки", "Weather with zero setup"),
			("Если город не задан, место определяется по IP. Отключается параметром bar.weather.autoLocate.", "If no city is set, the location is detected by IP. Turn off with bar.weather.autoLocate."),
			("Плеер Яндекс Музыки", "Yandex Music player"),
			("Моя волна, тексты, скорость, таймер сна, статистика. Вкладка «Музыка» или трей.", "My Wave, lyrics, speed, sleep timer, stats. \"Music\" tab or the tray."),
			("Полноэкранный режим", "Full-screen mode"),
			("Огромная обложка, аврора и текст-караоке. Ctrl+Alt+F. Сам включается, если долго не трогать ПК.", "Huge cover art, aurora and karaoke lyrics. Ctrl+Alt+F. Turns on by itself when the PC is idle."),
			("Напоминания и будильник", "Reminders and alarm"),
			("Баннер под панелью, предупреждение на острове, будильник с волной. Быстрое напоминание: Ctrl+Alt+R.", "Banner under the bar, a heads-up on the island, an alarm with My Wave. Quick reminder: Ctrl+Alt+R."),
			("История буфера", "Clipboard history"),
			("Последние 60 фрагментов, поиск и закрепление. Ctrl+Alt+V.", "Last 60 snippets, search and pinning. Ctrl+Alt+V."),
			("Глобальные клавиши", "Global hotkeys"),
			("Ctrl+Alt+Пробел — пауза, Ctrl+Alt+←/→ — треки, Ctrl+Alt+L — лайк, Ctrl+Alt+M — мини-плеер.", "Ctrl+Alt+Space — pause, Ctrl+Alt+←/→ — tracks, Ctrl+Alt+L — like, Ctrl+Alt+M — mini player."),
			("Статус «Слушает…» с обложкой — включается в «Настройках» → «Metamorph Плюс».", "\"Listening to…\" status with cover art — turn on in Settings → Metamorph Plus."),
			("Резервная копия", "Backup"),
			("Все настройки, темы и напоминания в одном файле — для переноса на другой ПК. «Настройки» → «Metamorph Плюс».", "All settings, themes and reminders in one file — to move to another PC. Settings → Metamorph Plus."),
			("Задачи, заметки, фокус", "Tasks, notes, focus"),
			("Вкладка «✅ Задачи»: дела со сроками, стикеры, помодоро с музыкой (Ctrl+Alt+P).", "\"✅ Tasks\" tab: to-dos with due dates, sticky notes, pomodoro with music (Ctrl+Alt+P)."),
			("Мета понимает больше", "Meta understands more"),
			("«Напомни купить хлеб через час», «будильник на 7:30», «добавь задачу…», «запиши…», «фокус» — и из Telegram.", "\"Remind me to buy bread in an hour\", \"alarm at 7:30\", \"add a task…\", \"note…\", \"focus\" — also from Telegram."),
			("Музыка с компьютера", "Music from your PC"),
			("MP3/FLAC/M4A из ваших папок в том же плеере, без входа в Яндекс; текст из .lrc.", "MP3/FLAC/M4A from your folders in the same player, no Yandex sign-in; lyrics from .lrc."),
			("Тема по времени суток", "Theme by time of day"),
			("День / вечер / ночь с плавным переливом и акцент из обоев — во вкладке «Настройки».", "Day / evening / night with a smooth blend and accent from the wallpaper — in the Settings tab."),
			("Плавные переходы и выравнивание", "Crossfade and loudness levelling"),
			("Треки перетекают друг в друга (3–10 с), громкие треки чуть тише — в настройках плеера.", "Tracks blend into each other (3–10 s), loud tracks play a bit quieter — in the player settings."),
			("Мета чувствует музыку", "Meta feels the music"),
			("Танцует под электронику, прыгает под рок, иногда комментирует, засыпает в тишине.", "Dances to electronic, jumps to rock, comments now and then, falls asleep in silence."),
			("Подсветка и карточка", "Ambient glow and card"),
			("Края экрана светятся под бас; карточка на рабочем столе; модули панели media/focus/reminder.", "Screen edges glow with the bass; a desktop card; bar modules media/focus/reminder."),
			("Голосовые заметки", "Voice notes"),
			("Ctrl+Alt+N — скажите фразу, Мета запишет. Со сроком — станет задачей с напоминанием.", "Ctrl+Alt+N — say a phrase and Meta writes it down. With a due time it becomes a task with a reminder."),
			("Изящность", "Polish"),
			("Пружинные анимации, тихие звуки, формы Material You, цвет из обложки.", "Spring animations, soft sounds, Material You shapes, colour from the cover art."));
	}
}
