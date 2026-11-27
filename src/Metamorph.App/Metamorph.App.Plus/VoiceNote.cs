using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Metamorph.App.Infrastructure;
using Metamorph.App.Reminders;
using Metamorph.Core.Localization;
using Metamorph.Core.Reminders;
using Metamorph.Core.Services;
using Windows.Media.SpeechRecognition;

namespace Metamorph.App.Plus;

// Голосовая заметка (Ctrl+Alt+N): распознавание речи Windows → текст в заметки. Если в фразе есть время
// («купить хлеб через час») — создаётся задача с напоминанием.
internal static class VoiceNote
{
	private static bool _busy;

	private static bool _cancelled;

	private static global::Windows.Foundation.IAsyncInfo? _op;

	static VoiceNote()
	{
		Loc.AddEnglish(("🎙  Слушаю… говорите", "🎙  Listening… speak"), ("Не расслышала — попробуйте ещё раз", "Didn't catch that — please try again"),
			("✅ Задача: «", "✅ Task: «"), ("📝 Записала: «", "📝 Noted: «"),
			("Включите: Параметры → Конфиденциальность → Голосовые функции → «Распознавание голоса в сети»", "Turn on: Settings → Privacy → Speech → «Online speech recognition»"),
			("Не получилось: ", "Failed: "), ("Отменить (Esc)", "Cancel (Esc)"), ("Закрыть", "Close"));
	}

	// ✕ / Esc на плашке: прерывает распознавание, ничего не сохраняет.
	private static void Cancel()
	{
		if (!_busy)
		{
			return;
		}
		_cancelled = true;
		try
		{
			_op?.Cancel();
		}
		catch
		{
		}
	}

	public static async void Start()
	{
		if (_busy)
		{
			return;
		}
		_busy = true;
		_cancelled = false;
		ListeningPill pill = new ListeningPill();
		pill.Show();
		UiSounds.Pop();
		try
		{
			string text = await ListenAsync();
			if (_cancelled)
			{
				pill.CloseNow();
			}
			else if (text.Trim().Length == 0)
			{
				pill.Say(Loc.T("Не расслышала — попробуйте ещё раз"));
			}
			else if (ReminderLogic.TryParseFree(text, DateTime.Now, out DateTime due, out string what) && what.Length > 0)
			{
				TaskItem task = Productivity.AddTask(text);
				pill.Say(Loc.T("✅ Задача: «") + task.Title + "» · " + ReminderLogic.Describe(due, DateTime.Now));
				UiSounds.Success();
			}
			else
			{
				Productivity.AddNote(char.ToUpper(text[0]) + text.Substring(1));
				pill.Say(Loc.T("📝 Записала: «") + (text.Length > 60 ? text.Substring(0, 59) + "…" : text) + "»");
				UiSounds.Success();
			}
		}
		catch (Exception ex)
		{
			if (_cancelled)
			{
				pill.CloseNow();
			}
			else
			{
				Log.Warn("Голосовая заметка: " + ex.Message);
				pill.Say(ex.HResult == unchecked((int)0x80045509) ? Loc.T("Включите: Параметры → Конфиденциальность → Голосовые функции → «Распознавание голоса в сети»") : Loc.T("Не получилось: ") + ex.Message);
			}
		}
		finally
		{
			_busy = false;
			_op = null;
			pill.CloseLater();
		}
	}

	private static async Task<string> ListenAsync()
	{
		SpeechRecognizer recognizer;
		try
		{
			recognizer = new SpeechRecognizer(new global::Windows.Globalization.Language("ru-RU"));
		}
		catch (Exception)
		{
			recognizer = new SpeechRecognizer();
		}
		using (recognizer)
		{
			recognizer.Constraints.Add(new SpeechRecognitionTopicConstraint(SpeechRecognitionScenario.Dictation, "dictation"));
			SpeechRecognitionCompilationResult compiled = await recognizer.CompileConstraintsAsync().AsTask();
			if (compiled.Status != SpeechRecognitionResultStatus.Success)
			{
				throw new InvalidOperationException("распознавание речи недоступно (" + compiled.Status + ")");
			}
			recognizer.Timeouts.InitialSilenceTimeout = TimeSpan.FromSeconds(6.0);
			recognizer.Timeouts.EndSilenceTimeout = TimeSpan.FromSeconds(1.2);
			if (_cancelled)
			{
				return "";
			}
			var operation = recognizer.RecognizeAsync();
			_op = operation;
			SpeechRecognitionResult result = await operation.AsTask();
			return result.Status == SpeechRecognitionResultStatus.Success ? result.Text : "";
		}
	}

	private sealed class ListeningPill : Window
	{
		private readonly TextBlock _text = new TextBlock { Text = Loc.T("🎙  Слушаю… говорите"), FontSize = 14.0, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };

		private bool _closed;

		public ListeningPill()
		{
			ReminderTheme.Apply(Resources);
			WindowStyle = WindowStyle.None;
			AllowsTransparency = true;
			Background = Brushes.Transparent;
			ResizeMode = ResizeMode.NoResize;
			ShowInTaskbar = false;
			ShowActivated = false;
			Topmost = true;
			SizeToContent = SizeToContent.WidthAndHeight;
			_text.Foreground = ReminderTheme.Fg;
			Closed += delegate
			{
				_closed = true;
			};
			Button close = ReminderTheme.Btn("✕", OnCloseClick, transparent: true, tip: "Отменить (Esc)");
			close.Padding = new Thickness(7.0, 1.0, 7.0, 1.0);
			close.Margin = new Thickness(10.0, 0.0, -8.0, 0.0);
			StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
			row.Children.Add(_text);
			row.Children.Add(close);
			KeyDown += (_, e) =>
			{
				if (e.Key == System.Windows.Input.Key.Escape)
				{
					OnCloseClick();
					e.Handled = true;
				}
			};
			Border card = new Border
			{
				Margin = new Thickness(8.0),
				Padding = new Thickness(18.0, 10.0, 18.0, 10.0),
				CornerRadius = new CornerRadius(22.0),
				Background = ReminderTheme.Alpha(ReminderTheme.Surface, 0.96),
				BorderBrush = ReminderTheme.Accent,
				BorderThickness = new Thickness(1.4),
				Child = row,
				Opacity = 0.0,
				RenderTransformOrigin = new Point(0.5, 0.0),
				RenderTransform = new ScaleTransform(0.9, 0.9)
			};
			Content = card;
			SizeChanged += delegate
			{
				Rect area = SystemParameters.WorkArea;
				Left = area.Left + (area.Width - ActualWidth) / 2.0;
				Top = ScreenBands.TopInset(includeIsland: true) + 10.0;
			};
			Loaded += delegate
			{
				Motion.SpringIn(card);
			};
		}

		private void OnCloseClick()
		{
			VoiceNote.Cancel();
			CloseNow();
		}

		public void CloseNow()
		{
			if (!_closed)
			{
				_closed = true;
				Close();
			}
		}

		public void Say(string text)
		{
			_text.Text = text;
			Motion.Pop(_text, 1.05);
		}

		public void CloseLater()
		{
			System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3.0) };
			t.Tick += delegate
			{
				t.Stop();
				CloseNow();
			};
			t.Start();
		}
	}
}
