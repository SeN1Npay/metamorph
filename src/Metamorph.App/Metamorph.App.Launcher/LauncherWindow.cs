using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Metamorph.App.Dock;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Launcher;
using Metamorph.Core.Localization;
using Metamorph.Core.Models;
using Metamorph.Core.Native;
using Metamorph.Core.Services;

namespace Metamorph.App.Launcher;

internal sealed class LauncherWindow : Window
{
	private const int MaxResults = 9;

	private const double RowHeight = 42.0;

	private sealed record Row(LauncherItem Item, Grid View, TextBlock Title, TextBlock? Note, TextBlock? Glyph);

	private readonly App _app;

	private readonly TextBox _query;

	private readonly StackPanel _list = new StackPanel();

	private readonly TextBlock _hint;

	private readonly List<Row> _rows = new List<Row>();

	private List<LauncherItem> _windows = new List<LauncherItem>();

	private int _selected;

	private readonly Grid _root;

	private Win32.POINT _cursor;

	private readonly TextBlock _placeholder;

	private readonly TextBlock _empty;

	// Одна метка на весь список: переезжает к выбранной строке, как метка раздела в главном окне.
	private readonly CutBorder _mark = new CutBorder
	{
		Shape = CutShape.Blade,
		Cut = 12.0,
		Height = RowHeight,
		VerticalAlignment = VerticalAlignment.Top,
		IsHitTestVisible = false,
		RenderTransform = new TranslateTransform()
	};

	static LauncherWindow()
	{
		Loc.AddEnglish(("Приложение, окно, тема или команда", "App, window, theme or command"),
			("Ничего не нашлось. Попробуйте другое слово.", "Nothing found. Try another word."));
		Loc.AddEnglish(("Открыть Metamorph", "Open Metamorph"),
			("Выйти из системы? Несохранённые данные в программах могут быть потеряны.", "Sign out? Unsaved data in open apps may be lost."),
			("Перезагрузить компьютер? Несохранённые данные в программах могут быть потеряны.", "Restart the computer? Unsaved data in open apps may be lost."),
			("Выключить компьютер? Несохранённые данные в программах могут быть потеряны.", "Shut down the computer? Unsaved data in open apps may be lost."));
		Loc.AddEnglish(
			("Metamorph: музыка — пауза/продолжить", "Metamorph: music — play/pause"),
			("Metamorph: музыка — следующий трек", "Metamorph: music — next track"),
			("Metamorph: музыка — предыдущий трек", "Metamorph: music — previous track"),
			("Metamorph: фокус — начать (25 минут)", "Metamorph: focus — start (25 min)"),
			("Metamorph: фокус — остановить", "Metamorph: focus — stop"),
			("Metamorph: открыть помощника Меты", "Metamorph: open Meta's assistant"),
			("Metamorph: игры с Метой", "Metamorph: games with Meta"),
			("Metamorph: MetaCleaner — очистка и автозагрузка", "Metamorph: MetaCleaner — cleanup and startup"),
			("Metamorph: история буфера обмена", "Metamorph: clipboard history"),
			("Metamorph: быстрое напоминание", "Metamorph: quick reminder"),
			("Metamorph: обои — пауза/продолжить", "Metamorph: wallpaper — pause/resume"),
			("Metamorph: витрина рабочего стола", "Metamorph: desktop showcase"),
			("Metamorph: все горячие клавиши", "Metamorph: all hotkeys"));
	}

	public LauncherWindow(App app)
	{
		_app = app;
		base.Title = "Metamorph Launcher";
		base.WindowStyle = WindowStyle.None;
		base.AllowsTransparency = true;
		base.Background = Brushes.Transparent;
		base.ShowInTaskbar = false;
		base.Topmost = true;
		base.ResizeMode = ResizeMode.NoResize;
		base.Width = 720.0;
		base.SizeToContent = SizeToContent.Height;
		_query = new TextBox
		{
			FontSize = 22.0,
			FontWeight = FontWeights.SemiBold,
			FontStretch = FontStretches.SemiCondensed,
			BorderThickness = new Thickness(0.0),
			Background = Brushes.Transparent,
			Padding = new Thickness(8.0, 5.0, 8.0, 6.0)
		};
		_query.TextChanged += delegate
		{
			Refresh();
		};
		_query.PreviewKeyDown += OnKey;
		_placeholder = new TextBlock
		{
			FontSize = 22.0,
			FontStretch = FontStretches.SemiCondensed,
			Margin = new Thickness(18.0, 0.0, 14.0, 2.0),
			VerticalAlignment = VerticalAlignment.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
			IsHitTestVisible = false,
			Opacity = 0.7
		};
		_placeholder.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
		_empty = new TextBlock { Margin = new Thickness(18.0, 14.0, 18.0, 12.0), Visibility = Visibility.Collapsed };
		_empty.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
		_hint = new TextBlock
		{
			FontSize = 11.5,
			Margin = new Thickness(18.0, 10.0, 34.0, 0.0),
			TextTrimming = TextTrimming.CharacterEllipsis
		};
		_hint.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
		_mark.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
		StackPanel child = new StackPanel
		{
			Children =
			{
				new Grid { Children = { _placeholder, _query } },
				new Grid { Margin = new Thickness(2.0, 10.0, 2.0, 0.0), Children = { _mark, _list } },
				_empty,
				_hint
			}
		};
		_root = Surfaces.Raised(child, 20.0, new Thickness(1.0, 6.0, 1.0, 14.0));
		_root.Margin = new Thickness(28.0);
		base.Content = _root;
		base.Deactivated += delegate
		{
			// При Alt+F4 окно теряет фокус уже во время закрытия, а Hide() у закрывающегося окна бросает исключение.
			if (!_closing)
			{
				Hide();
			}
		};
	}

	private bool _closing;

	protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
	{
		base.OnClosing(e);
		_closing = !e.Cancel;
	}

	public void Toggle()
	{
		if (base.IsVisible)
		{
			Hide();
			return;
		}
		_hint.Text = Loc.T("Enter — выполнить · ↑↓ — выбор · Esc — закрыть · «=» калькулятор · «>» команды");
		_placeholder.Text = Loc.T("Приложение, окно, тема или команда");
		_empty.Text = Loc.T("Ничего не нашлось. Попробуйте другое слово.");
		AppCatalog.RefreshAsync().ContinueWith((Task _) => base.Dispatcher.InvokeAsync(delegate
		{
			if (base.IsVisible)
			{
				Refresh();
			}
		}));
		_windows = OpenWindows();
		Win32.GetCursorPos(out _cursor);
		_query.Text = "";
		Refresh();
		PositionOnCursorScreen();
		Show();
		Activate();
		_query.Focus();
		Keyboard.Focus(_query);
		Surfaces.Open(_root, 220.0);
	}

	private void PositionOnCursorScreen()
	{
		Win32.GetCursorPos(out var pt);
		Rect workAreaDip = (Display.All().FirstOrDefault((Display d) => d.Contains(pt.X, pt.Y)) ?? Display.PrimaryDisplay).WorkAreaDip;
		base.Left = workAreaDip.Left + (workAreaDip.Width - base.Width) / 2.0;
		base.Top = workAreaDip.Top + workAreaDip.Height * 0.18;
	}

	private static readonly (string Id, string Title, string Words)[] Sections =
	{
		("home", "Главная", "быстрые переключатели, текущая тема, профиль"),		("themes", "Темы", "оформление, цвета, акцент, применить тему"),
		("wallpaper", "Обои", "видеообои, картинки, GIF, расписание обоев"),
		("mascot", "Мета-тян", "маскот, помощник, языковая модель, Telegram"),
		("editor", "Редактор темы", "панель, док, остров, шрифт, стиль, курсор"),
		("gallery", "Галерея тем", "скачать темы, каталог"),
		("music", "Музыка", "Яндекс Музыка, плеер, Плюс, буфер обмена, звуки"),
		("reminders", "Напоминания", "будильник, таймер"),
		("tasks", "Задачи", "список дел"),
		("cleaner", "MetaCleaner", "очистка диска, автозагрузка"),
		("settings", "Настройки", "горячие клавиши, автозапуск, обновления, язык")
	};

	private static string SectionGlyph(string id) => id switch
	{
		"home" => "\ue80f",
		"themes" => "\ue790",
		"wallpaper" => "\ueb9f",
		"mascot" => "\ue77b",
		"editor" => "\ue70f",
		"gallery" => "\ue7b8",
		"music" => "\ue8d6",
		"reminders" => "\ue823",
		"tasks" => "\ue73a",
		"cleaner" => "\ue74d",
		_ => "\ue713"
	};

	private IEnumerable<LauncherItem> Commands()
	{
		foreach (ThemeProfile item in _app.Services.Profiles.LoadAll())
		{
			ThemeProfile t = item;
			yield return new LauncherItem(Loc.F("Тема: {0}", t.Name), t.Description, "\ue790", delegate
			{
				_app.ApplyThemeAsync(t);
			}, Swatches: new[] { t.Palette.Background, t.Palette.Surface, t.Palette.Accent, t.Palette.Accent2, t.Palette.Green, t.Palette.Yellow, t.Palette.Red });
		}
		yield return new LauncherItem(Loc.T("Metamorph: вернуть предыдущую тему"), Loc.T("Шаг назад по истории тем"), "\ue7a7", delegate
		{
			_ = _app.ApplyPreviousThemeAsync();
		});		// Поиск по разделам Metamorph: «обои», «док», «шрифт» и т. п. сразу открывают нужную вкладку.
		foreach ((string Id, string Title, string Words) s in Sections)
		{
			string id = s.Id;
			yield return new LauncherItem(Loc.T("Раздел") + ": " + Loc.T(s.Title) + " — " + Loc.T(s.Words), Loc.T("Открыть в Metamorph"), SectionGlyph(id), () => _app.ShowMainSection(id));
		}		// Все действия горячих клавиш попадают в палитру автоматически, с подписью сочетания.
		// Оконные (половины экрана, по центру) не включаем: из лаунчера они применились бы к самому лаунчеру.
		Dictionary<string, string> keys = _app.Services.Settings.Current.Hotkeys ?? HotkeyActions.Defaults();
		foreach (string action in HotkeyActions.All)
		{
			if (!HotkeyActions.InPalette(action))
			{
				continue;
			}
			string a = action;
			string title = HotkeyActions.Titles.TryGetValue(a, out string name) ? Loc.T(name) : a;
			string gesture = keys.TryGetValue(a, out string g) && !string.IsNullOrWhiteSpace(g) ? g : "";
			yield return new LauncherItem("Metamorph: " + title, gesture, "\ue765", () => _app.RunHotkeyAction(a));
		}
		yield return new LauncherItem(Loc.T("Metamorph: вернуть исходный вид Windows"), "", "\ue7a7", Confirmed("Вернуть цвета, обои и панель задач к состоянию до первого применения темы Metamorph?", "Вернуть исходный вид", delegate
		{
			_app.RestoreOriginalAsync();
		}));
		// ---------- расширенная командная палитра Metamorph (идеи суда 12/27/56/80): музыка, фокус, помощник, игры —
		// команды только самого Metamorph, без поиска файлов и без запуска сторонних программ. ----------
		yield return new LauncherItem(Loc.T("Metamorph: фокус — начать (25 минут)"), "", "\ue916", () => Metamorph.App.Plus.FocusService.Start(null));
		yield return new LauncherItem(Loc.T("Metamorph: фокус — остановить"), "", "\ue71a", Metamorph.App.Plus.FocusService.Stop);
		yield return new LauncherItem(Loc.T("Metamorph: MetaCleaner — очистка и автозагрузка"), "", "\ue74d", Metamorph.App.Cleaner.CleanerHub.Show);
		yield return new LauncherItem(Loc.T("Metamorph: все горячие клавиши"), "", "\ue765", () => Metamorph.App.Plus.HotkeysSheet.ShowWindow(_app));
		yield return new LauncherItem(Loc.T("Metamorph: собрать отчёт"), Loc.T("Диагностика"), "\ue9d9", delegate
		{
			try
			{
				_app.CreateDiagnosticsReport();
			}
			catch (Exception ex)
			{
				Log.Error("Отчёт", ex);
			}
		});
		yield return new LauncherItem(Loc.T("Перезапустить Проводник"), "explorer.exe", "\ue72c", ExplorerService.Restart);
		yield return new LauncherItem(Loc.T("Заблокировать"), Loc.T("Питание"), "\ue72e", PowerActions.Lock);
		yield return new LauncherItem(Loc.T("Сон"), Loc.T("Питание"), "\ue708", PowerActions.Sleep);
		// Необратимые действия питания — только после подтверждения (Enter по неточному поиску не должен выключать ПК).
		yield return new LauncherItem(Loc.T("Выйти из системы"), Loc.T("Питание"), "\ue748", Confirmed("Выйти из системы? Несохранённые данные в программах могут быть потеряны.", "Выйти из системы", PowerActions.SignOut));
		yield return new LauncherItem(Loc.T("Перезагрузка"), Loc.T("Питание"), "\ue777", Confirmed("Перезагрузить компьютер? Несохранённые данные в программах могут быть потеряны.", "Перезагрузка", PowerActions.Restart));
		yield return new LauncherItem(Loc.T("Выключение"), Loc.T("Питание"), "\ue7e8", Confirmed("Выключить компьютер? Несохранённые данные в программах могут быть потеряны.", "Выключение", PowerActions.Shutdown));
	}

	private static Action Confirmed(string question, string title, Action action)
	{
		return delegate
		{
			if (MetaDialog.Show(Loc.T(question), Loc.T(title), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
			{
				action();
			}
		};
	}

	private static IEnumerable<LauncherItem> Apps()
	{
		return AppCatalog.Current.Select((AppEntry a) => new LauncherItem(a.Name, Loc.T("Приложение"), "\ue71d", a.Launch, a.IconPath));
	}

	private static List<LauncherItem> OpenWindows()
	{
		uint own = (uint)Environment.ProcessId;
		List<LauncherItem> result = new List<LauncherItem>();
		Win32.EnumWindows(delegate(nint hwnd, nint _)
		{
			try
			{
				if (!Win32.IsWindowVisible(hwnd) || Win32.IsCloaked(hwnd))
				{
					return true;
				}
				if (Win32.GetAncestor(hwnd, 3u) != hwnd)
				{
					return true;
				}
				if ((NativeMethods.GetWindowLong(hwnd, -20) & 0x80) != 0L)
				{
					return true;
				}
				Win32.GetWindowThreadProcessId(hwnd, out var pid);
				if (pid == own)
				{
					return true;
				}
				int windowTextLength = NativeMethods.GetWindowTextLength(hwnd);
				if (windowTextLength == 0)
				{
					return true;
				}
				StringBuilder stringBuilder = new StringBuilder(windowTextLength + 1);
				NativeMethods.GetWindowText(hwnd, stringBuilder, stringBuilder.Capacity);
				string text = stringBuilder.ToString();
				if ((text == "Program Manager" || (text != null && text.Length == 0)) ? true : false)
				{
					return true;
				}
				string text2;
				try
				{
					text2 = Process.GetProcessById((int)pid).ProcessName;
				}
				catch
				{
					text2 = "";
				}
				nint h = hwnd;
				result.Add(new LauncherItem(text, Loc.F("Окно · {0}", text2), "\ue8a7", delegate
				{
					Focus(h);
				}, null, h));
			}
			catch
			{
			}
			return true;
		}, IntPtr.Zero);
		return result;
	}

	private static void Focus(nint hwnd)
	{
		if (Win32.IsIconic(hwnd))
		{
			Win32.ShowWindow(hwnd, 9);
		}
		Win32.SetForegroundWindow(hwnd);
	}

	private IEnumerable<LauncherItem> Search(string query)
	{
		string q = query.Trim();
		if (q.StartsWith('='))
		{
			string text = q;
			string text2 = text.Substring(1, text.Length - 1);
			if (Calculator.TryEvaluate(text2, out var value))
			{
				yield return CalcItem(text2, value);
			}
			yield break;
		}
		if (q.Length > 0 && Calculator.LooksLikeExpression(q) && Calculator.TryEvaluate(q, out var value2))
		{
			yield return CalcItem(q, value2);
		}
		if (q.StartsWith('>'))
		{
			IEnumerable<LauncherItem> items = Commands();
			string text = q;
			foreach (LauncherItem item in FuzzyMatcher.Filter(items, text.Substring(1, text.Length - 1), (LauncherItem i) => i.Title, 9))
			{
				yield return item;
			}
			yield break;
		}
		if (q.Length == 0)
		{
			foreach (LauncherItem item2 in _windows.Take(5))
			{
				yield return item2;
			}
			foreach (LauncherItem item3 in Apps().Take(9))
			{
				yield return item3;
			}
			yield break;
		}
		IEnumerable<LauncherItem> items2 = _windows.Concat(Apps()).Concat(Commands());
		foreach (LauncherItem item4 in FuzzyMatcher.Filter(items2, q, (LauncherItem i) => i.Title, 9))
		{
			yield return item4;
		}
		string web = _app.Services.Settings.Current.Launcher.WebSearch;
		if (!string.IsNullOrWhiteSpace(web) && web.Contains("{0}"))
		{
			yield return new LauncherItem(Loc.F("Искать в интернете: {0}", q), new Uri(web.Replace("{0}", "x")).Host, "\ue721", delegate
			{
				Process.Start(new ProcessStartInfo(string.Format(web, Uri.EscapeDataString(q)))
				{
					UseShellExecute = true
				});
			});
		}
	}

	private static LauncherItem CalcItem(string expr, double value)
	{
		string text = Calculator.Format(value);
		return new LauncherItem("= " + text, Loc.F("{0} · Enter — скопировать", expr.Trim()), "\ue8ef", delegate
		{
			Clipboard.SetText(text);
		});
	}

	private void Refresh()
	{
		List<LauncherItem> list;
		try
		{
			list = Search(_query.Text).Take(10).ToList();
		}
		catch (Exception ex)
		{
			Log.Error("Лаунчер: поиск", ex);
			list = new List<LauncherItem>();
		}
		_list.Children.Clear();
		_rows.Clear();
		foreach (LauncherItem item in list)
		{
			AddRow(item);
		}
		_selected = 0;
		_placeholder.Visibility = (_query.Text.Length == 0) ? Visibility.Visible : Visibility.Collapsed;
		_empty.Visibility = (_rows.Count == 0) ? Visibility.Visible : Visibility.Collapsed;
		_mark.Visibility = (_rows.Count == 0) ? Visibility.Collapsed : Visibility.Visible;
		Highlight(glide: false);
	}

	private void AddRow(LauncherItem item)
	{
		Grid grid = new Grid { Height = RowHeight, Background = Brushes.Transparent, Cursor = Cursors.Hand };
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58.0) });
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		ImageSource? icon = (item.IconPath != null) ? SafeIcon(item.IconPath) : ((item.Window != IntPtr.Zero) ? WindowIcon(item.Window) : null);
		TextBlock? glyph = null;
		if (icon == null)
		{
			glyph = Surfaces.Glyph(item.Glyph, 16.0);
			grid.Children.Add(glyph);
		}
		else
		{
			grid.Children.Add(new Image { Source = icon, Width = 24.0, Height = 24.0, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
		}
		TextBlock title = new TextBlock
		{
			Text = item.Title,
			FontSize = 14.0,
			VerticalAlignment = VerticalAlignment.Center,
			TextTrimming = TextTrimming.CharacterEllipsis
		};
		Grid.SetColumn(title, 1);
		grid.Children.Add(title);
		TextBlock? note = null;
		if (item.Swatches != null)
		{
			// Тема показывает свои цвета теми же образцами, что и строка в разделе «Темы».
			StackPanel fan = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16.0, 0.0, 26.0, 0.0) };
			foreach (string color in item.Swatches)
			{
				fan.Children.Add(new CutBorder { Shape = CutShape.Slant, Cut = 6.0, Width = 20.0, Height = 16.0, Margin = new Thickness(-5.0, 0.0, 0.0, 0.0), Background = BrushFactory.Solid(color) });
			}
			Grid.SetColumn(fan, 2);
			grid.Children.Add(fan);
			if (item.Subtitle.Length > 0)
			{
				grid.ToolTip = item.Subtitle;
			}
		}
		else if (item.Subtitle.Length > 0)
		{
			note = new TextBlock
			{
				Text = item.Subtitle,
				FontSize = 12.0,
				MaxWidth = 230.0,
				Margin = new Thickness(16.0, 0.0, 26.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center,
				TextTrimming = TextTrimming.CharacterEllipsis
			};
			Grid.SetColumn(note, 2);
			grid.Children.Add(note);
		}
		int index = _rows.Count;
		grid.MouseMove += delegate
		{
			// Список открылся под неподвижным курсором: выбор остаётся за первой строкой, иначе Enter запустит не то.
			Win32.GetCursorPos(out var now);
			if (_selected == index || (now.X == _cursor.X && now.Y == _cursor.Y))
			{
				return;
			}
			_selected = index;
			Highlight();
		};
		grid.MouseLeftButtonUp += delegate
		{
			Execute(index);
		};
		_rows.Add(new Row(item, grid, title, note, glyph));
		_list.Children.Add(grid);
	}

	private static ImageSource? SafeIcon(string path)
	{
		try
		{
			return DockIcons.FromShell(path, 32);
		}
		catch
		{
			return null;
		}
	}

	private static ImageSource? WindowIcon(nint hwnd)
	{
		try
		{
			nint num = Win32.SendMessage(hwnd, 127, new IntPtr(1), IntPtr.Zero);
			if (num == IntPtr.Zero)
			{
				num = Win32.SendMessage(hwnd, 127, new IntPtr(2), IntPtr.Zero);
			}
			return (num == IntPtr.Zero) ? null : DockIcons.FromHIcon(num);
		}
		catch
		{
			return null;
		}
	}

	private void Highlight(bool glide = true)
	{
		for (int i = 0; i < _rows.Count; i++)
		{
			bool on = i == _selected;
			_rows[i].Title.SetResourceReference(TextBlock.ForegroundProperty, on ? "AccentTextBrush" : "TextBrush");
			_rows[i].Title.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
			_rows[i].Note?.SetResourceReference(TextBlock.ForegroundProperty, on ? "AccentTextBrush" : "SubTextBrush");
			_rows[i].Glyph?.SetResourceReference(TextBlock.ForegroundProperty, on ? "AccentTextBrush" : "AccentBrush");
		}
		TranslateTransform move = (TranslateTransform)_mark.RenderTransform;
		double y = Math.Max(0, _selected) * RowHeight;
		if (glide && !Motion.Reduced)
		{
			move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(y, new Duration(TimeSpan.FromMilliseconds(130.0))) { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } });
			return;
		}
		move.BeginAnimation(TranslateTransform.YProperty, null);
		move.Y = y;
	}

	private void OnKey(object sender, KeyEventArgs e)
	{
		Key key = e.Key;
		if (key <= Key.Return)
		{
			if (key != Key.Tab)
			{
				if (key == Key.Return)
				{
					Execute(_selected);
					e.Handled = true;
				}
				return;
			}
			if (Keyboard.Modifiers != 0)
			{
				return;
			}
		}
		else
		{
			switch (key)
			{
			default:
				return;
			case Key.Escape:
				Hide();
				e.Handled = true;
				return;
			case Key.Down:
				break;
			case Key.Up:
				if (_rows.Count > 0)
				{
					_selected = (_selected - 1 + _rows.Count) % _rows.Count;
				}
				Highlight();
				e.Handled = true;
				return;
			}
		}
		if (_rows.Count > 0)
		{
			_selected = (_selected + 1) % _rows.Count;
		}
		Highlight();
		e.Handled = true;
	}

	private void Execute(int index)
	{
		if (index < 0 || index >= _rows.Count)
		{
			return;
		}
		LauncherItem item = _rows[index].Item;
		Hide();
		try
		{
			item.Execute();
		}
		catch (Exception ex)
		{
			Log.Error("Лаунчер: " + item.Title, ex);
			MetaDialog.Show(ex.Message, "Metamorph", MessageBoxButton.OK, MessageBoxImage.Exclamation);
		}
	}

	protected override void OnSourceInitialized(EventArgs e)
	{
		base.OnSourceInitialized(e);
		WindowEffects.MakeToolWindow(new WindowInteropHelper(this).Handle, noActivate: false);
	}
}
