using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Metamorph.App.Infrastructure;
using Metamorph.App.Views;
using Metamorph.Core.Localization;
using Metamorph.Core.Models;

namespace Metamorph.App.Plus;

// Вкладка «Контекстные сцены» в настройках: список правил «условие → профиль настроек».
// Срабатывает первое включённое совпавшее правило сверху списка — порядок строк и есть приоритет.
internal static class ScenesPanel
{
	private static bool _locReady;

	public static UIElement Build()
	{
		RegisterEnglish();
		SceneSettings settings = SceneService.Settings;
		StackPanel sp = new StackPanel();
		sp.Children.Add(Ui.Header("🎬 Контекстные сцены"));
		sp.Children.Add(Ui.Hint("Правило «если … — то …»: активное приложение, время суток или питание от батареи переключают тему, панель, док и обои Metamorph. Срабатывает первое подходящее правило сверху списка — порядок строк и есть приоритет. Правила никогда не запускают и не закрывают сторонние программы — только настройки самого Metamorph. Сохраняется сразу."));
		CheckBox enabled = new CheckBox
		{
			Content = new TextBlock { Text = Loc.T("Включить контекстные сцены"), TextWrapping = TextWrapping.Wrap },
			IsChecked = settings.Enabled,
			Margin = new Thickness(0.0, 4.0, 0.0, 12.0)
		};
		enabled.Click += delegate
		{
			settings.Enabled = enabled.IsChecked == true;
			SceneService.Save();
			UiSounds.Click();
		};
		sp.Children.Add(enabled);
		StackPanel rows = new StackPanel();
		sp.Children.Add(rows);
		List<string> themeNames = AppBridge.Themes().Select(t => t.Name).ToList();
		void Rebuild()
		{
			rows.Children.Clear();
			if (settings.Rules.Count == 0)
			{
				rows.Children.Add(Ui.Hint("Правил пока нет — добавьте первое кнопкой ниже."));
			}
			foreach (SceneRule rule in settings.Rules.ToList())
			{
				rows.Children.Add(BuildRuleCard(rule, themeNames, Rebuild));
			}
		}
		Rebuild();
		Button add = Ui.Button("＋  Добавить правило", delegate
		{
			settings.Rules.Add(new SceneRule { Name = Loc.T("Новое правило") });
			SceneService.Save();
			Rebuild();
		}, primary: true);
		add.HorizontalAlignment = HorizontalAlignment.Left;
		sp.Children.Add(add);
		return sp;
	}

	private static UIElement BuildRuleCard(SceneRule rule, List<string> themeNames, Action onChanged)
	{
		StackPanel body = new StackPanel();

		// ---------- заголовок: включено / имя / удалить ----------
		Grid head = new Grid();
		head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		CheckBox enabled = new CheckBox { IsChecked = rule.Enabled, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0.0, 0.0, 8.0, 0.0), ToolTip = Loc.T("Включено") };
		enabled.Click += delegate
		{
			rule.Enabled = enabled.IsChecked == true;
			SceneService.Save();
		};
		head.Children.Add(enabled);
		TextBox name = new TextBox { Text = rule.Name, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
		name.LostFocus += delegate
		{
			rule.Name = name.Text.Trim();
			SceneService.Save();
		};
		Grid.SetColumn(name, 1);
		head.Children.Add(name);
		Button remove = new Button { Content = "✕", MinWidth = 30.0, MinHeight = 30.0, ToolTip = Loc.T("Удалить правило"), Margin = new Thickness(8.0, 0.0, 0.0, 0.0) };
		remove.Click += delegate
		{
			if (Ui.Confirm(remove, Loc.F("Удалить правило «{0}»?", rule.Name.Length > 0 ? rule.Name : Loc.T("без названия"))))
			{
				SceneService.Settings.Rules.Remove(rule);
				SceneService.Save();
				onChanged();
			}
		};
		Grid.SetColumn(remove, 2);
		head.Children.Add(remove);
		body.Children.Add(head);

		// ---------- триггер ----------
		ComboBox trigger = new ComboBox { Margin = new Thickness(0.0, 8.0, 0.0, 0.0) };
		string[] triggerLabels = { "Активное приложение", "Время суток", "Питание" };
		foreach (string t in triggerLabels)
		{
			trigger.Items.Add(Loc.T(t));
		}
		trigger.SelectedIndex = (int)rule.Trigger;
		trigger.SelectionChanged += delegate
		{
			if (trigger.SelectedIndex >= 0)
			{
				rule.Trigger = (SceneTrigger)trigger.SelectedIndex;
				SceneService.Save();
				onChanged();
			}
		};
		body.Children.Add(Ui.Row("Когда", trigger, null, 90.0));

		switch (rule.Trigger)
		{
		case SceneTrigger.Process:
		{
			TextBox names = Ui.TextBox(rule.ProcessNames);
			names.LostFocus += delegate
			{
				rule.ProcessNames = names.Text.Trim();
				SceneService.Save();
			};
			body.Children.Add(Ui.Row("Процессы", names, "Имена процессов через запятую, без «.exe» — посмотреть можно в диспетчере задач на вкладке «Подробности» (например: eldenring, csgo, obs64).", 90.0));
			break;
		}
		case SceneTrigger.Time:
		{
			StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
			row.Children.Add(TimeBox(rule.TimeFrom, t => rule.TimeFrom = t));
			row.Children.Add(new TextBlock { Text = "–", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6.0, 0.0, 6.0, 0.0) });
			row.Children.Add(TimeBox(rule.TimeTo, t => rule.TimeTo = t));
			body.Children.Add(Ui.Row("С – до", row, "Формат ЧЧ:ММ. Диапазон может переходить через полночь, например 22:00–06:00.", 90.0));
			break;
		}
		case SceneTrigger.Power:
		{
			ComboBox power = new ComboBox { Width = 160.0 };
			string[] powerLabels = { "На батарее", "Заряжается", "Низкий заряд" };
			foreach (string p in powerLabels)
			{
				power.Items.Add(Loc.T(p));
			}
			power.SelectedIndex = (int)rule.Power;
			power.SelectionChanged += delegate
			{
				if (power.SelectedIndex >= 0)
				{
					rule.Power = (ScenePower)power.SelectedIndex;
					SceneService.Save();
					onChanged();
				}
			};
			StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
			row.Children.Add(power);
			if (rule.Power == ScenePower.LowBattery)
			{
				ComboBox percent = new ComboBox { Width = 90.0, Margin = new Thickness(10.0, 0.0, 0.0, 0.0) };
				int[] values = { 10, 15, 20, 30, 40 };
				foreach (int v in values)
				{
					percent.Items.Add(v + "%");
				}
				percent.SelectedIndex = Math.Max(0, Array.IndexOf(values, rule.LowBatteryPercent));
				percent.SelectionChanged += delegate
				{
					if (percent.SelectedIndex >= 0)
					{
						rule.LowBatteryPercent = values[percent.SelectedIndex];
						SceneService.Save();
					}
				};
				row.Children.Add(percent);
			}
			body.Children.Add(Ui.Row("Когда", row, null, 90.0));
			break;
		}
		}

		// ---------- профиль: что применять ----------
		body.Children.Add(new TextBlock { Text = Loc.T("Что включить:"), Margin = new Thickness(0.0, 10.0, 0.0, 2.0), Foreground = Ui.Res("SubTextBrush") });
		ComboBox theme = new ComboBox();
		theme.Items.Add(Loc.T("— не менять —"));
		foreach (string t in themeNames)
		{
			theme.Items.Add(t);
		}
		theme.SelectedIndex = Math.Max(0, themeNames.FindIndex(t => string.Equals(t, rule.ThemeName, StringComparison.CurrentCultureIgnoreCase)) + 1);
		theme.SelectionChanged += delegate
		{
			rule.ThemeName = theme.SelectedIndex <= 0 ? null : themeNames[theme.SelectedIndex - 1];
			SceneService.Save();
		};
		body.Children.Add(Ui.Row("Тема", theme, null, 90.0));
		body.Children.Add(Ui.Row("Панель", TriBox(rule.BarVisible, "показать", "скрыть", v =>
		{
			rule.BarVisible = v;
			SceneService.Save();
		}), null, 90.0));
		body.Children.Add(Ui.Row("Док", TriBox(rule.DockVisible, "показать", "скрыть", v =>
		{
			rule.DockVisible = v;
			SceneService.Save();
		}), null, 90.0));
		body.Children.Add(Ui.Row("Обои", TriBox(rule.EffectsPaused, "на паузу", "играть", v =>
		{
			rule.EffectsPaused = v;
			SceneService.Save();
		}), null, 90.0));

		Border card = Ui.Card(body);
		card.Margin = new Thickness(0.0, 0.0, 0.0, 10.0);
		return card;
	}

	private static TextBox TimeBox(string initial, Action<string> apply)
	{
		string last = initial;
		TextBox box = new TextBox { Text = initial, Width = 70.0 };
		box.LostFocus += delegate
		{
			string text = box.Text.Trim();
			if (TimeOfDayParser.TryParse(text, out _))
			{
				last = text;
				apply(text);
				SceneService.Save();
			}
			else
			{
				box.Text = last;
				Motion.Shake(box);
			}
		};
		return box;
	}

	// Комбобокс «— не менять — / trueText / falseText» для bool?.
	private static ComboBox TriBox(bool? value, string trueText, string falseText, Action<bool?> apply)
	{
		ComboBox combo = new ComboBox { Width = 160.0 };
		combo.Items.Add(Loc.T("— не менять —"));
		combo.Items.Add(Loc.T(trueText));
		combo.Items.Add(Loc.T(falseText));
		combo.SelectedIndex = value == true ? 1 : (value == false ? 2 : 0);
		combo.SelectionChanged += delegate
		{
			apply(combo.SelectedIndex switch
			{
				1 => true,
				2 => false,
				_ => (bool?)null
			});
		};
		return combo;
	}

	private static void RegisterEnglish()
	{
		if (_locReady)
		{
			return;
		}
		_locReady = true;
		Loc.AddEnglish(
			("🎬 Контекстные сцены", "🎬 Context scenes"),
			("Правило «если … — то …»: активное приложение, время суток или питание от батареи переключают тему, панель, док и обои Metamorph. Срабатывает первое подходящее правило сверху списка — порядок строк и есть приоритет. Правила никогда не запускают и не закрывают сторонние программы — только настройки самого Metamorph. Сохраняется сразу.", "An \"if … then …\" rule: the active app, time of day, or battery power switches Metamorph's theme, bar, dock and wallpaper. The first matching enabled rule from the top of the list wins — row order is priority. Rules never launch or close other programs — only Metamorph's own settings. Saved immediately."),
			("Включить контекстные сцены", "Enable context scenes"),
			("Правил пока нет — добавьте первое кнопкой ниже.", "No rules yet — add the first one with the button below."),
			("＋  Добавить правило", "＋  Add rule"),
			("Новое правило", "New rule"),
			("Включено", "Enabled"),
			("Удалить правило", "Delete rule"),
			("Удалить правило «{0}»?", "Delete rule \"{0}\"?"),
			("без названия", "untitled"),
			("Активное приложение", "Active app"),
			("Время суток", "Time of day"),
			("Питание", "Power"),
			("Когда", "When"),
			("Процессы", "Processes"),
			("Имена процессов через запятую, без «.exe» — посмотреть можно в диспетчере задач на вкладке «Подробности» (например: eldenring, csgo, obs64).", "Process names separated by commas, without \".exe\" — check Task Manager's \"Details\" tab (e.g.: eldenring, csgo, obs64)."),
			("С – до", "From – to"),
			("Формат ЧЧ:ММ. Диапазон может переходить через полночь, например 22:00–06:00.", "HH:mm format. The range can cross midnight, e.g. 22:00–06:00."),
			("На батарее", "On battery"),
			("Заряжается", "Charging"),
			("Низкий заряд", "Low battery"),
			("Что включить:", "What to apply:"),
			("Тема", "Theme"),
			("— не менять —", "— don't change —"),
			("Панель", "Bar"),
			("показать", "show"),
			("скрыть", "hide"),
			("Док", "Dock"),
			("Обои", "Wallpaper"),
			("на паузу", "pause"),
			("играть", "play"));
	}
}
