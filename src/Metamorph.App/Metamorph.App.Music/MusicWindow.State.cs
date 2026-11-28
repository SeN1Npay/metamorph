using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Metamorph.App.Music;

// Снимок/восстановление состояния окна для MusicHub.Restyle(): раздел, прокрутка страницы,
// открытая боковая панель (очередь/текст) и текст последнего поиска. Без него пересборка окна
// при смене оформления выглядывает так, будто пользователя «откинуло» на главный раздел и в начало списка.
internal sealed partial class MusicWindow
{
	// Section хранится как строка (через ParseSection/_section.ToString()), чтобы ViewState можно было
	// использовать из MusicHub.cs — Section — приватный enum, и типом internal-члена он быть не может.
	internal readonly record struct ViewState(string Section, double ScrollOffset, bool DrawerOpen, string DrawerTab, string LastQuery);

	internal ViewState CaptureState()
	{
		return new ViewState(_section.ToString(), CaptureScrollOffset(), _cfg.QueueOpen, _drawerTab, _lastQuery);
	}

	// После Restyle раздел применяется сразу (Navigate синхронно наполняет страницу для тех разделов,
	// что не ходят в сеть — а Restyle всегда происходит со страницы «Настройки»). Прокрутку восстанавливаем
	// отложенно: разметка новой страницы должна сначала посчитать свои размеры.
	internal void RestoreState(ViewState state)
	{
		Section target = ParseSection(state.Section);
		if (_section != target)
		{
			Navigate(target);
		}
		if (state.LastQuery.Length > 0)
		{
			_lastQuery = state.LastQuery;
		}
		RestoreDrawer(state.DrawerOpen, state.DrawerTab);
		double offset = state.ScrollOffset;
		if (offset > 0.5)
		{
			Dispatcher.BeginInvoke(new Action(() => ApplyScrollOffset(offset)), DispatcherPriority.ContextIdle);
		}
	}

	private void RestoreDrawer(bool open, string tab)
	{
		if (open)
		{
			if (!_cfg.QueueOpen || _drawerTab != tab)
			{
				// ToggleDrawer открывает панель, если она закрыта, или переключает вкладку, если открыта
				// на другой — закрывает только когда вкладка совпадает с уже открытой (см. MusicWindow.Drawer.cs).
				ToggleDrawer(tab);
			}
			return;
		}
		if (_cfg.QueueOpen)
		{
			ToggleDrawer(_drawerTab);
		}
	}

	private double CaptureScrollOffset()
	{
		if (_page.Visibility == Visibility.Visible)
		{
			return _page.VerticalOffset;
		}
		if (_list.Visibility == Visibility.Visible)
		{
			return FindScrollViewer(_list)?.VerticalOffset ?? 0.0;
		}
		return 0.0;
	}

	private void ApplyScrollOffset(double offset)
	{
		if (_page.Visibility == Visibility.Visible)
		{
			_page.ScrollToVerticalOffset(offset);
			return;
		}
		if (_list.Visibility == Visibility.Visible)
		{
			FindScrollViewer(_list)?.ScrollToVerticalOffset(offset);
		}
	}

	// ListBox прокручивается своим внутренним ScrollViewer из шаблона — ищем его в визуальном дереве.
	private static ScrollViewer? FindScrollViewer(DependencyObject root)
	{
		if (root is ScrollViewer direct)
		{
			return direct;
		}
		int count = VisualTreeHelper.GetChildrenCount(root);
		for (int i = 0; i < count; i++)
		{
			ScrollViewer? found = FindScrollViewer(VisualTreeHelper.GetChild(root, i));
			if (found != null)
			{
				return found;
			}
		}
		return null;
	}
}
