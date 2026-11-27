using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Metamorph.App.Games;
using Metamorph.App.Infrastructure;
using Metamorph.App.Plus;
using Metamorph.App.Reminders;
using Metamorph.Core.Music;
using Metamorph.Core.Reminders;
using Metamorph.Core.Services;

namespace Metamorph.App.Music;

// Вкладка «🎵 Музыка» в главном окне: что играет + управление, быстрые плитки (напоминания, игры,
// рабочий стол, мини-плеер) и «Недавно играло».
internal sealed class MusicTab : Border
{
	private readonly App _app;
	private readonly Action _openReminders;
	private readonly Image _cover = new Image { Stretch = Stretch.UniformToFill };
	private readonly TextBlock _title = new TextBlock();
	private readonly TextBlock _artist = new TextBlock();
	private readonly TextBlock _next = new TextBlock();
	private readonly TextBlock _reminderHint = new TextBlock();
	private readonly StackPanel _recent = new StackPanel();
	private readonly Button _play;
	private MusicPlayer? _player;

	public MusicTab(App app, Action openReminders)
	{
		_app = app;
		_openReminders = openReminders;
		ReminderTheme.Load();
		Padding = new Thickness(22.0, 16.0, 22.0, 16.0);
		TextElement.SetForeground(this, ReminderTheme.Fg);
		_play = Round("▶", () => _player?.TogglePlay(), 54.0);
		Child = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = Build()
		};
		Loaded += delegate
		{
			Attach();
		};
		Unloaded += delegate
		{
			Detach();
		};
	}

	private UIElement Build()
	{
		StackPanel sp = new StackPanel { MaxWidth = 980.0, HorizontalAlignment = HorizontalAlignment.Left };
		sp.Children.Add(new TextBlock { Text = "🎵  Музыка и полезное", FontSize = 24.0, FontWeight = FontWeights.Bold });
		sp.Children.Add(Muted("Всё новое в Metamorph в одном месте: плеер Яндекс Музыки, мини-плеер, напоминания, игры. То же самое есть в меню значка в трее.", 4.0));
		Grid card = new Grid();
		card.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		card.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		card.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		Grid coverGrid = new Grid();
		coverGrid.Children.Add(new TextBlock { Text = "♪", FontSize = 44.0, Foreground = ReminderTheme.Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
		coverGrid.Children.Add(_cover);
		Border cover = new Border
		{
			Width = 124.0,
			Height = 124.0,
			Background = ReminderTheme.Surface,
			Clip = CoverShapes.Get(CoverShape.Cookie, 124.0),
			Child = coverGrid,
			Cursor = Cursors.Hand,
			ToolTip = "Открыть плеер"
		};
		cover.MouseLeftButtonUp += delegate
		{
			MusicHub.Show();
		};
		Grid.SetColumn(cover, 0);
		card.Children.Add(cover);
		StackPanel middle = new StackPanel { Margin = new Thickness(20.0, 0.0, 16.0, 0.0), VerticalAlignment = VerticalAlignment.Center };
		_title.FontSize = 20.0;
		_title.FontWeight = FontWeights.SemiBold;
		_title.TextTrimming = TextTrimming.CharacterEllipsis;
		_artist.Foreground = ReminderTheme.Muted;
		_artist.TextTrimming = TextTrimming.CharacterEllipsis;
		_next.Foreground = ReminderTheme.Muted;
		_next.FontSize = 12.0;
		_next.TextTrimming = TextTrimming.CharacterEllipsis;
		_next.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
		middle.Children.Add(_title);
		middle.Children.Add(_artist);
		middle.Children.Add(_next);
		StackPanel controls = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-4.0, 10.0, 0.0, 0.0) };
		controls.Children.Add(Round("⏮", () => Run(() => _player?.PreviousAsync() ?? Task.CompletedTask), 42.0));
		controls.Children.Add(_play);
		controls.Children.Add(Round("⏭", () => Run(() => _player?.NextAsync(userSkip: true) ?? Task.CompletedTask), 42.0));
		middle.Children.Add(controls);
		Grid.SetColumn(middle, 1);
		card.Children.Add(middle);
		StackPanel actions = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		actions.Children.Add(ActionButton("🎵  Открыть плеер", MusicHub.Show, accent: true));
		actions.Children.Add(ActionButton("🌊  Моя волна", StartWave));
		actions.Children.Add(ActionButton("⧉  Мини-плеер", MusicHub.ToggleMini));
		Grid.SetColumn(actions, 2);
		card.Children.Add(actions);
		Color a = ReminderTheme.Accent.Color;
		Color s = ReminderTheme.Surface.Color;
		sp.Children.Add(new Border
		{
			CornerRadius = new CornerRadius(26.0),
			Padding = new Thickness(18.0),
			Margin = new Thickness(0.0, 14.0, 0.0, 18.0),
			Background = new LinearGradientBrush(Color.FromArgb(110, a.R, a.G, a.B), Color.FromArgb(225, s.R, s.G, s.B), 20.0),
			Child = card
		});
		WrapPanel tiles = new WrapPanel();
		_reminderHint.Text = "Баннер вверху экрана";
		tiles.Children.Add(Tile("⏰", "Напоминания", _reminderHint, _openReminders));
		tiles.Children.Add(Tile("⧉", "Мини-плеер", Sub("Маленький, поверх всех окон"), MusicHub.ToggleMini));
		tiles.Children.Add(Tile("🎮", "Игры с Метой", Sub("Мини-игры с Мета-тян"), () => GameHub.Show(_app)));
		tiles.Children.Add(Tile("🧩", "Рабочий стол", Sub("Переставить карточки и виджеты"), () => _app.ToggleDesktopEdit()));
		tiles.Children.Add(Tile("📊", "Статистика музыки", Sub("Что и сколько вы слушаете"), MusicHub.Show));
		tiles.Children.Add(Tile("⛶", "Полный экран", Sub("Обложка, аврора и текст-караоке · Ctrl+Alt+F"), () => NowPlayingWindow.Toggle(idle: false)));
		tiles.Children.Add(Tile("⚡", "Быстрое напоминание", Sub("Написал — Enter · Ctrl+Alt+R"), QuickReminderWindow.ShowSingle));
		tiles.Children.Add(Tile("📋", "История буфера", Sub("Последние 60 фрагментов · Ctrl+Alt+V"), ClipboardWindow.ShowSingle));
		tiles.Children.Add(Tile("🍅", "Фокус с музыкой", Sub("Помодоро 25/5 · Ctrl+Alt+P"), FocusService.Toggle));
		tiles.Children.Add(Tile("✨", "Что нового", Sub("Все новые возможности коротко"), PlusService.ShowWhatsNew));
		sp.Children.Add(tiles);
		sp.Children.Add(new TextBlock { Text = "Недавно играло", FontSize = 17.0, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0.0, 18.0, 0.0, 2.0) });
		System.Windows.Shapes.Path squiggle = CoverShapes.Squiggle(46.0, ReminderTheme.Accent);
		squiggle.Margin = new Thickness(1.0, 0.0, 0.0, 8.0);
		sp.Children.Add(squiggle);
		sp.Children.Add(_recent);
		sp.Children.Add(BuildPlus());
		return sp;
	}

	// Настройки «Metamorph Плюс»: клавиши, звуки, буфер, экран покоя, Discord, резервная копия.
	private UIElement BuildPlus()
	{
		PlusSettings s = PlusService.Settings;
		StackPanel sp = new StackPanel { Margin = new Thickness(0.0, 22.0, 0.0, 10.0) };
		sp.Children.Add(new TextBlock { Text = "⚙  Metamorph Плюс", FontSize = 17.0, FontWeight = FontWeights.SemiBold });
		System.Windows.Shapes.Path wave = CoverShapes.Squiggle(46.0, ReminderTheme.Accent);
		wave.Margin = new Thickness(1.0, 0.0, 0.0, 8.0);
		sp.Children.Add(wave);
		sp.Children.Add(Toggle("Глобальные клавиши: Ctrl+Alt+Пробел / ← / → / L / M / F / R / V", s.Hotkeys, v => s.Hotkeys = v));
		if (PlusService.HotkeyProblems.Length > 0)
		{
			sp.Children.Add(Muted(PlusService.HotkeyProblems, 0.0));
		}
		sp.Children.Add(Toggle("💃 Мета-тян реагирует на музыку: танцует под электронику, прыгает под рок, засыпает в тишине", s.MetaVibe, v => s.MetaVibe = v));
		sp.Children.Add(Toggle("🌈 Подсветка краёв экрана под музыку (цвет обложки, пульсирует под бас)", s.AmbientGlow, v => s.AmbientGlow = v));
		sp.Children.Add(Toggle("🖼 Карточка на рабочем столе: сейчас играет, напоминания, задачи (перетаскивается)", s.DesktopCard, v => s.DesktopCard = v));
		sp.Children.Add(Muted("🎙 Голосовая заметка — Ctrl+Alt+N. Модули панели: media (плеер Metamorph с обложкой и прогрессом), focus, reminder — добавляются в настройках панели темы.", 2.0));
		sp.Children.Add(Toggle("Тихие звуки интерфейса (щелчок, «пуф», колокольчик)", s.UiSounds, v => s.UiSounds = v));
		sp.Children.Add(Toggle("История буфера обмена (только текст)", s.ClipboardHistory, v => s.ClipboardHistory = v));
		sp.Children.Add(Toggle("Сохранять историю буфера между запусками (не включайте, если копируете пароли)", s.ClipboardPersist, v => s.ClipboardPersist = v));
		sp.Children.Add(Toggle("Экран покоя: если играет музыка и ПК не трогают " + s.IdleMinutes + " мин — полноэкранный плеер с часами", s.IdleScreen, v => s.IdleScreen = v));
		StackPanel idle = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(24.0, 0.0, 0.0, 6.0) };
		idle.Children.Add(new TextBlock { Text = "Через:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0.0, 0.0, 8.0, 0.0) });
		ComboBox minutes = new ComboBox { Width = 120.0 };
		int[] values = { 2, 5, 10, 15, 30 };
		foreach (int v in values)
		{
			minutes.Items.Add(v + " мин");
		}
		minutes.SelectedIndex = Math.Max(0, Array.IndexOf(values, s.IdleMinutes));
		minutes.SelectionChanged += delegate
		{
			if (minutes.SelectedIndex >= 0)
			{
				s.IdleMinutes = values[minutes.SelectedIndex];
				PlusService.Save();
			}
		};
		idle.Children.Add(minutes);
		sp.Children.Add(idle);
		sp.Children.Add(Toggle("Discord: статус «Слушает Артист — Трек» с обложкой", s.Discord, v => s.Discord = v));
		StackPanel discord = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(24.0, 0.0, 0.0, 2.0) };
		discord.Children.Add(new TextBlock { Text = "Application ID:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0.0, 0.0, 8.0, 0.0) });
		TextBox id = new TextBox { Width = 220.0, Text = s.DiscordClientId, Padding = new Thickness(6.0, 4.0, 6.0, 4.0) };
		id.LostFocus += delegate
		{
			if (id.Text.Trim() != s.DiscordClientId)
			{
				s.DiscordClientId = id.Text.Trim();
				PlusService.Save();
			}
		};
		discord.Children.Add(id);
		sp.Children.Add(discord);
		sp.Children.Add(Muted("Создайте приложение на discord.com/developers → Applications → New Application (назовите, например, «Яндекс Музыка») и вставьте его Application ID. Discord должен быть запущен на этом ПК.", 2.0));
		StackPanel backup = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0.0, 12.0, 0.0, 0.0) };
		backup.Children.Add(ActionButton("💾  Сохранить резервную копию", PlusService.ExportBackup));
		Button restore = ActionButton("↩  Восстановить из копии", PlusService.ImportBackup);
		restore.Margin = new Thickness(8.0, 3.0, 0.0, 3.0);
		backup.Children.Add(restore);
		Button rebuild = ActionButton("🔄  Пересобрать и обновить", SelfUpdater.Rebuild);
		rebuild.Margin = new Thickness(8.0, 3.0, 0.0, 3.0);
		rebuild.ToolTip = "git pull (если есть) → сборка → темы → запуск новой версии";
		backup.Children.Add(rebuild);
		sp.Children.Add(backup);
		sp.Children.Add(BuildLook(s));
		return sp;
	}

	// Тема по времени суток и акцент из обоев.
	private UIElement BuildLook(PlusSettings s)
	{
		StackPanel sp = new StackPanel { Margin = new Thickness(0.0, 18.0, 0.0, 0.0) };
		sp.Children.Add(new TextBlock { Text = "🎨  Тема по времени суток", FontSize = 15.0, FontWeight = FontWeights.SemiBold });
		sp.Children.Add(Toggle("Менять тему Metamorph самой: день / вечер / ночь (с плавным переливом)", s.TimeThemes, v => s.TimeThemes = v));
		List<string> names = AppBridge.Themes().Select(t => t.Name).ToList();
		if (names.Count == 0)
		{
			sp.Children.Add(Muted("Не удалось прочитать список тем.", 0.0));
		}
		sp.Children.Add(SlotRow("☀  День с", s.DayHour, h => s.DayHour = h, names, s.DayTheme, t => s.DayTheme = t));
		sp.Children.Add(SlotRow("🌇  Вечер с", s.EveningHour, h => s.EveningHour = h, names, s.EveningTheme, t => s.EveningTheme = t));
		sp.Children.Add(SlotRow("🌙  Ночь с", s.NightHour, h => s.NightHour = h, names, s.NightTheme, t => s.NightTheme = t));
		Button now = ActionButton("✨  Применить сейчас", async delegate
		{
			await PlusLook.ApplyNowAsync(s);
		});
		now.HorizontalAlignment = HorizontalAlignment.Left;
		sp.Children.Add(now);
		sp.Children.Add(Toggle("Акцентный цвет плеера, напоминаний и панелей Плюс — из текущих обоев (для вновь открытых окон)", s.WallpaperAccent, v =>
		{
			s.WallpaperAccent = v;
			PlusLook.Tick(s);
		}));
		return sp;
	}

	private static UIElement SlotRow(string label, int hour, Action<int> setHour, List<string> themes, string theme, Action<string> setTheme)
	{
		StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(24.0, 3.0, 0.0, 3.0) };
		row.Children.Add(new TextBlock { Text = label, Width = 96.0, VerticalAlignment = VerticalAlignment.Center });
		ComboBox hours = new ComboBox { Width = 76.0, Margin = new Thickness(0.0, 0.0, 10.0, 0.0) };
		for (int h = 0; h < 24; h++)
		{
			hours.Items.Add(h.ToString("00") + ":00");
		}
		hours.SelectedIndex = Math.Clamp(hour, 0, 23);
		hours.SelectionChanged += delegate
		{
			setHour(hours.SelectedIndex);
			PlusService.Save();
		};
		row.Children.Add(hours);
		ComboBox names = new ComboBox { Width = 220.0 };
		names.Items.Add("— не менять —");
		foreach (string name in themes)
		{
			names.Items.Add(name);
		}
		names.SelectedIndex = Math.Max(0, themes.FindIndex(t => string.Equals(t, theme, StringComparison.CurrentCultureIgnoreCase)) + 1);
		names.SelectionChanged += delegate
		{
			setTheme(names.SelectedIndex <= 0 ? "" : themes[names.SelectedIndex - 1]);
			PlusService.Save();
		};
		row.Children.Add(names);
		return row;
	}

	private static CheckBox Toggle(string text, bool value, Action<bool> apply)
	{
		CheckBox box = new CheckBox { Content = text, IsChecked = value, Margin = new Thickness(0.0, 4.0, 0.0, 4.0) };
		box.Click += delegate
		{
			apply(box.IsChecked == true);
			PlusService.Save();
			UiSounds.Click();
		};
		return box;
	}

	private void Attach()
	{
		try
		{
			_player = MusicHub.Player;
			_player.TrackChanged -= Update;
			_player.StateChanged -= Update;
			_player.TrackChanged += Update;
			_player.StateChanged += Update;
		}
		catch (Exception ex)
		{
			Log.Error("Вкладка «Музыка»", ex);
		}
		IReadOnlyList<Reminder> upcoming = ReminderService.Upcoming;
		_reminderHint.Text = upcoming.Count == 0 ? "Баннер вверху экрана" : ReminderLogic.Describe(upcoming[0].DueAt, DateTime.Now) + " · " + upcoming[0].Text;
		Update();
		RefreshRecent();
	}

	private void Detach()
	{
		if (_player != null)
		{
			_player.TrackChanged -= Update;
			_player.StateChanged -= Update;
		}
	}

	private void Update()
	{
		MusicTrack? t = _player?.Current;
		_title.Text = t?.FullTitle ?? "Ничего не играет";
		_artist.Text = t?.ArtistText ?? (_player?.Yandex == null ? "Откройте плеер и войдите в Яндекс Музыку" : "Запустите «Мою волну» или выберите трек");
		_cover.Source = CoverCache.Get(t?.Cover(200), 248);
		_play.Content = _player != null && _player.IsPlaying ? "⏸" : "▶";
		string next = "";
		if (_player != null)
		{
			foreach (int index in _player.Queue.UpcomingIndices(2).Skip(1))
			{
				MusicTrack n = _player.Queue.Items[index];
				next = "Дальше: " + n.ArtistText + " — " + n.FullTitle;
			}
		}
		_next.Text = next;
	}

	private void RefreshRecent()
	{
		_recent.Children.Clear();
		if (_player == null)
		{
			return;
		}
		List<MusicTrack> list = _player.Stats.History.Take(8).Select(r => r.ToTrack()).ToList();
		if (list.Count == 0)
		{
			_recent.Children.Add(Muted("Пока пусто — включите что-нибудь в плеере.", 0.0));
			return;
		}
		WrapPanel wrap = new WrapPanel();
		for (int i = 0; i < list.Count; i++)
		{
			int index = i;
			MusicTrack t = list[i];
			DockPanel row = new DockPanel { Width = 300.0, Margin = new Thickness(0.0, 0.0, 12.0, 10.0), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = "Играть" };
			Border c = new Border
			{
				Width = 46.0,
				Height = 46.0,
				Background = ReminderTheme.Surface,
				Clip = CoverShapes.Get(CoverShape.Squircle, 46.0),
				Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
				Child = new Image { Source = CoverCache.Get(t.Cover(100), 92), Stretch = Stretch.UniformToFill }
			};
			DockPanel.SetDock(c, System.Windows.Controls.Dock.Left);
			row.Children.Add(c);
			StackPanel text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
			text.Children.Add(new TextBlock { Text = t.FullTitle, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
			text.Children.Add(new TextBlock { Text = t.ArtistText, Foreground = ReminderTheme.Muted, FontSize = 12.0, TextTrimming = TextTrimming.CharacterEllipsis });
			row.Children.Add(text);
			row.MouseLeftButtonUp += delegate
			{
				Run(() => _player?.PlayListAsync(list, index, "Недавно играло") ?? Task.CompletedTask);
			};
			wrap.Children.Add(row);
		}
		_recent.Children.Add(wrap);
	}

	private void StartWave()
	{
		Run(async () =>
		{
			MusicPlayer player = MusicHub.Player;
			if (player.Yandex == null)
			{
				MusicHub.Show();
				return;
			}
			await player.StartWaveAsync();
		});
	}

	private async void Run(Func<Task> work)
	{
		try
		{
			await work();
		}
		catch (Exception ex)
		{
			Log.Warn("Вкладка «Музыка»: " + ex.Message);
			_next.Text = ex.Message;
		}
	}

	private static Button Round(string text, Action click, double size)
	{
		Button b = new Button { Content = text, Width = size, Height = size, Padding = new Thickness(0.0), FontSize = size > 50.0 ? 20.0 : 15.0, Margin = new Thickness(4.0, 0.0, 4.0, 0.0) };
		b.Click += delegate
		{
			click();
		};
		return b;
	}

	private static Button ActionButton(string text, Action click, bool accent = false)
	{
		Button b = new Button { Content = text, MinWidth = 190.0, Margin = new Thickness(0.0, 3.0, 0.0, 3.0), Padding = new Thickness(14.0, 7.0, 14.0, 7.0), HorizontalContentAlignment = HorizontalAlignment.Left };
		if (accent)
		{
			b.Background = ReminderTheme.Accent;
			b.Foreground = ReminderTheme.OnAccent;
			b.FontWeight = FontWeights.SemiBold;
		}
		b.Click += delegate
		{
			click();
		};
		return b;
	}

	private static TextBlock Sub(string text)
	{
		return new TextBlock { Text = text };
	}

	private static UIElement Tile(string icon, string title, TextBlock sub, Action click)
	{
		sub.Foreground = ReminderTheme.Muted;
		sub.FontSize = 12.0;
		sub.TextWrapping = TextWrapping.Wrap;
		sub.MaxHeight = 34.0;
		StackPanel content = new StackPanel();
		content.Children.Add(new TextBlock { Text = icon, FontSize = 26.0 });
		content.Children.Add(new TextBlock { Text = title, FontSize = 15.0, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0.0, 6.0, 0.0, 2.0) });
		content.Children.Add(sub);
		Border tile = new Border
		{
			Width = 210.0,
			Height = 124.0,
			Margin = new Thickness(0.0, 0.0, 12.0, 12.0),
			Padding = new Thickness(16.0, 12.0, 16.0, 12.0),
			CornerRadius = new CornerRadius(22.0),
			Background = ReminderTheme.Alpha(ReminderTheme.Surface, 0.85),
			BorderBrush = ReminderTheme.Alpha(ReminderTheme.Accent, 0.0),
			BorderThickness = new Thickness(1.5),
			Cursor = Cursors.Hand,
			Child = content
		};
		tile.MouseEnter += delegate
		{
			tile.BorderBrush = ReminderTheme.Alpha(ReminderTheme.Accent, 0.7);
		};
		tile.MouseLeave += delegate
		{
			tile.BorderBrush = ReminderTheme.Alpha(ReminderTheme.Accent, 0.0);
		};
		tile.MouseLeftButtonUp += delegate
		{
			try
			{
				click();
			}
			catch (Exception ex)
			{
				Log.Error("Вкладка «Музыка»: " + title, ex);
			}
		};
		return tile;
	}

	private static TextBlock Muted(string text, double top)
	{
		return new TextBlock { Text = text, Foreground = ReminderTheme.Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0.0, top, 0.0, 4.0) };
	}
}
