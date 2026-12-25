using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Desktop;
using Metamorph.Core.Localization;
using Metamorph.Core.Mascot;
using Metamorph.Core.Models;

namespace Metamorph.App.Desktop.Cards;

internal sealed class ClockCard : CardView
{
	private TextBlock? _time;

	private TextBlock? _hours;

	private TextBlock? _minutes;

	private TextBlock _date = new TextBlock();

	private ClockScene? _scene;

	private TextBlock? _seconds;

	private int _lastSecond = -1;

	public ClockCard(CardContext context, CardSettings settings)
		: base(context, settings)
	{
	}

	public override FrameworkElement Build(double width, double height)
	{
		string style = (Theme.Settings.ClockStyle ?? "modern").Trim().ToLowerInvariant();
		bool withSeconds = Settings.Options.TryGetValue("seconds", out string? s) && s == "true";
		bool custom = !string.IsNullOrWhiteSpace(Theme.Settings.FontFamily);
		// Без явного шрифта у каждого стиля своё начертание — так стили реально отличаются.
		FontFamily font = custom ? Theme.Font : style switch
		{
			"mono" => Theme.Mono,
			"retro" => new FontFamily("Bahnschrift, Segoe UI"),
			"thin" => new FontFamily("Segoe UI Variable Display, Segoe UI"),
			_ => Theme.Display
		};
		bool stacked = style == "stacked";
		double big = Math.Min(height * 0.42, width * 0.2);
		_scene = new ClockScene(Theme, withSeconds)
		{
			Light = stacked ? new Point(width - 62.0, 62.0) : new Point(width - 66.0, height * 0.38),
			Opacity = Theme.SceneOpacity
		};
		Grid root = new Grid { Margin = new Thickness(24.0, 14.0, 22.0, 14.0) };
		root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		StackPanel stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		root.Children.Add(stack);
		switch (style)
		{
		case "stacked":
		{
			double size = Math.Min(height * 0.34, width * 0.36);
			_hours = CardUi.Text("", size, Theme.Foreground, FontWeights.Black, font);
			_minutes = CardUi.Text("", size, Theme.AccentGradient, FontWeights.Black, font);
			_hours.Margin = new Thickness(-2.0, -size * 0.2, 0.0, -size * 0.18);
			_minutes.Margin = new Thickness(-2.0, -size * 0.18, 0.0, -size * 0.12);
			_date = CardUi.Text("", 14.0, Theme.Muted, FontWeights.SemiBold, Theme.Font);
			_date.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
			stack.Children.Add(_hours);
			stack.Children.Add(_minutes);
			stack.Children.Add(_date);
			break;
		}
		case "thin":
			_time = CardUi.Text("", big * 1.12, Theme.Foreground, FontWeights.Light, font);
			_date = CardUi.Text("", 15.0, Theme.Muted, FontWeights.Light, Theme.Font);
			break;
		case "mono":
			_time = CardUi.Text("", big * 0.92, Theme.Foreground, FontWeights.Bold, font);
			_date = CardUi.Text("", 14.0, Theme.Accent, FontWeights.Normal, Theme.Mono);
			break;
		case "retro":
			_time = CardUi.Text("", big, Theme.AccentGradient, FontWeights.SemiBold, font);
			_time.Effect = new DropShadowEffect
			{
				Color = Theme.AccentColor,
				BlurRadius = 22.0,
				ShadowDepth = 0.0,
				Opacity = 0.75
			};
			_date = CardUi.Text("", 14.0, Theme.Accent2, FontWeights.Bold, font);
			break;
		default:
			_time = CardUi.Text("", big * 0.84, Theme.Foreground, FontWeights.Normal, font);
			_date = CardUi.Text("", 15.0, Theme.Foreground, FontWeights.SemiBold, Theme.Font);
			break;
		}
		if (_time != null)
		{
			_time.Margin = new Thickness(-2.0, -big * 0.14, 0.0, 0.0);
			_date.Margin = new Thickness(1.0, 6.0, 0.0, 0.0);
			stack.Children.Add(_time);
			stack.Children.Add(_date);
		}
		if (withSeconds)
		{
			// Число секунд стоит на самом светиле, вокруг него шестьдесят делений.
			_seconds = CardUi.Text("", 19.0, Theme.Foreground, FontWeights.Normal, Theme.Display);
			_seconds.HorizontalAlignment = HorizontalAlignment.Center;
			_seconds.VerticalAlignment = VerticalAlignment.Center;
		}
		Grid page = new Grid { Children = { _scene, root } };
		if (_seconds != null)
		{
			double r = ClockScene.Radius;
			page.Children.Add(new Border
			{
				Width = r * 2.0,
				Height = r * 2.0,
				HorizontalAlignment = HorizontalAlignment.Left,
				VerticalAlignment = VerticalAlignment.Top,
				Margin = new Thickness(_scene.Light.X - r, _scene.Light.Y - r, 0.0, 0.0),
				Child = _seconds
			});
		}
		Update();
		return page;
	}

	protected override void OnActiveChanged(bool active)
	{
		if (active)
		{
			Update();
		}
	}

	public override void Tick(long tick)
	{
		Update();
	}

	private void Update()
	{
		DateTime now = DateTime.Now;
		string time = now.ToString("HH:mm", CultureInfo.InvariantCulture);
		if (_time != null && _time.Text != time)
		{
			_time.Text = time;
		}
		if (_hours != null && _minutes != null)
		{
			_hours.Text = now.ToString("HH", CultureInfo.InvariantCulture);
			_minutes.Text = now.ToString("mm", CultureInfo.InvariantCulture);
		}
		string style = (Theme.Settings.ClockStyle ?? "").ToLowerInvariant();
		string date = style == "mono" ? now.ToString("ddd · dd.MM.yyyy", Loc.Culture) : now.ToString("dddd, d MMMM", Loc.Culture);
		date = style == "retro" ? date.ToUpper(Loc.Culture) : Capitalize(date);
		if (_date.Text != date)
		{
			_date.Text = date;
		}
		if (_scene != null && now.Second != _lastSecond)
		{
			bool redraw = _seconds != null || _scene.Now.Minute != now.Minute || _lastSecond < 0;
			_lastSecond = now.Second;
			if (redraw)
			{
				_scene.Now = now;
				_scene.InvalidateVisual();
			}
			if (_seconds != null)
			{
				if (redraw && (now.Second == 0 || _seconds.Text.Length == 0))
				{
					_seconds.Foreground = Surfaces.TextOn(new SolidColorBrush(ClockScene.Shine(Theme, ClockScene.IsDay(now))));
				}
				_seconds.Text = now.Second.ToString("00", CultureInfo.InvariantCulture);
			}
		}
	}

	internal static string Capitalize(string s)
	{
		return s.Length == 0 ? s : char.ToUpper(s[0], Loc.Culture) + s.Substring(1);
	}
}

internal sealed class CalendarCard : CardView
{
	private const double Head = 82.0;

	private readonly Grid _days = new Grid();

	private TextBlock _title = new TextBlock();

	private TextBlock _big = new TextBlock();

	private TextBlock _sub = new TextBlock();

	private DateTime _shown;

	private DateTime _today;

	public CalendarCard(CardContext context, CardSettings settings)
		: base(context, settings)
	{
	}

	public override FrameworkElement Build(double width, double height)
	{
		_today = DateTime.Today;
		_shown = new DateTime(_today.Year, _today.Month, 1);
		Grid root = new Grid();
		root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(Head) });
		root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
		// Шапка отрывного календаря: крупное число на цвете темы.
		Grid head = new Grid { Background = Theme.AccentGradient };
		head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		_big = CardUi.Text("", 46.0, Theme.OnAccent, FontWeights.Normal, Theme.Display);
		_big.VerticalAlignment = VerticalAlignment.Center;
		_big.Margin = new Thickness(18.0, 0.0, 0.0, 2.0);
		head.Children.Add(_big);
		_title = CardUi.Text("", 17.0, Theme.OnAccent, FontWeights.Normal, Theme.Display);
		_sub = CardUi.Text("", 12.0, Theme.OnAccent, FontWeights.SemiBold, Theme.Font);
		_sub.Opacity = 0.8;
		StackPanel names = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(14.0, 0.0, 0.0, 0.0),
			Background = Brushes.Transparent,
			Cursor = Cursors.Hand,
			ToolTip = Loc.T("Сегодня"),
			Children = { _title, _sub }
		};
		names.MouseLeftButtonUp += delegate
		{
			_shown = new DateTime(_today.Year, _today.Month, 1);
			Render();
		};
		Grid.SetColumn(names, 1);
		head.Children.Add(names);
		StackPanel nav = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
			Children = { Arrow(CardGlyphs.Left, -1), Arrow(CardGlyphs.Right, 1) }
		};
		Grid.SetColumn(nav, 2);
		head.Children.Add(nav);
		root.Children.Add(head);
		DateTimeFormatInfo fmt = Loc.Culture.DateTimeFormat;
		UniformGrid week = new UniformGrid { Columns = 7, Margin = new Thickness(14.0, 10.0, 14.0, 2.0) };
		foreach (DayOfWeek d in CardCalendar.WeekOrder(fmt.FirstDayOfWeek))
		{
			TextBlock t = CardUi.Text(ClockCard.Capitalize(fmt.GetShortestDayName(d)), 11.0, CardCalendar.IsWeekend(d) ? Theme.Accent2 : Theme.Foreground, FontWeights.SemiBold, Theme.Font);
			t.HorizontalAlignment = HorizontalAlignment.Center;
			t.Opacity = 0.7;
			week.Children.Add(t);
		}
		Grid.SetRow(week, 1);
		root.Children.Add(week);
		_days.Margin = new Thickness(14.0, 0.0, 14.0, 12.0);
		Grid.SetRow(_days, 2);
		root.Children.Add(_days);
		Render();
		return root;
	}

	private Border Arrow(string glyph, int months)
	{
		Border b = CardUi.IconButton(Theme, glyph, delegate
		{
			_shown = _shown.AddMonths(months);
			Render();
		}, 28.0);
		if (b.Child is TextBlock t)
		{
			t.Foreground = Theme.OnAccent;
		}
		return b;
	}

	private void Render()
	{
		DateTimeFormatInfo fmt = Loc.Culture.DateTimeFormat;
		bool current = _shown.Year == _today.Year && _shown.Month == _today.Month;
		_big.Text = _today.Day.ToString(CultureInfo.InvariantCulture);
		_big.Visibility = current ? Visibility.Visible : Visibility.Collapsed;
		_title.Text = ClockCard.Capitalize(fmt.GetMonthName(_shown.Month));
		_sub.Text = current ? ClockCard.Capitalize(fmt.GetDayName(_today.DayOfWeek)) : _shown.Year.ToString(CultureInfo.InvariantCulture);
		_days.Children.Clear();
		_days.RowDefinitions.Clear();
		List<DateTime> days = CardCalendar.Month(_shown.Year, _shown.Month, fmt.FirstDayOfWeek).ToList();
		// Последнюю неделю показываем, только если в ней есть дни этого месяца.
		int weeks = days.Count / 7;
		while (weeks > 1 && days.Skip((weeks - 1) * 7).Take(7).All(d => d.Month != _shown.Month))
		{
			weeks--;
		}
		for (int w = 0; w < weeks; w++)
		{
			_days.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
			List<DateTime> week = days.Skip(w * 7).Take(7).ToList();
			if (week.Contains(_today) && current)
			{
				Border now = new Border { Background = Theme.Hover, CornerRadius = new CornerRadius(12.0), Margin = new Thickness(0.0, 1.0, 0.0, 1.0) };
				Grid.SetRow(now, w);
				_days.Children.Add(now);
			}
			UniformGrid row = new UniformGrid { Columns = 7 };
			Grid.SetRow(row, w);
			foreach (DateTime day in week)
			{
				row.Children.Add(Day(day));
			}
			_days.Children.Add(row);
		}
	}

	private FrameworkElement Day(DateTime day)
	{
		bool inMonth = day.Month == _shown.Month;
		bool today = day == _today;
		TextBlock t = CardUi.Text(day.Day.ToString(CultureInfo.InvariantCulture), 13.0, today ? Theme.OnAccent : (CardCalendar.IsWeekend(day.DayOfWeek) ? Theme.Accent2 : Theme.Foreground), today ? FontWeights.Bold : FontWeights.Normal, Theme.Font);
		t.HorizontalAlignment = HorizontalAlignment.Center;
		t.VerticalAlignment = VerticalAlignment.Center;
		t.Opacity = !inMonth ? 0.25 : (day < _today ? 0.6 : 1.0);
		Grid cell = new Grid();
		if (today)
		{
			cell.Children.Add(new System.Windows.Shapes.Ellipse { Width = 28.0, Height = 28.0, Fill = Theme.AccentGradient });
		}
		cell.Children.Add(t);
		return cell;
	}

	public override void Tick(long tick)
	{
		if (tick % 30 == 0 && DateTime.Today != _today)
		{
			bool current = _shown.Year == _today.Year && _shown.Month == _today.Month;
			_today = DateTime.Today;
			if (current)
			{
				_shown = new DateTime(_today.Year, _today.Month, 1);
			}
			Render();
		}
	}
}

internal sealed class QuoteCard : CardView
{
	private TextBlock _text = new TextBlock();

	private TextBlock _author = new TextBlock();

	private CardMeta? _meta;

	private int _offset;

	private DateTime _day;

	public QuoteCard(CardContext context, CardSettings settings)
		: base(context, settings)
	{
	}

	// Цитату говорит Мета: реплика слева, она сама справа. Клик — следующая.
	public override FrameworkElement Build(double width, double height)
	{
		Grid root = new Grid
		{
			Cursor = Cursors.Hand,
			Background = Brushes.Transparent,
			ToolTip = Loc.T("Следующая цитата")
		};
		root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96.0) });
		SolidColorBrush fill = new SolidColorBrush(Theme.Tint(Theme.AccentColor, 0.24));
		fill.Freeze();
		System.Windows.Shapes.Path tail = new System.Windows.Shapes.Path
		{
			Data = Geometry.Parse("M0,0 Q8,9 20,10 Q8,18 0,17 Z"),
			Fill = fill,
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, -17.0, 0.0)
		};
		_text = CardUi.Text("", 15.0, Theme.Foreground, FontWeights.SemiBold, new FontFamily("Segoe UI Variable Display, Segoe UI"));
		_text.TextWrapping = TextWrapping.Wrap;
		_text.TextTrimming = TextTrimming.WordEllipsis;
		_text.VerticalAlignment = VerticalAlignment.Center;
		_author = CardUi.Text("", 12.0, Theme.Accent, FontWeights.SemiBold, Theme.Font);
		_author.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
		DockPanel words = new DockPanel { Margin = new Thickness(18.0, 10.0, 16.0, 12.0) };
		DockPanel.SetDock(_author, System.Windows.Controls.Dock.Bottom);
		words.Children.Add(_author);
		words.Children.Add(_text);
		Grid bubble = new Grid
		{
			Margin = new Thickness(14.0, 14.0, 6.0, 14.0),
			Children =
			{
				tail,
				new Border { CornerRadius = new CornerRadius(20.0), Background = fill },
				words
			}
		};
		root.Children.Add(bubble);
		_meta = new CardMeta(Context, Math.Clamp((height - 18.0) / 230.0, 0.3, 0.8), MascotClip.Idle);
		Grid.SetColumn(_meta, 1);
		root.Children.Add(_meta);
		root.MouseLeftButtonUp += delegate
		{
			_offset++;
			Render();
			_meta?.Play(_offset % 3 == 0 ? MascotClip.Think : MascotClip.Happy, 2.2);
		};
		Render();
		return root;
	}

	private void Render()
	{
		_day = DateTime.Today;
		int index = (CardQuotes.IndexFor(_day) + _offset) % CardQuotes.All.Count;
		CardQuote q = CardQuotes.All[index];
		string text = q.Text(Loc.IsEnglish);
		_text.Text = text;
		_text.FontSize = text.Length > 70 ? 13.5 : (text.Length > 40 ? 15.5 : 18.0);
		_author.Text = q.Author(Loc.IsEnglish);
	}

	protected override void OnActiveChanged(bool active)
	{
		if (active)
		{
			_meta?.Play(MascotClip.Wave, 2.0);
		}
		else
		{
			_meta?.Stop();
		}
	}

	public override void Tick(long tick)
	{
		if (tick % 60 == 0 && DateTime.Today != _day)
		{
			_offset = 0;
			Render();
		}
	}
}
