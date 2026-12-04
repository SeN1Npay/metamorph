using System.Collections.Generic;

namespace Metamorph.Core.Cleaner;

// Категории мусора, которые MetaCleaner умеет находить и чистить.
// Downloads сознательно не включены — слишком личные файлы, риск удалить что-то нужное.
public enum CleanupCategory
{
	TempFiles,
	WindowsTemp,
	RecycleBin,
	BrowserCache,
	MetamorphLogs,
	ShaderCache,
	ErrorReports,
	AppCache,
	ThumbnailCache
}

// Один найденный "мусорный" объект (файл или папка) с его размером.
// IsDirectory — true, если Path указывает на целую папку (например, кэш браузера).
public sealed class CleanupItem
{
	public CleanupCategory Category { get; set; }

	public string Path { get; set; } = "";

	public bool IsDirectory { get; set; }

	public long SizeBytes { get; set; }

	public bool Selected { get; set; } = true;
}

// Источник записи автозагрузки. HKLM и системная папка Startup не поддерживаются —
// их изменение требует прав администратора, что противоречит духу Metamorph (без админки).
public enum StartupSource
{
	HkcuRun,
	StartupFolder
}

// Одна запись автозагрузки пользователя (кроме самого Metamorph — он управляется отдельным
// переключателем "Запускать с Windows" и не показывается в этом списке).
public sealed class StartupEntry
{
	public string Name { get; set; } = "";

	public string Command { get; set; } = "";

	public StartupSource Source { get; set; }

	public bool Enabled { get; set; } = true;

	// Заполняется StartupEntryTools.DisplayName — то, что показываем пользователю
	// (очищенное от кавычек/аргументов имя программы), не обязано совпадать с Name (ключ реестра/файла).
	public string? DisplayName { get; set; }
}

// Что уже было отключено через MetaCleaner — бэкап, чтобы можно было восстановить без
// необратимой потери исходной команды запуска.
public sealed class DisabledStartupBackup
{
	public string Name { get; set; } = "";

	public string Command { get; set; } = "";

	public StartupSource Source { get; set; }
}

public sealed class CleanerSettings
{
	public bool TempFiles { get; set; } = true;

	public bool WindowsTemp { get; set; } = true;

	public bool RecycleBin { get; set; } = true;

	public bool BrowserCache { get; set; } = true;

	public bool MetamorphLogs { get; set; } = true;

	public bool ShaderCache { get; set; } = true;

	public bool ErrorReports { get; set; } = true;

	public bool AppCache { get; set; } = true;

	// Эскизы Проводника пересоздаются сами, но после очистки папки с фото первое время открываются медленнее — по умолчанию выключено.
	public bool ThumbnailCache { get; set; }

	public long TotalFreedBytes { get; set; }

	public int CleanupCount { get; set; }

	public List<DisabledStartupBackup> DisabledStartup { get; set; } = new List<DisabledStartupBackup>();

	public string? LastCleanupUtc { get; set; }

	public long LastFreedBytes { get; set; }
}
