using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Metamorph.App.Music.Components;

/// <summary>
/// Что компонентам окна «Музыка» нужно от окна (2.0, E1): цвет ссылок, прокручиваемая страница,
/// анимация наведения на обложку, «стопка» за плейлистом, запуск задач с показом ошибки, плавная прокрутка.
/// Окно реализует интерфейс явно (MusicWindow.Components.cs) — его поведение не меняется.
/// </summary>
internal interface IMusicHost
{
	/// <summary>Цвет ссылок и волнистой черты: цвет трека (при «цвете из обложки») или акцент темы.</summary>
	Brush LinkHover { get; }

	/// <summary>Вертикальная прокрутка страницы — полки отдают ей колёсико.</summary>
	ScrollViewer Page { get; }

	void HoverArt(FrameworkElement art, bool on);

	void AddStack(Grid art, Metamorph.App.Music.CoverShape shape, double size);

	void Run(Func<Task> work);

	void Scroll(ScrollViewer viewer, double to, bool horizontal, double ms);
}
