using System;
using System.Collections.Generic;

namespace Metamorph.Core.Reminders;

public sealed class TaskItem
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string Title { get; set; } = "";

	public bool Done { get; set; }

	public bool Starred { get; set; }

	public DateTime CreatedAt { get; set; } = DateTime.Now;

	public DateTime? DoneAt { get; set; }

	public DateTime? Due { get; set; }

	public string? ReminderId { get; set; }
}

public sealed class NoteItem
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string Text { get; set; } = "";

	public string Color { get; set; } = "#F9E2AF";

	public bool Pinned { get; set; }

	public DateTime CreatedAt { get; set; } = DateTime.Now;

	public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public sealed class ProductivityData
{
	public List<TaskItem> Tasks { get; set; } = new List<TaskItem>();

	public List<NoteItem> Notes { get; set; } = new List<NoteItem>();

	public int FocusMinutes { get; set; } = 25;

	public int BreakMinutes { get; set; } = 5;

	public bool FocusMusic { get; set; } = true;

	public bool FocusPauseMusicOnBreak { get; set; } = true;

	public DateTime FocusDay { get; set; } = DateTime.Today;

	public int FocusSessionsToday { get; set; }

	public double FocusTotalMinutes { get; set; }
}

public static class FocusPlan
{
	public static TimeSpan BreakAfter(int completedFocusSessions, int breakMinutes)
	{
		int minutes = Math.Max(1, breakMinutes);
		return TimeSpan.FromMinutes(completedFocusSessions > 0 && completedFocusSessions % 4 == 0 ? minutes * 3 : minutes);
	}

	public static string Clock(TimeSpan left)
	{
		if (left < TimeSpan.Zero)
		{
			left = TimeSpan.Zero;
		}
		return left.TotalHours >= 1.0 ? ((int)left.TotalHours + ":" + left.Minutes.ToString("00") + ":" + left.Seconds.ToString("00")) : (left.Minutes + ":" + left.Seconds.ToString("00"));
	}
}
