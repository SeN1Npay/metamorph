using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Assistant;
using Metamorph.Core.Localization;
using Metamorph.Core.Models;
using Metamorph.Core.Services;

namespace Metamorph.App.Desktop.Cards;

internal sealed class WeatherCard : CardView
{
	private WeatherScene? _scene;

	private TextBlock _temp = new TextBlock();

	private TextBlock _desc = new TextBlock();

	private TextBlock _place = new TextBlock();

	private WeatherNow? _now;

	private DateTime _loadedAt;

	private bool _busy;

	private bool _failed;

	private bool _disposed;

	public WeatherCard(CardContext context, CardSettings settings)
		: base(context, settings)
	{
	}

	public override FrameworkElement Build(double width, double height)
	{
		_scene = new WeatherScene(Theme) { Opacity = Theme.SceneOpacity };
		_temp = CardUi.Text("", Math.Min(40.0, height * 0.27), Theme.Foreground, FontWeights.Normal, Theme.Display);
		_desc = CardUi.Text("", 14.0, Theme.Foreground, FontWeights.SemiBold, Theme.Font);
		_place = CardUi.Text("", 12.0, Theme.Foreground, FontWeights.Normal, Theme.Font);
		_place.Margin = new Thickness(0.0, 3.0, 0.0, 0.0);
		StackPanel info = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(20.0, 8.0, 20.0, 8.0),
			Children = { _temp, _desc, _place }
		};
		Grid root = new Grid { Children = { _scene, info } };
		Render();
		return root;
	}

	protected override void OnActiveChanged(bool active)
	{
		if (_scene != null)
		{
			_scene.Moving = active;
		}
		if (active)
		{
			MaybeRefresh();
		}
	}

	public override void Tick(long tick)
	{
		if (tick % 30 == 0)
		{
			MaybeRefresh();
		}
	}

	// Для снимков в тестах: показать погоду без запроса к сервису.
	internal void Preview(WeatherNow now)
	{
		_now = now;
		Render();
	}

	private void MaybeRefresh()
	{
		// Раз в 15 минут; после ошибки без данных — повтор через 2 минуты.
		TimeSpan every = (_now == null && _failed) ? TimeSpan.FromMinutes(2.0) : TimeSpan.FromMinutes(15.0);
		if (!_busy && !_disposed && DateTime.UtcNow - _loadedAt >= every)
		{
			_ = RefreshAsync();
		}
	}

	private async Task RefreshAsync()
	{
		_busy = true;
		try
		{
			WeatherNow? w = await Context.Services.Weather.GetAsync(Context.Profile.Bar.Weather);
			_failed = w == null;
			_now = w ?? _now;
		}
		catch (Exception ex)
		{
			_failed = true;
			if (ex is System.Threading.Tasks.TaskCanceledException || ex is System.Net.Http.HttpRequestException)
			{
				Log.Warn("Карточки: погода: сервис погоды не ответил (" + ex.GetType().Name + "), повторю позже");
			}
			else
			{
				Log.Error("Карточки: погода", ex);
			}
		}
		finally
		{
			_loadedAt = DateTime.UtcNow;
			_busy = false;
		}
		if (!_disposed)
		{
			Render();
		}
	}

	private void Render()
	{
		WeatherNow? w = _now;
		if (w == null)
		{
			_temp.Text = "—";
			_desc.Text = _failed ? Loc.T("Нет данных о погоде") : Loc.T("Загрузка…");
			_place.Text = !_failed ? "" : ((string.IsNullOrWhiteSpace(Context.Profile.Bar.Weather.City) && Context.Profile.Bar.Weather.Latitude == null) ? Loc.T("Укажите город: «Редактор» → «Панель (бар)» → «Погода»") : Loc.T("Проверьте подключение"));
			return;
		}
		if (_scene != null)
		{
			_scene.Sky = WeatherScene.SkyOf(w.Code);
			_scene.Frost = w.Temperature <= (w.Fahrenheit ? 30.0 : -1.0) || _scene.Sky == CardSky.Snow;
			_scene.Night = !ClockScene.IsDay(DateTime.Now);
			_scene.Pace(_scene.Sky is CardSky.Rain or CardSky.Storm or CardSky.Snow ? 16.0 : 6.0);
			_scene.Wind = w.WindSpeed;
			_scene.InvalidateVisual();
		}
		_temp.Text = w.TemperatureText;
		_desc.Text = ClockCard.Capitalize(w.Description);
		_place.Text = $"{w.Place} · {Loc.T("ветер")} {w.WindSpeed:0} {Loc.T("км/ч")}";
		_place.Opacity = _failed ? 0.6 : 1.0;
	}

	public override void Dispose()
	{
		_disposed = true;
		base.Dispose();
	}
}

internal sealed class MediaCard : CardView
{
	private TextBlock _title = new TextBlock();

	private TextBlock _artist = new TextBlock();

	private TrackLine? _line;

	private VinylScene? _vinyl;

	private readonly System.Windows.Shapes.Rectangle _blur = new System.Windows.Shapes.Rectangle { IsHitTestVisible = false };

	private TextBlock _elapsed = new TextBlock();

	private Border _play = new Border();

	private readonly Grid _full = new Grid();

	private readonly StackPanel _empty = new StackPanel();

	private MediaDetails? _media;

	private DateTime _fetchedAt;

	private string? _artKey;

	private bool _busy;

	private bool _disposed;

	public MediaCard(CardContext context, CardSettings settings)
		: base(context, settings)
	{
	}

	public override FrameworkElement Build(double width, double height)
	{
		// Слева пластинка целиком, обложка на ней вместо этикетки. Справа название, ход трека и кнопки.
		double disc = Math.Min(height - 24.0, width * 0.36);
		Grid root = new Grid();
		_blur.Opacity = 0.55;
		root.Children.Add(_blur);
		SolidColorBrush veil = new SolidColorBrush(Theme.Back) { Opacity = 0.68 };
		veil.Freeze();
		root.Children.Add(new Border { Background = veil, IsHitTestVisible = false });
		_full.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		_full.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		_vinyl = new VinylScene(Theme)
		{
			Width = disc + 20.0,
			Height = disc,
			Margin = new Thickness(12.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		_full.Children.Add(_vinyl);
		StackPanel info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12.0, 0.0, 16.0, 0.0) };
		Grid.SetColumn(info, 1);
		_title = CardUi.Text("", 15.0, Theme.Foreground, FontWeights.Normal, Theme.Display);
		// Длинное название переносится на вторую строку, а не обрывается на первом слове.
		_title.TextWrapping = TextWrapping.Wrap;
		_title.LineHeight = 18.0;
		_title.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
		_title.MaxHeight = height >= 120.0 ? 36.0 : 18.0;
		_artist = CardUi.Text("", 12.0, Theme.Foreground, FontWeights.Normal, Theme.Font);
		_artist.Opacity = 0.8;
		_artist.Margin = new Thickness(0.0, 1.0, 0.0, 6.0);
		_line = new TrackLine(Theme) { Height = 8.0, Margin = new Thickness(0.0, 0.0, 0.0, 4.0) };
		_play = CardUi.IconButton(Theme, CardGlyphs.Play, delegate
		{
			Command(MediaInfo.PlayPauseAsync);
		}, 34.0, primary: true);
		_elapsed = CardUi.Text("", 11.5, Theme.Foreground, FontWeights.SemiBold, Theme.Font);
		_elapsed.VerticalAlignment = VerticalAlignment.Center;
		_elapsed.Opacity = 0.8;
		StackPanel controls = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Children =
			{
				CardUi.IconButton(Theme, CardGlyphs.Previous, delegate
				{
					Command(MediaInfo.PreviousAsync);
				}, 30.0),
				new Border { Width = 4.0 },
				_play,
				new Border { Width = 4.0 },
				CardUi.IconButton(Theme, CardGlyphs.Next, delegate
				{
					Command(MediaInfo.NextAsync);
				}, 30.0)
			}
		};
		info.Children.Add(_title);
		info.Children.Add(_artist);
		info.Children.Add(_line);
		info.Children.Add(new Grid { Children = { _elapsed, controls } });
		_full.Children.Add(info);
		_empty.VerticalAlignment = VerticalAlignment.Center;
		_empty.HorizontalAlignment = HorizontalAlignment.Center;
		_empty.Orientation = Orientation.Horizontal;
		double idle = Math.Clamp(height * 0.56, 40.0, 110.0);
		_empty.Children.Add(new VinylScene(Theme) { Width = idle, Height = idle, Margin = new Thickness(0.0, 0.0, 16.0, 0.0) });
		_empty.Children.Add(new Border { VerticalAlignment = VerticalAlignment.Center, Child = CardUi.Text(Loc.T("Ничего не играет"), 15.0, Theme.Foreground, FontWeights.Normal, Theme.Display) });
		root.Children.Add(_full);
		root.Children.Add(_empty);
		Render();
		return root;
	}

	protected override void OnActiveChanged(bool active)
	{
		if (active)
		{
			_ = RefreshAsync();
		}
		else if (_vinyl != null)
		{
			_vinyl.Moving = false;
		}
	}

	public override void Tick(long tick)
	{
		if (tick % 2 == 0)
		{
			_ = RefreshAsync();
		}
		else
		{
			UpdateProgress();
		}
	}

	private async void Command(Func<Task> action)
	{
		try
		{
			await action();
			await Task.Delay(300);
			await RefreshAsync();
		}
		catch (Exception ex)
		{
			Log.Error("Карточки: управление медиа", ex);
		}
	}

	private async Task RefreshAsync()
	{
		if (_busy || _disposed)
		{
			return;
		}
		_busy = true;
		try
		{
			MediaDetails? media = await MediaInfo.GetDetailsAsync();
			_media = media;
			_fetchedAt = DateTime.UtcNow;
			if (media != null && media.Key != _artKey)
			{
				_artKey = media.Key;
				SetArt(Decode(await MediaInfo.GetThumbnailAsync()));
			}
		}
		catch (Exception ex)
		{
			Log.Error("Карточки: медиа", ex);
		}
		finally
		{
			_busy = false;
		}
		if (!_disposed)
		{
			Render();
		}
	}

	private void SetArt(ImageSource? image)
	{
		_blur.Fill = image == null ? null : Haze(image);
		if (_vinyl != null)
		{
			_vinyl.Art = image;
		}
	}

	// Обложка, уменьшенная до нескольких точек и растянутая обратно: мягкий фон без эффекта размытия на каждый кадр.
	private static Brush? Haze(ImageSource image)
	{
		if (image is not BitmapSource source || source.PixelWidth < 8 || source.PixelHeight < 8)
		{
			return null;
		}
		TransformedBitmap small = new TransformedBitmap(source, new ScaleTransform(7.0 / source.PixelWidth, 5.0 / source.PixelHeight));
		small.Freeze();
		ImageBrush brush = new ImageBrush(small) { Stretch = Stretch.Fill };
		brush.Freeze();
		return brush;
	}

	// Для снимков в тестах.
	internal void Preview(MediaDetails media, ImageSource? art)
	{
		_media = media;
		_fetchedAt = DateTime.UtcNow;
		SetArt(art);
		Render();
	}

	private void Render()
	{
		MediaDetails? m = _media;
		if (_vinyl != null)
		{
			_vinyl.Moving = Active && m is { Playing: true };
		}
		_blur.Visibility = m == null ? Visibility.Collapsed : Visibility.Visible;
		_full.Visibility = m == null ? Visibility.Collapsed : Visibility.Visible;
		_empty.Visibility = m == null ? Visibility.Visible : Visibility.Collapsed;
		if (m == null)
		{
			return;
		}
		_title.Text = m.Title;
		_artist.Text = string.IsNullOrWhiteSpace(m.Album) || m.Album == m.Title ? m.Artist : m.Artist + " — " + m.Album;
		CardUi.SetGlyph(_play, m.Playing ? CardGlyphs.Pause : CardGlyphs.Play);
		UpdateProgress();
	}

	private void UpdateProgress()
	{
		MediaDetails? m = _media;
		if (m == null || m.Duration <= TimeSpan.Zero)
		{
			// Источник не сообщает длину: линию не рисуем, игла просто лежит на пластинке.
			if (_line != null)
			{
				_line.Visibility = Visibility.Hidden;
			}
			_vinyl?.Needle(m is { Playing: true } ? 0.3 : -1.0);
			_elapsed.Text = "";
			return;
		}
		TimeSpan pos = m.Position + (m.Playing ? DateTime.UtcNow - _fetchedAt : TimeSpan.Zero);
		pos = pos > m.Duration ? m.Duration : pos;
		double part = Math.Clamp(pos.TotalSeconds / m.Duration.TotalSeconds, 0.0, 1.0);
		if (_line != null)
		{
			_line.Visibility = Visibility.Visible;
			_line.Set(part);
		}
		_vinyl?.Needle(m.Playing ? part : -1.0);
		_elapsed.Text = Clock(pos) + " / " + Clock(m.Duration);
	}

	private static string Clock(TimeSpan t)
	{
		return t.ToString(t.TotalHours >= 1.0 ? @"h\:mm\:ss" : @"m\:ss", CultureInfo.InvariantCulture);
	}

	private static ImageSource? Decode(byte[]? bytes)
	{
		if (bytes == null || bytes.Length == 0)
		{
			return null;
		}
		try
		{
			BitmapImage image = new BitmapImage();
			image.BeginInit();
			image.StreamSource = new MemoryStream(bytes);
			image.DecodePixelWidth = 320;
			image.CacheOption = BitmapCacheOption.OnLoad;
			image.EndInit();
			image.Freeze();
			return image;
		}
		catch
		{
			return null;
		}
	}

	public override void Dispose()
	{
		_disposed = true;
		base.Dispose();
	}
}

internal sealed class SystemCard : CardView
{
	private sealed class Gauge
	{
		public required TextBlock Value;

		public required FrameworkElement Root;
	}

	private Gauge? _cpu;

	private Gauge? _ram;

	private Gauge? _gpu;

	private LoadScene? _scene;

	private TextBlock _footer = new TextBlock();

	private IDisposable? _lease;

	public SystemCard(CardContext context, CardSettings settings)
		: base(context, settings)
	{
	}

	public override FrameworkElement Build(double width, double height)
	{
		_scene = new LoadScene(Theme) { Opacity = Theme.SceneOpacity };
		UniformGrid row = new UniformGrid { Rows = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(20.0, 12.0, 6.0, 0.0) };
		Color[] colors = Theme.LoadColors;
		_cpu = Make("CPU", colors[0]);
		_ram = Make("RAM", colors[1]);
		_gpu = Make("GPU", colors[2]);
		row.Children.Add(_cpu.Root);
		row.Children.Add(_ram.Root);
		row.Children.Add(_gpu.Root);
		_footer = CardUi.Text("", 12.0, Theme.Foreground, FontWeights.SemiBold, Theme.Font);
		_footer.VerticalAlignment = VerticalAlignment.Bottom;
		_footer.Margin = new Thickness(20.0, 0.0, 20.0, 10.0);
		Grid root = new Grid { Children = { _scene, row, _footer } };
		Apply(SensorHub.Shared.Current);
		return root;
	}

	private Gauge Make(string label, Color color)
	{
		SolidColorBrush dot = new SolidColorBrush(color);
		dot.Freeze();
		TextBlock value = CardUi.Text("—", 25.0, Theme.Foreground, FontWeights.Normal, Theme.Display);
		TextBlock caption = CardUi.Text(label, 11.5, Theme.Foreground, FontWeights.SemiBold, Theme.Font);
		caption.Opacity = 0.75;
		StackPanel name = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Children =
			{
				new System.Windows.Shapes.Ellipse { Width = 8.0, Height = 8.0, Fill = dot, Margin = new Thickness(0.0, 0.0, 6.0, 0.0), VerticalAlignment = VerticalAlignment.Center },
				caption
			}
		};
		return new Gauge { Value = value, Root = new StackPanel { Children = { name, value } } };
	}

	protected override void OnActiveChanged(bool active)
	{
		if (active)
		{
			_lease ??= SensorHub.Shared.Acquire(gpu: true);
			SensorHub.Shared.Updated -= OnUpdated;
			SensorHub.Shared.Updated += OnUpdated;
			Apply(SensorHub.Shared.Current);
		}
		else
		{
			SensorHub.Shared.Updated -= OnUpdated;
			_lease?.Dispose();
			_lease = null;
		}
	}

	private void OnUpdated(SensorSnapshot s)
	{
		if (Active)
		{
			Apply(s);
		}
	}

	internal void Apply(SensorSnapshot s)
	{
		Set(_cpu, s.Cpu);
		Set(_ram, s.RamLoad);
		Set(_gpu, s.Gpu);
		if (s.At != DateTime.MinValue)
		{
			_scene?.Push(s.Cpu, s.RamLoad, s.Gpu);
		}
		if (_ram != null && s.RamUsedGb.HasValue && s.RamTotalGb.HasValue)
		{
			_ram.Root.ToolTip = $"{s.RamUsedGb:0.0} / {s.RamTotalGb:0} GB";
		}
		string footer = "";
		if (s.Down.HasValue && s.Up.HasValue)
		{
			footer = $"↓ {SystemStats.Rate(s.Down.Value)}/s   ↑ {SystemStats.Rate(s.Up.Value)}/s";
		}
		if (s.BatteryPercent.HasValue)
		{
			footer += (footer.Length > 0 ? "   " : "") + (s.Charging ? "⚡ " : "") + Loc.T("заряд") + " " + s.BatteryPercent.Value.ToString(CultureInfo.InvariantCulture) + "%";
		}
		_footer.Text = footer;
	}

	private static void Set(Gauge? g, double? percent)
	{
		if (g == null)
		{
			return;
		}
		if (!percent.HasValue)
		{
			g.Value.Text = "—";
			return;
		}
		double p = Math.Clamp(percent.Value, 0.0, 100.0);
		g.Value.Text = p.ToString("0", CultureInfo.InvariantCulture) + "%";
	}

	public override void Dispose()
	{
		base.Dispose();
		SensorHub.Shared.Updated -= OnUpdated;
		_lease?.Dispose();
		_lease = null;
	}
}

internal sealed class PomodoroCard : CardView
{
	private TomatoScene? _tomato;

	private TextBlock _time = new TextBlock();

	private TextBlock _phase = new TextBlock();

	private Border _play = new Border();

	private FocusTimer? _timer;

	private static FocusTimer? AppTimer => Application.Current is App app ? app.Focus : null;

	public PomodoroCard(CardContext context, CardSettings settings)
		: base(context, settings)
	{
	}

	public override FrameworkElement Build(double width, double height)
	{
		double size = Math.Clamp(Math.Min(width - 48.0, height - 72.0), 100.0, 240.0);
		StackPanel root = new StackPanel
		{
			Margin = new Thickness(12.0, 10.0, 12.0, 12.0),
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		_tomato = new TomatoScene(Theme) { Width = size, Height = size * 0.94 };
		_phase = CardUi.Text("", 11.5, Theme.Foreground, FontWeights.SemiBold, Theme.Font);
		_phase.HorizontalAlignment = HorizontalAlignment.Center;
		_time = CardUi.Text("", size * 0.2, Theme.Foreground, FontWeights.Normal, Theme.Display);
		_time.HorizontalAlignment = HorizontalAlignment.Center;
		root.Children.Add(new Grid
		{
			HorizontalAlignment = HorizontalAlignment.Center,
			Children =
			{
				_tomato,
				new StackPanel
				{
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness(0.0, size * 0.14, 0.0, 0.0),
					Children = { _time, _phase }
				}
			}
		});
		_play = CardUi.IconButton(Theme, CardGlyphs.Play, Toggle, 40.0, primary: true);
		root.Children.Add(new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
			Children =
			{
				CardUi.IconButton(Theme, CardGlyphs.Reset, delegate
				{
					_timer?.Cancel();
				}, 34.0),
				new Border { Width = 12.0 },
				_play,
				new Border { Width = 46.0 }
			}
		});
		_timer = AppTimer;
		if (_timer != null)
		{
			_timer.Changed += OnChanged;
		}
		Render(animate: false);
		return root;
	}

	private void Toggle()
	{
		FocusTimer? t = _timer;
		if (t == null)
		{
			return;
		}
		if (!t.Running)
		{
			t.StartPomodoro();
		}
		else if (t.Paused)
		{
			t.Resume();
		}
		else
		{
			t.Pause();
		}
	}

	private void OnChanged()
	{
		Render(animate: Active);
	}

	protected override void OnActiveChanged(bool active)
	{
		if (active)
		{
			Render(animate: false);
		}
		else if (_tomato != null)
		{
			_tomato.Moving = false;
		}
	}

	public override void Tick(long tick)
	{
		Render(animate: true);
	}

	private void Render(bool animate)
	{
		FocusTimer? t = _timer;
		if (_tomato == null)
		{
			return;
		}
		if (t == null || !t.Running)
		{
			_phase.Text = Loc.T("Помодоро");
			_time.Text = FocusTimer.Format(t?.FocusLength ?? TimeSpan.FromMinutes(25.0));
			_tomato.Break = false;
			_tomato.Moving = false;
			SetLevel(1.0, animate);
			CardUi.SetGlyph(_play, CardGlyphs.Play);
			return;
		}
		string phase = t.Phase switch
		{
			FocusPhase.Break => Loc.T("Перерыв"),
			FocusPhase.Timer => Loc.T("Таймер"),
			_ => Loc.T("Фокус")
		};
		if (t.Phase == FocusPhase.Focus && t.Round > 0)
		{
			phase += " · " + t.Round.ToString(CultureInfo.InvariantCulture);
		}
		_phase.Text = t.Paused ? Loc.T("Пауза") : phase;
		_time.Text = FocusTimer.Format(t.Remaining);
		_tomato.Break = t.Phase == FocusPhase.Break;
		_tomato.Moving = Active && !t.Paused;
		SetLevel(_tomato.Break ? t.Progress : 1.0 - t.Progress, animate);
		CardUi.SetGlyph(_play, t.Paused ? CardGlyphs.Play : CardGlyphs.Pause);
	}

	private void SetLevel(double level, bool animate)
	{
		if (_tomato == null)
		{
			return;
		}
		level = Math.Clamp(double.IsFinite(level) ? level : 1.0, 0.0, 1.0);
		if (!animate || !CardRing.Enabled || Motion.Reduced || Math.Abs(level - _tomato.Level) < 0.02)
		{
			_tomato.BeginAnimation(TomatoScene.LevelProperty, null);
			_tomato.Level = level;
			return;
		}
		double from = _tomato.Level;
		_tomato.Level = level;
		_tomato.BeginAnimation(TomatoScene.LevelProperty, new System.Windows.Media.Animation.DoubleAnimation(from, level, new Duration(TimeSpan.FromMilliseconds(700.0)))
		{
			EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut },
			FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop
		});
	}

	// Для снимков в тестах.
	internal void Preview(double level, bool rest)
	{
		if (_tomato != null)
		{
			_tomato.Break = rest;
			SetLevel(level, animate: false);
		}
	}

	public override void Dispose()
	{
		if (_tomato != null)
		{
			_tomato.Moving = false;
		}
		if (_timer != null)
		{
			_timer.Changed -= OnChanged;
		}
		base.Dispose();
	}
}
