using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Music;

// Правка очереди (1.8): перетаскивание строк, «Убрать из очереди» (меню и Delete), «Сохранить очередь как плейлист».
// Перетаскивание — штатный DragDrop WPF без своих таймеров и анимаций; в движении мыши только сравнение координат.
internal sealed partial class MusicWindow
{
	private const string QueueDragFormat = "Metamorph.QueueRow";

	private Point _queueDragStart;
	private RowVm? _queueDragRow;
	private readonly StackPanel _queueSaveRow = new StackPanel();
	private readonly TextBox _queueSaveTitle = new TextBox();
	private Button? _queueSaveButton;

	private UIElement BuildQueueTools()
	{
		StackPanel box = new StackPanel { Margin = new Thickness(6.0, 0.0, 6.0, 8.0) };
		_queueSaveButton = Btn(Loc.T("💾  Сохранить как плейлист"), ShowQueueSave, transparent: true, tip: Loc.T("Новый приватный плейлист в Яндекс Музыке из треков очереди"));
		_queueSaveButton.HorizontalAlignment = HorizontalAlignment.Left;
		_queueSaveButton.Padding = new Thickness(8.0, 4.0, 8.0, 4.0);
		_queueSaveButton.FontSize = 12.0;
		box.Children.Add(_queueSaveButton);
		_queueSaveRow.Visibility = Visibility.Collapsed;
		_queueSaveRow.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
		StyleBox(_queueSaveTitle);
		_queueSaveTitle.KeyDown += (_, e) =>
		{
			if (e.Key == Key.Return)
			{
				e.Handled = true;
				SaveQueueAsPlaylist();
			}
			else if (e.Key == Key.Escape)
			{
				e.Handled = true;
				_queueSaveRow.Visibility = Visibility.Collapsed;
			}
		};
		_queueSaveRow.Children.Add(_queueSaveTitle);
		StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0.0, 6.0, 0.0, 0.0) };
		Button save = Btn(Loc.T("Сохранить"), SaveQueueAsPlaylist, accent: true);
		save.Padding = new Thickness(12.0, 5.0, 12.0, 5.0);
		Button cancel = Btn(Loc.T("Отмена"), () => _queueSaveRow.Visibility = Visibility.Collapsed);
		cancel.Padding = new Thickness(12.0, 5.0, 12.0, 5.0);
		cancel.Margin = new Thickness(6.0, 0.0, 0.0, 0.0);
		buttons.Children.Add(save);
		buttons.Children.Add(cancel);
		_queueSaveRow.Children.Add(buttons);
		box.Children.Add(_queueSaveRow);
		return box;
	}

	private void SetupQueueEditing()
	{
		_queueList.AllowDrop = true;
		_queueList.PreviewMouseLeftButtonDown += (_, e) =>
		{
			_queueDragRow = null;
			if (ArtistLinks.IsLink(e.OriginalSource))
			{
				return;
			}
			RowVm? row = RowAtSource(_queueList, e.OriginalSource);
			// Играющий трек не перетаскивается: иначе треки перед ним молча станут «сыгранными».
			if (row != null && row.QueueIndex >= 0 && _player.Queue.PositionOf(row.QueueIndex) != _player.Queue.CurrentPosition)
			{
				_queueDragRow = row;
				_queueDragStart = e.GetPosition(_queueList);
			}
		};
		_queueList.PreviewMouseMove += OnQueueMouseMove;
		_queueList.DragOver += (_, e) =>
		{
			e.Effects = e.Data.GetDataPresent(QueueDragFormat) ? DragDropEffects.Move : DragDropEffects.None;
			e.Handled = true;
		};
		_queueList.Drop += OnQueueDrop;
		_queueList.KeyDown += (_, e) =>
		{
			if (e.Key == Key.Delete && _queueList.SelectedItem is RowVm row)
			{
				e.Handled = true;
				RemoveQueueRow(row);
			}
		};
		_queueList.ContextMenu = BuildQueueMenu();
	}

	private void OnQueueMouseMove(object sender, MouseEventArgs e)
	{
		if (_queueDragRow == null || e.LeftButton != MouseButtonState.Pressed)
		{
			return;
		}
		Point p = e.GetPosition(_queueList);
		if (Math.Abs(p.Y - _queueDragStart.Y) < SystemParameters.MinimumVerticalDragDistance && Math.Abs(p.X - _queueDragStart.X) < SystemParameters.MinimumHorizontalDragDistance)
		{
			return;
		}
		RowVm row = _queueDragRow;
		_queueDragRow = null;
		try
		{
			DragDrop.DoDragDrop(_queueList, new DataObject(QueueDragFormat, row), DragDropEffects.Move);
		}
		catch (Exception ex)
		{
			Log.Warn("Музыка: перетаскивание в очереди — " + ex.Message);
		}
	}

	// Трек встаёт на место строки, на которую его бросили (вниз — после неё, вверх — перед ней).
	// Выше играющего трека не ставим: бросок на него = «играть следующим».
	private void OnQueueDrop(object sender, DragEventArgs e)
	{
		if (e.Data.GetData(QueueDragFormat) is not RowVm source)
		{
			return;
		}
		e.Handled = true;
		PlayQueue q = _player.Queue;
		int from = q.PositionOf(source.QueueIndex);
		RowVm? target = RowAtSource(_queueList, e.OriginalSource);
		int to = target != null && target.QueueIndex >= 0 ? q.PositionOf(target.QueueIndex) : q.Count - 1;
		to = Math.Max(to, q.CurrentPosition + 1);
		if (from < 0 || to < 0 || from == to)
		{
			return;
		}
		_player.MoveInQueue(from, to);
	}

	private ContextMenu BuildQueueMenu()
	{
		ContextMenu menu = new ContextMenu();
		menu.Items.Add(new MenuItem { Header = "…" });
		menu.Opened += delegate
		{
			menu.Items.Clear();
			if (_queueList.SelectedItem is not RowVm row || row.Track is not MusicTrack track || row.QueueIndex < 0)
			{
				menu.Items.Add(MenuItem(Loc.T("💾  Сохранить очередь как плейлист…"), ShowQueueSave));
				return;
			}
			PlayQueue q = _player.Queue;
			int position = q.PositionOf(row.QueueIndex);
			bool current = position == q.CurrentPosition;
			int index = row.QueueIndex;
			if (!current)
			{
				menu.Items.Add(MenuItem(Loc.T("▶  Играть"), () => Run(() => _player.JumpToAsync(index))));
				if (position != q.CurrentPosition + 1)
				{
					menu.Items.Add(MenuItem(Loc.T("⏭  Играть следующим"), delegate
					{
						int p = _player.Queue.PositionOf(index);
						_player.MoveInQueue(p, _player.Queue.CurrentPosition + 1);
					}));
				}
			}
			if (CanTrackWave(track))
			{
				menu.Items.Add(MenuItem(Loc.T("🌊  Волна по треку"), () => StartTrackWave(track)));
			}
			menu.Items.Add(MenuItem(Loc.T("✕  Убрать из очереди"), () => RemoveQueueRow(row)));
			menu.Items.Add(MenuItem(_player.IsLiked(track) ? Loc.T("💔  Убрать из «Моих треков»") : Loc.T("♥  Добавить в «Мои треки»"), () => Run(() => _player.ToggleLikeAsync(track))));
			if (ArtistLinks.HasAlbumLink(track))
			{
				menu.Items.Add(MenuItem(Loc.F("💿  Альбом «{0}»", track.AlbumTitle), () => OpenAlbum(track)));
			}
			menu.Items.Add(new Separator());
			menu.Items.Add(MenuItem(Loc.T("💾  Сохранить очередь как плейлист…"), ShowQueueSave));
		};
		return menu;
	}

	private void RemoveQueueRow(RowVm row)
	{
		if (row.QueueIndex < 0)
		{
			return;
		}
		int position = _player.Queue.PositionOf(row.QueueIndex);
		if (position < 0)
		{
			return;
		}
		Run(() => _player.RemoveFromQueueAsync(position));
	}

	private void ShowQueueSave()
	{
		if (_player.Yandex == null)
		{
			Toast(Loc.T("Сначала войдите в Яндекс Музыку."));
			return;
		}
		if (_player.Queue.Count == 0)
		{
			Toast(Loc.T("Очередь пуста — сохранять нечего."));
			return;
		}
		if (!_cfg.QueueOpen || _drawerTab != "queue")
		{
			ToggleDrawer("queue");
		}
		string title = _player.SourceTitle.Length > 0 ? _player.SourceTitle : Loc.T("Очередь");
		_queueSaveTitle.Text = Loc.F("{0} · {1}", title, DateTime.Now.ToString("d MMM HH:mm", Loc.Culture));
		_queueSaveRow.Visibility = Visibility.Visible;
		_queueSaveTitle.Focus();
		_queueSaveTitle.SelectAll();
	}

	private void SaveQueueAsPlaylist()
	{
		string title = _queueSaveTitle.Text.Trim();
		if (title.Length == 0)
		{
			Motion.Shake(_queueSaveTitle);
			return;
		}
		_queueSaveRow.Visibility = Visibility.Collapsed;
		if (_queueSaveButton != null)
		{
			_queueSaveButton.IsEnabled = false;
		}
		Run(async () =>
		{
			try
			{
				MusicCollection playlist = await _player.SaveQueueAsPlaylistAsync(title);
				Notice(playlist.TrackCount > 0
					? Loc.F("Плейлист «{0}» сохранён: {1}", playlist.Title, MusicFormat.Tracks(playlist.TrackCount))
					: Loc.F("Плейлист «{0}» создан пустым: в очереди только файлы с компьютера", playlist.Title));
			}
			finally
			{
				if (_queueSaveButton != null)
				{
					_queueSaveButton.IsEnabled = true;
				}
			}
		});
	}

	private static RowVm? RowAtSource(ListBox list, object? source)
	{
		if (source is not DependencyObject element)
		{
			return null;
		}
		// Run (ссылка в подписи) не Visual — ContainerFromElement его не понимает; поднимаемся к TextBlock.
		if (element is System.Windows.Documents.TextElement text)
		{
			element = text.Parent as DependencyObject ?? element;
			while (element is System.Windows.Documents.TextElement inner && inner.Parent is DependencyObject parent)
			{
				element = parent;
			}
		}
		return (ItemsControl.ContainerFromElement(list, element) as ListBoxItem)?.DataContext as RowVm;
	}
}
