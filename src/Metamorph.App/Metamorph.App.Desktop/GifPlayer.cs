using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Metamorph.Core.Services;

namespace Metamorph.App.Desktop;

internal sealed class GifPlayer : IDisposable
{
	private readonly DispatcherTimer _timer = new DispatcherTimer(DispatcherPriority.Render);

	private readonly List<GifView> _views = new List<GifView>();

	private readonly string _name;

	private GifAnimation? _animation;

	private int _frame;

	// Не чаще 30 кадров/с: у GIF бывают задержки 0,01–0,02 с, и каждый кадр — новая полноэкранная текстура для видеокарты.
	// Лишние кадры пропускаем по реальному времени, чтобы скорость анимации не менялась.
	private const double MinInterval = 1.0 / 30.0;

	private readonly Stopwatch _clock = new Stopwatch();

	private double _lag;

	private bool _running;

	private bool _disposed;

	// targetWidth/Height — размер самого большого монитора в пикселях (0 — без уменьшения).
	public GifPlayer(string path, int targetWidth, int targetHeight)
	{
		string path2 = path;
		GifPlayer gifPlayer = this;
		_name = Path.GetFileName(path2);
		_timer.Tick += delegate
		{
			gifPlayer.Advance();
		};
		TaskScheduler scheduler = TaskScheduler.FromCurrentSynchronizationContext();
		Task.Run(() => GifAnimation.Load(path2, targetWidth, targetHeight)).ContinueWith(delegate(Task<GifAnimation> t)
		{
			if (!gifPlayer._disposed)
			{
				gifPlayer._animation = (t.IsCompletedSuccessfully ? t.Result : null);
				if (gifPlayer._animation == null || gifPlayer._animation.Frames.Count == 0)
				{
					Log.Warn("GIF-обои: не удалось прочитать кадры " + gifPlayer._name);
					{
						foreach (GifView view in gifPlayer._views)
						{
							view.MarkReady();
						}
						return;
					}
				}
				EventTrace.Mark("wallpaper.gif.loaded", $"{gifPlayer._name} {gifPlayer._animation.Frames.Count} frames {gifPlayer._animation.PixelWidth}x{gifPlayer._animation.PixelHeight} merged={gifPlayer._animation.Merged} step={gifPlayer._animation.Step} {gifPlayer._animation.Bytes / 1048576}MB");
				gifPlayer._frame = 0;
				foreach (GifView view2 in gifPlayer._views)
				{
					view2.Image.Source = gifPlayer._animation.Frames[0];
					view2.MarkReady();
				}
				gifPlayer.Reschedule();
			}
		}, scheduler);
	}

	public GifView CreateView(Stretch stretch, ImageSource? poster)
	{
		GifView gifView = new GifView(this, stretch, poster);
		GifAnimation animation = _animation;
		if (animation != null)
		{
			IReadOnlyList<BitmapSource> frames = animation.Frames;
			if (frames != null && frames.Count > 0)
			{
				gifView.Image.Source = animation.Frames[Math.Clamp(_frame, 0, animation.Frames.Count - 1)];
				gifView.MarkReady();
			}
		}
		_views.Add(gifView);
		return gifView;
	}

	internal void Remove(GifView view)
	{
		_views.Remove(view);
		Reschedule();
	}

	public void Reschedule()
	{
		_timer.Stop();
		if (!_disposed && _animation != null && _animation.Frames.Count >= 2 && DesktopActivity.CanAnimate && !_views.All((GifView v) => v.Paused))
		{
			if (!_running)
			{
				// После паузы продолжаем с того же кадра, без рывка вперёд.
				_running = true;
				_lag = 0.0;
				_clock.Restart();
			}
			_timer.Interval = TimeSpan.FromSeconds(Math.Max(MinInterval, _animation.DelayOf(_frame) - _lag));
			_timer.Start();
		}
		else
		{
			_running = false;
			_clock.Stop();
		}
	}

	private void Advance()
	{
		try
		{
			if (_animation == null)
			{
				return;
			}
			int count = _animation.Frames.Count;
			_lag += _clock.Elapsed.TotalSeconds;
			_clock.Restart();
			int guard = count;
			do
			{
				_lag -= _animation.DelayOf(_frame);
				_frame = (_frame + 1) % count;
			}
			while (_lag >= _animation.DelayOf(_frame) && --guard > 0);
			_lag = ((guard > 0) ? Math.Max(0.0, _lag) : 0.0);
			BitmapSource source = _animation.Frames[_frame];
			foreach (GifView view in _views)
			{
				if (!view.Paused)
				{
					view.Image.Source = source;
				}
			}
			Reschedule();
		}
		catch (Exception ex)
		{
			Log.Error("GIF-обои: кадр", ex);
			_timer.Stop();
		}
	}

	public void Dispose()
	{
		_disposed = true;
		_timer.Stop();
	}
}
