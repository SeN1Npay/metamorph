using System;
using System.IO;

namespace Metamorph.Core.Services;

/// <summary>
/// Безопасная работа с файлами данных: повреждённый файл не затирается молча, а откладывается рядом
/// как «имя.bad-ДАТА», запись идёт через временный файл, чтобы при сбое не остался полузаписанный файл.
/// </summary>
public static class SafeFile
{
	/// <summary>Копирует повреждённый файл в «path.bad-yyyyMMdd-HHmmss». Возвращает путь копии или null.</summary>
	public static string? Preserve(string path)
	{
		try
		{
			if (string.IsNullOrEmpty(path) || !File.Exists(path))
			{
				return null;
			}
			string bad = path + ".bad-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
			for (int i = 2; File.Exists(bad); i++)
			{
				bad = path + ".bad-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + i;
			}
			File.Copy(path, bad);
			Log.Warn("Повреждённый файл сохранён как " + Path.GetFileName(bad));
			return bad;
		}
		catch (Exception ex)
		{
			Log.Warn("Не удалось сохранить копию повреждённого файла " + Path.GetFileName(path) + ": " + ex.Message);
			return null;
		}
	}

	/// <summary>Записывает текст через временный файл и атомарную замену.</summary>
	public static void WriteAtomic(string path, string text)
	{
		string? dir = Path.GetDirectoryName(path);
		if (!string.IsNullOrEmpty(dir))
		{
			Directory.CreateDirectory(dir);
		}
		string tmp = path + ".tmp";
		File.WriteAllText(tmp, text);
		File.Move(tmp, path, overwrite: true);
	}
}