using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Metamorph.App.Music.Components;

namespace Metamorph.App.Music;

// Окно как хозяин компонентов (2.0, E1): компоненты из Components/ получают отсюда цвет ссылок, страницу,
// анимацию наведения и запуск задач. Явная реализация — существующие методы окна остаются прежними.
internal sealed partial class MusicWindow : IMusicHost
{
	Brush IMusicHost.LinkHover => _cfg.DynamicColor ? _live : MusicTheme.Accent;

	ScrollViewer IMusicHost.Page => _page;

	void IMusicHost.HoverArt(FrameworkElement art, bool on) => HoverArt(art, on);

	void IMusicHost.AddStack(Grid art, CoverShape shape, double size) => AddStack(art, shape, size);

	void IMusicHost.Run(Func<Task> work) => Run(work);

	void IMusicHost.Scroll(ScrollViewer viewer, double to, bool horizontal, double ms) => AnimateScroll(viewer, to, horizontal, ms);
}
