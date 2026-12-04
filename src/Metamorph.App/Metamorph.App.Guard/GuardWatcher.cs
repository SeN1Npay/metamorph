using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Metamorph.Core.Dock;
using Metamorph.Core.Localization;
using Metamorph.Core.Native;
using Metamorph.Core.Security;
using Metamorph.Core.Services;

namespace Metamorph.App.Guard;

// Проверка новых загрузок: исполняемые файлы, скрипты и архивы в «Загрузках» проверяются, когда размер не меняется
// 3 секунды и файл открывается. При запуске досчитываются файлы, появившиеся, пока Metamorph был закрыт.
// Это не защита в реальном времени: запуск файла до конца проверки не блокируется.
internal static class GuardWatcher
{
	private static readonly HashSet<string> Extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		".exe", ".dll", ".msi", ".scr", ".com", ".bat", ".cmd", ".ps1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".hta", ".jar", ".lnk",
		".zip", ".rar", ".7z", ".iso", ".img"
	};

	private static readonly Dictionary<string, (long Size, DateTime Changed)> Pending = new Dictionary<string, (long, DateTime)>(StringComparer.OrdinalIgnoreCase);

	private static readonly List<string> QueuedNotes = new List<string>();

	private static FileSystemWatcher? _watcher;

	private static DispatcherTimer? _timer;

	private static App? _app;

	private static bool _busy;

	private static bool? _defenderUsable;

	public static event Action<List<GuardDetection>>? Found;

	public static string Downloads => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

	public static bool Enabled(GuardSettings settings)
	{
		return settings.WatchDownloads ?? (_defenderUsable != true);
	}

	public static void Start(App app)
	{
		_app = app;
		_timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.0) };
		_timer.Tick += delegate
		{
			Tick();
		};
		_timer.Start();
		_ = InitAsync();
	}

	private static async Task InitAsync()
	{
		try
		{
			DefenderStatus status = await Task.Run(GuardService.GetDefenderStatus);
			_defenderUsable = status.Usable;
			Apply();
			if (Enabled(GuardSettingsStore.Shared))
			{
				await Task.Run(CatchUp);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Защита: проверка загрузок — " + ex.Message);
		}
	}

	public static void Apply()
	{
		bool on = Enabled(GuardSettingsStore.Shared) && Directory.Exists(Downloads);
		if (on && _watcher == null)
		{
			_watcher = new FileSystemWatcher(Downloads)
			{
				IncludeSubdirectories = true,
				NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite,
				InternalBufferSize = 64 * 1024
			};
			_watcher.Created += delegate(object _, FileSystemEventArgs e)
			{
				Enqueue(e.FullPath);
			};
			_watcher.Changed += delegate(object _, FileSystemEventArgs e)
			{
				Enqueue(e.FullPath);
			};
			_watcher.Renamed += delegate(object _, RenamedEventArgs e)
			{
				Enqueue(e.FullPath);
			};
			_watcher.Error += delegate(object _, ErrorEventArgs e)
			{
				Log.Warn("Защита: наблюдение за загрузками — " + e.GetException().Message);
				Task.Run(CatchUp);
			};
			_watcher.EnableRaisingEvents = true;
			Log.Info("Защита: проверка новых загрузок включена");
		}
		else if (!on && _watcher != null)
		{
			_watcher.Dispose();
			_watcher = null;
			Log.Info("Защита: проверка новых загрузок выключена");
		}
	}

	private static bool Interesting(string path)
	{
		return Extensions.Contains(Path.GetExtension(path));
	}

	private static void Enqueue(string path)
	{
		if (!Interesting(path))
		{
			return;
		}
		lock (Pending)
		{
			Pending[path] = (-1L, DateTime.UtcNow);
		}
	}

	private static void CatchUp()
	{
		GuardSettings settings = GuardSettingsStore.Shared;
		DateTime since = DateTime.TryParse(settings.LastWatchUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime t) ? t.ToUniversalTime() : DateTime.UtcNow.AddDays(-1.0);
		EnumerationOptions options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Offline };
		try
		{
			foreach (string file in Directory.EnumerateFiles(Downloads, "*", options))
			{
				if (Interesting(file) && File.GetLastWriteTimeUtc(file) > since)
				{
					Enqueue(file);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Защита: досчёт загрузок — " + ex.Message);
		}
	}

	private static void Tick()
	{
		if (QueuedNotes.Count > 0 && !ForegroundIsFullscreen())
		{
			string note = QueuedNotes.Count == 1 ? QueuedNotes[0] : Loc.F("Пока было открыто полноэкранное окно, нашлось подозрительных загрузок: {0}. Подробности во вкладке «Защита».", QueuedNotes.Count);
			QueuedNotes.Clear();
			_app?.MascotSay(note);
		}
		if (_busy || _app == null)
		{
			return;
		}
		List<string> ready = new List<string>();
		lock (Pending)
		{
			foreach (string path in Pending.Keys.ToList())
			{
				(long size, DateTime changed) = Pending[path];
				FileInfo info = new FileInfo(path);
				if (!info.Exists)
				{
					Pending.Remove(path);
					continue;
				}
				if (info.Length != size)
				{
					Pending[path] = (info.Length, DateTime.UtcNow);
					continue;
				}
				if (DateTime.UtcNow - changed >= TimeSpan.FromSeconds(3.0) && CanOpen(path))
				{
					ready.Add(path);
					Pending.Remove(path);
					if (ready.Count >= 200)
					{
						break;
					}
				}
			}
		}
		if (ready.Count > 0)
		{
			_ = ScanBatchAsync(ready);
		}
	}

	private static bool CanOpen(string path)
	{
		try
		{
			using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
			{
				return true;
			}
		}
		catch (Exception)
		{
			return false;
		}
	}

	private static async Task ScanBatchAsync(List<string> files)
	{
		_busy = true;
		try
		{
			GuardSettings settings = GuardSettingsStore.Shared;
			if (!Enabled(settings) || !YaraEngine.Installed)
			{
				return;
			}
			GuardScanResult result = await GuardScanner.ScanAsync(files, settings, new Progress<string>(), CancellationToken.None);
			settings.LastWatchUtc = DateTime.UtcNow.ToString("o");
			GuardSettingsStore.Save(settings);
			List<GuardDetection> found = result.Detections.Where(d => d.Severity >= GuardSeverity.Warning).ToList();
			if (found.Count == 0)
			{
				return;
			}
			foreach (GuardDetection d in found)
			{
				GuardJournal.Append("watch", Loc.F("Новая загрузка: {0} — {1} ({2})", d.Path, d.Rule, d.Severity));
			}
			Found?.Invoke(found);
			GuardDetection top = found[0];
			string note = top.Severity == GuardSeverity.Danger
				? Loc.F("Новая загрузка выглядит опасной: {0}. Не запускай её — загляни во вкладку «Защита».", Path.GetFileName(top.Path))
				: Loc.F("Новая загрузка выглядит подозрительно: {0}. Подробности во вкладке «Защита».", Path.GetFileName(top.Path));
			if (ForegroundIsFullscreen())
			{
				QueuedNotes.Add(note);
			}
			else
			{
				_app?.MascotSay(note);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Защита: проверка загрузки — " + ex.Message);
		}
		finally
		{
			_busy = false;
		}
	}

	private static bool ForegroundIsFullscreen()
	{
		try
		{
			nint foreground = Win32.GetForegroundWindow();
			return foreground != IntPtr.Zero && WindowActions.IsFullscreen(foreground);
		}
		catch (Exception)
		{
			return false;
		}
	}
}
