using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Metamorph.App.Infrastructure;
using Metamorph.App.Reminders;
using Metamorph.Core.Reminders;
using Metamorph.Core.Services;
using Windows.Media.SpeechRecognition;

namespace Metamorph.App.Plus;

// Голосовая заметка (Ctrl+Alt+N): распознавание речи Windows → текст в заметки. Если в фразе есть время
// («купить хлеб через час») — создаётся задача с напоминанием.
internal static class VoiceNote
{
	private static bool _busy;

	public static async void Start()
	{
		if (_busy)
		{
			return;
		}
		_busy = true;
		ListeningPill pill = new ListeningPill();
		pill.Show();
		UiSounds.Pop();
		try
		{
			string text = await ListenAsync();
			if (text.Trim().Length == 0)
			{
				pill.Say("Не расслышала — попробуйте ещё раз");
			}
			else if (ReminderLogic.TryParseFree(text, DateTime.Now, out DateTime due, out string what) && what.Length > 0)
			{
				TaskItem task = Productivity.AddTask(text);
				pill.Say("✅ Задача: «" + task.Title + "» · " + ReminderLogic.Describe(due, DateTime.Now));
				UiSounds.Success();
			}
			else
			{
				Productivity.AddNote(char.ToUpper(text[0]) + text.Substring(1));
				pill.Say("📝 Записала: «" + (text.Length > 60 ? text.Substring(0, 59) + "…" : text) + "»");
				UiSounds.Success();
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Голосовая заметка: " + ex.Message);
			pill.Say(ex.HResult == unchecked((int)0x80045509) ? "Включите: Параметры → Конфиденциальность → Голосовые функции → «Распознавание голоса в сети»" : "Не получилось: " + ex.Message);
		}
		finally
		{
			_busy = false;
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
			SpeechRecognitionResult result = await recognizer.RecognizeAsync().AsTask();
			return result.Status == SpeechRecognitionResultStatus.Success ? result.Text : "";
		}
	}

	private sealed class ListeningPill : Window
	{
		private readonly TextBlock _text = new TextBlock { Text = "🎙  Слушаю… говорите", FontSize = 14.0, FontWeight = FontWeights.SemiBold };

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
			Border card = new Border
			{
				Margin = new Thickness(8.0),
				Padding = new Thickness(18.0, 10.0, 18.0, 10.0),
				CornerRadius = new CornerRadius(22.0),
				Background = ReminderTheme.Alpha(ReminderTheme.Surface, 0.96),
				BorderBrush = ReminderTheme.Accent,
				BorderThickness = new Thickness(1.4),
				Child = _text,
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
				Close();
			};
			t.Start();
		}
	}
}
