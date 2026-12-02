using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Metamorph.Core.Services;

namespace Metamorph.App.Infrastructure;

// «Глобальный шрифт темы»: позволяет применить один из встроенных в Windows шрифтов
// (в т.ч. более удобные для чтения многим людям, включая часть людей с дислексией)
// или собственный файл шрифта (.ttf/.otf/.ttc), который пользователь скачал сам —
// без установки в систему и без прав администратора.
//
// Приём «докрутить уже открытое/будущее окно» скопирован из MainWindowExtras.cs:
// там для MainWindow используется EventManager.RegisterClassHandler(..., FrameworkElement.LoadedEvent, ...).
// Здесь тот же приём применён к типу Window (базовому для всех окон приложения), чтобы
// шрифт подхватывали вообще все окна Metamorph, а не только главное.
//
// Самодостаточный класс: никто его пока не вызывает — подключение (пункт в настройках,
// вызов при старте) описано в tmp/feature_fonts.md.
internal static class FontManager
{
	// Встроенные в Windows шрифты с честной пометкой удобства чтения.
	// Ничего из списка не выдаётся за специализированный «дислексик-шрифт» типа OpenDyslexic —
	// это обычные системные шрифты с теми или иными наблюдаемыми свойствами начертания.
	public static readonly (string Name, string Hint)[] BuiltInChoices = new (string Name, string Hint)[]
	{
		("Segoe UI", "Обычный системный шрифт Windows, используется по умолчанию."),
		("Verdana", "Широкие буквы с увеличенным расстоянием между ними и хорошо различимые по форме символы — многим читателям, в том числе части людей с дислексией, легче удерживать строку и не путать похожие буквы."),
		("Comic Sans MS", "Неформальный шрифт с разнообразными, не «зеркальными» очертаниями похожих букв. У части людей с дислексией это снижает число ошибок чтения, но это обычный системный шрифт, а не специализированное решение вроде OpenDyslexic."),
		("Calibri", "Современный читаемый шрифт с мягкими округлыми формами букв, используется по умолчанию в Microsoft Office."),
		("Consolas", "Моноширинный шрифт — все символы одной ширины, что облегчает построчное чтение и отслеживание позиции в строке.")
	};

	// Имя собственного файла настроек шрифта: по аналогии с MusicSettings.cs
	// (%AppData%\Metamorph\music.json — отдельно от settings.json), но свой файл,
	// чтобы не трогать существующий Metamorph.Core.Services.AppSettingsStore/settings.json.
	private const string SettingsFileName = "font-theme.json";

	private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	private static bool _installed;

	private static FontFamily? _current;

	// Текущий применённый шрифт (null, если ApplyToApplication ещё не вызывался в этом процессе).
	public static FontFamily? Current => _current;

	// Загружает файл шрифта (.ttf/.otf/.ttc) прямо из файловой системы, без установки в систему.
	// WPF умеет адресовать шрифт по составному URI вида "<папка со слэшем>" + "./#<ИмяСемейства>".
	// Чтобы не угадывать имя семейства внутри файла, оно сначала считывается через
	// System.Windows.Media.Fonts.GetFontFamilies(Uri) по самому файлу.
	public static bool TryLoadCustomFont(string ttfFilePath, out FontFamily? family, out string? error)
	{
		family = null;
		error = null;
		try
		{
			if (string.IsNullOrWhiteSpace(ttfFilePath))
			{
				error = "Не указан путь к файлу шрифта.";
				return false;
			}
			if (!File.Exists(ttfFilePath))
			{
				error = "Файл шрифта не найден: " + ttfFilePath;
				return false;
			}
			string fullPath = Path.GetFullPath(ttfFilePath);
			string? folder = Path.GetDirectoryName(fullPath);
			if (string.IsNullOrEmpty(folder))
			{
				error = "Не удалось определить папку файла шрифта.";
				return false;
			}
			Uri fileUri = new Uri(fullPath, UriKind.Absolute);
			ICollection<FontFamily> discovered = Fonts.GetFontFamilies(fileUri);
			if (discovered.Count == 0)
			{
				error = "В файле не найдено ни одного шрифта.";
				return false;
			}
			FontFamily first = discovered.First();
			string? familyName = ExtractFamilyName(first.Source);
			if (string.IsNullOrWhiteSpace(familyName))
			{
				error = "Не удалось определить имя шрифта внутри файла.";
				return false;
			}
			Uri folderUri = new Uri(EnsureTrailingSeparator(folder), UriKind.Absolute);
			family = new FontFamily(folderUri, "./#" + familyName);
			return true;
		}
		catch (Exception ex)
		{
			family = null;
			error = "Не удалось загрузить файл шрифта: " + ex.Message;
			return false;
		}
	}

	// Применяет шрифт ко всем открытым окнам приложения и один раз регистрирует класс-хендлер,
	// чтобы его подхватывали и все окна, которые откроются позже. Повторные вызовы только
	// меняют текущий запомненный шрифт — повторная регистрация хендлера не происходит.
	public static void ApplyToApplication(FontFamily family)
	{
		if (family == null)
		{
			throw new ArgumentNullException(nameof(family));
		}
		_current = family;
		EnsureInstalled();
		ApplyToOpenWindows(family);
	}

	// Возвращает системный шрифт по умолчанию (как у обычных окон Windows).
	public static void ResetToDefault()
	{
		ApplyToApplication(SystemFonts.MessageFontFamily);
	}

	// Сохраняет выбранный шрифт в собственный JSON-файл в папке данных приложения
	// (%AppData%\Metamorph\font-theme.json — путь берётся из App.Current.Services.Paths.Root,
	// как это делает MusicSettingsStore для music.json).
	public static void SaveSelection(FontFamily family)
	{
		if (family == null)
		{
			return;
		}
		try
		{
			FontSelection selection;
			if (family.BaseUri != null)
			{
				string? familyName = ExtractFamilyName(family.Source);
				selection = new FontSelection
				{
					CustomFolder = family.BaseUri.LocalPath,
					CustomFamilyName = familyName
				};
			}
			else
			{
				selection = new FontSelection
				{
					BuiltInName = family.Source
				};
			}
			File.WriteAllText(SettingsFilePath, JsonSerializer.Serialize(selection, JsonOptions));
		}
		catch (Exception ex)
		{
			Log.Warn("Шрифт темы: не удалось сохранить выбор — " + ex.Message);
		}
	}

	// Восстанавливает ранее сохранённый шрифт (built-in или кастомный файл). Возвращает null,
	// если ничего не сохранено, файл повреждён или кастомный шрифт больше не находится по пути.
	public static FontFamily? LoadSelection()
	{
		try
		{
			if (!File.Exists(SettingsFilePath))
			{
				return null;
			}
			FontSelection? selection = JsonSerializer.Deserialize<FontSelection>(File.ReadAllText(SettingsFilePath), JsonOptions);
			if (selection == null)
			{
				return null;
			}
			if (!string.IsNullOrWhiteSpace(selection.CustomFolder) && !string.IsNullOrWhiteSpace(selection.CustomFamilyName))
			{
				Uri folderUri = new Uri(EnsureTrailingSeparator(selection.CustomFolder), UriKind.Absolute);
				return new FontFamily(folderUri, "./#" + selection.CustomFamilyName);
			}
			if (!string.IsNullOrWhiteSpace(selection.BuiltInName))
			{
				return new FontFamily(selection.BuiltInName);
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Шрифт темы: " + SettingsFileName + " не прочитан — " + ex.Message);
		}
		return null;
	}

	// Удобный однострочный вызов для старта приложения: применяет сохранённый шрифт,
	// а если ничего не сохранено — системный шрифт по умолчанию (т.е. ничего не меняет внешне).
	public static void ApplySavedOrDefault()
	{
		FontFamily family = LoadSelection() ?? SystemFonts.MessageFontFamily;
		ApplyToApplication(family);
	}

	private static string SettingsFilePath => Path.Combine(App.Current.Services.Paths.Root, SettingsFileName);

	private static void EnsureInstalled()
	{
		if (_installed)
		{
			return;
		}
		_installed = true;
		EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnWindowLoaded));
	}

	private static void OnWindowLoaded(object sender, RoutedEventArgs e)
	{
		if (_current != null && sender is Window window && ReferenceEquals(e.OriginalSource, window))
		{
			window.FontFamily = _current;
		}
	}

	private static void ApplyToOpenWindows(FontFamily family)
	{
		if (Application.Current == null)
		{
			return;
		}
		foreach (Window window in Application.Current.Windows)
		{
			window.FontFamily = family;
		}
	}

	private static string? ExtractFamilyName(string source)
	{
		if (string.IsNullOrEmpty(source))
		{
			return null;
		}
		int hashIndex = source.LastIndexOf('#');
		return hashIndex >= 0 ? source.Substring(hashIndex + 1) : source;
	}

	private static string EnsureTrailingSeparator(string folder)
	{
		return folder.EndsWith(Path.DirectorySeparatorChar) || folder.EndsWith(Path.AltDirectorySeparatorChar)
			? folder
			: folder + Path.DirectorySeparatorChar;
	}

	// Хранится как собственный JSON-файл (font-theme.json), а не внутри settings.json,
	// чтобы не трогать Metamorph.Core.Services.AppSettingsStore / AppSettings.
	private sealed class FontSelection
	{
		public string? BuiltInName { get; set; }

		public string? CustomFolder { get; set; }

		public string? CustomFamilyName { get; set; }
	}
}
