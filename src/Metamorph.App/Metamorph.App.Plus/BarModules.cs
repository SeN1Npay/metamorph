using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Metamorph.App.Bar;
using Metamorph.App.Infrastructure;
using Metamorph.App.Music;
using Metamorph.App.Reminders;
using Metamorph.Core.Music;
using Metamorph.Core.Reminders;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// Модуль панели «media»/«music»: обложка-сквиркл, название и тонкая полоска прогресса для плеера Metamorph;
// для других плееров (Spotify, браузер) — как раньше, через системные медиа-сессии Windows.
// ЛКМ — пауза, ПКМ — следующий, средняя — предыдущий, колесо — громкость, двойной клик — открыть плеер.
internal sealed class MusicBarModule : BarModule
{
	private readonly BarContext _ctx;
	private readonly Grid _root = new Grid();
	private readonly Border _cover = new Border();
	private readonly Image _image = new Image { Stretch = Stretch.UniformToFill };
	private readonly TextBlock _text = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 260.0 };
	private readonly Grid _track = new Grid { Height = 2.0, Margin = new Thickness(0.0, 1.0, 0.0, 0.0) };
	private readonly Border _fill = new Border { HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(1.0) };
	private string? _key;
	private bool _busy;
	private bool _own;

	public MusicBarModule(BarContext context)
	{
		_ctx = context;
		_root.Margin = new Thickness(7.0, 0.0, 7.0, 0.0);
		_root.Background = Brushes.Transparent;
		_root.Cursor = Cursors.Hand;
		_root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		_root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		_cover.Width = 18.0;
		_cover.Height = 18.0;
		_cover.Margin = new Thickness(0.0, 0.0, 7.0, 0.0);
		_cover.Background = context.Surface;
		_cover.Clip = CoverShapes.Get(CoverShape.Squircle, 18.0);
		_cover.Child = _image;
		_cover.VerticalAlignment = VerticalAlignment.Center;
		_root.Children.Add(_cover);
		StackPanel stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		_text.Foreground = context.Foreground;
		stack.Children.Add(_text);
		_track.Children.Add(new Border { Background = context.Muted, Opacity = 0.35, CornerRadius = new CornerRadius(1.0) });
		_fill.Background = context.Accent;
		_track.Children.Add(_fill);
		stack.Children.Add(_track);
		Grid.SetColumn(stack, 1);
		_root.Children.Add(stack);
		_root.Visibility = Visibility.Collapsed;
		_root.ToolTip = "ЛКМ — пауза · ПКМ — следующий · средняя — предыдущий · колесо — громкость · двойной клик — плеер";
		_root.MouseLeftButtonDown += (_, e) =>
		{
			if (e.ClickCount == 2)
			{
				MusicHub.Show();
				e.Handled = true;
			}
		};
		_root.MouseUp += OnMouseUp;
		_root.MouseWheel += (_, e) =>
		{
			if (_own && MusicHub.IsStarted)
			{
				MusicHub.Player.Volume += Math.Sign(e.Delta) * 0.05;
				e.Handled = true;
			}
		};
	}

	public override FrameworkElement View => _root;

	public override int IntervalTicks => 1;

	private void OnMouseUp(object sender, MouseButtonEventArgs e)
	{
		try
		{
			if (_own && MusicHub.IsStarted)
			{
				MusicPlayer p = MusicHub.Player;
				switch (e.ChangedButton)
				{
				case MouseButton.Left:
					p.TogglePlay();
					break;
				case MouseButton.Right:
					Fire(p.NextAsync(userSkip: true));
					break;
				case MouseButton.Middle:
					Fire(p.PreviousAsync());
					break;
				}
			}
			else
			{
				switch (e.ChangedButton)
				{
				case MouseButton.Left:
					Fire(MediaInfo.PlayPauseAsync());
					break;
				case MouseButton.Right:
					Fire(MediaInfo.NextAsync());
					break;
				case MouseButton.Middle:
					Fire(MediaInfo.PreviousAsync());
					break;
				}
			}
		}
		catch (Exception ex)
		{
			Log.Error("Модуль music", ex);
		}
		e.Handled = true;
	}

	private static async void Fire(Task task)
	{
		try
		{
			await task;
		}
		catch (Exception ex)
		{
			Log.Warn("Модуль music: " + ex.Message);
		}
	}

	public override void Update()
	{
		MusicTrack? track = MusicHub.IsStarted ? MusicHub.Player.Current : null;
		if (track != null)
		{
			_own = true;
			MusicPlayer p = MusicHub.Player;
			_root.Visibility = Visibility.Visible;
			_cover.Visibility = Visibility.Visible;
			_track.Visibility = Visibility.Visible;
			if (track.Key != _key)
			{
				_key = track.Key;
				_image.Source = CoverCache.Get(track.Cover(50), 36);
			}
			string text = track.FullTitle + (track.ArtistText.Length > 0 ? " — " + track.ArtistText : "");
			string pause = p.IsPlaying ? "" : "❚❚  ";
			// «Название — Исполнители»: имена — ссылки; их клик гасится, поэтому пауза по ЛКМ не срабатывает.
			ArtistLinks.Fill(_text, track, pause + text, _ctx.Accent, prefix: pause + track.FullTitle + " — ");
			_text.Foreground = p.IsPlaying ? _ctx.Foreground : _ctx.Muted;
			double k = p.Duration.TotalSeconds > 0.0 ? Math.Clamp(p.Position.TotalSeconds / p.Duration.TotalSeconds, 0.0, 1.0) : 0.0;
			_fill.Width = Math.Max(0.0, _track.ActualWidth * k);
			return;
		}
		_own = false;
		_cover.Visibility = Visibility.Collapsed;
		_track.Visibility = Visibility.Collapsed;
		if (!_busy)
		{
			_busy = true;
			RefreshSystem();
		}
	}

	private async void RefreshSystem()
	{
		try
		{
			MediaNow? now = await MediaInfo.GetAsync();
			if (_own)
			{
				return;
			}
			_root.Visibility = now != null ? Visibility.Visible : Visibility.Collapsed;
			if (now != null)
			{
				// Трек другого плеера (браузер, Spotify): перейти к исполнителю нельзя — обычный текст.
				ArtistLinks.SetText(_text, (now.Playing ? "♪  " : "❚❚  ") + MediaInfo.Format(now));
				_text.Foreground = now.Playing ? _ctx.Foreground : _ctx.Muted;
			}
		}
		catch (Exception ex)
		{
			Log.Error("Модуль music", ex);
		}
		finally
		{
			_busy = false;
		}
	}
}

// Модуль «focus»: «🍅 18:23» пока идёт фокус. ЛКМ — вкл/выкл, ПКМ — дальше.
internal sealed class FocusBarModule : LabeledModule
{
	public FocusBarModule(BarContext context)
		: base(context, "🍅")
	{
		Clickable(FocusService.Toggle, FocusService.Skip);
		TextView.ToolTip = "Фокус: ЛКМ — старт/стоп, ПКМ — фокус ⇄ перерыв";
	}

	public override int IntervalTicks => 1;

	public override void Update()
	{
		SetValue(FocusService.Running ? (FocusService.InBreak ? "☕ " : "") + FocusPlan.Clock(FocusService.Left) : "фокус", FocusService.Running ? null : Context.Muted);
	}
}

// Модуль «reminder»: ближайшее напоминание на сутки. ЛКМ — список, ПКМ — быстрое напоминание.
internal sealed class ReminderBarModule : LabeledModule
{
	public ReminderBarModule(BarContext context)
		: base(context, "⏰")
	{
		Clickable(ReminderWindow.ShowSingle, QuickReminderWindow.ShowSingle);
		TextView.ToolTip = "Напоминания: ЛКМ — список, ПКМ — быстрое напоминание";
	}

	public override int IntervalTicks => 4;

	public override void Update()
	{
		ReminderService.Start();
		Reminder? next = ReminderService.Upcoming.FirstOrDefault(r => r.DueAt - DateTime.Now < TimeSpan.FromDays(1.0));
		if (next == null)
		{
			SetValue("+", Context.Muted);
			return;
		}
		string text = next.Text.Length > 24 ? next.Text.Substring(0, 23) + "…" : next.Text;
		SetValue(next.DueAt.ToString("HH:mm") + " " + text);
	}
}
