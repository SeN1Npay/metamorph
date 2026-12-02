using System;
using System.IO;
using System.Threading;
using Metamorph.Core.Services;
using Xunit;

namespace Metamorph.Tests;

/// <summary>Настоящий запуск скриптов обновления в папках с кириллицей и пробелами (Windows, PowerShell).</summary>
public class UpdateScriptIntegrationTests : IDisposable
{
	private readonly string _root = Path.Combine(Path.GetTempPath(), "Метаморф тест Сергей " + Guid.NewGuid().ToString("N").Substring(0, 6));

	public UpdateScriptIntegrationTests()
	{
		Directory.CreateDirectory(_root);
	}

	public void Dispose()
	{
		try { Directory.Delete(_root, recursive: true); } catch { }
	}

	private static bool WaitFor(string path, int seconds = 30)
	{
		for (int i = 0; i < seconds * 4; i++)
		{
			if (File.Exists(path)) return true;
			Thread.Sleep(250);
		}
		return false;
	}

	[Fact]
	public void ScheduleReplace_CopiesFiles_IntoCyrillicFolder()
	{
		string src = Path.Combine(_root, "новая версия");
		string dst = Path.Combine(_root, "Программа");
		Directory.CreateDirectory(Path.Combine(src, "вложенная"));
		Directory.CreateDirectory(dst);
		File.WriteAllText(Path.Combine(src, "файл.txt"), "привет");
		File.WriteAllText(Path.Combine(src, "вложенная", "ещё.txt"), "ок");
		UpdateService.ScheduleReplace(src, dst, 999999);
		Assert.True(WaitFor(Path.Combine(dst, "вложенная", "ещё.txt")), "robocopy не скопировал файлы");
		Assert.Equal("привет", File.ReadAllText(Path.Combine(dst, "файл.txt")));
	}

	[Fact]
	public void ScheduleInstaller_RunsInstaller_FromCyrillicFolder()
	{
		string dir = Path.Combine(_root, "обновления");
		Directory.CreateDirectory(dir);
		string fake = Path.Combine(dir, "Metamorph-Setup-тест.cmd");
		File.WriteAllText(fake, "@echo %* > \"%~dp0installed.txt\"\r\n");
		UpdateService.ScheduleInstaller(fake, Path.Combine(_root, "Программа"), 999999);
		string marker = Path.Combine(dir, "installed.txt");
		Assert.True(WaitFor(marker), "установщик не запустился");
		Assert.Contains("/SILENT", File.ReadAllText(marker));
	}
}