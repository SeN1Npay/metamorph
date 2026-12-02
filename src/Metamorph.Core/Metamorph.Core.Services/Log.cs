using System;
using System.IO;

namespace Metamorph.Core.Services;

public static class Log
{
	private static readonly object Sync = new object();

	private static string? _path;

	private static int _writes;

	/// <summary>Предел размера журнала: при превышении он переносится в *.old.log (и при запуске, и во время работы).</summary>
	public const long MaxBytes = 1000000;

	public static string? FilePath => _path;

	public static void Init(string path)
	{
		_path = path;
		try
		{
			FileInfo fileInfo = new FileInfo(path);
			if (fileInfo.Exists && fileInfo.Length > MaxBytes)
			{
				File.Move(path, OldPath(path), overwrite: true);
			}
		}
		catch
		{
		}
	}

	/// <summary>Переносит журнал в *.old.log, если он больше MaxBytes. Прежний *.old.log заменяется.</summary>
	public static bool RotateIfLarge(string path, long maxBytes = MaxBytes)
	{
		try
		{
			FileInfo fileInfo = new FileInfo(path);
			if (fileInfo.Exists && fileInfo.Length > maxBytes)
			{
				File.Move(path, OldPath(path), overwrite: true);
				return true;
			}
		}
		catch
		{
		}
		return false;
	}

	public static string OldPath(string path)
	{
		return Path.ChangeExtension(path, ".old.log");
	}

	public static void Info(string message)
	{
		Write("INFO", message);
	}

	public static void Warn(string message)
	{
		Write("WARN", message);
	}

	public static void Error(string message, Exception? ex = null)
	{
		Write("ERROR", (ex == null) ? message : $"{message}: {ex}");
	}

	private static void Write(string level, string message)
	{
		if (_path == null)
		{
			return;
		}
		try
		{
			lock (Sync)
			{
				File.AppendAllText(_path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{level}] {message}{Environment.NewLine}");
				if (++_writes % 200 == 0)
				{
					RotateIfLarge(_path);
				}
			}
		}
		catch
		{
		}
	}
}
