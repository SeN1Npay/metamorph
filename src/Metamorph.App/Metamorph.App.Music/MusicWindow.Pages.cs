using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Music;

// Страницы: вход, настройки (оформление и поведение), статистика прослушиваний.
internal sealed partial class MusicWindow
{
	private static readonly string[] AccentPresets = { "#CBA6F7", "#89B4FA", "#74C7EC", "#94E2D5", "#A6E3A1", "#F9E2AF", "#FFDB4D", "#FAB387", "#F38BA8", "#F5C2E7", "#FF4D6D", "#FFFFFF" };

	private static readonly int[] RadiusPresets = { 0, 6, 12, 22 };

	private static readonly double[] ScalePresets = { 0.9, 1.0, 1.1, 1.25 };

	private static readonly int[] QualityPresets = { 320, 192, 128 };

	// ---------- вход ----------

	private UIElement BuildLoginPage()
	{
		StackPanel sp = Page(620.0);
		sp.Children.Add(Para(Loc.T("Metamorph подключается к Яндекс Музыке от вашего имени. Токен хранится только на этом компьютере в зашифрованном виде и отправляется только на серверы Яндекса.")));
		sp.Children.Add(Para(Loc.T("1. Нажмите «Открыть вход Яндекса» и войдите в свой аккаунт."), fg: true));
		sp.Children.Add(Para(Loc.T("2. После входа браузер откроет страницу Яндекса. Скопируйте адрес из адресной строки целиком: в нём есть «access_token=…»."), fg: true));
		sp.Children.Add(Para(Loc.T("3. Вставьте адрес (или сам токен) в поле ниже и нажмите «Войти»."), fg: true));
		Button open = Btn(Loc.T("Открыть вход Яндекса"), OpenOAuth);
		open.HorizontalAlignment = HorizontalAlignment.Left;
		open.Padding = new Thickness(16.0, 8.0, 16.0, 8.0);
		open.Margin = new Thickness(0.0, 10.0, 0.0, 14.0);
		sp.Children.Add(open);
		TextBox box = new TextBox();
		StyleBox(box);
		sp.Children.Add(box);
		TextBlock error = new TextBlock
		{
			Foreground = MusicTheme.Red,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
		};
		Button login = Btn(Loc.T("Войти"), () => { }, accent: true);
		login.HorizontalAlignment = HorizontalAlignment.Left;
		login.Padding = new Thickness(16.0, 8.0, 16.0, 8.0);
		login.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
		login.Click += async delegate
		{
			string? token = YandexMusicClient.ExtractToken(box.Text);
			if (token == null)
			{
				error.Text = Loc.T("Не нашёл токен. Вставьте адрес страницы после входа (с «access_token=») или сам токен.");
				return;
			}
			login.IsEnabled = false;
			error.Text = Loc.T("Проверяю…");
			try
			{
				await _player.LoginAsync(token);
				error.Text = "";
			}
			catch (YandexAuthException)
			{
				error.Text = Loc.T("Яндекс не принял токен. Попробуйте войти ещё раз.");
			}
			catch (Exception ex)
			{
				error.Text = Loc.F("Не удалось войти: {0}", ex.Message);
			}
			finally
			{
				login.IsEnabled = true;
			}
		};
		box.KeyDown += (_, e) =>
		{
			if (e.Key == Key.Return)
			{
				e.Handled = true;
				login.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
			}
		};
		sp.Children.Add(login);
		sp.Children.Add(error);
		sp.Children.Add(Para(Loc.T("Чтобы слушать треки целиком, нужна подписка Яндекс Плюс: без неё Яндекс может отдавать только фрагменты или отказывать в воспроизведении."), top: 18.0));
		return sp;
	}

	private void OpenOAuth()
	{
		try
		{
			Process.Start(new ProcessStartInfo(YandexMusicClient.OAuthUrl) { UseShellExecute = true })?.Dispose();
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка: не открыть браузер — " + ex.Message);
			MetaDialog.Show(this, YandexMusicClient.OAuthUrl, Loc.T("Откройте адрес в браузере"));
		}
	}

	// ---------- настройки ----------

	private UIElement BuildSettingsPage()
	{
		StackPanel sp = Page(760.0);
		sp.Children.Add(Caption(Loc.T("Аккаунт")));
		YandexMusicClient? y = _player.Yandex;
		MusicAccount? account = y?.Account;
		sp.Children.Add(Para(y == null ? Loc.T("Вход не выполнен.") : (account == null ? Loc.T("Вход выполнен.") : account.DisplayName + " (" + account.Login + ")" + (account.HasPlus ? " · " + Loc.T("Яндекс Плюс") : " · " + Loc.T("без Плюса"))), fg: true));
		Button accountButton = y == null ? Btn(Loc.T("Войти"), () => Navigate(Section.Login), accent: true) : Danger(Btn(Loc.T("Выйти из аккаунта"), delegate
		{
			if (MetaDialog.Show(this, Loc.T("Выйти из Яндекс Музыки? Токен будет удалён с этого компьютера."), Loc.T("Музыка"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
			{
				_player.Logout();
			}
		}));
		accountButton.HorizontalAlignment = HorizontalAlignment.Left;
		accountButton.Padding = new Thickness(16.0, 8.0, 16.0, 8.0);
		sp.Children.Add(accountButton);

		sp.Children.Add(Caption(Loc.T("Оформление")));
		sp.Children.Add(Row(Loc.T("Фон"), Combo(new[] { Loc.T("Как в теме Metamorph"), Loc.T("AMOLED — чистый чёрный"), Loc.T("Тёмный"), Loc.T("Светлый") }, (int)_cfg.Backdrop, i =>
		{
			_cfg.Backdrop = (MusicBackdrop)i;
			Restyle();
		})));
		WrapPanel swatches = new WrapPanel { Margin = new Thickness(0.0, 2.0, 0.0, 2.0) };
		Button fromTheme = Chip(Loc.T("Из темы"), _cfg.AccentHex == null, delegate
		{
			_cfg.AccentHex = null;
			Restyle();
		});
		swatches.Children.Add(fromTheme);
		foreach (string hex in AccentPresets)
		{
			string value = hex;
			bool selected = string.Equals(_cfg.AccentHex, hex, StringComparison.OrdinalIgnoreCase);
			Border swatch = new Border
			{
				Width = 28.0,
				Height = 28.0,
				CornerRadius = new CornerRadius(14.0),
				Background = Metamorph.App.Infrastructure.BrushFactory.Solid(hex),
				BorderBrush = selected ? MusicTheme.Fg : MusicTheme.Alpha(MusicTheme.Muted, 0.4),
				BorderThickness = new Thickness(selected ? 3.0 : 1.0),
				Margin = new Thickness(0.0, 0.0, 8.0, 8.0),
				Cursor = Cursors.Hand,
				ToolTip = hex
			};
			swatch.MouseLeftButtonUp += delegate
			{
				_cfg.AccentHex = value;
				Restyle();
			};
			swatches.Children.Add(swatch);
		}
		sp.Children.Add(Row(Loc.T("Акцентный цвет"), swatches));
		StackPanel custom = new StackPanel { Orientation = Orientation.Horizontal };
		TextBox hexBox = new TextBox { Width = 120.0, Text = _cfg.AccentHex ?? "" };
		StyleBox(hexBox);
		Button applyHex = Btn(Loc.T("Применить"), delegate
		{
			string? normalized = MusicTheme.NormalizeHex(hexBox.Text);
			if (normalized == null)
			{
				Toast(Loc.T("Нужен цвет вида #FF5577"));
				return;
			}
			_cfg.AccentHex = normalized;
			Restyle();
		});
		applyHex.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		custom.Children.Add(hexBox);
		custom.Children.Add(applyHex);
		sp.Children.Add(Row(Loc.T("Свой цвет (HEX)"), custom));
		sp.Children.Add(Row(Loc.T("Фон окна"), Combo(new[] { Loc.T("Без эффектов"), Loc.T("Размытая обложка трека"), Loc.T("Аврора — живые цветные пятна"), Loc.T("Обложка + аврора") }, Math.Clamp(_cfg.BackdropStyle, 0, 3), i =>
		{
			_cfg.BackdropStyle = i;
			Restyle();
		})));
		sp.Children.Add(Row(Loc.T("Форма обложек"), Combo(CoverShapes.Options.Select(o => o.Label), Math.Max(0, Array.FindIndex(CoverShapes.Options, o => o.Shape.ToString() == _cfg.CoverShape)), i =>
		{
			_cfg.CoverShape = CoverShapes.Options[i].Shape.ToString();
			Restyle();
		})));
		sp.Children.Add(Check(Loc.T("Цвет из обложки — полоса, свечение и фон перекрашиваются под трек"), _cfg.DynamicColor, v =>
		{
			_cfg.DynamicColor = v;
			Restyle();
		}));
		sp.Children.Add(Check(Loc.T("Волнистая полоса прогресса (бежит волной, на паузе распрямляется)"), _cfg.WavyProgress, v =>
		{
			_cfg.WavyProgress = v;
			Restyle();
		}));
		sp.Children.Add(Check(Loc.T("Визуализатор звука: столбики у трека и «живая капля» волны"), _cfg.Visualizer, v =>
		{
			_cfg.Visualizer = v;
			Restyle();
		}));
		sp.Children.Add(Check(Loc.T("Кнопка Play-«печенька», крутится пока играет"), _cfg.FancyPlay, v =>
		{
			_cfg.FancyPlay = v;
			Restyle();
		}));
		sp.Children.Add(Check(Loc.T("Плавающая нижняя панель со свечением"), _cfg.FloatingBar, v =>
		{
			_cfg.FloatingBar = v;
			Restyle();
		}));
		sp.Children.Add(Row(Loc.T("Скругление (для «квадрата»)"), Combo(new[] { Loc.T("Квадратные"), Loc.T("Слегка скруглённые"), Loc.T("Скруглённые"), Loc.T("Почти круглые") }, Nearest(RadiusPresets.Select(v => (double)v).ToArray(), _cfg.CoverRadius), i =>
		{
			_cfg.CoverRadius = RadiusPresets[i];
			Restyle();
		})));
		sp.Children.Add(Row(Loc.T("Плотность списков"), Combo(new[] { Loc.T("Компактно"), Loc.T("Обычно"), Loc.T("Крупно") }, _cfg.RowDensity, i =>
		{
			_cfg.RowDensity = i;
			Restyle();
		})));
		sp.Children.Add(Row(Loc.T("Масштаб интерфейса"), Combo(new[] { "90%", "100%", "110%", "125%" }, Nearest(ScalePresets, _cfg.UiScale), i =>
		{
			_cfg.UiScale = ScalePresets[i];
			Restyle();
		})));
		sp.Children.Add(Check(Loc.T("Номера треков в списках"), _cfg.ShowNumbers, v =>
		{
			_cfg.ShowNumbers = v;
			Restyle();
		}));
		sp.Children.Add(Check(Loc.T("Компактное меню — только иконки слева"), _cfg.CompactNav, v =>
		{
			_cfg.CompactNav = v;
			Restyle();
		}));

		sp.Children.Add(Caption(Loc.T("Воспроизведение")));
		sp.Children.Add(Row(Loc.T("Качество звука"), Combo(new[] { Loc.T("Высокое — MP3 320 kbps"), Loc.T("Среднее — 192 kbps"), Loc.T("Экономия трафика — 128 kbps") }, Math.Max(0, Array.IndexOf(QualityPresets, _cfg.PreferredKbps)), i => _player.SetQuality(QualityPresets[i]))));
		sp.Children.Add(Check(Loc.T("Плавные старт и пауза (без щелчков)"), _cfg.SmoothFade, v =>
		{
			_cfg.SmoothFade = v;
			_player.SaveSettings();
		}));
		int[] crossfades = { 0, 3, 6, 10 };
		sp.Children.Add(Row(Loc.T("Плавный переход между треками"), Combo(new[] { Loc.T("Выключен"), Loc.T("3 секунды"), Loc.T("6 секунд"), Loc.T("10 секунд") }, Math.Max(0, Array.IndexOf(crossfades, _cfg.CrossfadeSeconds)), i =>
		{
			_cfg.CrossfadeSeconds = crossfades[i];
			_player.SaveSettings();
		})));
		sp.Children.Add(Check(Loc.T("Выравнивать громкость треков (громкие чуть тише, по данным Яндекса)"), _cfg.Normalize, v =>
		{
			_cfg.Normalize = v;
			_player.Volume = _player.Volume;
			_player.SaveSettings();
		}));
		sp.Children.Add(Check(Loc.T("Запоминать скорость воспроизведения между запусками"), _cfg.RememberSpeed, v =>
		{
			_cfg.RememberSpeed = v;
			_player.SaveSettings();
		}));
		sp.Children.Add(Check(Loc.T("Продолжать с того же места при следующем запуске"), _cfg.ResumeOnStart, v =>
		{
			_cfg.ResumeOnStart = v;
			_player.SaveSettings();
		}));
		sp.Children.Add(Check(Loc.T("Сообщать Яндексу о прослушанных треках (история и рекомендации)"), _cfg.ReportPlayback, _player.SetReportPlayback));

		sp.Children.Add(Caption(Loc.T("Моя волна")));
		sp.Children.Add(Row(Loc.T("Настроение"), Combo(WaveOptions.Moods.Select(m => m.Label), Math.Max(0, Array.FindIndex(WaveOptions.Moods, m => m.Key == _cfg.WaveMood)), i => ApplyWave(WaveOptions.Moods[i].Key, _cfg.WaveDiversity, WaveOptions.Moods[i].Label))));
		sp.Children.Add(Row(Loc.T("Характер"), Combo(WaveOptions.Diversity.Select(m => m.Label), Math.Max(0, Array.FindIndex(WaveOptions.Diversity, m => m.Key == _cfg.WaveDiversity)), i => ApplyWave(_cfg.WaveMood, WaveOptions.Diversity[i].Key, WaveOptions.Diversity[i].Label))));

		sp.Children.Add(Caption(Loc.T("Мини-плеер")));
		sp.Children.Add(Check(Loc.T("Поверх всех окон"), _cfg.MiniTopmost, v =>
		{
			_cfg.MiniTopmost = v;
			_player.SaveSettings();
			if (MusicHub.IsMiniOpen)
			{
				MusicHub.ToggleMini();
				MusicHub.ToggleMini();
			}
		}));
		Button mini = Btn("⧉  " + Loc.T("Открыть мини-плеер"), MusicHub.ToggleMini);
		mini.HorizontalAlignment = HorizontalAlignment.Left;
		mini.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
		sp.Children.Add(mini);

		sp.Children.Add(Caption(Loc.T("Мета-тян и Metamorph")));
		sp.Children.Add(Check(Loc.T("Мета-тян объявляет новый трек в облачке"), _cfg.MetaAnnounce, v =>
		{
			_cfg.MetaAnnounce = v;
			_player.SaveSettings();
		}));
		sp.Children.Add(Para(Loc.T("Плеер виден Windows как обычный медиаплеер: остров, модуль media на панели, карточка-плеер и медиаклавиши показывают трек и управляют им, а Мета-тян танцует под музыку. Закрытие окна не останавливает музыку."), top: 4.0));

		sp.Children.Add(Caption(Loc.T("Горячие клавиши")));
		sp.Children.Add(HotkeysTable(new (string Key, string Action)[]
		{
			("Space", Loc.T("Пауза / продолжить")),
			("Ctrl+→", Loc.T("Следующий трек")),
			("Ctrl+←", Loc.T("Предыдущий трек")),
			("Ctrl+↑", Loc.T("Громкость выше")),
			("Ctrl+↓", Loc.T("Громкость тише")),
			("Ctrl+L", Loc.T("Нравится")),
			("Ctrl+F", Loc.T("Поиск")),
			("Ctrl+M", Loc.T("Мини-плеер")),
			("[ и ]", Loc.T("Скорость воспроизведения")),
			("F5", Loc.T("Обновить")),
			("Backspace", Loc.T("Назад")),
			(Loc.T("Колёсико над 🔊"), Loc.T("Громкость")),
			(Loc.T("Shift+колёсико над подборками"), Loc.T("Прокрутка вбок"))
		}));
		return sp;
	}

	private static UIElement HotkeysTable((string Key, string Action)[] rows)
	{
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		for (int i = 0; i < rows.Length; i++)
		{
			grid.RowDefinitions.Add(new RowDefinition());
			TextBlock key = new TextBlock { Text = rows[i].Key, FontWeight = FontWeights.SemiBold, Foreground = MusicTheme.Fg, Margin = new Thickness(0.0, 0.0, 18.0, 6.0), VerticalAlignment = VerticalAlignment.Top };
			TextBlock action = new TextBlock { Text = rows[i].Action, Foreground = MusicTheme.Fg, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0.0, 0.0, 0.0, 6.0) };
			Grid.SetRow(key, i);
			Grid.SetColumn(key, 0);
			Grid.SetRow(action, i);
			Grid.SetColumn(action, 1);
			grid.Children.Add(key);
			grid.Children.Add(action);
		}
		return grid;
	}

	private static StackPanel Page(double maxWidth)
	{
		return new StackPanel
		{
			MaxWidth = maxWidth,
			HorizontalAlignment = HorizontalAlignment.Left,
			Margin = new Thickness(14.0, 4.0, 14.0, 30.0)
		};
	}

	private static int Nearest(double[] values, double value)
	{
		int best = 0;
		for (int i = 1; i < values.Length; i++)
		{
			if (Math.Abs(values[i] - value) < Math.Abs(values[best] - value))
			{
				best = i;
			}
		}
		return best;
	}

	private static UIElement Row(string label, UIElement editor)
	{
		DockPanel row = new DockPanel { Margin = new Thickness(0.0, 4.0, 0.0, 4.0) };
		TextBlock text = new TextBlock
		{
			Text = label,
			Width = 220.0,
			VerticalAlignment = VerticalAlignment.Center,
			TextWrapping = TextWrapping.Wrap,
			Foreground = MusicTheme.Fg
		};
		DockPanel.SetDock(text, System.Windows.Controls.Dock.Left);
		row.Children.Add(text);
		row.Children.Add(editor);
		return row;
	}

	private static ComboBox Combo(IEnumerable<string> items, int selected, Action<int> changed)
	{
		ComboBox combo = new ComboBox
		{
			Width = 300.0,
			HorizontalAlignment = HorizontalAlignment.Left
		};
		foreach (string item in items)
		{
			combo.Items.Add(item);
		}
		combo.SelectedIndex = Math.Clamp(selected, 0, Math.Max(0, combo.Items.Count - 1));
		combo.SelectionChanged += delegate
		{
			if (combo.SelectedIndex >= 0)
			{
				changed(combo.SelectedIndex);
			}
		};
		return combo;
	}

	private static CheckBox Check(string text, bool value, Action<bool> changed)
	{
		CheckBox box = new CheckBox
		{
			Content = text,
			IsChecked = value,
			Foreground = MusicTheme.Fg,
			Margin = new Thickness(0.0, 5.0, 0.0, 5.0)
		};
		box.Click += delegate
		{
			changed(box.IsChecked == true);
		};
		return box;
	}

	// ---------- статистика ----------

	private UIElement BuildStatsPage()
	{
		MusicStats stats = _player.Stats;
		StackPanel sp = Page(820.0);
		WrapPanel metrics = new WrapPanel { Margin = new Thickness(0.0, 4.0, 0.0, 4.0) };
		metrics.Children.Add(Metric(Loc.T("Слушали"), FormatListening(stats.TotalSeconds)));
		metrics.Children.Add(Metric(Loc.T("Прослушиваний"), stats.Plays.ToString(CultureInfo.CurrentCulture)));
		metrics.Children.Add(Metric(Loc.T("Исполнителей"), stats.ArtistSeconds.Count.ToString(CultureInfo.CurrentCulture)));
		metrics.Children.Add(Metric(Loc.T("Треков"), stats.Tracks.Count.ToString(CultureInfo.CurrentCulture)));
		sp.Children.Add(metrics);
		sp.Children.Add(Para(Loc.F("Считается с {0}. Прослушиванием считается не меньше половины трека или 30 секунд.", stats.Since.ToString("d MMMM yyyy", Loc.Culture))));
		IReadOnlyList<KeyValuePair<string, double>> artists = stats.TopArtists(10);
		sp.Children.Add(Caption(Loc.T("Любимые исполнители")));
		if (artists.Count == 0)
		{
			sp.Children.Add(Para(Loc.T("Пока пусто — включите что-нибудь!")));
		}
		double max = artists.Count > 0 ? Math.Max(1.0, artists[0].Value) : 1.0;
		foreach (KeyValuePair<string, double> artist in artists)
		{
			Grid row = new Grid { Margin = new Thickness(0.0, 3.0, 0.0, 3.0) };
			row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200.0) });
			row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
			row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110.0) });
			Add(row, new TextBlock { Text = artist.Key, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }, 0);
			Grid track = new Grid { Height = 10.0, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8.0, 0.0, 8.0, 0.0) };
			track.Children.Add(new Border { CornerRadius = new CornerRadius(5.0), Background = MusicTheme.Alpha(MusicTheme.Surface, 0.9) });
			Border fill = new Border { CornerRadius = new CornerRadius(5.0), Background = MusicTheme.Accent, HorizontalAlignment = HorizontalAlignment.Left };
			double share = artist.Value / max;
			track.SizeChanged += delegate
			{
				fill.Width = Math.Max(6.0, track.ActualWidth * share);
			};
			track.Children.Add(fill);
			Add(row, track, 1);
			Add(row, new TextBlock { Text = FormatListening(artist.Value), Foreground = MusicTheme.Muted, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right }, 2);
			sp.Children.Add(row);
		}
		IReadOnlyList<TrackStat> tracks = stats.TopTracks(10);
		sp.Children.Add(Caption(Loc.T("Чаще всего")));
		int place = 1;
		foreach (TrackStat t in tracks)
		{
			DockPanel row = new DockPanel { Margin = new Thickness(0.0, 4.0, 0.0, 4.0) };
			TextBlock number = new TextBlock { Text = (place++).ToString(CultureInfo.CurrentCulture), Width = 28.0, Foreground = MusicTheme.Muted, VerticalAlignment = VerticalAlignment.Center };
			DockPanel.SetDock(number, System.Windows.Controls.Dock.Left);
			row.Children.Add(number);
			double r = Math.Min(20.0, MusicTheme.CoverRadius);
			Border cover = new Border
			{
				Width = 40.0,
				Height = 40.0,
				CornerRadius = new CornerRadius(r),
				Background = MusicTheme.Surface,
				Clip = CoverShapes.Get(CoverShapes.ForTrack(), 40.0),
				Margin = new Thickness(0.0, 0.0, 12.0, 0.0),
				Child = new Image { Source = CoverCache.Get(YandexCovers.Url(t.CoverUri, 100), 80), Stretch = Stretch.UniformToFill }
			};
			DockPanel.SetDock(cover, System.Windows.Controls.Dock.Left);
			row.Children.Add(cover);
			TextBlock count = new TextBlock { Text = t.Plays + " " + (Loc.IsEnglish ? (t.Plays == 1 ? "play" : "plays") : MusicFormat.Plural(t.Plays, "раз", "раза", "раз")) + " · " + FormatListening(t.Seconds), Foreground = MusicTheme.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12.0, 0.0, 0.0, 0.0) };
			DockPanel.SetDock(count, System.Windows.Controls.Dock.Right);
			row.Children.Add(count);
			StackPanel text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
			text.Children.Add(new TextBlock { Text = t.Title, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
			text.Children.Add(new TextBlock { Text = t.Artist, Foreground = MusicTheme.Muted, FontSize = 12.0, TextTrimming = TextTrimming.CharacterEllipsis });
			row.Children.Add(text);
			sp.Children.Add(row);
		}
		Button reset = Danger(Btn("🗑  " + Loc.T("Сбросить статистику"), delegate
		{
			if (MetaDialog.Show(this, Loc.T("Сбросить статистику прослушиваний? История треков останется."), Loc.T("Музыка"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
			{
				_player.ResetStats();
				Refresh();
			}
		}));
		reset.HorizontalAlignment = HorizontalAlignment.Left;
		reset.Margin = new Thickness(0.0, 22.0, 0.0, 0.0);
		sp.Children.Add(reset);
		return sp;
	}

	private static UIElement Metric(string label, string value)
	{
		StackPanel content = new StackPanel();
		content.Children.Add(new TextBlock { Text = value, FontSize = 26.0, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis });
		content.Children.Add(new TextBlock { Text = label, Foreground = MusicTheme.Muted });
		return new Border
		{
			Width = 180.0,
			Padding = new Thickness(16.0, 12.0, 16.0, 12.0),
			Margin = new Thickness(0.0, 0.0, 12.0, 12.0),
			CornerRadius = new CornerRadius(14.0),
			Background = MusicTheme.Alpha(MusicTheme.Surface, 0.85),
			Child = content
		};
	}

	private static string FormatListening(double seconds)
	{
		TimeSpan t = TimeSpan.FromSeconds(Math.Max(0.0, seconds));
		if (Loc.IsEnglish)
		{
			if (t.TotalHours >= 1.0)
			{
				return (int)t.TotalHours + " hr " + t.Minutes + " min";
			}
			return t.TotalMinutes >= 1.0 ? (int)t.TotalMinutes + " min" : (int)t.TotalSeconds + " s";
		}
		if (t.TotalHours >= 1.0)
		{
			return (int)t.TotalHours + " ч " + t.Minutes + " мин";
		}
		return t.TotalMinutes >= 1.0 ? (int)t.TotalMinutes + " мин" : (int)t.TotalSeconds + " с";
	}
}
