using System.Windows.Markup;
using System.Windows;

namespace Metamorph.App.Infrastructure;

// Глобальный шрифт темы: один WPF-ресурс AppFontFamily, на который подписаны implicit-стили Control/TextBlock
// через DynamicResource — ровно тот же приём, что и ModernStyles.cs (XamlReader.Parse + MergedDictionaries),
// потому что исходный XAML проекта утерян и своих стилей в .xaml-файлах просто нет.
internal static class ThemeFontResources
{
	private const string Xaml = """
		<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
		                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">

		  <FontFamily x:Key="AppFontFamily">Segoe UI</FontFamily>

		  <Style TargetType="Control">
		    <Setter Property="FontFamily" Value="{DynamicResource AppFontFamily}"/>
		  </Style>

		  <Style TargetType="TextBlock">
		    <Setter Property="FontFamily" Value="{DynamicResource AppFontFamily}"/>
		  </Style>

		</ResourceDictionary>
		""";

	// Вызывается один раз из App.OnStartup, сразу после ModernStyles.Install(this).
	public static void Install(Application app)
	{
		try
		{
			app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Xaml));
		}
		catch (System.Exception ex)
		{
			Metamorph.Core.Services.Log.Warn("Шрифт темы: не удалось установить ресурсы — " + ex.Message);
		}
	}
}
