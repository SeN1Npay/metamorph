using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Music;

// Строка списка: трек или коллекция (альбом / исполнитель / плейлист).
internal sealed class RowVm : INotifyPropertyChanged
{
	private readonly string? _coverUrl;

	private readonly bool _explicit;

	private ImageSource? _cover;

	private bool _coverLoaded;

	private bool _isCurrent;

	private bool _liked;

	public RowVm(object payload, string title, string subtitle, string? coverUrl, string right, bool isExplicit, string number, string glyph)
	{
		Payload = payload;
		Title = title;
		Subtitle = subtitle;
		_coverUrl = coverUrl;
		Right = right;
		_explicit = isExplicit;
		Number = number;
		Glyph = glyph;
	}

	public object Payload { get; }

	public MusicTrack? Track => Payload as MusicTrack;

	public string Title { get; }

	public string Subtitle { get; }

	public string Right { get; }

	public string Number { get; }

	public string Glyph { get; }

	// Индекс в PlayQueue.Items для строк очереди и волны; -1 — обычная строка.
	public int QueueIndex { get; set; } = -1;

	public ImageSource? Cover
	{
		get
		{
			if (!_coverLoaded)
			{
				_coverLoaded = true;
				_cover = CoverCache.Get(_coverUrl, 84);
			}
			return _cover;
		}
	}

	public Visibility ExplicitVisibility => _explicit ? Visibility.Visible : Visibility.Collapsed;

	public Visibility LikedVisibility => _liked ? Visibility.Visible : Visibility.Collapsed;

	public Brush TitleBrush => _isCurrent ? MusicTheme.Accent : MusicTheme.Fg;

	public bool IsCurrent
	{
		get => _isCurrent;
		set
		{
			if (_isCurrent != value)
			{
				_isCurrent = value;
				Raise(nameof(TitleBrush));
				Raise(nameof(IsCurrent));
			}
		}
	}

	public bool Liked
	{
		get => _liked;
		set
		{
			if (_liked != value)
			{
				_liked = value;
				Raise(nameof(LikedVisibility));
			}
		}
	}

	public event PropertyChangedEventHandler? PropertyChanged;

	private void Raise(string name)
	{
		PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
	}

	public static RowVm FromTrack(MusicTrack t, int number, bool liked)
	{
		string sub = t.ArtistText;
		if (t.AlbumTitle.Length > 0)
		{
			sub = sub.Length > 0 ? sub + " · " + t.AlbumTitle : t.AlbumTitle;
		}
		if (!t.Available)
		{
			sub = Loc.T("недоступен") + " · " + sub;
		}
		return new RowVm(t, t.FullTitle, sub, t.Cover(100), MusicFormat.Time(t.Duration), t.Explicit, number > 0 && MusicTheme.ShowNumbers ? number.ToString() : "", "♪")
		{
			Liked = liked
		};
	}

	public static RowVm FromCollection(MusicCollection c, string prefix)
	{
		string sub = prefix;
		if (c.Subtitle.Length > 0)
		{
			sub = sub.Length > 0 ? sub + " · " + c.Subtitle : c.Subtitle;
		}
		if (c.TrackCount > 0)
		{
			sub = (sub.Length > 0 ? sub + " · " : "") + MusicFormat.Tracks(c.TrackCount);
		}
		string glyph = c.Kind switch
		{
			CollectionKind.Album => "💿",
			// Исполнитель без фото — инициалы, а не микрофон.
			CollectionKind.Artist => ArtistNames.Initials(c.Title),
			_ => "📃"
		};
		return new RowVm(c, c.Title, sub, c.Cover(100), "›", false, "", glyph);
	}
}

// Обложки грузятся асинхронно (BitmapImage с http-адресом) и декодируются сразу в нужный размер.
internal static class CoverCache
{
	private static readonly Dictionary<string, BitmapImage> Cache = new Dictionary<string, BitmapImage>();

	public static ImageSource? Get(string? url, int pixels)
	{
		if (string.IsNullOrWhiteSpace(url))
		{
			return null;
		}
		string key = pixels + "|" + url;
		if (Cache.TryGetValue(key, out BitmapImage? cached))
		{
			return cached;
		}
		try
		{
			BitmapImage image = new BitmapImage();
			image.BeginInit();
			image.UriSource = new Uri(url);
			image.DecodePixelWidth = pixels;
			image.CacheOption = BitmapCacheOption.OnLoad;
			image.EndInit();
			if (Cache.Count > 800)
			{
				Cache.Clear();
			}
			Cache[key] = image;
			return image;
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка: обложка — " + ex.Message);
			return null;
		}
	}
}

internal static class MusicFormat
{
	public static string Time(TimeSpan t)
	{
		if (t < TimeSpan.Zero)
		{
			t = TimeSpan.Zero;
		}
		return t.TotalHours >= 1.0 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
	}

	public static string Tracks(int n) => n + " " + (Loc.IsEnglish ? (n == 1 ? "track" : "tracks") : Plural(n, "трек", "трека", "треков"));

	public static string Plural(int n, string one, string few, string many)
	{
		int mod100 = Math.Abs(n) % 100;
		int mod10 = mod100 % 10;
		if (mod100 >= 11 && mod100 <= 19)
		{
			return many;
		}
		if (mod10 == 1)
		{
			return one;
		}
		return mod10 >= 2 && mod10 <= 4 ? few : many;
	}

	public static string Total(IEnumerable<MusicTrack> tracks)
	{
		TimeSpan sum = TimeSpan.FromTicks(tracks.Sum(t => t.Duration.Ticks));
		if (Loc.IsEnglish)
		{
			return sum.TotalHours >= 1.0 ? $"{(int)sum.TotalHours} hr {sum.Minutes} min" : $"{(int)Math.Ceiling(sum.TotalMinutes)} min";
		}
		return sum.TotalHours >= 1.0 ? $"{(int)sum.TotalHours} ч {sum.Minutes} мин" : $"{(int)Math.Ceiling(sum.TotalMinutes)} мин";
	}
}
