using System;
using System.Windows.Media;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Colors;
using Metamorph.Core.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Music;

/// <summary>
/// Тема из обложки (1.9), мягкий режим: акцент панели и острова плавно перетекает в цвет обложки текущего трека.
/// Выключено по умолчанию (галочка «Тема из обложки» в «Настройках»). Работает только когда панель/остров созданы
/// с включённой галочкой: им выдаётся одна общая живая кисть вместо замороженной.
/// Пересчёт — только при смене обложки (TrackChanged), один ColorAnimation на 0,9 с, без таймеров и выделений на тиках.
/// В режиме экономии и при «меньше анимаций» цвет не анимируется (экономия — возвращается акцент темы).
/// Рамки окон (DWM) — отдельной галочкой: при выключении и сбросе возвращается цвет темы.
/// </summary>
internal static class CoverAccent
{
	private static SolidColorBrush? _live;
	private static Color _base = Colors.MediumPurple;
	private static bool _dark = true;
	private static string? _key;
	private static bool _bordersTouched;
	private static MusicPlayer? _player;
	private static bool _powerHooked;

	private static LiveSettings? Settings
	{
		get
		{
			try
			{
				return App.Current?.Services?.Settings.Current.Live;
			}
			catch
			{
				return null;
			}
		}
	}

	public static bool Enabled => Settings?.CoverTheme == true;

	private static bool Borders => Settings?.CoverThemeBorders == true;

	/// <summary>Акцент для панели или острова: при включённой теме из обложки — общая живая кисть, иначе — обычная замороженная.</summary>
	public static Brush AccentFor(Metamorph.Core.Models.Palette palette)
	{
		if (!Enabled)
		{
			return BrushFactory.Solid(palette.Accent);
		}
		Color accent = BrushFactory.ToColor(palette.Accent);
		Color bg = BrushFactory.ToColor(palette.Background);
		_dark = (0.2126 * bg.R + 0.7152 * bg.G + 0.0722 * bg.B) / 255.0 < 0.5;
		bool baseChanged = accent != _base;
		_base = accent;
		if (_live == null)
		{
			_live = new SolidColorBrush(accent);
		}
		else if (baseChanged && _key == null)
		{
			_live.BeginAnimation(SolidColorBrush.ColorProperty, null);
			_live.Color = accent;
		}
		if (!_powerHooked)
		{
			_powerHooked = true;
			PowerSaver.Changed += Refresh;
		}
		if (MusicHub.IsStarted)
		{
			Attach(MusicHub.Player);
		}
		Refresh();
		return _live;
	}

	/// <summary>Зовёт MusicHub при создании плеера: подписка на смену трека.</summary>
	public static void Attach(MusicPlayer player)
	{
		if (ReferenceEquals(_player, player))
		{
			return;
		}
		if (_player != null)
		{
			_player.TrackChanged -= Refresh;
		}
		_player = player;
		player.TrackChanged += Refresh;
	}

	/// <summary>Сбросить к акценту темы (выключили галочку, сменили тему).</summary>
	public static void Reset()
	{
		_key = null;
		if (_live != null)
		{
			Animate(_base);
		}
		RestoreBorders();
	}

	/// <summary>Пересчитать для текущего трека (сменили галочку рамок окон).</summary>
	public static void Reapply()
	{
		_key = null;
		RestoreBorders();
		Refresh();
	}

	private static void Refresh()
	{
		if (_live == null)
		{
			return;
		}
		MusicTrack? track = _player?.Current;
		if (!Enabled || PowerSaver.Active || track == null || string.IsNullOrEmpty(track.CoverUri))
		{
			if (_key != null || _bordersTouched)
			{
				Reset();
			}
			return;
		}
		string key = track.CoverUri!;
		if (key == _key)
		{
			return;
		}
		_key = key;
		ColorTools.FromCover(CoverCache.Get(track.Cover(50), 24), color =>
		{
			if (_key != key || _live == null)
			{
				return;
			}
			Color vivid = ColorTools.Vivid(color, _dark);
			Animate(vivid);
			if (Borders)
			{
				_bordersTouched = DwmColorization.TrySet(new Rgba(vivid.R, vivid.G, vivid.B, 196)) || _bordersTouched;
			}
			else
			{
				RestoreBorders();
			}
		});
	}

	private static void Animate(Color color)
	{
		if (_live == null)
		{
			return;
		}
		if (Motion.Reduced || PowerSaver.Active)
		{
			_live.BeginAnimation(SolidColorBrush.ColorProperty, null);
			_live.Color = color;
			return;
		}
		ColorTools.AnimateTo(_live, color, 900.0);
	}

	private static void RestoreBorders()
	{
		if (!_bordersTouched)
		{
			return;
		}
		_bordersTouched = false;
		DwmColorization.TrySet(new Rgba(_base.R, _base.G, _base.B, 196));
	}
}
