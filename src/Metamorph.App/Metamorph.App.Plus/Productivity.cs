using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.App.Music;
using Metamorph.App.Reminders;
using Metamorph.Core.Reminders;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// Задачи и заметки (%AppData%\Metamorph\productivity.json). Задача со сроком создаёт напоминание.
internal static class Productivity
{
	private static ProductivityData? _data;

	public static event Action? Changed;

	public static ProductivityData Data => _data ??= Load();

	private static string FilePath => Path.Combine(MusicSettingsStore.Root, "productivity.json");

	private static ProductivityData Load()
	{
		ProductivityData data = MusicSettingsStore.Read<ProductivityData>(FilePath) ?? new ProductivityData();
		if (data.FocusDay.Date != DateTime.Today)
		{
			data.FocusDay = DateTime.Today;
			data.FocusSessionsToday = 0;
		}
		return data;
	}

	public static void Save()
	{
		MusicSettingsStore.Write(FilePath, Data);
		Changed?.Invoke();
	}

	// «Сдать отчёт завтра в 10» → задача «Сдать отчёт» со сроком и напоминанием.
	public static TaskItem AddTask(string input)
	{
		TaskItem task = new TaskItem();
		if (ReminderLogic.TryParseFree(input, DateTime.Now, out DateTime due, out string text) && text.Length > 0)
		{
			task.Title = text;
			task.Due = due;
			task.ReminderId = ReminderService.Add("✅ " + text, due, ReminderRepeat.None, "✅").Id;
		}
		else
		{
			task.Title = input.Trim();
		}
		Data.Tasks.Insert(0, task);
		Save();
		return task;
	}

	public static void Toggle(TaskItem task)
	{
		task.Done = !task.Done;
		task.DoneAt = task.Done ? DateTime.Now : null;
		if (task.Done)
		{
			ReminderService.RemoveById(task.ReminderId);
			task.ReminderId = null;
			UiSounds.Success();
		}
		Save();
	}

	public static void Star(TaskItem task)
	{
		task.Starred = !task.Starred;
		Save();
	}

	public static void Remove(TaskItem task)
	{
		ReminderService.RemoveById(task.ReminderId);
		Data.Tasks.Remove(task);
		Save();
	}

	public static void ClearDone()
	{
		Data.Tasks.RemoveAll(t => t.Done);
		Save();
	}

	public static NoteItem AddNote(string text, string color = "#F9E2AF")
	{
		NoteItem note = new NoteItem { Text = text, Color = color };
		Data.Notes.Insert(0, note);
		Save();
		return note;
	}

	public static void UpdateNote(NoteItem note, string text)
	{
		if (note.Text == text)
		{
			return;
		}
		note.Text = text;
		note.UpdatedAt = DateTime.Now;
		MusicSettingsStore.Write(FilePath, Data);
	}

	public static void RemoveNote(NoteItem note)
	{
		Data.Notes.Remove(note);
		Save();
	}
}

// Фокус «Помодоро + музыка»: 25 минут работы, перерыв (каждый 4-й длинный), в фокусе играет музыка,
// на перерыве — пауза. Остров и Мета сообщают о сменах, пилюля с отсчётом — под панелью.
internal static class FocusService
{
	private static readonly DispatcherTimer Timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.0) };

	private static bool _hooked;

	private static DateTime _endsAt;

	private static TimeSpan _length;

	private static int _completed;

	private static bool _pausedMusic;

	private static FocusPill? _pill;

	public static event Action? Changed;

	public static bool Running { get; private set; }

	public static bool InBreak { get; private set; }

	public static TimeSpan Left => Running ? _endsAt - DateTime.Now : TimeSpan.FromMinutes(Productivity.Data.FocusMinutes);

	public static double Progress => Running && _length.TotalSeconds > 0.0 ? Math.Clamp(1.0 - Left.TotalSeconds / _length.TotalSeconds, 0.0, 1.0) : 0.0;

	public static void Toggle()
	{
		if (Running)
		{
			Stop();
		}
		else
		{
			Start(null);
		}
	}

	public static void Start(int? minutes)
	{
		if (!_hooked)
		{
			_hooked = true;
			Timer.Tick += delegate
			{
				Tick();
			};
		}
		ProductivityData data = Productivity.Data;
		if (minutes.HasValue && minutes.Value > 0)
		{
			data.FocusMinutes = Math.Clamp(minutes.Value, 1, 180);
			Productivity.Save();
		}
		_completed = 0;
		BeginFocus(first: true);
		Timer.Start();
	}

	public static void Stop()
	{
		Running = false;
		InBreak = false;
		Timer.Stop();
		_pill?.Close();
		_pill = null;
		ResumeMusic();
		Announce("🍅", "Фокус остановлен", "Сегодня: " + Productivity.Data.FocusSessionsToday + " 🍅");
		Changed?.Invoke();
	}

	public static void Skip()
	{
		if (Running)
		{
			_endsAt = DateTime.Now;
			Tick();
		}
	}

	private static void BeginFocus(bool first)
	{
		ProductivityData data = Productivity.Data;
		Running = true;
		InBreak = false;
		_length = TimeSpan.FromMinutes(data.FocusMinutes);
		_endsAt = DateTime.Now + _length;
		Announce("🍅", first ? "Фокус" : "Снова фокус", data.FocusMinutes + " минут — погнали!");
		UiSounds.Chime();
		if (data.FocusMusic)
		{
			StartMusic();
		}
		ShowPill();
		Changed?.Invoke();
	}

	private static void BeginBreak()
	{
		ProductivityData data = Productivity.Data;
		_completed++;
		if (data.FocusDay.Date != DateTime.Today)
		{
			data.FocusDay = DateTime.Today;
			data.FocusSessionsToday = 0;
		}
		data.FocusSessionsToday++;
		data.FocusTotalMinutes += data.FocusMinutes;
		Productivity.Save();
		InBreak = true;
		_length = FocusPlan.BreakAfter(_completed, data.BreakMinutes);
		_endsAt = DateTime.Now + _length;
		Announce("☕", "Перерыв", (int)_length.TotalMinutes + " мин — разомнись, попей воды 💧");
		UiSounds.Success();
		try
		{
			App.Current.MascotSay("Перерыв! Ты молодец — уже " + data.FocusSessionsToday + " 🍅 сегодня.");
		}
		catch
		{
		}
		if (data.FocusPauseMusicOnBreak && MusicHub.IsStarted && MusicHub.Player.IsPlaying)
		{
			MusicHub.Player.TogglePlay();
			_pausedMusic = true;
		}
		Changed?.Invoke();
	}

	private static void Tick()
	{
		if (!Running)
		{
			return;
		}
		if (DateTime.Now >= _endsAt)
		{
			if (InBreak)
			{
				ResumeMusic();
				BeginFocus(first: false);
			}
			else
			{
				BeginBreak();
			}
		}
		_pill?.Update();
		Changed?.Invoke();
	}

	private static async void StartMusic()
	{
		try
		{
			MusicPlayer player = MusicHub.Player;
			if (player.IsPlaying || player.Yandex == null)
			{
				return;
			}
			if (player.Current != null && !player.IsWave)
			{
				player.TogglePlay();
				return;
			}
			await player.StartWaveAsync();
		}
		catch (Exception ex)
		{
			Log.Warn("Фокус: музыка — " + ex.Message);
		}
	}

	private static void ResumeMusic()
	{
		if (_pausedMusic && MusicHub.IsStarted && !MusicHub.Player.IsPlaying)
		{
			MusicHub.Player.TogglePlay();
		}
		_pausedMusic = false;
	}

	private static void ShowPill()
	{
		try
		{
			if (_pill == null)
			{
				_pill = new FocusPill();
				_pill.Closed += delegate
				{
					_pill = null;
				};
				_pill.Show();
			}
			_pill.Update();
		}
		catch (Exception ex)
		{
			Log.Warn("Фокус: пилюля — " + ex.Message);
		}
	}

	private static void Announce(string icon, string title, string text)
	{
		try
		{
			App.Current.Session?.Announce(icon, title, text);
		}
		catch
		{
		}
	}
}
