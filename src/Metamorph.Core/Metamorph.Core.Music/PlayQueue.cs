using System;
using System.Collections.Generic;
using System.Linq;

namespace Metamorph.Core.Music;

public enum RepeatMode
{
	Off,
	All,
	One
}

// _items — треки в порядке добавления, _order — порядок проигрывания (индексы в _items), _pos — позиция в _order.
public sealed class PlayQueue
{
	private readonly List<MusicTrack> _items = new List<MusicTrack>();
	private List<int> _order = new List<int>();
	private int _pos = -1;
	private readonly Random _rng;

	public PlayQueue(Random? rng = null)
	{
		_rng = rng ?? new Random();
	}

	public event Action? Changed;

	public IReadOnlyList<MusicTrack> Items => _items;
	public bool Shuffle { get; private set; }
	public RepeatMode Repeat { get; set; }
	public int Count => _items.Count;
	public int CurrentIndex => (_pos >= 0 && _pos < _order.Count) ? _order[_pos] : -1;
	public MusicTrack? Current => CurrentIndex >= 0 ? _items[CurrentIndex] : null;
	public int Remaining => _pos < 0 ? _order.Count : (_order.Count - _pos - 1);

	// Позиция текущего трека в порядке проигрывания (-1 — очередь пуста).
	public int CurrentPosition => _pos;

	// Позиция трека с индексом itemIndex (в Items) в порядке проигрывания; -1 — нет такого.
	public int PositionOf(int itemIndex) => _order.IndexOf(itemIndex);

	// Индекс в Items для позиции в порядке проигрывания; -1 — позиция вне очереди.
	public int ItemAt(int position) => position >= 0 && position < _order.Count ? _order[position] : -1;

	// Перетаскивание в очереди: трек с позиции from (в порядке проигрывания) встаёт на позицию to.
	// Текущий трек остаётся текущим — меняется только его позиция. false — позиции вне очереди или совпадают.
	public bool Move(int from, int to)
	{
		if (from < 0 || from >= _order.Count || to < 0 || to >= _order.Count || from == to)
		{
			return false;
		}
		int item = _order[from];
		_order.RemoveAt(from);
		_order.Insert(to, item);
		if (_pos == from)
		{
			_pos = to;
		}
		else if (from < _pos && to >= _pos)
		{
			_pos--;
		}
		else if (from > _pos && to <= _pos)
		{
			_pos++;
		}
		Changed?.Invoke();
		return true;
	}

	// «Убрать из очереди»: трек на позиции position удаляется и из порядка, и из Items (индексы в Items сдвигаются).
	// true — убран текущий трек: текущим становится следующий (или предыдущий, если убран последний), плеер должен его загрузить.
	public bool RemoveAt(int position)
	{
		if (position < 0 || position >= _order.Count)
		{
			return false;
		}
		int item = _order[position];
		bool wasCurrent = position == _pos;
		_order.RemoveAt(position);
		_items.RemoveAt(item);
		for (int i = 0; i < _order.Count; i++)
		{
			if (_order[i] > item)
			{
				_order[i]--;
			}
		}
		if (_order.Count == 0)
		{
			_pos = -1;
		}
		else if (position < _pos)
		{
			_pos--;
		}
		else if (wasCurrent && _pos >= _order.Count)
		{
			_pos = _order.Count - 1;
		}
		Changed?.Invoke();
		return wasCurrent;
	}

	// Треки в порядке проигрывания — для «Сохранить очередь как плейлист».
	public IReadOnlyList<MusicTrack> InPlayOrder() => _order.Select(i => _items[i]).ToList();

	public void Set(IEnumerable<MusicTrack> tracks, int start = 0, bool shuffle = false)
	{
		_items.Clear();
		_items.AddRange(tracks);
		Shuffle = shuffle;
		if (_items.Count == 0)
		{
			_order = new List<int>();
			_pos = -1;
			Changed?.Invoke();
			return;
		}
		start = Math.Clamp(start, 0, _items.Count - 1);
		_order = Enumerable.Range(0, _items.Count).ToList();
		if (shuffle)
		{
			ShuffleWithFirst(start);
			_pos = 0;
		}
		else
		{
			_pos = start;
		}
		Changed?.Invoke();
	}

	public void Clear()
	{
		_items.Clear();
		_order = new List<int>();
		_pos = -1;
		Changed?.Invoke();
	}

	public void SetShuffle(bool on)
	{
		if (on == Shuffle)
		{
			return;
		}
		Shuffle = on;
		int current = CurrentIndex;
		if (_items.Count > 0)
		{
			_order = Enumerable.Range(0, _items.Count).ToList();
			if (on)
			{
				ShuffleWithFirst(current >= 0 ? current : 0);
				_pos = current >= 0 ? 0 : -1;
			}
			else
			{
				_pos = current;
			}
		}
		Changed?.Invoke();
	}

	public void Append(IEnumerable<MusicTrack> tracks)
	{
		foreach (MusicTrack track in tracks)
		{
			_items.Add(track);
			_order.Add(_items.Count - 1);
		}
		if (_pos < 0 && _order.Count > 0)
		{
			_pos = 0;
		}
		Changed?.Invoke();
	}

	public void PlayNext(MusicTrack track)
	{
		_items.Add(track);
		_order.Insert(Math.Max(_pos + 1, 0), _items.Count - 1);
		if (_pos < 0)
		{
			_pos = 0;
		}
		Changed?.Invoke();
	}

	// userSkip = true — пользователь нажал «следующий»: повтор одного трека его не держит.
	// null — очередь закончилась (текущий трек не меняется).
	public MusicTrack? Next(bool userSkip)
	{
		if (_order.Count == 0)
		{
			return null;
		}
		if (!userSkip && Repeat == RepeatMode.One && Current != null)
		{
			return Current;
		}
		if (_pos + 1 < _order.Count)
		{
			_pos++;
		}
		else
		{
			if (Repeat == RepeatMode.Off)
			{
				return null;
			}
			if (Shuffle && _items.Count > 1)
			{
				_order = Enumerable.Range(0, _items.Count).ToList();
				ShuffleWithFirst(_rng.Next(_items.Count));
			}
			_pos = 0;
		}
		Changed?.Invoke();
		return Current;
	}

	public MusicTrack? Previous()
	{
		if (_order.Count == 0)
		{
			return null;
		}
		if (_pos > 0)
		{
			_pos--;
		}
		else if (Repeat == RepeatMode.All)
		{
			_pos = _order.Count - 1;
		}
		else
		{
			_pos = 0;
		}
		Changed?.Invoke();
		return Current;
	}

	public MusicTrack? JumpTo(int itemIndex)
	{
		int p = _order.IndexOf(itemIndex);
		if (p < 0)
		{
			return null;
		}
		_pos = p;
		Changed?.Invoke();
		return Current;
	}

	// Текущий трек и следующие за ним — индексы в Items.
	public IReadOnlyList<int> UpcomingIndices(int max)
	{
		if (_pos < 0)
		{
			return Array.Empty<int>();
		}
		return _order.Skip(_pos).Take(max).ToList();
	}

	private void ShuffleWithFirst(int first)
	{
		_order.Remove(first);
		for (int i = _order.Count - 1; i > 0; i--)
		{
			int j = _rng.Next(i + 1);
			(_order[i], _order[j]) = (_order[j], _order[i]);
		}
		_order.Insert(0, first);
	}
}
