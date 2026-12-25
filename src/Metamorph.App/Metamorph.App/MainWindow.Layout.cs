using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Models;
using Metamorph.Core.Services;

namespace Metamorph.App;

// Разметка и движение главного окна. Исходный XAML был утерян (оставался только BAML), теперь разметка снова в исходниках.
public partial class MainWindow
{
	private const string LayoutXaml = """
		<Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
		      xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
		      xmlns:mm="clr-namespace:Metamorph.App.Infrastructure;assembly=Metamorph">
		  <Grid.Resources>
		    <Style x:Key="NavItem" TargetType="TabItem">
		      <Setter Property="Foreground" Value="{DynamicResource SubTextBrush}"/>
		      <Setter Property="FontSize" Value="13.5"/>
		      <Setter Property="Cursor" Value="Hand"/>
		      <Setter Property="FocusVisualStyle"><Setter.Value><Style TargetType="Control"><Setter Property="Template"><Setter.Value><ControlTemplate><Rectangle Margin="-2" RadiusX="20" RadiusY="20" StrokeThickness="2" Stroke="{DynamicResource TextBrush}"/></ControlTemplate></Setter.Value></Setter></Style></Setter.Value></Setter>
		      <Setter Property="Template">
		        <Setter.Value>
		          <ControlTemplate TargetType="TabItem">
		            <Grid Height="36" Margin="0,0,4,0" Background="Transparent">
		              <mm:CutBorder x:Name="Pill" Shape="Slant" Background="{DynamicResource TextBrush}" Opacity="0"/>
		              <ContentPresenter ContentSource="Header" Margin="14,0,16,0" VerticalAlignment="Center"/>
		            </Grid>
		            <ControlTemplate.Triggers>
		              <Trigger Property="IsMouseOver" Value="True"><Setter Property="Foreground" Value="{DynamicResource TextBrush}"/><Setter TargetName="Pill" Property="Opacity" Value="0.1"/></Trigger>
		              <Trigger Property="IsSelected" Value="True">
		                <Setter Property="Foreground" Value="{DynamicResource AccentTextBrush}"/>
		                <Setter Property="FontWeight" Value="SemiBold"/>
		                <Setter TargetName="Pill" Property="Background" Value="{DynamicResource AccentBrush}"/>
		                <Setter TargetName="Pill" Property="Opacity" Value="1"/>
		              </Trigger>
		            </ControlTemplate.Triggers>
		          </ControlTemplate>
		        </Setter.Value>
		      </Setter>
		    </Style>
		    <Style x:Key="FanItem" TargetType="ListBoxItem">
		      <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
		      <Setter Property="Cursor" Value="Hand"/>
		      <Setter Property="Template">
		        <Setter.Value>
		          <ControlTemplate TargetType="ListBoxItem">
		            <Grid Width="138" Height="176" Margin="0,14,12,6" Background="Transparent">
		              <Grid.RenderTransform><TranslateTransform x:Name="Out"/></Grid.RenderTransform>
		              <mm:CutBorder Cut="14" Background="{Binding PreviewBrush}"/>
		              <mm:CutBorder Cut="14" Background="{Binding Swatches[0]}" Opacity="0.45"/>
		              <Canvas>
		                <Ellipse Canvas.Left="50" Canvas.Top="16" Width="72" Height="72" Fill="{Binding Swatches[3]}"/>
		                <Ellipse Canvas.Left="28" Canvas.Top="56" Width="40" Height="40" Fill="{Binding Swatches[4]}"/>
		                <Ellipse Canvas.Left="74" Canvas.Top="80" Width="22" Height="22" Fill="{Binding Swatches[6]}"/>
		              </Canvas>
		              <TextBlock Text="{Binding Name}" Margin="14,0,10,13" VerticalAlignment="Bottom" MaxHeight="44" Foreground="{Binding Swatches[2]}" FontFamily="{DynamicResource DisplayFont}" FontSize="15" TextWrapping="Wrap" TextTrimming="CharacterEllipsis"/>
		              <mm:CutBorder x:Name="Edge" Cut="14" BorderThickness="3" BorderBrush="Transparent"/>
		            </Grid>
		            <ControlTemplate.Triggers>
		              <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Edge" Property="BorderBrush" Value="{DynamicResource SubTextBrush}"/></Trigger>
		              <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Edge" Property="BorderBrush" Value="{DynamicResource TextBrush}"/></Trigger>
		              <Trigger Property="IsSelected" Value="True">
		                <Setter TargetName="Edge" Property="BorderBrush" Value="{DynamicResource AccentBrush}"/>
		                <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Out" Storyboard.TargetProperty="Y" To="-10" Duration="0:0:0.3"><DoubleAnimation.EasingFunction><BackEase EasingMode="EaseOut" Amplitude="0.6"/></DoubleAnimation.EasingFunction></DoubleAnimation></Storyboard></BeginStoryboard></Trigger.EnterActions>
		                <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Out" Storyboard.TargetProperty="Y" To="0" Duration="0:0:0.2"/></Storyboard></BeginStoryboard></Trigger.ExitActions>
		              </Trigger>
		            </ControlTemplate.Triggers>
		          </ControlTemplate>
		        </Setter.Value>
		      </Setter>
		    </Style>
		  </Grid.Resources>
		  <Grid.RowDefinitions><RowDefinition Height="*"/><RowDefinition Height="Auto"/><RowDefinition Height="Auto"/></Grid.RowDefinitions>
		  <ContentControl x:Name="StageHost" Grid.RowSpan="3" Focusable="False"/>
		  <TabControl x:Name="Tabs" Background="Transparent" BorderThickness="0" Padding="0" ItemContainerStyle="{StaticResource NavItem}">
		    <TabControl.Template>
		      <ControlTemplate TargetType="TabControl">
		        <Grid>
		          <Grid.RowDefinitions><RowDefinition Height="56"/><RowDefinition Height="Auto"/><RowDefinition Height="Auto"/><RowDefinition Height="*"/></Grid.RowDefinitions>
		          <WrapPanel x:Name="Row" Grid.Row="1" Margin="22,2,20,8" IsItemsHost="True" KeyboardNavigation.TabNavigation="Once" KeyboardNavigation.DirectionalNavigation="Cycle"/>
		          <TextBlock x:Name="PageTitle" Grid.Row="2" Text="{Binding SelectedItem.Header.Text, RelativeSource={RelativeSource TemplatedParent}, FallbackValue=''}" Margin="36,8,70,6" FontFamily="{DynamicResource DisplayFont}" FontSize="36" Foreground="{DynamicResource TextBrush}"/>
		          <Border x:Name="Sheet" Grid.Row="3" CornerRadius="26,26,0,0" Background="{DynamicResource PanelBrush}"/>
		          <ContentPresenter x:Name="PART_SelectedContentHost" Grid.Row="3" Margin="16,16,12,0" ContentSource="SelectedContent"/>
		        </Grid>
		        <ControlTemplate.Triggers>
		          <DataTrigger Binding="{Binding SelectedItem.Uid, RelativeSource={RelativeSource Self}}" Value="home"><Setter TargetName="PageTitle" Property="Visibility" Value="Collapsed"/><Setter TargetName="Row" Property="Visibility" Value="Collapsed"/><Setter TargetName="Sheet" Property="Visibility" Value="Collapsed"/><Setter TargetName="PART_SelectedContentHost" Property="Margin" Value="0"/></DataTrigger>
		          <DataTrigger Binding="{Binding SelectedItem.Uid, RelativeSource={RelativeSource Self}}" Value="themes"><Setter TargetName="PageTitle" Property="Visibility" Value="Collapsed"/><Setter TargetName="PART_SelectedContentHost" Property="Margin" Value="0,16,0,0"/></DataTrigger>
		        </ControlTemplate.Triggers>
		      </ControlTemplate>
		    </TabControl.Template>
		    <TabItem Header="Темы">
		      <DockPanel>
		        <ListBox x:Name="ThemeList" DockPanel.Dock="Bottom" Height="222" Margin="36,0,0,0" Padding="0" Background="Transparent" BorderThickness="0" ItemContainerStyle="{StaticResource FanItem}"
		                 ScrollViewer.HorizontalScrollBarVisibility="Auto" ScrollViewer.VerticalScrollBarVisibility="Disabled" ScrollViewer.CanContentScroll="False">
		          <ListBox.ItemsPanel><ItemsPanelTemplate><StackPanel Orientation="Horizontal"/></ItemsPanelTemplate></ListBox.ItemsPanel>
		          <ListBox.Template><ControlTemplate TargetType="ListBox"><ScrollViewer x:Name="Strip" Focusable="False" VerticalScrollBarVisibility="Disabled" HorizontalScrollBarVisibility="Auto"><ItemsPresenter/></ScrollViewer></ControlTemplate></ListBox.Template>
		        </ListBox>
		        <DockPanel Margin="36,4,0,0">
		          <Border DockPanel.Dock="Bottom" Padding="0,8,28,0">
		            <WrapPanel>
		              <Button x:Name="ApplyButton" Content="Применить тему" Margin="0,0,8,6" Style="{DynamicResource PrimaryButton}" FontSize="14"/>
		              <Button x:Name="SaveCopyButton" Content="Сохранить как свою" Margin="0,0,8,6"/>
		              <Button x:Name="EditJsonButton" Content="Открыть JSON" Margin="0,0,8,6"/>
		              <Button x:Name="FolderButton" Content="Папка тем" Margin="0,0,0,6" Style="{DynamicResource QuietButton}"/>
		              <Button x:Name="ReloadButton" Content="Обновить список" Margin="0,0,0,6" Style="{DynamicResource QuietButton}"/>
		            </WrapPanel>
		          </Border>
		          <ScrollViewer VerticalScrollBarVisibility="Auto" Focusable="False">
		            <Grid Margin="0,4,36,4">
		              <Grid.ColumnDefinitions><ColumnDefinition Width="1.15*" MaxWidth="760"/><ColumnDefinition Width="28"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
		              <Viewbox Stretch="Uniform" HorizontalAlignment="Left" VerticalAlignment="Top">
		                <Border x:Name="PreviewDesktop" Width="640" Height="360" ClipToBounds="True">
		                  <Grid>
		                    <Border x:Name="PreviewWindow" Width="340" Height="196" HorizontalAlignment="Center" VerticalAlignment="Center" BorderThickness="1">
		                      <DockPanel>
		                        <Border x:Name="PreviewTitle" DockPanel.Dock="Top" Height="22"><TextBlock x:Name="PreviewTitleText" Text="Windows PowerShell" Margin="8,0" FontSize="10" VerticalAlignment="Center"/></Border>
		                        <TextBlock x:Name="PreviewTerminal" Margin="10,8" FontFamily="Consolas" FontSize="10"/>
		                      </DockPanel>
		                    </Border>
		                    <Border x:Name="PreviewTaskbar" Height="22" VerticalAlignment="Bottom"/>
		                    <Border x:Name="PreviewBar" Height="18" VerticalAlignment="Top">
		                      <Grid Margin="8,0">
		                        <TextBlock x:Name="PreviewBarLeft" HorizontalAlignment="Left" VerticalAlignment="Center" FontFamily="Consolas" FontSize="9"/>
		                        <TextBlock x:Name="PreviewBarCenter" HorizontalAlignment="Center" VerticalAlignment="Center" FontFamily="Consolas" FontSize="9"/>
		                        <TextBlock x:Name="PreviewBarRight" HorizontalAlignment="Right" VerticalAlignment="Center" FontFamily="Consolas" FontSize="9"/>
		                      </Grid>
		                    </Border>
		                    <Border x:Name="PreviewIsland" Width="100" Height="16" VerticalAlignment="Top" HorizontalAlignment="Center" Visibility="Collapsed">
		                      <Grid Margin="7,0">
		                        <TextBlock x:Name="PreviewIslandText" Text="12:45" FontSize="9" FontWeight="SemiBold" HorizontalAlignment="Center" VerticalAlignment="Center"/>
		                        <StackPanel x:Name="PreviewIslandBars" Orientation="Horizontal" HorizontalAlignment="Right" VerticalAlignment="Center"/>
		                      </Grid>
		                    </Border>
		                    <Border x:Name="PreviewDock" HorizontalAlignment="Center" VerticalAlignment="Bottom"><StackPanel x:Name="PreviewDockIcons" Orientation="Horizontal"/></Border>
		                  </Grid>
		                </Border>
		              </Viewbox>
		              <StackPanel Grid.Column="2">
		              <TextBlock x:Name="ThemeName" Margin="-1,0,40,2" FontFamily="{DynamicResource DisplayFont}" FontSize="40" TextWrapping="Wrap"/>
		              <TextBlock x:Name="ThemeDescription" Foreground="{DynamicResource SubTextBrush}" TextWrapping="Wrap" MaxWidth="620" HorizontalAlignment="Left"/>
		              <WrapPanel ItemWidth="152" Margin="0,16,-16,0">
		                <StackPanel Margin="0,0,16,14">
		                  <CheckBox x:Name="BarEnabledCheck" Content="Панель (polybar)" Margin="0,0,0,10"/>
		                  <ComboBox x:Name="BarPositionCombo"><ComboBoxItem Content="Сверху"/><ComboBoxItem Content="Снизу"/></ComboBox>
		                  <TextBlock Text="Панель задач:" Height="18" Margin="0,14,0,8"/>
		                  <ComboBox x:Name="TaskbarModeCombo"><ComboBoxItem Content="Обычная"/><ComboBoxItem Content="Автоскрытие"/><ComboBoxItem Content="Скрыта"/></ComboBox>
		                </StackPanel>
		                <StackPanel Margin="0,0,16,14">
		                  <CheckBox x:Name="DockEnabledCheck" Content="Док" Margin="0,0,0,10" ToolTip="Metamorph Dock: закреплённые и запущенные приложения, увеличение при наведении"/>
		                  <ComboBox x:Name="DockPositionCombo" Margin="0,0,0,6" ToolTip="Край экрана для дока"><ComboBoxItem Content="Снизу"/><ComboBoxItem Content="Слева"/><ComboBoxItem Content="Справа"/></ComboBox>
		                  <ComboBox x:Name="DockBehaviorCombo" Margin="0,0,0,6" ToolTip="Поведение дока">
		                    <ComboBoxItem Content="Всегда виден" ToolTip="Резервирует место у края, окна его не перекрывают"/>
		                    <ComboBoxItem Content="Автоскрытие" ToolTip="Появляется, когда курсор у края экрана"/>
		                    <ComboBoxItem Content="Уступает окнам" ToolTip="Прячется, только когда окно заходит на док (как intellihide)"/>
		                    <ComboBoxItem Content="Поверх окон" ToolTip="Всегда виден и не резервирует место"/>
		                  </ComboBox>
		                  <ComboBox x:Name="DockEffectCombo" ToolTip="Эффект при наведении"><ComboBoxItem Content="Увеличение"/><ComboBoxItem Content="Подъём"/><ComboBoxItem Content="Без эффекта"/></ComboBox>
		                </StackPanel>
		                <StackPanel Margin="0,0,16,14">
		                  <CheckBox x:Name="IslandEnabledCheck" Content="Остров" Margin="0,0,0,12" ToolTip="«Остров» вверху экрана: музыка с обложкой и визуализатором, громкость, раскладка, батарея"/>
		                  <CheckBox x:Name="TitleAccentCheck" Margin="0,0,0,12"><TextBlock Text="Акцент в заголовках окон" TextWrapping="Wrap"/></CheckBox>
		                  <CheckBox x:Name="TransparencyCheck"><TextBlock Text="Прозрачность Windows" TextWrapping="Wrap"/></CheckBox>
		                </StackPanel>
		              </WrapPanel>
		              </StackPanel>
		            </Grid>
		          </ScrollViewer>
		        </DockPanel>
		      </DockPanel>
		    </TabItem>
		    <TabItem x:Name="WallpaperTab" Header="Обои"/>
		    <TabItem x:Name="MascotTab" Header="Мета-тян"/>
		    <TabItem x:Name="EditorTab" Header="Редактор"/>
		    <TabItem x:Name="SettingsTab" Header="Настройки"/>
		    <TabItem x:Name="GalleryTab" Header="Галерея"/>
		  </TabControl>
		  <StackPanel x:Name="Places" Orientation="Horizontal" Margin="22,10,0,0" Height="42" HorizontalAlignment="Left" VerticalAlignment="Top"/>
		  <Button x:Name="ActivePlate" VerticalAlignment="Top" HorizontalAlignment="Right" Height="40" Margin="0,10,36,0" Padding="12,0,12,0" Style="{DynamicResource QuietButton}">
		    <StackPanel Orientation="Horizontal" VerticalAlignment="Center">
		      <StackPanel x:Name="ActiveSwatches" Orientation="Horizontal" Height="14" Margin="0,0,14,0"/>
		      <TextBlock x:Name="ActiveThemeText" Foreground="{DynamicResource TextBrush}" FontSize="13.5" FontWeight="SemiBold" VerticalAlignment="Center"/>
		    </StackPanel>
		  </Button>
		  <Border Grid.Row="1" Background="{DynamicResource PanelBrush}"><WrapPanel x:Name="SystemRow" Margin="26,8,28,12" Visibility="Collapsed">
		    <CheckBox x:Name="AutostartCheck" Content="Запуск вместе с Windows" Margin="10,0,16,0" VerticalAlignment="Center"/>
		    <Button x:Name="RestartButton" Content="Перезапустить Проводник" Style="{DynamicResource QuietButton}"/>
		    <Button x:Name="RestoreButton" Content="Вернуть исходный вид" Style="{DynamicResource QuietButton}" Foreground="{DynamicResource DangerBrush}"/>
		  </WrapPanel></Border>
		  <Border Grid.Row="2" Background="{DynamicResource PanelBrush}" Padding="36,9,28,10">
		    <Border.Style><Style TargetType="Border"><Style.Triggers><DataTrigger Binding="{Binding Text, ElementName=StatusText}" Value=""><Setter Property="Visibility" Value="Collapsed"/></DataTrigger></Style.Triggers></Style></Border.Style>
		    <TextBlock x:Name="StatusText" TextWrapping="Wrap" MaxHeight="54" Foreground="{DynamicResource SubTextBrush}"/>
		  </Border>
		</Grid>
		""";

	private Button ActivePlate = null!;

	private readonly Metamorph.App.Views.StageBackdrop _stage = new Metamorph.App.Views.StageBackdrop();

	private WrapPanel SystemRow = null!;

	private StackPanel Places = null!;

	// Последний открытый раздел каждого места: возврат ведёт туда, где человек был.
	private readonly System.Collections.Generic.Dictionary<string, TabItem> _lastIn = new System.Collections.Generic.Dictionary<string, TabItem>();

	private StackPanel ActiveSwatches = null!;

	private void InitializeComponent()
	{
		Title = "Metamorph";
		Width = 1180.0;
		Height = 760.0;
		MinWidth = 960.0;
		MinHeight = 640.0;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		UseLayoutRounding = true;
		AllowDrop = true;
		FontSize = 13.0;
		try
		{
			Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Metamorph;component/assets/metamorph.ico"));
		}
		catch (Exception ex)
		{
			Log.Warn("Окно: значок — " + ex.Message);
		}
		SetResourceReference(BackgroundProperty, "BaseBrush");
		SetResourceReference(ForegroundProperty, "TextBrush");
		SetResourceReference(FontFamilyProperty, "AppFontFamily");

		Grid root = (Grid)XamlReader.Parse(LayoutXaml);
		T Get<T>(string name) where T : class => (T)root.FindName(name);
		Tabs = Get<TabControl>(nameof(Tabs));
		ThemeList = Get<ListBox>(nameof(ThemeList));
		ThemeName = Get<TextBlock>(nameof(ThemeName));
		ThemeDescription = Get<TextBlock>(nameof(ThemeDescription));
		PreviewBarLeft = Get<TextBlock>(nameof(PreviewBarLeft));
		PreviewBarCenter = Get<TextBlock>(nameof(PreviewBarCenter));
		PreviewBarRight = Get<TextBlock>(nameof(PreviewBarRight));
		PreviewTitleText = Get<TextBlock>(nameof(PreviewTitleText));
		PreviewTerminal = Get<TextBlock>(nameof(PreviewTerminal));
		PreviewIslandText = Get<TextBlock>(nameof(PreviewIslandText));
		StatusText = Get<TextBlock>(nameof(StatusText));
		ActiveThemeText = Get<TextBlock>(nameof(ActiveThemeText));
		PreviewDesktop = Get<Border>(nameof(PreviewDesktop));
		PreviewBar = Get<Border>(nameof(PreviewBar));
		PreviewWindow = Get<Border>(nameof(PreviewWindow));
		PreviewTitle = Get<Border>(nameof(PreviewTitle));
		PreviewTaskbar = Get<Border>(nameof(PreviewTaskbar));
		PreviewIsland = Get<Border>(nameof(PreviewIsland));
		PreviewDock = Get<Border>(nameof(PreviewDock));
		PreviewIslandBars = Get<StackPanel>(nameof(PreviewIslandBars));
		PreviewDockIcons = Get<StackPanel>(nameof(PreviewDockIcons));
		ActiveSwatches = Get<StackPanel>(nameof(ActiveSwatches));
		BarEnabledCheck = Get<CheckBox>(nameof(BarEnabledCheck));
		DockEnabledCheck = Get<CheckBox>(nameof(DockEnabledCheck));
		IslandEnabledCheck = Get<CheckBox>(nameof(IslandEnabledCheck));
		TitleAccentCheck = Get<CheckBox>(nameof(TitleAccentCheck));
		TransparencyCheck = Get<CheckBox>(nameof(TransparencyCheck));
		AutostartCheck = Get<CheckBox>(nameof(AutostartCheck));
		BarPositionCombo = Get<ComboBox>(nameof(BarPositionCombo));
		TaskbarModeCombo = Get<ComboBox>(nameof(TaskbarModeCombo));
		DockPositionCombo = Get<ComboBox>(nameof(DockPositionCombo));
		DockBehaviorCombo = Get<ComboBox>(nameof(DockBehaviorCombo));
		DockEffectCombo = Get<ComboBox>(nameof(DockEffectCombo));
		ApplyButton = Get<Button>(nameof(ApplyButton));
		SaveCopyButton = Get<Button>(nameof(SaveCopyButton));
		EditJsonButton = Get<Button>(nameof(EditJsonButton));
		ActivePlate = Get<Button>(nameof(ActivePlate));
		Places = Get<StackPanel>(nameof(Places));
		SystemRow = Get<WrapPanel>(nameof(SystemRow));
		Get<ContentControl>("StageHost").Content = _stage;
		WallpaperTab = Get<TabItem>(nameof(WallpaperTab));
		MascotTab = Get<TabItem>(nameof(MascotTab));
		EditorTab = Get<TabItem>(nameof(EditorTab));
		SettingsTab = Get<TabItem>(nameof(SettingsTab));
		GalleryTab = Get<TabItem>(nameof(GalleryTab));
		ThemeList.SelectionChanged += ThemeList_SelectionChanged;
		// Выбранный образец раскрывается по высоте: докручиваем список, когда он уже раскрыт.
		DispatcherTimer settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(340.0) };
		settle.Tick += delegate
		{
			settle.Stop();
			(ThemeList.ItemContainerGenerator.ContainerFromItem(ThemeList.SelectedItem) as FrameworkElement)?.BringIntoView();
		};
		ThemeList.SelectionChanged += delegate
		{
			settle.Start();
		};
		ThemeList.IsVisibleChanged += delegate
		{
			settle.Start();
		};
		foreach (CheckBox check in new[] { BarEnabledCheck, DockEnabledCheck, IslandEnabledCheck, TitleAccentCheck, TransparencyCheck })
		{
			check.Checked += Option_Changed;
			check.Unchecked += Option_Changed;
		}
		foreach (ComboBox combo in new[] { BarPositionCombo, TaskbarModeCombo, DockPositionCombo, DockBehaviorCombo, DockEffectCombo })
		{
			combo.SelectionChanged += Option_Changed;
		}
		ApplyButton.Click += Apply_Click;
		SaveCopyButton.Click += SaveCopy_Click;
		EditJsonButton.Click += EditJson_Click;
		Get<Button>("RestoreButton").Click += Restore_Click;
		Get<Button>("RestartButton").Click += RestartExplorer_Click;
		Get<Button>("FolderButton").Click += OpenThemesFolder_Click;
		Get<Button>("ReloadButton").Click += Reload_Click;
		AutostartCheck.Checked += Autostart_Changed;
		AutostartCheck.Unchecked += Autostart_Changed;
		ActivePlate.Click += delegate
		{
			SelectSection("themes");
		};
		ActivePlate.ToolTip = Loc.T("Активная тема. Открыть список тем");
		Tabs.SelectionChanged += OnSectionChanged;
		Tabs.Loaded += delegate
		{
			ShowPlace();
		};
		// Колесо листает ленту афиш вбок.
		ThemeList.PreviewMouseWheel += delegate(object _, System.Windows.Input.MouseWheelEventArgs e)
		{
			if (ThemeList.Template?.FindName("Strip", ThemeList) is ScrollViewer strip)
			{
				strip.ScrollToHorizontalOffset(strip.HorizontalOffset - e.Delta);
				e.Handled = true;
			}
		};
		Content = root;
	}

	// Полоска палитры активной темы: настоящие цвета, в которые перекрашена система.
	private void ShowActiveSwatches(ThemeProfile? active)
	{
		_stage.Show(active);
		ActiveSwatches.Children.Clear();
		Palette? p = active?.Palette;
		if (p == null)
		{
			return;
		}
		foreach (string hex in new[] { p.Accent, p.Accent2, p.Green, p.Yellow, p.Red, p.Foreground, p.Muted, p.Surface })
		{
			ActiveSwatches.Children.Add(new CutBorder { Shape = CutShape.Slant, Width = 14.0, Margin = new Thickness(0.0, 0.0, -4.0, 0.0), Background = BrushFactory.Solid(hex) });
		}
		Reveal.Wipe(ActiveSwatches, 600.0);
	}

	private void OnSectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (!ReferenceEquals(e.OriginalSource, Tabs))
		{
			return;
		}
		Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
		{
			ShowPlace();
			Reveal.Wipe(Tabs.Template?.FindName("PART_SelectedContentHost", Tabs) as FrameworkElement, 300.0);
		}));
	}

	// Верхний ряд: четыре места крупными словами. Под ним разделы только выбранного места.
	private void ShowPlace()
	{
		try
		{
			if (Tabs.SelectedItem is not TabItem now || Nav.GetGroup(now) is not string place)
			{
				return;
			}
			StackPanel places = Places;
			_lastIn[place] = now;
			System.Collections.Generic.List<string> names = new System.Collections.Generic.List<string>();
			foreach (object o in Tabs.Items)
			{
				if (o is TabItem item && Nav.GetGroup(item) is string g)
				{
					item.Visibility = g == place ? Visibility.Visible : Visibility.Collapsed;
					if (!names.Contains(g))
					{
						names.Add(g);
						_lastIn.TryAdd(g, item);
					}
				}
			}
			if (places.Children.Count != names.Count)
			{
				places.Children.Clear();
				foreach (string name in names)
				{
					TextBlock word = new TextBlock { Text = name, FontSize = 18.0, VerticalAlignment = VerticalAlignment.Center };
					word.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
					Button go = new Button { Content = word, Tag = name, Padding = new Thickness(14.0, 6.0, 14.0, 8.0), Margin = new Thickness(0.0) };
					go.SetResourceReference(StyleProperty, "QuietButton");
					System.Windows.Automation.AutomationProperties.SetName(go, name);
					go.Click += delegate
					{
						Tabs.SelectedItem = _lastIn[name];
					};
					places.Children.Add(go);
				}
			}
			foreach (Button go in places.Children)
			{
				((TextBlock)go.Content).SetResourceReference(TextBlock.ForegroundProperty, (string)go.Tag == place ? "TextBrush" : "SubTextBrush");
			}
			bool home = now.Uid == "home";
			ActivePlate.Visibility = home ? Visibility.Collapsed : Visibility.Visible;
			SystemRow.Visibility = now.Uid is "settings" or "cleaner" or "guard" ? Visibility.Visible : Visibility.Collapsed;
			Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
			{
				double edge = Tabs.Template.FindName("Sheet", Tabs) is Border sheet && sheet.IsVisible ? sheet.TranslatePoint(new Point(0.0, 0.0), _stage).Y : 0.0;
				_stage.MoveTo(home ? 0.0 : edge + 44.0);
				HideRepeatedTitle(now);
			}));
		}
		catch (Exception ex)
		{
			Log.Warn("Окно: места — " + ex.Message);
		}
	}

	// Название раздела уже написано крупно над листом: такой же заголовок внутри страницы не нужен.
	private static void HideRepeatedTitle(TabItem now)
	{
		string title = Metamorph.App.Views.Ui.Plain(now.Header?.ToString() ?? "");
		bool Look(DependencyObject node, int depth)
		{
			for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node) && depth < 14; i++)
			{
				DependencyObject child = VisualTreeHelper.GetChild(node, i);
				if (child is TextBlock t && ReferenceEquals(t.Style, Application.Current.TryFindResource("SectionHeader")))
				{
					if (t.Text.Trim().StartsWith(title, StringComparison.CurrentCultureIgnoreCase))
					{
						t.Visibility = Visibility.Collapsed;
					}
					return true;
				}
				if (Look(child, depth + 1))
				{
					return true;
				}
			}
			return false;
		}
		if (now.Content is DependencyObject page && title.Length > 0 && now.Uid != "settings")
		{
			Look(page, 0);
		}
	}
}
