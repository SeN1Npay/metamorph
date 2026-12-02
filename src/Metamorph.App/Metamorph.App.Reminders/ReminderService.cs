using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Dock;
using Metamorph.Core.Native;
using Metamorph.Core.Reminders;
using Metamorph.Core.Services;

namespace Metamorph.App.Reminders;

// Хранит напоминания (%AppData%\Metamorph\reminders.json), раз в 5 секунд проверяет сроки и показывает:
// баннер вверху экрана + остров + звук + Мета-тян + Telegram (если вас нет за компьютером).
internal static class ReminderService
{
	private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
	};

	private static readonly List<ReminderBanner> Banners = new List<ReminderBanner>();

	private static ReminderData _data = new ReminderData();

	private static DispatcherTimer? _timer;

	private static ReminderTicker? _ticker;

	private static bool _started;

	public static event Action? Changed;

	public static ReminderData Data => _data;

	private static string FilePath => Path.Combine(App.Current.Services.Paths.Root, "reminders.json");

	public static IReadOnlyList<Reminder> Upcoming => _data.Items.Where(r => !r.Done && !r.Fired).OrderBy(r => r.DueAt).ToList();

	public static IReadOnlyList<Reminder> FiredItems => _data.Items.Where(r => !r.Done && r.Fired).OrderBy(r => r.DueAt).ToList();

	public static IReadOnlyList<Reminder> Completed => _data.Items.Where(r => r.Done).OrderByDescending(r => r.DoneAt ?? r.DueAt).Take(15).ToList();

	public static void Start()
	{
		if (_started)
		{
			return;
		}
		_started = true;
		try
		{
			if (File.Exists(FilePath))
			{
				_data = JsonSerializer.Deserialize<ReminderData>(File.ReadAllText(FilePath), Options) ?? new ReminderData();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Напоминания: файл не прочитан — " + ex.Message);
			// Сохраняем повреждённый файл: иначе первое же сохранение затрёт все напоминания пустым списком.
			try
			{
				File.Copy(FilePath, FilePath + ".bad-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture), overwrite: false);
			}
			catch (Exception copyEx)
			{
				Log.Warn("Напоминания: не удалось сохранить повреждённый файл — " + copyEx.Message);
			}
		}
		// Сработавшие, но не закрытые до выхода — покажем снова.
		foreach (Reminder r in _data.Items.Where(r => !r.Done && r.Fired))
		{
			r.Fired = false;
		}
		_timer = new DispatcherTimer(DispatcherPriority.Background)
		{
			Interval = TimeSpan.FromSeconds(5.0)
		};
		_timer.Tick += delegate
		{
			Check();
		};
		_timer.Start();
		Application.Current?.Dispatcher.BeginInvoke(new Action(Check), DispatcherPriority.ApplicationIdle);
		if (Application.Current != null)
		{
			Application.Current.Exit += delegate
			{
				Save();
			};
		}
	}

	public static Reminder Add(string text, DateTime due, ReminderRepeat repeat, string icon, string kind = "")
	{
		Reminder r = new Reminder
		{
			Text = string.IsNullOrWhiteSpace(text) ? "Напоминание" : text.Trim(),
			DueAt = due,
			Repeat = repeat,
			Icon = string.IsNullOrEmpty(icon) ? "⏰" : icon,
			Kind = kind ?? ""
		};
		_data.Items.Add(r);
		Commit();
		return r;
	}

	public static void Complete(Reminder r)
	{
		r.Done = true;
		r.Fired = false;
		r.DoneAt = DateTime.Now;
		CloseBanner(r);
		Commit();
	}

	// «Готово» на баннере: разовое закрывается, повторяющееся ждёт следующего раза.
	public static void Acknowledge(Reminder r)
	{
		if (r.Repeat == ReminderRepeat.None)
		{
			Complete(r);
		}
		else
		{
			CloseBanner(r);
		}
	}

	public static void Snooze(Reminder r, TimeSpan by)
	{
		CloseBanner(r);
		if (r.Repeat == ReminderRepeat.None)
		{
			r.DueAt = DateTime.Now + by;
			r.Fired = false;
			r.Warned = true;
			Commit();
		}
		else
		{
			Add(r.Text, DateTime.Now + by, ReminderRepeat.None, r.Icon);
		}
	}

	public static void Remove(Reminder r)
	{
		_data.Items.Remove(r);
		CloseBanner(r);
		Commit();
	}

	public static void RemoveById(string? id)
	{
		Reminder? r = id == null ? null : _data.Items.FirstOrDefault(x => x.Id == id);
		if (r != null)
		{
			Remove(r);
		}
	}

	public static void ClearCompleted()
	{
		_data.Items.RemoveAll(r => r.Done);
		Commit();
	}

	public static void SaveOptions()
	{
		Commit();
	}

	private static void Commit()
	{
		Save();
		UpdateTicker();
		Changed?.Invoke();
	}

	private static void Save()
	{
		try
		{
			string tmp = FilePath + ".tmp";
			File.WriteAllText(tmp, JsonSerializer.Serialize(_data, Options));
			File.Move(tmp, FilePath, overwrite: true);
		}
		catch (Exception ex)
		{
			Log.Warn("Напоминания: не сохранено — " + ex.Message);
		}
	}

	private static void Check()
	{
		DateTime now = DateTime.Now;
		bool changed = false;
		if (_data.WarnMinutes > 0)
		{
			TimeSpan warn = TimeSpan.FromMinutes(_data.WarnMinutes);
			foreach (Reminder r in _data.Items.Where(r => !r.Done && !r.Fired && !r.Warned && r.DueAt > now && r.DueAt - now <= warn).ToList())
			{
				r.Warned = true;
				changed = true;
				if (r.DueAt - r.CreatedAt <= warn + TimeSpan.FromMinutes(1.0))
				{
					continue;
				}
				try
				{
					App.Current.Session?.Announce(r.Icon, ReminderLogic.Describe(r.DueAt, now), r.Text);
					UiSounds.Soft();
				}
				catch (Exception ex)
				{
					Log.Warn("Напоминание: предупреждение — " + ex.Message);
				}
			}
		}
		foreach (Reminder r in _data.Items.Where(r => !r.Done && !r.Fired && r.DueAt <= now).ToList())
		{
			DateTime when = r.DueAt;
			bool missed = now - when > TimeSpan.FromMinutes(2.0);
			if (r.Repeat == ReminderRepeat.None)
			{
				r.Fired = true;
			}
			else
			{
				r.DueAt = ReminderLogic.NextAfter(r.Repeat, r.DueAt, now) ?? now.AddDays(1.0);
				r.Warned = false;
			}
			Fire(r, when, missed);
			changed = true;
		}
		if (changed)
		{
			Commit();
		}
		else
		{
			UpdateTicker();
		}
	}

	private static void Fire(Reminder r, DateTime when, bool missed)
	{
		Log.Info("Напоминание: " + r.Text);
		try
		{
			if (Banners.Any(b => b.Reminder == r))
			{
				return;
			}
			ReminderBanner banner = new ReminderBanner(r, when, missed, Banners.Count);
			banner.Closed += delegate
			{
				Banners.Remove(banner);
				for (int i = 0; i < Banners.Count; i++)
				{
					Banners[i].MoveTo(i);
				}
			};
			Banners.Add(banner);
			banner.Show();
		}
		catch (Exception ex)
		{
			Log.Error("Напоминание: баннер", ex);
		}
		try
		{
			App.Current.Session?.Announce(r.Icon, missed ? "Пропущенное напоминание" : "Напоминание", r.Text);
		}
		catch (Exception ex)
		{
			Log.Warn("Напоминание: остров — " + ex.Message);
		}
		if (_data.Sound)
		{
			try
			{
				if (UiSounds.Enabled)
				{
					UiSounds.Chime();
				}
				else
				{
					SystemSounds.Exclamation.Play();
				}
			}
			catch
			{
			}
		}
		if (r.Kind == "alarm")
		{
			MusicAlarm.Start();
		}
		if (_data.MetaSays)
		{
			try
			{
				App.Current.MascotSay(r.Icon + " Напоминаю: " + r.Text);
			}
			catch
			{
			}
		}
		if (_data.Telegram)
		{
			try
			{
				if (Win32.IdleSeconds() > 120.0)
				{
					object? service = typeof(App).GetProperty("Telegram", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)?.GetValue(App.Current);
					if (service is Metamorph.App.Assistant.TelegramService telegram && telegram.Running)
					{
						telegram.NotifyOwnerAsync("⏰ Напоминание: " + r.Text);
					}
				}
			}
			catch (Exception ex)
			{
				Log.Warn("Напоминание: Telegram — " + ex.Message);
			}
		}
	}

	private static void CloseBanner(Reminder r)
	{
		foreach (ReminderBanner banner in Banners.Where(b => b.Reminder == r).ToList())
		{
			banner.Dismiss();
		}
	}

	// Полоска с ближайшим напоминанием в правом верхнем углу (прячется в полноэкранных приложениях).
	private static void UpdateTicker()
	{
		try
		{
			IReadOnlyList<Reminder> upcoming = Upcoming;
			if (!_data.ShowTicker || upcoming.Count == 0 || _data.TickerPlace == "Hidden" || _data.TickerPlace == "Island")
			{
				_ticker?.Close();
				_ticker = null;
				return;
			}
			bool fullscreen = false;
			try
			{
				nint foreground = Win32.GetForegroundWindow();
				fullscreen = foreground != IntPtr.Zero && WindowActions.IsFullscreen(foreground);
			}
			catch
			{
			}
			if (_ticker == null)
			{
				_ticker = new ReminderTicker();
				_ticker.Closed += delegate
				{
					_ticker = null;
				};
			}
			_ticker.Update(upcoming[0], upcoming.Count, fullscreen, _data.TickerPlace);
		}
		catch (Exception ex)
		{
			Log.Warn("Напоминания: полоска — " + ex.Message);
		}
	}
}
