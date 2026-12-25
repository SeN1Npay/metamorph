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
		      <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
		      <Setter Property="Cursor" Value="Hand"/>
		      <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
		      <Setter Property="Template">
		        <Setter.Value>
		          <ControlTemplate TargetType="TabItem">
		            <StackPanel>
		              <TextBlock x:Name="Group" Text="{Binding Path=(mm:Nav.Group), RelativeSource={RelativeSource TemplatedParent}}" Margin="22,15,0,5" FontSize="12" Foreground="{DynamicResource SubTextBrush}" Opacity="0.75"/>
		              <Grid x:Name="Row" Height="33" Background="Transparent">
		                <mm:CutBorder x:Name="Hover" Shape="Blade" Cut="12" Margin="0,0,14,0" Background="{DynamicResource CardHoverBrush}" RenderTransformOrigin="0,0.5">
		                  <mm:CutBorder.RenderTransform><ScaleTransform x:Name="HoverX" ScaleX="0"/></mm:CutBorder.RenderTransform>
		                </mm:CutBorder>
		                <mm:CutBorder x:Name="Focus" Shape="Blade" Cut="12" Margin="0,0,14,0" BorderThickness="1" BorderBrush="{DynamicResource TextBrush}" Visibility="Collapsed"/>
		                <ContentPresenter x:Name="Head" ContentSource="Header" Margin="22,0,0,0" VerticalAlignment="Center" TextElement.FontSize="13.5" TextElement.Foreground="{DynamicResource SubTextBrush}"/>
		              </Grid>
		            </StackPanel>
		            <ControlTemplate.Triggers>
		              <Trigger Property="mm:Nav.Group" Value="{x:Null}"><Setter TargetName="Group" Property="Visibility" Value="Collapsed"/></Trigger>
		              <Trigger SourceName="Row" Property="IsMouseOver" Value="True">
		                <Setter TargetName="Head" Property="TextElement.Foreground" Value="{DynamicResource TextBrush}"/>
		                <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="HoverX" Storyboard.TargetProperty="ScaleX" To="1" Duration="0:0:0.22"><DoubleAnimation.EasingFunction><QuarticEase EasingMode="EaseOut"/></DoubleAnimation.EasingFunction></DoubleAnimation></Storyboard></BeginStoryboard></Trigger.EnterActions>
		                <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="HoverX" Storyboard.TargetProperty="ScaleX" To="0" Duration="0:0:0.16"/></Storyboard></BeginStoryboard></Trigger.ExitActions>
		              </Trigger>
		              <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Focus" Property="Visibility" Value="Visible"/></Trigger>
		              <Trigger Property="IsSelected" Value="True">
		                <Setter TargetName="Head" Property="TextElement.Foreground" Value="{DynamicResource AccentTextBrush}"/>
		                <Setter TargetName="Head" Property="TextElement.FontWeight" Value="SemiBold"/>
		                <Setter TargetName="Hover" Property="Visibility" Value="Hidden"/>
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
		            <Grid x:Name="Fan" Height="46" Margin="0,0,26,3" Background="Transparent">
		              <Grid.RenderTransform><TranslateTransform x:Name="Out"/></Grid.RenderTransform>
		              <Grid.ColumnDefinitions><ColumnDefinition Width="*"/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
		              <mm:CutBorder Shape="Blade" Cut="17" Background="{Binding Swatches[0]}"/>
		              <mm:CutBorder x:Name="Edge" Grid.ColumnSpan="2" Shape="Blade" Cut="17" BorderThickness="1" BorderBrush="{DynamicResource LineBrush}" Panel.ZIndex="2"/>
		              <StackPanel Margin="16,0,20,0" VerticalAlignment="Center">
		                <TextBlock x:Name="Title" Text="{Binding Name}" Foreground="{Binding Swatches[2]}" FontFamily="{DynamicResource DisplayFont}" FontStretch="SemiCondensed" FontSize="16" TextTrimming="CharacterEllipsis"/>
		              </StackPanel>
		              <StackPanel Grid.Column="1" Orientation="Horizontal" Margin="-17,0,0,0">
		                <mm:CutBorder Shape="Slant" Cut="17" Width="26" Background="{Binding Swatches[3]}"/>
		                <mm:CutBorder Shape="Slant" Cut="17" Width="26" Margin="-17,0,0,0" Background="{Binding Swatches[4]}"/>
		                <mm:CutBorder Shape="Slant" Cut="17" Width="26" Margin="-17,0,0,0" Background="{Binding Swatches[6]}"/>
		                <mm:CutBorder Shape="Slant" Cut="17" Width="84" Margin="-17,0,0,0" Background="{Binding PreviewBrush}"/>
		              </StackPanel>
		            </Grid>
		            <ControlTemplate.Triggers>
		              <MultiTrigger>
		                <MultiTrigger.Conditions><Condition Property="IsMouseOver" Value="True"/><Condition Property="IsSelected" Value="False"/></MultiTrigger.Conditions>
		                <Setter TargetName="Edge" Property="BorderBrush" Value="{DynamicResource SubTextBrush}"/>
		              </MultiTrigger>
		              <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Edge" Property="BorderBrush" Value="{DynamicResource TextBrush}"/></Trigger>
		              <Trigger Property="IsSelected" Value="True">
		                <Setter TargetName="Edge" Property="BorderBrush" Value="{DynamicResource AccentBrush}"/>
		                <Setter TargetName="Edge" Property="BorderThickness" Value="2"/>
		                <Setter TargetName="Title" Property="FontWeight" Value="SemiBold"/>
		                <Trigger.EnterActions><BeginStoryboard><Storyboard>
		                  <DoubleAnimation Storyboard.TargetName="Fan" Storyboard.TargetProperty="Height" To="70" Duration="0:0:0.3"><DoubleAnimation.EasingFunction><BackEase EasingMode="EaseOut" Amplitude="0.35"/></DoubleAnimation.EasingFunction></DoubleAnimation>
		                  <DoubleAnimation Storyboard.TargetName="Out" Storyboard.TargetProperty="X" To="18" Duration="0:0:0.3"><DoubleAnimation.EasingFunction><BackEase EasingMode="EaseOut" Amplitude="0.35"/></DoubleAnimation.EasingFunction></DoubleAnimation>
		                </Storyboard></BeginStoryboard></Trigger.EnterActions>
		                <Trigger.ExitActions><BeginStoryboard><Storyboard>
		                  <DoubleAnimation Storyboard.TargetName="Fan" Storyboard.TargetProperty="Height" To="46" Duration="0:0:0.2"/>
		                  <DoubleAnimation Storyboard.TargetName="Out" Storyboard.TargetProperty="X" To="0" Duration="0:0:0.2"/>
		                </Storyboard></BeginStoryboard></Trigger.ExitActions>
		              </Trigger>
		            </ControlTemplate.Triggers>
		          </ControlTemplate>
		        </Setter.Value>
		      </Setter>
		    </Style>
		  </Grid.Resources>
		  <Grid.RowDefinitions><RowDefinition Height="*"/><RowDefinition Height="Auto"/></Grid.RowDefinitions>
		  <Grid.ColumnDefinitions><ColumnDefinition Width="216"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
		  <Border Grid.RowSpan="2" Background="{DynamicResource PanelBrush}"/>
		  <TabControl x:Name="Tabs" Grid.ColumnSpan="2" Background="Transparent" BorderThickness="0" Padding="0" ItemContainerStyle="{StaticResource NavItem}">
		    <TabControl.Template>
		      <ControlTemplate TargetType="TabControl">
		        <Grid>
		          <Grid.ColumnDefinitions><ColumnDefinition Width="216"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
		          <ScrollViewer Margin="0,84,0,118" VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled" Focusable="False">
		            <Grid x:Name="NavHost">
		              <mm:CutBorder x:Name="NavMark" Shape="Blade" Cut="12" Height="33" Margin="0,0,8,0" VerticalAlignment="Top" Background="{DynamicResource AccentBrush}" Opacity="0"/>
		              <StackPanel IsItemsHost="True" KeyboardNavigation.TabNavigation="Once" KeyboardNavigation.DirectionalNavigation="Cycle"/>
		            </Grid>
		          </ScrollViewer>
		          <Grid Grid.Column="1">
		            <Grid.RowDefinitions><RowDefinition Height="Auto"/><RowDefinition Height="*"/></Grid.RowDefinitions>
		            <TextBlock x:Name="PageTitle" Text="{Binding SelectedItem.Header.Text, RelativeSource={RelativeSource TemplatedParent}, FallbackValue=''}" Margin="30,14,70,6" FontFamily="{DynamicResource DisplayFont}" FontStretch="SemiCondensed" FontWeight="SemiBold" FontSize="30" Foreground="{DynamicResource TextBrush}"/>
		            <ContentPresenter x:Name="PART_SelectedContentHost" Grid.Row="1" ContentSource="SelectedContent"/>
		          </Grid>
		        </Grid>
		        <ControlTemplate.Triggers>
		          <DataTrigger Binding="{Binding SelectedItem.Uid, RelativeSource={RelativeSource Self}}" Value="home"><Setter TargetName="PageTitle" Property="Visibility" Value="Collapsed"/></DataTrigger>
		          <DataTrigger Binding="{Binding SelectedItem.Uid, RelativeSource={RelativeSource Self}}" Value="themes"><Setter TargetName="PageTitle" Property="Visibility" Value="Collapsed"/></DataTrigger>
		        </ControlTemplate.Triggers>
		      </ControlTemplate>
		    </TabControl.Template>
		    <TabItem Header="Темы">
		      <Grid>
		        <Grid.ColumnDefinitions><ColumnDefinition Width="326"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
		        <DockPanel>
		        <StackPanel DockPanel.Dock="Bottom" Orientation="Horizontal" Margin="6,8,0,14">
		          <Button x:Name="FolderButton" Content="Папка тем" Style="{DynamicResource QuietButton}"/>
		          <Button x:Name="ReloadButton" Content="Обновить список" Style="{DynamicResource QuietButton}"/>
		        </StackPanel>
		        <ListBox x:Name="ThemeList" Margin="0,16,0,0" Padding="0" Background="Transparent" BorderThickness="0" ItemContainerStyle="{StaticResource FanItem}"
		                 ScrollViewer.HorizontalScrollBarVisibility="Disabled" ScrollViewer.CanContentScroll="False">
		          <ListBox.Template><ControlTemplate TargetType="ListBox"><ScrollViewer Focusable="False" VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled"><ItemsPresenter Margin="0,0,0,16"/></ScrollViewer></ControlTemplate></ListBox.Template>
		        </ListBox>
		        </DockPanel>
		        <DockPanel Grid.Column="1" Margin="18,0,0,0">
		          <Border DockPanel.Dock="Bottom" BorderBrush="{DynamicResource LineBrush}" BorderThickness="0,1,0,0" Padding="0,14,28,16">
		            <DockPanel LastChildFill="False">
		              <Button x:Name="ApplyButton" Content="Применить тему" Style="{DynamicResource PrimaryButton}" FontSize="14"/>
		              <Button x:Name="SaveCopyButton" Content="Сохранить как свою"/>
		              <Button x:Name="EditJsonButton" Content="Открыть JSON"/>
		            </DockPanel>
		          </Border>
		          <ScrollViewer VerticalScrollBarVisibility="Auto" Focusable="False">
		            <StackPanel Margin="0,16,28,12">
		              <TextBlock x:Name="ThemeName" Margin="-2,0,48,0" FontFamily="{DynamicResource DisplayFont}" FontStretch="SemiCondensed" FontWeight="SemiBold" FontSize="42" TextTrimming="CharacterEllipsis"/>
		              <TextBlock x:Name="ThemeDescription" Foreground="{DynamicResource SubTextBrush}" TextWrapping="Wrap" Margin="0,0,0,14" MaxWidth="620" HorizontalAlignment="Left"/>
		              <Viewbox Stretch="Uniform" HorizontalAlignment="Left" MaxHeight="560">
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
		              <UniformGrid Columns="4" Margin="0,18,-16,0">
		                <StackPanel Margin="0,0,16,0">
		                  <CheckBox x:Name="BarEnabledCheck" Content="Панель (polybar)" Margin="0,0,0,10"/>
		                  <ComboBox x:Name="BarPositionCombo"><ComboBoxItem Content="Сверху"/><ComboBoxItem Content="Снизу"/></ComboBox>
		                </StackPanel>
		                <StackPanel Margin="0,0,16,0">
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
		                <StackPanel Margin="0,0,16,0">
		                  <TextBlock Text="Панель задач:" Height="18" Margin="0,0,0,10"/>
		                  <ComboBox x:Name="TaskbarModeCombo"><ComboBoxItem Content="Обычная"/><ComboBoxItem Content="Автоскрытие"/><ComboBoxItem Content="Скрыта"/></ComboBox>
		                </StackPanel>
		                <StackPanel Margin="0,0,16,0">
		                  <CheckBox x:Name="IslandEnabledCheck" Content="Остров" Margin="0,0,0,12" ToolTip="«Остров» вверху экрана: музыка с обложкой и визуализатором, громкость, раскладка, батарея"/>
		                  <CheckBox x:Name="TitleAccentCheck" Margin="0,0,0,12"><TextBlock Text="Акцент в заголовках окон" TextWrapping="Wrap"/></CheckBox>
		                  <CheckBox x:Name="TransparencyCheck"><TextBlock Text="Прозрачность Windows" TextWrapping="Wrap"/></CheckBox>
		                </StackPanel>
		              </UniformGrid>
		            </StackPanel>
		          </ScrollViewer>
		        </DockPanel>
		      </Grid>
		    </TabItem>
		    <TabItem x:Name="WallpaperTab" Header="Обои"/>
		    <TabItem x:Name="MascotTab" Header="Мета-тян"/>
		    <TabItem x:Name="EditorTab" Header="Редактор"/>
		    <TabItem x:Name="SettingsTab" Header="Настройки"/>
		    <TabItem x:Name="GalleryTab" Header="Галерея"/>
		  </TabControl>
		  <Button x:Name="ActivePlate" VerticalAlignment="Top" Height="72" Margin="0,8,0,0" Padding="22,0,12,0" Style="{DynamicResource QuietButton}" HorizontalContentAlignment="Stretch">
		    <StackPanel VerticalAlignment="Center">
		      <TextBlock x:Name="ActiveThemeText" Foreground="{DynamicResource TextBrush}" FontFamily="{DynamicResource DisplayFont}" FontStretch="SemiCondensed" FontWeight="SemiBold" FontSize="20" TextTrimming="CharacterEllipsis"/>
		      <StackPanel x:Name="ActiveSwatches" Orientation="Horizontal" Height="13" Margin="0,6,0,0"/>
		    </StackPanel>
		  </Button>
		  <StackPanel Grid.RowSpan="2" VerticalAlignment="Bottom" Margin="12,0,12,12">
		    <CheckBox x:Name="AutostartCheck" Content="Запуск вместе с Windows" Margin="10,0,0,8" Foreground="{DynamicResource SubTextBrush}"/>
		    <Button x:Name="RestartButton" Content="Перезапустить Проводник" Style="{DynamicResource QuietButton}"/>
		    <Button x:Name="RestoreButton" Content="Вернуть исходный вид" Style="{DynamicResource QuietButton}" Foreground="{DynamicResource DangerBrush}"/>
		  </StackPanel>
		  <Border Grid.Row="1" Grid.Column="1" BorderBrush="{DynamicResource LineBrush}" BorderThickness="0,1,0,0" Padding="30,9,28,10">
		    <Border.Style><Style TargetType="Border"><Style.Triggers><DataTrigger Binding="{Binding Text, ElementName=StatusText}" Value=""><Setter Property="Visibility" Value="Collapsed"/></DataTrigger></Style.Triggers></Style></Border.Style>
		    <TextBlock x:Name="StatusText" TextWrapping="Wrap" MaxHeight="54" Foreground="{DynamicResource SubTextBrush}"/>
		  </Border>
		</Grid>
		""";

	private Button ActivePlate = null!;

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
		Tabs.SizeChanged += delegate
		{
			MoveNavMark(animate: false);
		};
		Content = root;
	}

	// Полоска палитры активной темы: настоящие цвета, в которые перекрашена система.
	private void ShowActiveSwatches(ThemeProfile? active)
	{
		ActiveSwatches.Children.Clear();
		Palette? p = active?.Palette;
		if (p == null)
		{
			return;
		}
		foreach (string hex in new[] { p.Accent, p.Accent2, p.Green, p.Yellow, p.Red, p.Foreground, p.Muted, p.Surface })
		{
			ActiveSwatches.Children.Add(new CutBorder { Shape = CutShape.Slant, Cut = 5.0, Width = 23.0, Margin = new Thickness(0.0, 0.0, -3.0, 0.0), Background = BrushFactory.Solid(hex) });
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
			MoveNavMark(animate: true);
			Reveal.Wipe(Tabs.Template?.FindName("PART_SelectedContentHost", Tabs) as FrameworkElement, 300.0);
		}));
	}

	// Метка раздела переезжает к выбранному пункту и по дороге вытягивается, поэтому видно, откуда она ушла.
	private void MoveNavMark(bool animate)
	{
		try
		{
			if (Tabs.Template?.FindName("NavMark", Tabs) is not CutBorder mark || Tabs.Template.FindName("NavHost", Tabs) is not Grid host
				|| Tabs.SelectedItem is not TabItem item || item.Template?.FindName("Row", item) is not FrameworkElement row || !row.IsVisible)
			{
				return;
			}
			double to = row.TranslatePoint(new Point(0.0, 0.0), host).Y;
			double from = mark.Margin.Top;
			double height = row.ActualHeight;
			bool first = mark.Opacity < 1.0;
			mark.Opacity = 1.0;
			if (!animate || first || Motion.Reduced || Math.Abs(to - from) < 1.0)
			{
				mark.BeginAnimation(MarginProperty, null);
				mark.BeginAnimation(HeightProperty, null);
				mark.Margin = new Thickness(0.0, to, 8.0, 0.0);
				mark.Height = height;
				return;
			}
			double span = Math.Min(Math.Abs(to - from), 70.0);
			Duration time = new Duration(TimeSpan.FromMilliseconds(300.0));
			mark.BeginAnimation(MarginProperty, new ThicknessAnimation(new Thickness(0.0, to, 8.0, 0.0), time) { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } });
			DoubleAnimationUsingKeyFrames stretch = new DoubleAnimationUsingKeyFrames { Duration = time };
			stretch.KeyFrames.Add(new EasingDoubleKeyFrame(height + span * 0.35, KeyTime.FromPercent(0.25), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
			stretch.KeyFrames.Add(new EasingDoubleKeyFrame(height, KeyTime.FromPercent(1.0), new QuarticEase { EasingMode = EasingMode.EaseOut }));
			mark.BeginAnimation(HeightProperty, stretch);
		}
		catch (Exception ex)
		{
			Log.Warn("Окно: метка раздела — " + ex.Message);
		}
	}
}
