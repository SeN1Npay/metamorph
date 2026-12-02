using Metamorph.Core.Dock;
using Xunit;

namespace Metamorph.Tests;

public class FullscreenCaptionTests
{
	[Theory]
	[InlineData(0x17CF0000L, true)]   // развёрнутый Яндекс Браузер / Chrome: WS_CAPTION есть
	[InlineData(0x16CF0000L, true)]   // обычное окно с WS_OVERLAPPEDWINDOW
	[InlineData(0x96000000L, false)]  // WS_POPUP без заголовка — игра или видео на весь экран
	[InlineData(0x16080000L, false)]  // только WS_SYSMENU, без WS_CAPTION
	[InlineData(0x16800000L, false)]  // только WS_BORDER — заголовка нет
	public void HasCaption_DetectsTitleBar(long style, bool expected)
	{
		Assert.Equal(expected, WindowActions.HasCaption(style));
	}

	[Fact]
	public void IsMaximizedWithCaption_NullWindow_False()
	{
		Assert.False(WindowActions.IsMaximizedWithCaption(System.IntPtr.Zero));
	}
}