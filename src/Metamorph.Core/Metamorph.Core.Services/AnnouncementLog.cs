using System;
using System.Collections.Generic;

namespace Metamorph.Core.Services;

// Одна запись истории собственных уведомлений Metamorph (как у Острова/карточек) — не системные тосты Windows.
public sealed class AnnouncementEntry
{
	public DateTime When { get; set; }

	public string Glyph { get; set; } = "";

	public string Label { get; set; } = "";

	public string Value { get; set; } = "";
}

// Кольцевой буфер последних уведомлений Metamorph в памяти (без сохранения на диск — это просто журнал за сессию,
// а не Windows UserNotificationListener: системные тосты других программ здесь никак не перехватываются).
public static class AnnouncementLog
{
	// Храним не больше этого числа записей — старые просто вытесняются.
	private const int Capacity = 50;

	private static readonly object Lock = new object();

	private static readonly List<AnnouncementEntry> Items = new List<AnnouncementEntry>();

	public static event Action? Changed;

	public static void Add(string glyph, string label, string value)
	{
		lock (Lock)
		{
			Items.Insert(0, new AnnouncementEntry { When = DateTime.Now, Glyph = glyph, Label = label, Value = value });
			while (Items.Count > Capacity)
			{
				Items.RemoveAt(Items.Count - 1);
			}
		}
		Changed?.Invoke();
	}

	// Новые — первыми. Копия списка, чтобы вызывающий код мог спокойно перечислять без лока.
	public static IReadOnlyList<AnnouncementEntry> Snapshot()
	{
		lock (Lock)
		{
			return new List<AnnouncementEntry>(Items);
		}
	}
}
