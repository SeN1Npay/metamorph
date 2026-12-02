using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Metamorph.App.Infrastructure;
using Metamorph.App.Views;
using Metamorph.Core.Localization;

namespace Metamorph.App.Plus;

// Настройки «Metamorph Плюс» во вкладке «Настройки» (раньше лежали во вкладке «Музыка»).
// В отличие от остальной вкладки, эти пункты сохраняются сразу, без кнопки «Сохранить настройки».
internal static class PlusSettingsPanel
{
	private static bool _registered;

	// «Тема по времени суток» — ставится сразу после «Расписания день/ночь», чтобы обе настройки были рядом.
	public static UIElement BuildLook()
	{
		RegisterEnglish();
		PlusSettings s = PlusService.Settings;
		StackPanel sp = new StackPanel();
		sp.Children.Add(Ui.Header("Тема по времени суток (день / вечер / ночь)"));
		sp.Children.Add(Ui.Hint("Три слота с плавным переливом. Не включайте одновременно с «Расписанием день/ночь» выше — они будут переключать темы наперекор друг другу. Сохраняется сразу."));
		sp.Children.Add(Toggle("Менять тему Metamorph самой: день / вечер / ночь (с плавным переливом)", s.TimeThemes, v => s.TimeThemes = v));
		List<string> names = AppBridge.Themes().Select(t => t.Name).ToList();
		if (names.Count == 0)
		{
			sp.Children.Add(Ui.Hint("Не удалось прочитать список тем."));
		}
		sp.Children.Add(SlotRow("☀  День с", s.DayHour, h => s.DayHour = h, names, s.DayTheme, t => s.DayTheme = t));
		sp.Children.Add(SlotRow("🌇  Вечер с", s.EveningHour, h => s.EveningHour = h, names, s.EveningTheme, t => s.EveningTheme = t));
		sp.Children.Add(SlotRow("🌙  Ночь с", s.NightHour, h => s.NightHour = h, names, s.NightTheme, t => s.NightTheme = t));
		WrapPanel buttons = new WrapPanel { Margin = new Thickness(0.0, 6.0, 0.0, 0.0) };
		buttons.Children.Add(Ui.Button("✨  Применить сейчас", async delegate
		{
			await PlusLook.ApplyNowAsync(s);
		}));
		sp.Children.Add(buttons);
		sp.Children.Add(Toggle("Акцентный цвет плеера, напоминаний и панелей Плюс — из текущих обоев (для вновь открытых окон)", s.WallpaperAccent, v =>
		{
			s.WallpaperAccent = v;
			PlusLook.Tick(s);
		}));
		sp.Children.Add(Ui.Header("🌅 Утренний брифинг"));
		sp.Children.Add(Ui.Hint("Раз в день, в выбранный час, Мета коротко расскажет пузырём: сколько напоминаний и задач на сегодня, какая тема активна. Без голоса и без Telegram. Сохраняется сразу."));
		MorningBriefingSettings briefing = MorningBriefing.Settings;
		sp.Children.Add(Toggle("Включить утренний брифинг от Меты", briefing.Enabled, v =>
		{
			briefing.Enabled = v;
			MorningBriefing.Save();
		}));
		ComboBox briefingHour = new ComboBox { Width = 86.0, HorizontalAlignment = HorizontalAlignment.Left };
		for (int h = 0; h < 24; h++)
		{
			briefingHour.Items.Add(h.ToString("00") + ":00");
		}
		briefingHour.SelectedIndex = Math.Clamp(briefing.Hour, 0, 23);
		briefingHour.SelectionChanged += delegate
		{
			if (briefingHour.SelectedIndex >= 0)
			{
				briefing.Hour = briefingHour.SelectedIndex;
				MorningBriefing.Save();
			}
		};
		sp.Children.Add(Ui.Row("Говорить в", briefingHour));
		return sp;
	}

	// Общие настройки Плюс: клавиши, Мета, подсветка, звуки, буфер, экран покоя, Discord, резервная копия.
	public static UIElement BuildGeneral()
	{
		RegisterEnglish();
		PlusSettings s = PlusService.Settings;
		StackPanel sp = new StackPanel();
		sp.Children.Add(Ui.Header("Metamorph Плюс"));
		sp.Children.Add(Ui.Hint("Эти пункты сохраняются сразу."));
		sp.Children.Add(Toggle("Глобальные клавиши: Ctrl+Alt+Пробел / ← / → / L / M / F / R / V", s.Hotkeys, v => s.Hotkeys = v));
		if (PlusService.HotkeyProblems.Length > 0)
		{
			sp.Children.Add(Ui.Hint(PlusService.HotkeyProblems));
		}
		sp.Children.Add(Toggle("💃 Мета-тян реагирует на музыку: танцует под электронику, прыгает под рок, засыпает в тишине", s.MetaVibe, v => s.MetaVibe = v));
		sp.Children.Add(Toggle("🌈 Подсветка краёв экрана под музыку (цвет обложки, пульсирует под бас)", s.AmbientGlow, v => s.AmbientGlow = v));
		sp.Children.Add(Toggle("🖼 Карточка на рабочем столе: сейчас играет, напоминания, задачи (перетаскивается)", s.DesktopCard, v => s.DesktopCard = v));
		sp.Children.Add(Ui.Hint("🎙 Голосовая заметка — Ctrl+Alt+N. Модули панели: media (плеер Metamorph с обложкой и прогрессом), focus, reminder — добавляются в настройках панели темы."));
		sp.Children.Add(Toggle("Тихие звуки интерфейса (щелчок, «пуф», колокольчик)", s.UiSounds, v => s.UiSounds = v));
		sp.Children.Add(Toggle("История буфера обмена (только текст)", s.ClipboardHistory, v => s.ClipboardHistory = v));
		sp.Children.Add(Toggle("Сохранять историю буфера между запусками (не включайте, если копируете пароли)", s.ClipboardPersist, v => s.ClipboardPersist = v));
		sp.Children.Add(Toggle("Экран покоя: если играет музыка и ПК долго не трогают — полноэкранный плеер с часами", s.IdleScreen, v => s.IdleScreen = v));
		ComboBox minutes = new ComboBox { Width = 120.0, HorizontalAlignment = HorizontalAlignment.Left };
		int[] values = { 2, 5, 10, 15, 30 };
		foreach (int v in values)
		{
			minutes.Items.Add(Loc.F("{0} мин", v));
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
		sp.Children.Add(Ui.Row("Экран покоя через", minutes));

		sp.Children.Add(Ui.Header("Шрифт"));
		ComboBox font = new ComboBox { Width = 200.0, HorizontalAlignment = HorizontalAlignment.Left };
		font.Items.Add(Loc.T("Системный (Segoe UI)"));
		foreach (string f in ThemeFontService.CuratedFonts)
		{
			font.Items.Add(f);
		}
		font.SelectedIndex = Math.Max(0, Array.IndexOf(ThemeFontService.CuratedFonts, s.FontFamily) + 1);
		font.SelectionChanged += delegate
		{
			s.FontFamily = font.SelectedIndex <= 0 ? "" : ThemeFontService.CuratedFonts[font.SelectedIndex - 1];
			PlusService.Save();
		};
		sp.Children.Add(Ui.Row("Шрифт интерфейса Metamorph", font, "Применяется только к окнам самого Metamorph, системный шрифт Windows не меняется."));

				sp.Children.Add(Toggle("Discord: статус «Слушает Артист — Трек» с обложкой", s.Discord, v => s.Discord = v));
		TextBox id = Ui.TextBox(s.DiscordClientId, 240.0);
		id.LostFocus += delegate
		{
			if (id.Text.Trim() != s.DiscordClientId)
			{
				s.DiscordClientId = id.Text.Trim();
				PlusService.Save();
			}
		};
		sp.Children.Add(Ui.Row("Discord Application ID", id));
		sp.Children.Add(Ui.Hint("Создайте приложение на discord.com/developers → Applications → New Application (назовите, например, «Яндекс Музыка») и вставьте его Application ID. Discord должен быть запущен на этом ПК."));
		sp.Children.Add(Ui.Header("Доступность"));
		sp.Children.Add(Toggle("✨ Курсор-компаньон: лёгкий след искр за курсором (цвет темы)", CursorCompanionService.Settings.Enabled, v =>
		{
			CursorCompanionService.Settings.Enabled = v;
			CursorCompanionService.Save();
		}));
		sp.Children.Add(Toggle("🔤 Шрифт для дислексии (Comic Sans MS) для текста Metamorph", DyslexiaFontService.Enabled, v =>
		{
			DyslexiaFontService.SetEnabled(v);
		}));
		sp.Children.Add(Ui.Hint("Ctrl+Alt+H — история уведомлений Меты. Ctrl+Alt+Q — «Не беспокоить» (скрыть панель, док и карточки одной клавишей). Ctrl+Alt+S — «Тишина» (пауза обоев + тихие звуки). Ctrl+Alt+Z — экранная лупа."));
		sp.Children.Add(Ui.Header("Резервная копия"));
		sp.Children.Add(Ui.Hint("Все настройки, темы и напоминания в одном файле — для переноса на другой ПК."));
		WrapPanel backup = new WrapPanel();
		backup.Children.Add(Ui.Button("💾  Сохранить резервную копию", PlusService.ExportBackup));
		backup.Children.Add(Ui.Button("↩  Восстановить из копии", PlusService.ImportBackup));
		sp.Children.Add(backup);
		return sp;
	}

	// Кнопка сборки из исходников — для раздела «Обновления».
	public static UIElement BuildRebuild()
	{
		RegisterEnglish();
		StackPanel sp = new StackPanel();
		sp.Children.Add(Ui.Hint("Для запуска из исходников: git pull (если есть) → сборка → темы → запуск новой версии."));
		WrapPanel row = new WrapPanel();
		row.Children.Add(Ui.Button("🔄  Пересобрать из исходников", SelfUpdater.Rebuild));
		sp.Children.Add(row);
		return sp;
	}

	private static UIElement SlotRow(string label, int hour, Action<int> setHour, List<string> themes, string theme, Action<string> setTheme)
	{
		StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0.0, 3.0, 0.0, 3.0) };
		row.Children.Add(new TextBlock { Text = Loc.T(label), Width = 110.0, VerticalAlignment = VerticalAlignment.Center });
		ComboBox hours = new ComboBox { Width = 86.0, Margin = new Thickness(0.0, 0.0, 10.0, 0.0) };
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
		ComboBox names = new ComboBox { Width = 240.0 };
		names.Items.Add(Loc.T("— не менять —"));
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
		CheckBox box = new CheckBox
		{
			Content = new TextBlock { Text = Loc.T(text), TextWrapping = TextWrapping.Wrap },
			IsChecked = value,
			Margin = new Thickness(0.0, 4.0, 0.0, 4.0)
		};
		box.Click += delegate
		{
			apply(box.IsChecked == true);
			PlusService.Save();
			UiSounds.Click();
		};
		return box;
	}

	private static void RegisterEnglish()
	{
		if (_registered)
		{
			return;
		}
		_registered = true;
		Loc.AddEnglish(
			("Шрифт", "Font"),
			("Системный (Segoe UI)", "System (Segoe UI)"),
			("Шрифт интерфейса Metamorph", "Metamorph interface font"),
			("Применяется только к окнам самого Metamorph, системный шрифт Windows не меняется.", "Applies only to Metamorph's own windows; the Windows system font is not changed."),
			("Тема по времени суток (день / вечер / ночь)", "Theme by time of day (day / evening / night)"),
			("Три слота с плавным переливом. Не включайте одновременно с «Расписанием день/ночь» выше — они будут переключать темы наперекор друг другу. Сохраняется сразу.", "Three slots with a smooth blend. Don't enable it together with the day/night schedule above — they would fight over the theme. Saved immediately."),
			("Менять тему Metamorph самой: день / вечер / ночь (с плавным переливом)", "Switch the Metamorph theme automatically: day / evening / night (smooth blend)"),
			("Не удалось прочитать список тем.", "Couldn't read the theme list."),
			("☀  День с", "☀  Day from"),
			("🌇  Вечер с", "🌇  Evening from"),
			("🌙  Ночь с", "🌙  Night from"),
			("— не менять —", "— don't change —"),
			("✨  Применить сейчас", "✨  Apply now"),
			("Акцентный цвет плеера, напоминаний и панелей Плюс — из текущих обоев (для вновь открытых окон)", "Accent colour of the player, reminders and Plus panels from the current wallpaper (for newly opened windows)"),
			("Metamorph Плюс", "Metamorph Plus"),
			("Эти пункты сохраняются сразу.", "These options are saved immediately."),
			("Глобальные клавиши: Ctrl+Alt+Пробел / ← / → / L / M / F / R / V", "Global hotkeys: Ctrl+Alt+Space / ← / → / L / M / F / R / V"),
			("💃 Мета-тян реагирует на музыку: танцует под электронику, прыгает под рок, засыпает в тишине", "💃 Meta-chan reacts to music: dances to electronic, jumps to rock, falls asleep in silence"),
			("🌈 Подсветка краёв экрана под музыку (цвет обложки, пульсирует под бас)", "🌈 Screen-edge glow with the music (cover colour, pulses with the bass)"),
			("🖼 Карточка на рабочем столе: сейчас играет, напоминания, задачи (перетаскивается)", "🖼 Desktop card: now playing, reminders, tasks (draggable)"),
			("🎙 Голосовая заметка — Ctrl+Alt+N. Модули панели: media (плеер Metamorph с обложкой и прогрессом), focus, reminder — добавляются в настройках панели темы.", "🎙 Voice note — Ctrl+Alt+N. Bar modules media (Metamorph player with cover and progress), focus, reminder are added in the theme's bar settings."),
			("Тихие звуки интерфейса (щелчок, «пуф», колокольчик)", "Soft UI sounds (click, \"poof\", chime)"),
			("История буфера обмена (только текст)", "Clipboard history (text only)"),
			("Сохранять историю буфера между запусками (не включайте, если копируете пароли)", "Keep clipboard history between launches (don't enable if you copy passwords)"),
			("Экран покоя: если играет музыка и ПК долго не трогают — полноэкранный плеер с часами", "Idle screen: when music plays and the PC is idle — full-screen player with a clock"),
			("{0} мин", "{0} min"),
			("Экран покоя через", "Idle screen after"),
			("Discord: статус «Слушает Артист — Трек» с обложкой", "Discord: \"Listening to Artist — Track\" status with cover art"),
			("Discord Application ID", "Discord Application ID"),
			("Создайте приложение на discord.com/developers → Applications → New Application (назовите, например, «Яндекс Музыка») и вставьте его Application ID. Discord должен быть запущен на этом ПК.", "Create an app at discord.com/developers → Applications → New Application (name it e.g. \"Yandex Music\") and paste its Application ID. Discord must be running on this PC."),
			("Резервная копия", "Backup"),
			("Все настройки, темы и напоминания в одном файле — для переноса на другой ПК.", "All settings, themes and reminders in one file — to move to another PC."),
			("💾  Сохранить резервную копию", "💾  Save backup"),
			("↩  Восстановить из копии", "↩  Restore from backup"),
			("Для запуска из исходников: git pull (если есть) → сборка → темы → запуск новой версии.", "When running from source: git pull (if available) → build → themes → launch the new version."),
			("🔄  Пересобрать из исходников", "🔄  Rebuild from source"));
		Loc.AddEnglish(
			("Доступность", "Accessibility"),
			("✨ Курсор-компаньон: лёгкий след искр за курсором (цвет темы)", "✨ Cursor companion: a light sparkle trail behind the cursor (theme colour)"),
			("🔤 Шрифт для дислексии (Comic Sans MS) для текста Metamorph", "🔤 Dyslexia-friendly font (Comic Sans MS) for Metamorph's text"),
			("Ctrl+Alt+H — история уведомлений Меты. Ctrl+Alt+Q — «Не беспокоить» (скрыть панель, док и карточки одной клавишей). Ctrl+Alt+S — «Тишина» (пауза обоев + тихие звуки). Ctrl+Alt+Z — экранная лупа.", "Ctrl+Alt+H — Meta's announcement history. Ctrl+Alt+Q — \"Do not disturb\" (hide bar, dock and cards with one key). Ctrl+Alt+S — \"Quiet mode\" (pause wallpaper + mute sounds). Ctrl+Alt+Z — screen loupe."),
			("🌅 Утренний брифинг", "🌅 Morning briefing"),
			("Раз в день, в выбранный час, Мета коротко расскажет пузырём: сколько напоминаний и задач на сегодня, какая тема активна. Без голоса и без Telegram. Сохраняется сразу.", "Once a day, at the chosen hour, Meta will briefly say in a speech bubble: how many reminders and tasks are due today, and which theme is active. No voice, no Telegram. Saved immediately."),
			("Включить утренний брифинг от Меты", "Enable Meta's morning briefing"),
			("Говорить в", "Speak at"));
	}
}
