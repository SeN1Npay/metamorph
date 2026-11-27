using System;
using System.IO;
using System.Linq;
using System.Windows;
using Metamorph.Core.Music;

namespace Metamorph.App.Music;

// Раздел «💽 На компьютере»: папки с музыкой, сканирование, воспроизведение без Яндекса.
internal sealed partial class MusicWindow
{
	private async void ShowLocal()
	{
		string sub = LocalMusic.Folders.Count == 0 ? "Добавьте папку с MP3 / FLAC — играет и без входа в Яндекс" : string.Join(" · ", LocalMusic.Folders.Select(f => Path.GetFileName(f.TrimEnd('\\')) is { Length: > 0 } n ? n : f));
		int token = BeginList("Музыка на компьютере", "💽", null, sub);
		SetTracks(LocalMusic.Tracks, "Музыка на компьютере", refresh: false);
		if (LocalMusic.Tracks.Count == 0)
		{
			_headerSub.Text = sub;
		}
		_headerButtons.Children.Add(Btn("📁  Добавить папку", AddLocalFolder, tip: "Папка с музыкой (подпапки тоже)"));
		if (LocalMusic.Folders.Count > 0)
		{
			_headerButtons.Children.Add(Btn("⟳  Обновить", RescanLocal, transparent: true, tip: "Заново просканировать папки"));
			_headerButtons.Children.Add(Danger(Btn("🗑  Убрать папки", delegate
			{
				if (MessageBox.Show(this, "Убрать все папки из раздела? Файлы на диске не удаляются.", "Музыка", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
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
		if (LocalMusic.Tracks.Count == 0 && LocalMusic.Folders.Count > 0 && !LocalMusic.IsScanning)
		{
			await LocalMusic.RescanAsync();
			if (token == _viewToken)
			{
				ShowLocal();
			}
		}
	}

	private void AddLocalFolder()
	{
		using System.Windows.Forms.FolderBrowserDialog dialog = new System.Windows.Forms.FolderBrowserDialog
		{
			Description = "Папка с музыкой",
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
		Toast("Сканирую папки с музыкой…");
		try
		{
			int count = await LocalMusic.RescanAsync();
			Toast("Найдено треков: " + count);
		}
		catch (Exception ex)
		{
			Toast("Не удалось просканировать: " + ex.Message);
		}
		if (_section == Section.Local)
		{
			ShowLocal();
		}
	}
}
