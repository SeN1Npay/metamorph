using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Metamorph.App.Cleaner;
using Metamorph.App.Views;
using Metamorph.Core.Cleaner;
using Metamorph.Core.Localization;
using Metamorph.Core.Security;
using Metamorph.Core.Services;
using Microsoft.Win32;

namespace Metamorph.App.Guard;

// Блок «Защита» во вкладке MetaCleaner: состояние антивируса, проверки (Defender или YARA), результаты,
// карантин и проверка системы. Честно пишет, что без Defender постоянной защиты нет.
internal sealed class GuardView : UserControl
{
	private static readonly Color DangerColor = Color.FromRgb(229, 72, 77);
	private static readonly Color WarningColor = Color.FromRgb(245, 165, 36);
	private static readonly Color OkColor = Color.FromRgb(48, 164, 108);

	private readonly App _app;
	private readonly Action<string, bool> _status;
	private readonly AppPaths _paths;
	private readonly CleanerSettings _cleaner;
	private readonly Action _startupChanged;
	private readonly GuardSettings _settings;
	private DefenderStatus? _defender;
	private readonly TextBlock _shield = new TextBlock { Text = "\uE83D", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 38.0, Margin = new Thickness(0.0, 2.0, 16.0, 0.0), VerticalAlignment = VerticalAlignment.Top };
	private readonly TextBlock _title = new TextBlock { FontSize = 18.0, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
	private readonly TextBlock _details = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0.0, 4.0, 0.0, 0.0) };
	private readonly TextBlock _engine = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12.0, Margin = new Thickness(0.0, 4.0, 0.0, 0.0) };
	private readonly TextBlock _lastScan = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12.0, Margin = new Thickness(0.0, 4.0, 0.0, 0.0) };
	private readonly TextBlock _progressText = new TextBlock { FontSize = 12.0, Margin = new Thickness(0.0, 6.0, 0.0, 2.0) };
	private readonly ProgressBar _progress = new ProgressBar { Height = 4.0, IsIndeterminate = true, Visibility = Visibility.Collapsed };
	private readonly Button _quick;
	private readonly Button _folder;
	private readonly Button _full;
	private readonly Button _stop;
	private readonly Button _update;
	private readonly Button _winsec;
	private readonly StackPanel _results = new StackPanel();
	private readonly Border _resultsCard;
	private readonly StackPanel _quarantine = new StackPanel();
	private readonly StackPanel _checks = new StackPanel();
	private readonly DispatcherTimer _tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.0) };
	private CancellationTokenSource? _cts;
	private bool _busy;
	private bool _loaded;
	private DateTime _started;
	private string _label = "";

	static GuardView()
	{
		Loc.AddEnglish(
			("Защита", "Protection"), ("Быстрая проверка", "Quick scan"), ("Проверить папку…", "Scan folder…"), ("Полная проверка", "Full scan"),
			("Остановить", "Stop"), ("Обновить правила", "Update rules"), ("Скачать YARA", "Download YARA"), ("Безопасность Windows", "Windows Security"),
			("Проверяю состояние защиты…", "Checking protection status…"), ("Защита: Microsoft Defender", "Protection: Microsoft Defender"),
			("Постоянная защита: {0}. Базы: {1}, обновлены {2} дн. назад.", "Real-time protection: {0}. Signatures: {1}, updated {2} day(s) ago."),
			("включена", "on"), ("выключена", "off"), ("выключен", "off"),
			("Проверки идут через Defender — найденное он обезвреживает сам.", "Scans run through Defender, which removes what it finds."),
			("Defender выключен — проверка правилами YARA", "Defender is off — scanning with YARA rules"),
			("Постоянной защиты нет: файлы проверяются, только когда вы запускаете проверку.", "No real-time protection: files are checked only when you run a scan."),
			("YARA {0}, правила YARA Forge от {1}: {2} шт.", "YARA {0}, YARA Forge rules from {1}: {2}."),
			("Движок YARA ещё не скачан — скачается с GitHub при первой проверке (около 4 МБ).", "The YARA engine is not downloaded yet — it is fetched from GitHub on the first scan (about 4 MB)."),
			("Установлен антивирус: {0}.", "Antivirus installed: {0}."), ("Последняя проверка: {0} — {1}", "Last scan: {0} — {1}"), ("Проверок ещё не было.", "No scans yet."),
			("Результаты проверки", "Scan results"), ("Карантин", "Quarantine"), ("Карантин пуст.", "Quarantine is empty."), ("Проверка системы", "System check"),
			("Проверить снова", "Check again"), ("Проверяю…", "Checking…"), ("Какую папку проверить?", "Which folder to scan?"),
			("Скачать с GitHub движок YARA (около 2 МБ) и правила YARA Forge (около 2 МБ)?", "Download the YARA engine (about 2 MB) and YARA Forge rules (about 2 MB) from GitHub?"),
			("Проверяю: {0}", "Scanning: {0}"), ("угроз не найдено", "no threats found"), ("найдено: {0}", "found: {0}"),
			("Проверка остановлена", "Scan stopped"), ("Угроз не найдено", "No threats found"), ("Правила YARA ничего не нашли.", "YARA rules found nothing."),
			("Совпадение с правилом — не всегда вирус. Проверьте файл, прежде чем удалять: карантин можно отменить.", "A rule match is not always a virus. Check the file before deleting: quarantine can be undone."),
			("Опасно", "Dangerous"), ("Подозрительно", "Suspicious"), ("Для сведения", "For information"), ("В порядке", "OK"),
			("подписан: {0}", "signed by {0}"), ("без цифровой подписи", "no digital signature"), ("Показать", "Show"), ("В карантин", "Quarantine"),
			("Не угроза", "Not a threat"), ("Восстановить", "Restore"), ("Удалить", "Delete"), ("Отключить", "Disable"),
			("Переместить «{0}» в карантин? Файл можно будет восстановить.", "Move \"{0}\" to quarantine? It can be restored."),
			("В карантине: {0}", "Quarantined: {0}"), ("Не удалось: {0}", "Failed: {0}"),
			("Вернуть «{0}» на место? Делайте это, только если уверены, что файл безопасен.", "Restore \"{0}\"? Do this only if you are sure the file is safe."),
			("Восстановлено: {0}", "Restored: {0}"), ("Удалить «{0}» навсегда?", "Delete \"{0}\" permanently?"),
			("Defender: угроз не найдено", "Defender: no threats found"),
			("Defender нашёл угроз: {0}. Он обезвреживает их сам — подробности в «Безопасности Windows».", "Defender found {0} threat(s) and handles them itself — see Windows Security for details."),
			("Defender не смог проверить: {0}", "Defender could not scan: {0}"),
			("Нашла кое-что подозрительное — загляни в «Защиту» в MetaCleaner.", "Found something suspicious — check Protection in MetaCleaner."),
			("Обновляю правила…", "Updating rules…"),
			("Defender: быстрая проверка", "Defender: quick scan"), ("Defender: полная проверка", "Defender: full scan"), ("Defender: проверка папки", "Defender: folder scan"));
	}

	public GuardView(App app, Action<string, bool> status, CleanerSettings cleaner, Action startupChanged)
	{
		_app = app;
		_status = status;
		_paths = app.Services.Paths;
		_cleaner = cleaner;
		_startupChanged = startupChanged;
		_settings = GuardSettingsStore.Load();
		_title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		foreach (TextBlock t in new TextBlock[] { _details, _engine, _lastScan, _progressText })
		{
			t.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
		}
		_quick = Ui.Button("Быстрая проверка", delegate
		{
			_ = ScanAsync(GuardScanKind.Quick);
		}, primary: true);
		_folder = Ui.Button("Проверить папку…", delegate
		{
			_ = ScanAsync(GuardScanKind.Folder);
		});
		_full = Ui.Button("Полная проверка", delegate
		{
			_ = ScanAsync(GuardScanKind.Full);
		});
		_stop = Ui.Button("Остановить", delegate
		{
			_cts?.Cancel();
		});
		_stop.Visibility = Visibility.Collapsed;
		_update = Ui.Button("Обновить правила", delegate
		{
			_ = UpdateRulesAsync();
		});
		_winsec = Ui.Button("Безопасность Windows", delegate
		{
			CleanupService.Launch("windowsdefender:", null);
		});
		_winsec.Visibility = Visibility.Collapsed;

		StackPanel root = new StackPanel();
		StackPanel statusBox = new StackPanel();
		DockPanel head = new DockPanel { LastChildFill = true };
		DockPanel.SetDock(_shield, System.Windows.Controls.Dock.Left);
		head.Children.Add(_shield);
		StackPanel texts = new StackPanel();
		texts.Children.Add(_title);
		texts.Children.Add(_details);
		texts.Children.Add(_engine);
		texts.Children.Add(_lastScan);
		head.Children.Add(texts);
		statusBox.Children.Add(head);
		WrapPanel buttons = new WrapPanel { Margin = new Thickness(0.0, 12.0, 0.0, 0.0) };
		foreach (Button b in new Button[] { _quick, _folder, _full, _stop, _update, _winsec })
		{
			buttons.Children.Add(b);
		}
		statusBox.Children.Add(buttons);
		statusBox.Children.Add(_progressText);
		statusBox.Children.Add(_progress);
		root.Children.Add(Ui.Card(statusBox));

		StackPanel resultsBox = new StackPanel();
		resultsBox.Children.Add(CardTitle("Результаты проверки"));
		resultsBox.Children.Add(_results);
		_resultsCard = Ui.Card(resultsBox);
		_resultsCard.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		_resultsCard.Visibility = Visibility.Collapsed;
		root.Children.Add(_resultsCard);

		StackPanel quarantineBox = new StackPanel();
		quarantineBox.Children.Add(CardTitle("Карантин"));
		quarantineBox.Children.Add(_quarantine);
		Border quarantineCard = Ui.Card(quarantineBox);
		quarantineCard.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		root.Children.Add(quarantineCard);

		StackPanel checksBox = new StackPanel();
		DockPanel checksHead = new DockPanel { LastChildFill = true };
		Button again = Ui.Button("Проверить снова", delegate
		{
			_ = RunChecksAsync();
		});
		DockPanel.SetDock(again, System.Windows.Controls.Dock.Right);
		checksHead.Children.Add(again);
		checksHead.Children.Add(CardTitle("Проверка системы"));
		checksBox.Children.Add(checksHead);
		checksBox.Children.Add(_checks);
		Border checksCard = Ui.Card(checksBox);
		checksCard.Margin = new Thickness(0.0, 10.0, 0.0, 0.0);
		root.Children.Add(checksCard);

		Content = root;
		_tick.Tick += delegate
		{
			_progressText.Text = _label + " · " + (DateTime.Now - _started).ToString("m\\:ss", CultureInfo.InvariantCulture);
		};
		RenderStatus();
		RenderQuarantine();
		IsVisibleChanged += delegate
		{
			if (IsVisible && !_loaded)
			{
				_loaded = true;
				_ = LoadAsync();
			}
		};
	}

	// ---------- состояние

	private async Task LoadAsync()
	{
		try
		{
			_defender = await Task.Run(GuardService.GetDefenderStatus);
			RenderStatus();
			await RunChecksAsync();
		}
		catch (Exception ex)
		{
			Log.Error("Защита: загрузка", ex);
		}
	}

	private void RenderStatus()
	{
		bool defenderOn = _defender?.Usable == true;
		bool yara = GuardService.YaraInstalled;
		_shield.Foreground = new SolidColorBrush(defenderOn ? OkColor : (yara ? WarningColor : DangerColor));
		if (_defender == null)
		{
			_title.Text = Loc.T("Проверяю состояние защиты…");
			_details.Text = "";
			_engine.Text = "";
		}
		else if (defenderOn)
		{
			_title.Text = Loc.T("Защита: Microsoft Defender");
			_details.Text = Loc.F("Постоянная защита: {0}. Базы: {1}, обновлены {2} дн. назад.", _defender.RealTime == true ? Loc.T("включена") : Loc.T("выключена"), _defender.SignatureVersion ?? "?", _defender.SignatureAgeDays?.ToString(CultureInfo.InvariantCulture) ?? "?");
			_engine.Text = Loc.T("Проверки идут через Defender — найденное он обезвреживает сам.");
		}
		else
		{
			_title.Text = Loc.T("Defender выключен — проверка правилами YARA");
			_details.Text = Loc.T("Постоянной защиты нет: файлы проверяются, только когда вы запускаете проверку.");
			_engine.Text = yara ? Loc.F("YARA {0}, правила YARA Forge от {1}: {2} шт.", _settings.YaraVersion ?? "?", YaraRules.FormatRulesVersion(_settings.RulesVersion, Loc.Culture), _settings.RuleCount) : Loc.T("Движок YARA ещё не скачан — скачается с GitHub при первой проверке (около 4 МБ).");
		}
		string others = string.Join(", ", (_defender?.OtherProducts ?? Enumerable.Empty<SecurityProduct>()).Select(p => p.Name + (p.Enabled ? "" : " (" + Loc.T("выключен") + ")")));
		if (others.Length > 0)
		{
			_details.Text = _details.Text + " " + Loc.F("Установлен антивирус: {0}.", others);
		}
		if (!string.IsNullOrEmpty(_settings.LastScanUtc) && DateTime.TryParse(_settings.LastScanUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime last))
		{
			_lastScan.Text = Loc.F("Последняя проверка: {0} — {1}", last.ToLocalTime().ToString("g", Loc.Culture), _settings.LastScanSummary ?? "");
		}
		else
		{
			_lastScan.Text = Loc.T("Проверок ещё не было.");
		}
		_update.Content = Loc.T(yara ? "Обновить правила" : "Скачать YARA");
		_update.Visibility = defenderOn ? Visibility.Collapsed : Visibility.Visible;
		_winsec.Visibility = defenderOn ? Visibility.Visible : Visibility.Collapsed;
		SetButtons();
	}

	private void SetButtons()
	{
		foreach (Button b in new Button[] { _quick, _folder, _full, _update })
		{
			b.IsEnabled = !_busy;
		}
		_stop.Visibility = _busy ? Visibility.Visible : Visibility.Collapsed;
	}

	private void Begin(string label)
	{
		_busy = true;
		_started = DateTime.Now;
		_label = label;
		_progressText.Text = label;
		_progress.Visibility = Visibility.Visible;
		_tick.Start();
		SetButtons();
	}

	private void End()
	{
		_busy = false;
		_tick.Stop();
		_progress.Visibility = Visibility.Collapsed;
		_progressText.Text = "";
		_cts?.Dispose();
		_cts = null;
		RenderStatus();
	}

	// ---------- проверка

	private async Task ScanAsync(GuardScanKind kind)
	{
		if (_busy)
		{
			return;
		}
		string? folder = null;
		if (kind == GuardScanKind.Folder)
		{
			OpenFolderDialog dialog = new OpenFolderDialog { Title = Loc.T("Какую папку проверить?") };
			Window? owner = Window.GetWindow(this);
			bool? ok = owner != null ? dialog.ShowDialog(owner) : dialog.ShowDialog();
			if (ok != true)
			{
				return;
			}
			folder = dialog.FolderName;
		}
		_cts = new CancellationTokenSource();
		CancellationToken token = _cts.Token;
		Begin(Loc.T("Проверяю состояние защиты…"));
		try
		{
			_defender = await Task.Run(GuardService.GetDefenderStatus);
			RenderStatus();
			SetButtons();
			if (_defender.Usable)
			{
				_label = Loc.T(kind == GuardScanKind.Quick ? "Defender: быстрая проверка" : (kind == GuardScanKind.Full ? "Defender: полная проверка" : "Defender: проверка папки"));
				DefenderScanResult result = await GuardService.ScanDefenderAsync(kind, folder, token);
				if (result.Outcome != DefenderScanOutcome.Failed || !GuardService.YaraInstalled)
				{
					ShowDefenderResult(result);
					return;
				}
			}
			if (!GuardService.YaraInstalled)
			{
				if (!Ui.Confirm(this, Loc.T("Скачать с GitHub движок YARA (около 2 МБ) и правила YARA Forge (около 2 МБ)?")))
				{
					return;
				}
				string msg = await GuardService.InstallOrUpdateYaraAsync(_settings, new Progress<string>(t => _label = t), token);
				GuardSettingsStore.Save(_settings);
				_status(msg, false);
			}
			List<string> targets = kind switch
			{
				GuardScanKind.Quick => GuardService.QuickTargets(AutostartFiles()),
				GuardScanKind.Full => GuardService.FullTargets(),
				_ => new List<string> { folder! }
			};
			List<YaraMatch> matches = await GuardService.ScanYaraAsync(targets, new Progress<string>(t => _label = Loc.F("Проверяю: {0}", t)), token);
			List<GuardDetection> detections = await Task.Run(() => GuardService.BuildDetections(matches, _settings));
			ShowDetections(detections);
			SaveLastScan(detections.Count == 0 ? Loc.T("угроз не найдено") : Loc.F("найдено: {0}", detections.Count));
			if (detections.Any(d => d.Severity == GuardSeverity.Danger))
			{
				_app.MascotSay(Loc.T("Нашла кое-что подозрительное — загляни в «Защиту» в MetaCleaner."));
			}
		}
		catch (OperationCanceledException)
		{
			_status(Loc.T("Проверка остановлена"), false);
		}
		catch (Exception ex)
		{
			Log.Error("Защита: проверка", ex);
			_status(ex.Message, true);
		}
		finally
		{
			End();
		}
	}

	private List<string> AutostartFiles()
	{
		try
		{
			return StartupItemsService.List(_paths, _cleaner).Where(e => e.Enabled).Select(e => GuardPaths.ExecutablePath(Environment.ExpandEnvironmentVariables(e.Command ?? ""))).Where(File.Exists).ToList();
		}
		catch (Exception ex)
		{
			Log.Warn("Защита: автозагрузка — " + ex.Message);
			return new List<string>();
		}
	}

	private async Task UpdateRulesAsync()
	{
		if (_busy)
		{
			return;
		}
		_cts = new CancellationTokenSource();
		CancellationToken token = _cts.Token;
		Begin(Loc.T("Обновляю правила…"));
		try
		{
			string msg = await GuardService.InstallOrUpdateYaraAsync(_settings, new Progress<string>(t => _label = t), token);
			GuardSettingsStore.Save(_settings);
			_status(msg, false);
		}
		catch (OperationCanceledException)
		{
			_status(Loc.T("Проверка остановлена"), false);
		}
		catch (Exception ex)
		{
			Log.Error("Защита: обновление правил", ex);
			_status(ex.Message, true);
		}
		finally
		{
			End();
		}
	}

	private void SaveLastScan(string summary)
	{
		_settings.LastScanUtc = DateTime.UtcNow.ToString("o");
		_settings.LastScanSummary = summary;
		GuardSettingsStore.Save(_settings);
	}

	private void ShowDefenderResult(DefenderScanResult result)
	{
		_results.Children.Clear();
		_resultsCard.Visibility = Visibility.Visible;
		switch (result.Outcome)
		{
		case DefenderScanOutcome.Clean:
			_results.Children.Add(InfoRow(GuardSeverity.Ok, Loc.T("Defender: угроз не найдено"), ""));
			SaveLastScan(Loc.T("угроз не найдено"));
			break;
		case DefenderScanOutcome.Threats:
			_results.Children.Add(InfoRow(GuardSeverity.Danger, Loc.F("Defender нашёл угроз: {0}. Он обезвреживает их сам — подробности в «Безопасности Windows».", result.ThreatCount), string.Join(", ", result.ThreatNames)));
			SaveLastScan(Loc.F("найдено: {0}", result.ThreatCount));
			break;
		default:
			_results.Children.Add(InfoRow(GuardSeverity.Warning, Loc.F("Defender не смог проверить: {0}", result.Message), ""));
			break;
		}
	}

	private void ShowDetections(List<GuardDetection> detections)
	{
		_results.Children.Clear();
		_resultsCard.Visibility = Visibility.Visible;
		if (detections.Count == 0)
		{
			_results.Children.Add(InfoRow(GuardSeverity.Ok, Loc.T("Угроз не найдено"), Loc.T("Правила YARA ничего не нашли.")));
			return;
		}
		_results.Children.Add(Sub(Loc.T("Совпадение с правилом — не всегда вирус. Проверьте файл, прежде чем удалять: карантин можно отменить.")));
		foreach (GuardDetection d in detections.Take(100))
		{
			_results.Children.Add(DetectionRow(d));
		}
	}

	private UIElement DetectionRow(GuardDetection d)
	{
		string name = Path.GetFileName(d.Path);
		string sub = d.Path + " · " + (d.Signer != null ? Loc.F("подписан: {0}", d.Signer) : Loc.T("без цифровой подписи"));
		DockPanel row = null!;
		row = Row(d.Severity, SeverityLabel(d.Severity) + " · " + d.Rule, sub, new (string, Action)[]
		{
			("Показать", delegate
			{
				CleanupService.ShowInExplorer(d.Path);
			}),
			("В карантин", delegate
			{
				if (!Ui.Confirm(this, Loc.F("Переместить «{0}» в карантин? Файл можно будет восстановить.", name)))
				{
					return;
				}
				try
				{
					GuardService.Quarantine(_settings, d.Path, d.Rule);
					GuardSettingsStore.Save(_settings);
					_results.Children.Remove(row);
					RenderQuarantine();
					_status(Loc.F("В карантине: {0}", name), false);
				}
				catch (Exception ex)
				{
					Log.Warn("Защита: карантин — " + ex.Message);
					_status(Loc.F("Не удалось: {0}", ex.Message), true);
				}
			}),
			("Не угроза", delegate
			{
				_settings.Ignored.Add(GuardIgnore.Key(d.Rule, d.Path));
				GuardSettingsStore.Save(_settings);
				_results.Children.Remove(row);
			})
		});
		return row;
	}

	// ---------- карантин

	private void RenderQuarantine()
	{
		_quarantine.Children.Clear();
		if (_settings.Quarantine.Count == 0)
		{
			_quarantine.Children.Add(Sub(Loc.T("Карантин пуст.")));
			return;
		}
		foreach (QuarantineEntry entry in _settings.Quarantine.ToList())
		{
			QuarantineEntry e = entry;
			string name = Path.GetFileName(e.OriginalPath);
			string date = DateTime.TryParse(e.DateUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime d) ? d.ToLocalTime().ToString("g", Loc.Culture) : "";
			_quarantine.Children.Add(Row(GuardSeverity.Info, name, e.OriginalPath + " · " + e.Rule + " · " + date, new (string, Action)[]
			{
				("Восстановить", delegate
				{
					if (!Ui.Confirm(this, Loc.F("Вернуть «{0}» на место? Делайте это, только если уверены, что файл безопасен.", name)))
					{
						return;
					}
					try
					{
						string target = GuardService.Restore(_settings, e);
						GuardSettingsStore.Save(_settings);
						_status(Loc.F("Восстановлено: {0}", target), false);
					}
					catch (Exception ex)
					{
						_status(Loc.F("Не удалось: {0}", ex.Message), true);
					}
					RenderQuarantine();
				}),
				("Удалить", delegate
				{
					if (!Ui.Confirm(this, Loc.F("Удалить «{0}» навсегда?", name)))
					{
						return;
					}
					try
					{
						GuardService.DeleteForever(_settings, e);
						GuardSettingsStore.Save(_settings);
					}
					catch (Exception ex)
					{
						_status(Loc.F("Не удалось: {0}", ex.Message), true);
					}
					RenderQuarantine();
				})
			}));
		}
	}

	// ---------- проверка системы

	private async Task RunChecksAsync()
	{
		_checks.Children.Clear();
		_checks.Children.Add(Sub(Loc.T("Проверяю…")));
		try
		{
			DefenderStatus defender = _defender ?? new DefenderStatus();
			List<GuardCheck> checks = await Task.Run(() => GuardService.RunSystemChecks(_paths, _cleaner, defender));
			_checks.Children.Clear();
			foreach (GuardCheck c in checks.OrderByDescending(c => c.Severity))
			{
				_checks.Children.Add(CheckRow(c));
			}
		}
		catch (Exception ex)
		{
			Log.Error("Защита: проверка системы", ex);
			_checks.Children.Clear();
			_checks.Children.Add(Sub(ex.Message));
		}
	}

	private UIElement CheckRow(GuardCheck check)
	{
		List<(string, Action)> actions = new List<(string, Action)>();
		if (check.Path != null && File.Exists(check.Path))
		{
			string path = check.Path;
			actions.Add(("Показать", delegate
			{
				CleanupService.ShowInExplorer(path);
			}));
		}
		if (check.Startup != null)
		{
			StartupEntry entry = check.Startup;
			actions.Add(("Отключить", delegate
			{
				try
				{
					StartupItemsService.SetEnabled(_paths, _cleaner, entry, enabled: false);
					CleanerSettingsStore.Save(_cleaner);
					_startupChanged();
				}
				catch (Exception ex)
				{
					_status(Loc.F("Не удалось: {0}", ex.Message), true);
				}
				_ = RunChecksAsync();
			}));
		}
		return Row(check.Severity, check.Title, check.Details, actions.ToArray());
	}

	// ---------- элементы

	private DockPanel Row(GuardSeverity severity, string title, string details, (string Text, Action Click)[] actions)
	{
		DockPanel row = new DockPanel { Margin = new Thickness(0.0, 4.0, 0.0, 4.0), LastChildFill = true };
		if (actions.Length > 0)
		{
			StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
			foreach ((string label, Action click) in actions)
			{
				buttons.Children.Add(Ui.Button(label, click));
			}
			DockPanel.SetDock(buttons, System.Windows.Controls.Dock.Right);
			row.Children.Add(buttons);
		}
		TextBlock icon = new TextBlock { Text = Glyph(severity), FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 16.0, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0.0, 2.0, 10.0, 0.0) };
		Paint(icon, severity);
		DockPanel.SetDock(icon, System.Windows.Controls.Dock.Left);
		row.Children.Add(icon);
		StackPanel text = new StackPanel();
		TextBlock t = new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap };
		t.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		text.Children.Add(t);
		if (!string.IsNullOrWhiteSpace(details))
		{
			TextBlock s = new TextBlock { Text = details, FontSize = 11.5, TextWrapping = TextWrapping.Wrap };
			s.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
			text.Children.Add(s);
		}
		row.Children.Add(text);
		return row;
	}

	private UIElement InfoRow(GuardSeverity severity, string title, string details)
	{
		return Row(severity, title, details, Array.Empty<(string, Action)>());
	}

	private static void Paint(TextBlock icon, GuardSeverity severity)
	{
		switch (severity)
		{
		case GuardSeverity.Danger:
			icon.Foreground = new SolidColorBrush(DangerColor);
			break;
		case GuardSeverity.Warning:
			icon.Foreground = new SolidColorBrush(WarningColor);
			break;
		case GuardSeverity.Ok:
			icon.Foreground = new SolidColorBrush(OkColor);
			break;
		default:
			icon.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
			break;
		}
	}

	private static string Glyph(GuardSeverity severity)
	{
		return severity switch
		{
			GuardSeverity.Danger => "\uE783",
			GuardSeverity.Warning => "\uE7BA",
			GuardSeverity.Ok => "\uE73E",
			_ => "\uE946"
		};
	}

	private static string SeverityLabel(GuardSeverity severity)
	{
		return Loc.T(severity switch
		{
			GuardSeverity.Danger => "Опасно",
			GuardSeverity.Warning => "Подозрительно",
			GuardSeverity.Ok => "В порядке",
			_ => "Для сведения"
		});
	}

	private static TextBlock CardTitle(string text)
	{
		TextBlock t = new TextBlock { Text = Loc.T(text), FontSize = 15.0, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0.0, 0.0, 0.0, 6.0), VerticalAlignment = VerticalAlignment.Center };
		t.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		return t;
	}

	private static TextBlock Sub(string text)
	{
		TextBlock t = new TextBlock { Text = text, FontSize = 12.0, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0.0, 2.0, 0.0, 2.0) };
		t.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
		return t;
	}
}
