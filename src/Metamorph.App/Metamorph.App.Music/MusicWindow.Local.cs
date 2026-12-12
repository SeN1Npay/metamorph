using System;
using System.IO;
using System.Linq;
using System.Windows;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Music;

// Раздел «💽 На компьютере»: папки с музыкой, сканирование, воспроизведение без Яндекса.
internal sealed partial class MusicWindow
{
	private async void ShowLocal(bool afterRescan = false)
	{
		try
		{
			ShowLocalCore(afterRescan);
			await RescanIfEmptyAsync(afterRescan);
		}
		catch (Exception ex)
		{
			Log.Error("Музыка: раздел «На компьютере»", ex);
		}
	}

	private int _localToken;

	private void ShowLocalCore(bool afterRescan)
	{
		string sub = LocalMusic.Folders.Count == 0 ? Loc.T("Добавьте папку с MP3 / FLAC — играет и без входа в Яндекс") : string.Join(" · ", LocalMusic.Folders.Select(f => Path.GetFileName(f.TrimEnd('\\')) is { Length: > 0 } n ? n : f));
		int token = BeginList(Loc.T("Музыка на компьютере"), "💽", null, sub);
		SetTracks(LocalMusic.Tracks, Loc.T("Музыка на компьютере"), refresh: false);
		if (LocalMusic.Tracks.Count == 0)
		{
			_headerSub.Text = sub;
		}
		_headerButtons.Children.Add(Btn(Loc.T("📁  Добавить папку"), AddLocalFolder, tip: Loc.T("Папка с музыкой (подпапки тоже)")));
		if (LocalMusic.Folders.Count > 0)
		{
			_headerButtons.Children.Add(Btn(Loc.T("⟳  Обновить"), RescanLocal, transparent: true, tip: Loc.T("Заново просканировать папки")));
			_headerButtons.Children.Add(Danger(Btn(Loc.T("🗑  Убрать папки"), delegate
			{
				if (MetaDialog.Show(this, Loc.T("Убрать все папки из раздела? Файлы на диске не удаляются."), Loc.T("Музыка"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
				{
					LocalMusic.ClearFolders();
					ShowLocal();
				}
			}, transparent: true)));
		}
		foreach (UIElement b in _headerButtons.Children)
		{
			if (b is FrameworkElement fe)
			{
				fe.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
			}
		}
		_localToken = token;
	}

	// Пустой раздел сканируется один раз: раньше после пустого скана раздел открывался заново и сканировал снова — бесконечно.
	private async System.Threading.Tasks.Task RescanIfEmptyAsync(bool afterRescan)
	{
		int token = _localToken;
		if (!afterRescan && LocalMusic.Tracks.Count == 0 && LocalMusic.Folders.Count > 0 && !LocalMusic.IsScanning)
		{
			await LocalMusic.RescanAsync();
			if (token == _viewToken)
			{
				ShowLocal(afterRescan: true);
			}
		}
	}

	private void AddLocalFolder()
	{
		using System.Windows.Forms.FolderBrowserDialog dialog = new System.Windows.Forms.FolderBrowserDialog
		{
			Description = Loc.T("Папка с музыкой"),
			UseDescriptionForTitle = true,
			ShowNewFolderButton = false
		};
		if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
		{
			return;
		}
		LocalMusic.AddFolder(dialog.SelectedPath);
		RescanLocal();
	}

	private async void RescanLocal()
	{
		Toast(Loc.T("Сканирую папки с музыкой…"));
		try
		{
			int count = await LocalMusic.RescanAsync();
			Toast(Loc.IsEnglish ? (count == 1 ? "Found 1 track." : $"Found {count} tracks.") : "Найдено треков: " + count);
		}
		catch (Exception ex)
		{
			Toast(Loc.F("Не удалось просканировать: {0}", ex.Message));
		}
		if (_section == Section.Local)
		{
			ShowLocal();
		}
	}
}
