using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Metamorph.App.Games;
using Metamorph.App.Music;
using Metamorph.App.Reminders;
using Metamorph.Core.Localization;
using Metamorph.Core.Models;
using Metamorph.Core.Services;
using Metamorph.Core.Wallpaper;

namespace Metamorph.App.Infrastructure;

internal sealed class TrayIcon : IDisposable
{
	private readonly App _app;

	private readonly NotifyIcon _icon;

	private ToolStripMenuItem _themesMenu = new ToolStripMenuItem("Темы");

	private bool _hintShown;

	private ToolStripMenuItem? _wallpaperMenu;

	private ToolStripMenuItem? _mascotItem;

	private ToolStripMenuItem? _musicPlayItem;

	public TrayIcon(App app)
	{
		_app = app;
		_icon = new NotifyIcon
		{
			Text = "Metamorph",
			Icon = LoadIcon(),
			Visible = true,
			ContextMenuStrip = BuildMenu()
		};
		_icon.DoubleClick += delegate
		{
			_app.ShowMainWindow();
		};
		ReminderService.Start();
		MainWindowExtras.Install();
		Metamorph.App.Plus.PlusService.Start();
	}

	public void ShowHint(string title, string text)
	{
		_icon.BalloonTipTitle = title;
		_icon.BalloonTipText = text;
		_icon.ShowBalloonTip(3000);
	}

	public void ShowHintOnce(string title, string text)
	{
		if (!_hintShown)
		{
			_hintShown = true;
			ShowHint(title, text);
		}
	}

	public void Rebuild()
	{
		ContextMenuStrip? contextMenuStrip = _icon.ContextMenuStrip;
		_icon.ContextMenuStrip = BuildMenu();
		contextMenuStrip?.Dispose();
	}

	// Меню трея сгруппировано: вверху главное, дальше подменю «Вид», «Музыка», «Инструменты»,
	// внизу — откат и выход. Раньше это был один столбец примерно из 25 пунктов.
	private static readonly (string Text, string Action)[] MenuHotkeys =
	{
		("Открыть Metamorph", "showMain"), ("Лаунчер", "launcher"), ("Спросить Мету", "assistant"),
		("Показать/скрыть панель", "toggleBar"), ("Показать/скрыть док", "toggleDock"), ("Показать остров", "showIsland"),
		("Редактировать рабочий стол", "editDesktop"), ("Музыка: пауза", "musicPlayPause"), ("Мини-плеер", "musicMini"),
		("Музыка на весь экран", "nowPlaying"), ("Быстрое напоминание", "quickReminder"), ("Голосовая заметка", "voiceNote"),
		("Фокус (помодоро)", "focus"), ("История буфера", "clipboardHistory"), ("Игры с Метой", "games")
	};

	/// <summary>Подписывает пункты меню их горячими клавишами (справа, как в обычных программах).</summary>
	private void LabelHotkeys(ToolStripItemCollection items)
	{
		Dictionary<string, string> keys = _app.Services.Settings.Current.Hotkeys ?? HotkeyActions.Defaults();
		foreach (ToolStripItem item in items)
		{
			if (item is not ToolStripMenuItem mi)
			{
				continue;
			}
			// Эмодзи-префиксы («🎵 », «⚡ ») в меню трея убираем: в разных шрифтах они разного размера и сбивают выравнивание.
			if (mi.Text != null)
			{
				mi.Text = System.Text.RegularExpressions.Regex.Replace(mi.Text, @"^[^\p{L}\p{N}]+\s+", "");
			}			foreach ((string text, string action) in MenuHotkeys)
			{
				if (mi.Text != null && mi.Text.Contains(Loc.T(text), StringComparison.OrdinalIgnoreCase) && keys.TryGetValue(action, out string g) && !string.IsNullOrWhiteSpace(g))
				{
					mi.ShortcutKeyDisplayString = g;
					mi.ShowShortcutKeys = true;
					break;
				}
			}
			if (mi.DropDownItems.Count > 0)
			{
				LabelHotkeys(mi.DropDownItems);
			}
		}
	}
	private ContextMenuStrip BuildMenu()
	{
		Loc.AddEnglish(
			("Вид", "View"),
			("Инструменты", "Tools"),
			("Открыть плеер", "Open player"),
			("Музыка на весь экран", "Music full screen"),
			("Вернуть исходный вид Windows…", "Restore original Windows look…"),
			("Горячие клавиши…", "Hotkeys…"));
		ContextMenuStrip contextMenuStrip = new ContextMenuStrip();
		_themesMenu = new ToolStripMenuItem(Loc.T("Темы"));
		contextMenuStrip.Items.Add(Loc.T("Открыть Metamorph"), null, delegate
		{
			_app.ShowMainWindow();
		});
		contextMenuStrip.Items.Add(Loc.T("Лаунчер"), null, delegate
		{
			_app.ShowLauncher();
		});
		contextMenuStrip.Items.Add(Loc.T("Спросить Мету…"), null, delegate
		{
			_app.ShowAssistant();
		});
		contextMenuStrip.Items.Add(new ToolStripSeparator());
		contextMenuStrip.Items.Add(_themesMenu);
		_wallpaperMenu = new ToolStripMenuItem(Loc.T("Обои"));
		contextMenuStrip.Items.Add(_wallpaperMenu);

		ToolStripMenuItem view = new ToolStripMenuItem(Loc.T("Вид"));
		view.DropDownItems.Add(Loc.T("Показать/скрыть панель"), null, delegate
		{
			_app.Session.ToggleBar();
		});
		view.DropDownItems.Add(Loc.T("Показать/скрыть док"), null, delegate
		{
			_app.Session.ToggleDock();
		});
		view.DropDownItems.Add(Loc.T("Показать остров"), null, delegate
		{
			_app.Session.SummonIsland();
		});
		_mascotItem = new ToolStripMenuItem(Loc.T("Мета-тян"), null, delegate
		{
			_app.ToggleMascot();
		});
		view.DropDownItems.Add(_mascotItem);
		view.DropDownItems.Add("🧩 " + Loc.T("Редактировать рабочий стол"), null, delegate
		{
			_app.ToggleDesktopEdit();
		});
		contextMenuStrip.Items.Add(view);

		ToolStripMenuItem music = new ToolStripMenuItem("🎵 " + Loc.T("Музыка"));
		music.DropDownItems.Add(Loc.T("Открыть плеер"), null, delegate
		{
			MusicHub.Show();
		});
		_musicPlayItem = new ToolStripMenuItem("⏯ " + Loc.T("Музыка: пауза / продолжить"), null, delegate
		{
			MusicHub.TogglePlay();
		});
		music.DropDownItems.Add(_musicPlayItem);
		music.DropDownItems.Add("⧉ " + Loc.T("Мини-плеер"), null, delegate
		{
			MusicHub.ToggleMini();
		});
		music.DropDownItems.Add("⛶ " + Loc.T("Музыка на весь экран"), null, delegate
		{
			NowPlayingWindow.Toggle(idle: false);
		});
		contextMenuStrip.Items.Add(music);

		ToolStripMenuItem tools = new ToolStripMenuItem("⚡ " + Loc.T("Инструменты"));
		tools.DropDownItems.Add("⏰ " + Loc.T("Напоминания…"), null, delegate
		{
			ReminderWindow.ShowSingle();
		});
		tools.DropDownItems.Add("⚡ " + Loc.T("Быстрое напоминание"), null, delegate
		{
			QuickReminderWindow.ShowSingle();
		});
		tools.DropDownItems.Add("🎙 " + Loc.T("Голосовая заметка"), null, delegate
		{
			Metamorph.App.Plus.VoiceNote.Start();
		});
		tools.DropDownItems.Add("🍅 " + Loc.T("Фокус (помодоро)"), null, delegate
		{
			Metamorph.App.Plus.FocusService.Toggle();
		});
		tools.DropDownItems.Add("📋 " + Loc.T("История буфера"), null, delegate
		{
			Metamorph.App.Plus.ClipboardWindow.ShowSingle();
		});
		tools.DropDownItems.Add("🎮 " + Loc.T("Игры с Метой"), null, delegate
		{
			GameHub.Show(_app);
		});
		tools.DropDownItems.Add("⌨ " + Loc.T("Горячие клавиши…"), null, delegate
		{
			Metamorph.App.Plus.HotkeysSheet.ShowWindow(_app);
		});
		contextMenuStrip.Items.Add(tools);

		contextMenuStrip.Items.Add(new ToolStripSeparator());
		contextMenuStrip.Items.Add(Loc.T("Вернуть предыдущую тему"), null, delegate
		{
			_ = _app.ApplyPreviousThemeAsync();
		});		contextMenuStrip.Items.Add(Loc.T("Вернуть исходный вид Windows…"), null, async delegate
		{
			// Как и кнопка в главном окне — сначала спрашиваем.
			if (MetaDialog.Show(Loc.T("Вернуть цвета, обои и панель задач к состоянию до первого применения темы Metamorph?"), Loc.T("Вернуть исходный вид"), System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question, System.Windows.MessageBoxResult.No) == System.Windows.MessageBoxResult.Yes)
			{
				try
				{
					await _app.RestoreOriginalAsync();
				}
				catch (Exception ex)
				{
					// async-обработчик меню: необработанное исключение здесь роняет весь Metamorph.
					Log.Error("Трей: возврат исходного вида", ex);
					MetaDialog.Show(Loc.T("Не удалось вернуть исходный вид: ") + ex.Message, "Metamorph", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
				}
			}
		});
		foreach (ExtensionAction extensionAction in AppExtensions.Actions)
		{
			ExtensionAction action = extensionAction;
			contextMenuStrip.Items.Add(Loc.T(action.Title), null, delegate
			{
				action.Run();
			});
		}
		contextMenuStrip.Items.Add(new ToolStripSeparator());
		contextMenuStrip.Items.Add(Loc.T("Выход"), null, delegate
		{
			_app.ExitApp();
		});
		contextMenuStrip.Opening += delegate
		{
			RebuildThemes();
			RebuildWallpapers();
			_mascotItem.Checked = _app.IsMascotVisible;
			_musicPlayItem.Visible = MusicHub.IsStarted;
		};
		LabelHotkeys(contextMenuStrip.Items);		return contextMenuStrip;
	}

	private void RebuildWallpapers()
	{
		if (_wallpaperMenu == null)
		{
			return;
		}
		_wallpaperMenu.DropDownItems.Clear();
		_wallpaperMenu.DropDownItems.Add(Loc.T("Следующие"), null, delegate
		{
			_app.NextWallpaper();
		});
		_wallpaperMenu.DropDownItems.Add(_app.Session.IsWallpaperPaused ? Loc.T("Продолжить") : Loc.T("Пауза"), null, delegate
		{
			_app.ToggleWallpaperPause();
		});
		ToolStripMenuItem value = new ToolStripMenuItem(Loc.T("Обои темы"), null, async delegate
		{
			await _app.ApplyWallpaperChoiceAsync(null);
		})
		{
			Checked = (_app.WallpaperOverride == null)
		};
		_wallpaperMenu.DropDownItems.Add(value);
		_wallpaperMenu.DropDownItems.Add(new ToolStripSeparator());
		WallpaperChoice current = _app.WallpaperOverride;
		IReadOnlyList<string> readOnlyList;
		try
		{
			readOnlyList = _app.Library.List();
		}
		catch
		{
			readOnlyList = Array.Empty<string>();
		}
		foreach (string item in readOnlyList.Take(15))
		{
			string file = item;
			string fileName = Path.GetFileName(file.TrimEnd('\\', '/'));
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem(WallpaperLibrary.MediaOf(file) switch
			{
				WallpaperMedia.Video => "▶", 
				WallpaperMedia.Gif => "\ud83c\udf9e", 
				WallpaperMedia.Folder => "\ud83d\udcc1", 
				_ => "\ud83d\uddbc", 
			} + "  " + fileName)
			{
				Checked = string.Equals(current?.Path, file, StringComparison.OrdinalIgnoreCase)
			};
			toolStripMenuItem.Click += async delegate
			{
				WallpaperChoice wallpaperChoice = current?.Copy() ?? new WallpaperChoice();
				wallpaperChoice.Path = file;
				await _app.ApplyWallpaperChoiceAsync(wallpaperChoice);
			};
			_wallpaperMenu.DropDownItems.Add(toolStripMenuItem);
		}
		if (readOnlyList.Count == 0)
		{
			_wallpaperMenu.DropDownItems.Add(new ToolStripMenuItem(Loc.T("(«Мои обои» пусты)"))
			{
				Enabled = false
			});
		}
		_wallpaperMenu.DropDownItems.Add(new ToolStripSeparator());
		_wallpaperMenu.DropDownItems.Add(Loc.T("Добавить GIF или видео…"), null, delegate
		{
			_app.ShowWallpapersTab();
		});
	}

	private void RebuildThemes()
	{
		_themesMenu.DropDownItems.Clear();
		_themesMenu.DropDownItems.Add("\ud83c\udfb2 " + Loc.T("Удиви меня"), null, async delegate
		{
			await _app.SurpriseThemeAsync();
		});
		_themesMenu.DropDownItems.Add(new ToolStripSeparator());
		string text = _app.Session.Active?.Id;
		foreach (ThemeProfile item in _app.Services.Profiles.LoadAll())
		{
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem(item.Name)
			{
				Checked = (item.Id == text)
			};
			ThemeProfile captured = item;
			toolStripMenuItem.Click += async delegate
			{
				await _app.ApplyThemeAsync(captured);
			};
			_themesMenu.DropDownItems.Add(toolStripMenuItem);
		}
		if (_themesMenu.DropDownItems.Count <= 2)
		{
			_themesMenu.DropDownItems.Add(new ToolStripMenuItem(Loc.T("(темы не найдены)"))
			{
				Enabled = false
			});
		}
	}

	private static Icon LoadIcon()
	{
		try
		{
			string processPath = Environment.ProcessPath;
			if (processPath != null)
			{
				return Icon.ExtractAssociatedIcon(processPath) ?? SystemIcons.Application;
			}
		}
		catch
		{
		}
		return SystemIcons.Application;
	}

	public void Dispose()
	{
		_icon.Visible = false;
		_icon.Dispose();
	}
}
