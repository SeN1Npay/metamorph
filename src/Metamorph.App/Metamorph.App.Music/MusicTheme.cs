using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using Metamorph.App.Infrastructure;

namespace Metamorph.App.Music;

// Цвета окна «Музыка» берутся из палитры активной темы (или Catppuccin Mocha, если тема не применена).
// Шаблоны собираются из XAML-строк (как ModernStyles) и ссылаются на ключи Music* через DynamicResource.
internal static class MusicTheme
{
	private const string Ns = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";

	private const string ButtonXaml = """
<Style {NS} TargetType="Button">
  <Setter Property="Foreground" Value="{DynamicResource MusicFg}"/>
  <Setter Property="Background" Value="{DynamicResource MusicSurface}"/>
  <Setter Property="Padding" Value="12,6"/>
  <Setter Property="BorderThickness" Value="0"/>
  <Setter Property="Cursor" Value="Hand"/>
  <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
  <Setter Property="HorizontalContentAlignment" Value="Center"/>
  <Setter Property="Template">
    <Setter.Value>
      <ControlTemplate TargetType="Button">
        <Border x:Name="Bd" Background="{TemplateBinding Background}" CornerRadius="16" Padding="{TemplateBinding Padding}" SnapsToDevicePixels="True" RenderTransformOrigin="0.5,0.5">
          <Border.RenderTransform><ScaleTransform x:Name="Sc"/></Border.RenderTransform>
          <ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="Center" RecognizesAccessKey="False"/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property="IsMouseOver" Value="True">
            <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Bd" Storyboard.TargetProperty="Opacity" To="0.8" Duration="0:0:0.12"/></Storyboard></BeginStoryboard></Trigger.EnterActions>
            <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Bd" Storyboard.TargetProperty="Opacity" To="1" Duration="0:0:0.2"/></Storyboard></BeginStoryboard></Trigger.ExitActions>
          </Trigger>
          <Trigger Property="IsPressed" Value="True">
            <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Bd" Storyboard.TargetProperty="Opacity" To="0.7" Duration="0:0:0.06"/><DoubleAnimation Storyboard.TargetName="Sc" Storyboard.TargetProperty="ScaleX" To="0.93" Duration="0:0:0.08"/><DoubleAnimation Storyboard.TargetName="Sc" Storyboard.TargetProperty="ScaleY" To="0.93" Duration="0:0:0.08"/></Storyboard></BeginStoryboard></Trigger.EnterActions>
            <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Bd" Storyboard.TargetProperty="Opacity" To="0.8" Duration="0:0:0.15"/><DoubleAnimation Storyboard.TargetName="Sc" Storyboard.TargetProperty="ScaleX" To="1" Duration="0:0:0.35"><DoubleAnimation.EasingFunction><BackEase EasingMode="EaseOut" Amplitude="0.7"/></DoubleAnimation.EasingFunction></DoubleAnimation><DoubleAnimation Storyboard.TargetName="Sc" Storyboard.TargetProperty="ScaleY" To="1" Duration="0:0:0.35"><DoubleAnimation.EasingFunction><BackEase EasingMode="EaseOut" Amplitude="0.7"/></DoubleAnimation.EasingFunction></DoubleAnimation></Storyboard></BeginStoryboard></Trigger.ExitActions>
          </Trigger>
          <Trigger Property="IsEnabled" Value="False"><Setter TargetName="Bd" Property="Opacity" Value="0.4"/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
""";

	private const string ItemXaml = """
<Style {NS} TargetType="ListBoxItem">
  <Setter Property="HorizontalContentAlignment" Value="Stretch"/>
  <Setter Property="Padding" Value="0"/>
  <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
  <Setter Property="Template">
    <Setter.Value>
      <ControlTemplate TargetType="ListBoxItem">
        <Grid Margin="0,1,0,1">
          <Border x:Name="Hl" Background="{DynamicResource MusicHover}" CornerRadius="13" Opacity="0"/>
          <Border x:Name="Bd" Background="Transparent" CornerRadius="13">
            <ContentPresenter/>
          </Border>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property="IsMouseOver" Value="True">
            <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Hl" Storyboard.TargetProperty="Opacity" To="1" Duration="0:0:0.12"/></Storyboard></BeginStoryboard></Trigger.EnterActions>
            <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Hl" Storyboard.TargetProperty="Opacity" To="0" Duration="0:0:0.28"/></Storyboard></BeginStoryboard></Trigger.ExitActions>
          </Trigger>
          <Trigger Property="IsSelected" Value="True"><Setter TargetName="Bd" Property="Background" Value="{DynamicResource MusicSurface}"/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
""";

	private const string RowXaml = """
<DataTemplate {NS} xmlns:m="clr-namespace:Metamorph.App.Music;assembly=Metamorph">
  <Grid Height="{ROWH}" Background="Transparent">
    <Grid.ColumnDefinitions>
      <ColumnDefinition Width="40"/>
      <ColumnDefinition Width="Auto"/>
      <ColumnDefinition Width="*"/>
      <ColumnDefinition Width="Auto"/>
    </Grid.ColumnDefinitions>
    <Grid>
      <TextBlock x:Name="Num" Text="{Binding Number}" Foreground="{DynamicResource MusicMuted}" FontSize="12" HorizontalAlignment="Center" VerticalAlignment="Center"/>
      <StackPanel x:Name="Eq" Orientation="Horizontal" HorizontalAlignment="Center" VerticalAlignment="Center" Height="14" Visibility="Collapsed">
        <Rectangle Width="3" Height="14" RadiusX="1.5" RadiusY="1.5" Margin="1,0" Fill="{DynamicResource MusicAccent}" RenderTransformOrigin="0.5,1"><Rectangle.RenderTransform><ScaleTransform x:Name="B1" ScaleY="0.4"/></Rectangle.RenderTransform></Rectangle><Rectangle Width="3" Height="14" RadiusX="1.5" RadiusY="1.5" Margin="1,0" Fill="{DynamicResource MusicAccent}" RenderTransformOrigin="0.5,1"><Rectangle.RenderTransform><ScaleTransform x:Name="B2" ScaleY="0.8"/></Rectangle.RenderTransform></Rectangle><Rectangle Width="3" Height="14" RadiusX="1.5" RadiusY="1.5" Margin="1,0" Fill="{DynamicResource MusicAccent}" RenderTransformOrigin="0.5,1"><Rectangle.RenderTransform><ScaleTransform x:Name="B3" ScaleY="0.55"/></Rectangle.RenderTransform></Rectangle>
      </StackPanel>
    </Grid>
    <Border Grid.Column="1" Margin="4,0,4,0" Width="{COV}" Height="{COV}" Background="{DynamicResource MusicSurface}" Clip="{SHAPE}">
      <Grid>
        <TextBlock Text="{Binding Glyph}" Foreground="{DynamicResource MusicMuted}" FontSize="16" HorizontalAlignment="Center" VerticalAlignment="Center"/>
        <Image Source="{Binding Cover}" Stretch="UniformToFill"/>
      </Grid>
    </Border>
    <StackPanel Grid.Column="2" VerticalAlignment="Center" Margin="12,0,12,0">
      <DockPanel LastChildFill="True">
        <TextBlock DockPanel.Dock="Right" Text=" ♥" Foreground="{DynamicResource MusicAccent}" FontSize="12" VerticalAlignment="Center" Visibility="{Binding LikedVisibility}"/>
        <Border DockPanel.Dock="Right" Margin="6,0,0,0" Padding="4,0,4,0" CornerRadius="3" Background="{DynamicResource MusicSurface}" VerticalAlignment="Center" Visibility="{Binding ExplicitVisibility}">
          <TextBlock Text="E" FontSize="10" Foreground="{DynamicResource MusicMuted}"/>
        </Border>
        <TextBlock Text="{Binding Title}" Foreground="{Binding TitleBrush}" FontSize="14" TextTrimming="CharacterEllipsis"/>
      </DockPanel>
      <!-- Исполнители — ссылками (ArtistRowText собирает тот же текст, что Subtitle, но имена кликабельны). -->
      <TextBlock m:ArtistRowText.Row="{Binding}" Foreground="{DynamicResource MusicMuted}" FontSize="12" TextTrimming="CharacterEllipsis" Margin="0,2,0,0"/>
    </StackPanel>
    <TextBlock Grid.Column="3" Text="{Binding Right}" Foreground="{DynamicResource MusicMuted}" VerticalAlignment="Center" Margin="0,0,16,0"/>
  </Grid>
  <DataTemplate.Triggers>
    <DataTrigger Binding="{Binding IsCurrent}" Value="True">
      <Setter TargetName="Num" Property="Visibility" Value="Collapsed"/>
      <Setter TargetName="Eq" Property="Visibility" Value="Visible"/>
      <DataTrigger.EnterActions>
        <BeginStoryboard x:Name="EqAnim"><Storyboard><DoubleAnimation Storyboard.TargetName="B1" Storyboard.TargetProperty="ScaleY" From="0.25" To="1" Duration="0:0:0.42" BeginTime="0:0:0" AutoReverse="True" RepeatBehavior="Forever"/><DoubleAnimation Storyboard.TargetName="B2" Storyboard.TargetProperty="ScaleY" From="0.9" To="0.3" Duration="0:0:0.33" BeginTime="0:0:0.08" AutoReverse="True" RepeatBehavior="Forever"/><DoubleAnimation Storyboard.TargetName="B3" Storyboard.TargetProperty="ScaleY" From="0.35" To="0.95" Duration="0:0:0.5" BeginTime="0:0:0.15" AutoReverse="True" RepeatBehavior="Forever"/></Storyboard></BeginStoryboard>
      </DataTrigger.EnterActions>
      <DataTrigger.ExitActions><StopStoryboard BeginStoryboardName="EqAnim"/></DataTrigger.ExitActions>
    </DataTrigger>
  </DataTemplate.Triggers>
</DataTemplate>
""";

	private static Style? _button;

	private static Style? _item;

	private static DataTemplate? _row;

	public static SolidColorBrush Bg { get; private set; } = Brushes.Black;

	public static SolidColorBrush Side { get; private set; } = Brushes.Black;

	public static SolidColorBrush Rail { get; private set; } = Brushes.Black;

	public static SolidColorBrush Bar { get; private set; } = Brushes.Black;

	public static SolidColorBrush Surface { get; private set; } = Brushes.DimGray;

	public static SolidColorBrush Hover { get; private set; } = Brushes.DimGray;

	public static SolidColorBrush Fg { get; private set; } = Brushes.White;

	public static SolidColorBrush Muted { get; private set; } = Brushes.Gray;

	public static SolidColorBrush Accent { get; private set; } = Brushes.MediumPurple;

	public static SolidColorBrush OnAccent { get; private set; } = Brushes.Black;

	public static SolidColorBrush Red { get; private set; } = Brushes.IndianRed;

	public static bool IsDark { get; private set; } = true;

	public static double CoverRadius { get; private set; } = 8.0;

	public static double RowHeight { get; private set; } = 54.0;

	public static double RowCover { get; private set; } = 42.0;

	public static bool ShowNumbers { get; private set; } = true;

	public static Style ButtonStyle => _button ??= Parse<Style>(ButtonXaml);

	public static Style ItemStyle => _item ??= Parse<Style>(ItemXaml);

	public static DataTemplate RowTemplate => _row ??= Parse<DataTemplate>(RowXaml);

	static MusicTheme()
	{
		Load();
	}

	public static void Load()
	{
		Load(null);
	}

	public static void Load(MusicSettings? settings)
	{
		string bg = P("Background", "#1E1E2E");
		string surface = P("Surface", "#313244");
		string fg = P("Foreground", "#CDD6F4");
		string muted = P("Muted", "#7F849C");
		string accent = P("Accent", "#CBA6F7");
		string red = P("Red", "#F38BA8");
		if (settings != null)
		{
			switch (settings.Backdrop)
			{
			case MusicBackdrop.Amoled:
				bg = "#000000"; surface = "#1A1A1C"; fg = "#EDEDED"; muted = "#8A8A90";
				break;
			case MusicBackdrop.Dark:
				bg = "#121214"; surface = "#26262C"; fg = "#E6E6EA"; muted = "#8B8B96";
				break;
			case MusicBackdrop.Light:
				bg = "#F4F4F7"; surface = "#E2E2EA"; fg = "#1B1B22"; muted = "#6B6B78";
				break;
			}
			string? custom = NormalizeHex(settings.AccentHex) ?? NormalizeHex(Metamorph.App.Reminders.ReminderTheme.AccentOverride);
			if (custom != null)
			{
				accent = custom;
			}
			CoverRadius = Math.Clamp(settings.CoverRadius, 0, 30);
			RowHeight = settings.RowDensity switch { 0 => 44.0, 2 => 66.0, _ => 54.0 };
			RowCover = settings.RowDensity switch { 0 => 34.0, 2 => 54.0, _ => 42.0 };
			ShowNumbers = settings.ShowNumbers;
			CoverShapes.Current = Enum.TryParse(settings.CoverShape, out CoverShape shape) ? shape : CoverShape.Auto;
			CoverShapes.Radius = CoverRadius;
			Viz.Enabled = settings.Visualizer && !PowerSaver.Active;
		}
		_row = null;
		Color bgColor = BrushFactory.ToColor(bg);
		IsDark = (0.2126 * bgColor.R + 0.7152 * bgColor.G + 0.0722 * bgColor.B) / 255.0 < 0.5;
		Bg = BrushFactory.Solid(bg);
		Side = Mix(bg, surface, 0.35);
		Rail = Mix(bg, IsDark ? "#000000" : "#FFFFFF", 0.25);
		Bar = Mix(bg, surface, 0.6);
		Surface = BrushFactory.Solid(surface);
		Hover = BrushFactory.Solid(surface, 0.55);
		Fg = BrushFactory.Solid(fg);
		Muted = BrushFactory.Solid(muted);
		Accent = BrushFactory.Solid(accent);
		Color accentColor = BrushFactory.ToColor(accent);
		OnAccent = BrushFactory.Solid((0.2126 * accentColor.R + 0.7152 * accentColor.G + 0.0722 * accentColor.B) / 255.0 > 0.6 ? "#111114" : "#FFFFFF");
		Red = BrushFactory.Solid(red);
	}

	public static void Apply(ResourceDictionary resources)
	{
		resources["MusicBg"] = Bg;
		resources["MusicSurface"] = Surface;
		resources["MusicHover"] = Hover;
		resources["MusicFg"] = Fg;
		resources["MusicMuted"] = Muted;
		resources["MusicAccent"] = Accent;
		resources[typeof(Button)] = ButtonStyle;
	}

	// Палитра читается по именам свойств, чтобы не зависеть от точного состава класса Palette.
	private static string P(string name, string fallback)
	{
		try
		{
			object? palette = App.Current?.Session?.Active?.Palette;
			object? value = palette?.GetType().GetProperty(name)?.GetValue(palette);
			return value is string s && s.Trim().Length > 0 ? s.Trim() : fallback;
		}
		catch
		{
			return fallback;
		}
	}

	private static SolidColorBrush Mix(string a, string b, double t)
	{
		Color ca = BrushFactory.ToColor(a);
		Color cb = BrushFactory.ToColor(b);
		SolidColorBrush brush = new SolidColorBrush(Color.FromRgb(Lerp(ca.R, cb.R, t), Lerp(ca.G, cb.G, t), Lerp(ca.B, cb.B, t)));
		brush.Freeze();
		return brush;
	}

	private static byte Lerp(byte x, byte y, double t) => (byte)Math.Clamp(Math.Round(x + (y - x) * t), 0.0, 255.0);

	public static string? NormalizeHex(string? hex)
	{
		if (string.IsNullOrWhiteSpace(hex))
		{
			return null;
		}
		string h = hex.Trim().TrimStart('#');
		if (h.Length != 6)
		{
			return null;
		}
		foreach (char c in h)
		{
			if (!Uri.IsHexDigit(c))
			{
				return null;
			}
		}
		return "#" + h.ToUpperInvariant();
	}

	public static SolidColorBrush Alpha(SolidColorBrush brush, double opacity)
	{
		Color c = brush.Color;
		SolidColorBrush b = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255.0 * Math.Clamp(opacity, 0.0, 1.0)), c.R, c.G, c.B));
		b.Freeze();
		return b;
	}

	private static T Parse<T>(string xaml) where T : class
	{
		return (T)XamlReader.Parse(xaml.Replace("{NS}", Ns).Replace("{ROWH}", RowHeight.ToString(System.Globalization.CultureInfo.InvariantCulture)).Replace("{COV}", RowCover.ToString(System.Globalization.CultureInfo.InvariantCulture)).Replace("{RAD}", Math.Min(CoverRadius, RowCover / 2.0).ToString(System.Globalization.CultureInfo.InvariantCulture)).Replace("{SHAPE}", CoverShapes.PathData(CoverShapes.ForTrack(), RowCover)));
	}
}
