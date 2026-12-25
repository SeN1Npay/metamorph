using System;
using System.Windows;
using System.Windows.Markup;
using Metamorph.Core.Services;

namespace Metamorph.App.Infrastructure;

// Дизайн-система «Сцена»: шаблоны всех стандартных контролов. Подключается после styles/appstyles и перекрывает его
// (исходный XAML утерян). Правила: один угол среза, прямые края, цвет только из активной темы, см. docs/design-system.md.
// Цвета берутся из ключей appstyles через DynamicResource.
internal static class ModernStyles
{
	private const string Xaml = """
		<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
		                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
		                    xmlns:mm="clr-namespace:Metamorph.App.Infrastructure;assembly=Metamorph">
		  <FontFamily x:Key="DisplayFont">Bahnschrift, Segoe UI</FontFamily>
		  <SolidColorBrush x:Key="CardHoverBrush" Color="#262637"/>
		  <SolidColorBrush x:Key="LineBrush" Color="#26263A"/>
		  <SolidColorBrush x:Key="Accent2Brush" Color="#89B4FA"/>
		  <SolidColorBrush x:Key="AccentSoftBrush" Color="#33CBA6F7"/>

		  <Style TargetType="Button">
		    <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
		    <Setter Property="Background" Value="{DynamicResource CardBrush}"/>
		    <Setter Property="BorderBrush" Value="{DynamicResource BorderBrush}"/>
		    <Setter Property="BorderThickness" Value="1"/>
		    <Setter Property="Padding" Value="14,7,16,8"/>
		    <Setter Property="Margin" Value="0,0,8,0"/>
		    <Setter Property="Cursor" Value="Hand"/>
		    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
		    <Setter Property="HorizontalContentAlignment" Value="Center"/>
		    <Setter Property="VerticalContentAlignment" Value="Center"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="Button">
		          <Grid SnapsToDevicePixels="True">
		            <mm:CutBorder x:Name="Chrome" Cut="8" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}"/>
		            <mm:CutBorder x:Name="Sweep" Cut="8" Background="{DynamicResource TextBrush}" Opacity="0" RenderTransformOrigin="0,0.5">
		              <mm:CutBorder.RenderTransform><ScaleTransform x:Name="SweepX"/></mm:CutBorder.RenderTransform>
		            </mm:CutBorder>
		            <ContentPresenter x:Name="Text" Margin="{TemplateBinding Padding}" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="{TemplateBinding VerticalContentAlignment}" RecognizesAccessKey="True">
		              <ContentPresenter.RenderTransform><TranslateTransform x:Name="Press"/></ContentPresenter.RenderTransform>
		            </ContentPresenter>
		          </Grid>
		          <ControlTemplate.Triggers>
		            <Trigger Property="IsMouseOver" Value="True">
		              <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Sweep" Storyboard.TargetProperty="Opacity" To="0.13" Duration="0:0:0.24"><DoubleAnimation.EasingFunction><QuarticEase EasingMode="EaseOut"/></DoubleAnimation.EasingFunction></DoubleAnimation></Storyboard></BeginStoryboard></Trigger.EnterActions>
		              <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Sweep" Storyboard.TargetProperty="Opacity" To="0" Duration="0:0:0.16"/></Storyboard></BeginStoryboard></Trigger.ExitActions>
		            </Trigger>
		            <Trigger Property="IsPressed" Value="True">
		              <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Press" Storyboard.TargetProperty="Y" To="2" Duration="0:0:0.05"/></Storyboard></BeginStoryboard></Trigger.EnterActions>
		              <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Press" Storyboard.TargetProperty="Y" To="0" Duration="0:0:0.2"><DoubleAnimation.EasingFunction><BackEase EasingMode="EaseOut" Amplitude="0.6"/></DoubleAnimation.EasingFunction></DoubleAnimation></Storyboard></BeginStoryboard></Trigger.ExitActions>
		            </Trigger>
		            <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Chrome" Property="BorderBrush" Value="{DynamicResource AccentBrush}"/></Trigger>
		            <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger>
		          </ControlTemplate.Triggers>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		  </Style>

		  <Style x:Key="PrimaryButton" TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
		    <Setter Property="Foreground" Value="{DynamicResource AccentTextBrush}"/>
		    <Setter Property="Background" Value="{DynamicResource AccentBrush}"/>
		    <Setter Property="BorderThickness" Value="0"/>
		    <Setter Property="FontWeight" Value="SemiBold"/>
		    <Setter Property="Padding" Value="22,8,22,9"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="Button">
		          <Grid SnapsToDevicePixels="True">
		            <mm:CutBorder x:Name="Chrome" Shape="Blade" Cut="13" Background="{TemplateBinding Background}"/>
		            <mm:CutBorder x:Name="Sweep" Shape="Blade" Cut="13" Background="{DynamicResource AccentTextBrush}" Opacity="0" RenderTransformOrigin="0,0.5">
		              <mm:CutBorder.RenderTransform><ScaleTransform x:Name="SweepX"/></mm:CutBorder.RenderTransform>
		            </mm:CutBorder>
		            <mm:CutBorder x:Name="Focus" Shape="Blade" Cut="13" BorderBrush="{DynamicResource TextBrush}" BorderThickness="2" Visibility="Collapsed"/>
		            <ContentPresenter Margin="{TemplateBinding Padding}" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="Center" RecognizesAccessKey="True">
		              <ContentPresenter.RenderTransform><TranslateTransform x:Name="Press"/></ContentPresenter.RenderTransform>
		            </ContentPresenter>
		          </Grid>
		          <ControlTemplate.Triggers>
		            <Trigger Property="IsMouseOver" Value="True">
		              <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Sweep" Storyboard.TargetProperty="Opacity" To="0.13" Duration="0:0:0.28"><DoubleAnimation.EasingFunction><QuarticEase EasingMode="EaseOut"/></DoubleAnimation.EasingFunction></DoubleAnimation></Storyboard></BeginStoryboard></Trigger.EnterActions>
		              <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Sweep" Storyboard.TargetProperty="Opacity" To="0" Duration="0:0:0.18"/></Storyboard></BeginStoryboard></Trigger.ExitActions>
		            </Trigger>
		            <Trigger Property="IsPressed" Value="True">
		              <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Press" Storyboard.TargetProperty="Y" To="2" Duration="0:0:0.05"/></Storyboard></BeginStoryboard></Trigger.EnterActions>
		              <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Press" Storyboard.TargetProperty="Y" To="0" Duration="0:0:0.22"><DoubleAnimation.EasingFunction><BackEase EasingMode="EaseOut" Amplitude="0.6"/></DoubleAnimation.EasingFunction></DoubleAnimation></Storyboard></BeginStoryboard></Trigger.ExitActions>
		            </Trigger>
		            <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Focus" Property="Visibility" Value="Visible"/></Trigger>
		            <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger>
		          </ControlTemplate.Triggers>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		  </Style>

		  <Style x:Key="QuietButton" TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
		    <Setter Property="Background" Value="Transparent"/>
		    <Setter Property="BorderBrush" Value="Transparent"/>
		    <Setter Property="Foreground" Value="{DynamicResource SubTextBrush}"/>
		    <Setter Property="Padding" Value="10,6"/>
		    <Setter Property="Margin" Value="0"/>
		    <Setter Property="HorizontalContentAlignment" Value="Left"/>
		  </Style>

		  <Style x:Key="SectionHeader" TargetType="TextBlock">
		    <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
		    <Setter Property="FontFamily" Value="{DynamicResource DisplayFont}"/>
		    <Setter Property="FontSize" Value="18"/>
		    <Setter Property="FontWeight" Value="SemiBold"/>
		    <Setter Property="FontStretch" Value="SemiCondensed"/>
		    <Setter Property="Margin" Value="0,18,0,8"/>
		  </Style>

		  <Style x:Key="MmListItem" TargetType="ListBoxItem">
		    <Setter Property="Cursor" Value="Hand"/>
		    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
		    <Setter Property="Template"><Setter.Value>
		      <ControlTemplate TargetType="ListBoxItem">
		        <Grid Height="31" Background="Transparent">
		          <mm:CutBorder x:Name="Bd" Shape="Blade" Cut="11" Margin="0,0,8,0"/>
		          <ContentPresenter x:Name="Cp" Margin="14,0,20,0" VerticalAlignment="Center" TextElement.Foreground="{DynamicResource SubTextBrush}"/>
		        </Grid>
		        <ControlTemplate.Triggers>
		          <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Bd" Property="Background" Value="{DynamicResource CardHoverBrush}"/><Setter TargetName="Cp" Property="TextElement.Foreground" Value="{DynamicResource TextBrush}"/></Trigger>
		          <Trigger Property="IsSelected" Value="True"><Setter TargetName="Bd" Property="Background" Value="{DynamicResource AccentSoftBrush}"/><Setter TargetName="Cp" Property="TextElement.Foreground" Value="{DynamicResource AccentBrush}"/></Trigger>
		          <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Bd" Property="BorderBrush" Value="{DynamicResource AccentBrush}"/><Setter TargetName="Bd" Property="BorderThickness" Value="1"/></Trigger>
		        </ControlTemplate.Triggers>
		      </ControlTemplate>
		    </Setter.Value></Setter>
		  </Style>
		  <Style x:Key="MmField" TargetType="Control">
		    <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
		    <Setter Property="Background" Value="{DynamicResource CardBrush}"/>
		    <Setter Property="BorderBrush" Value="{DynamicResource BorderBrush}"/>
		    <Setter Property="BorderThickness" Value="1"/>
		    <Setter Property="Padding" Value="8,6"/>
		    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
		    <Setter Property="VerticalContentAlignment" Value="Center"/>
		  </Style>
		  <Style TargetType="TextBox" BasedOn="{StaticResource MmField}">
		    <Setter Property="CaretBrush" Value="{DynamicResource AccentBrush}"/>
		    <Setter Property="SelectionBrush" Value="{DynamicResource AccentBrush}"/>
		    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="TextBox"><Grid SnapsToDevicePixels="True">
		      <mm:CutBorder x:Name="Bd" Cut="9" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}"/>
		      <ScrollViewer x:Name="PART_ContentHost" Margin="{TemplateBinding Padding}" VerticalAlignment="{TemplateBinding VerticalContentAlignment}" Focusable="False" Background="Transparent"/>
		      <Border Height="2" Margin="12,0" VerticalAlignment="Bottom" Background="{DynamicResource AccentBrush}" RenderTransformOrigin="0,0.5"><Border.RenderTransform><ScaleTransform x:Name="Line" ScaleX="0"/></Border.RenderTransform></Border>
		    </Grid><ControlTemplate.Triggers>
		      <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Bd" Property="BorderBrush" Value="{DynamicResource SubTextBrush}"/></Trigger>
		      <Trigger Property="IsKeyboardFocused" Value="True">
		        <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Line" Storyboard.TargetProperty="ScaleX" To="1" Duration="0:0:0.26"><DoubleAnimation.EasingFunction><QuarticEase EasingMode="EaseOut"/></DoubleAnimation.EasingFunction></DoubleAnimation></Storyboard></BeginStoryboard></Trigger.EnterActions>
		        <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Line" Storyboard.TargetProperty="ScaleX" To="0" Duration="0:0:0.16"/></Storyboard></BeginStoryboard></Trigger.ExitActions>
		      </Trigger>
		      <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger>
		    </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
		    <Style.Triggers><Trigger Property="AcceptsReturn" Value="True"><Setter Property="VerticalContentAlignment" Value="Top"/></Trigger></Style.Triggers>
		  </Style>
		  <Style TargetType="PasswordBox" BasedOn="{StaticResource MmField}">
		    <Setter Property="CaretBrush" Value="{DynamicResource AccentBrush}"/>
		    <Setter Property="SelectionBrush" Value="{DynamicResource AccentBrush}"/>
		    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="PasswordBox"><Grid SnapsToDevicePixels="True">
		      <mm:CutBorder x:Name="Bd" Cut="9" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}"/>
		      <ScrollViewer x:Name="PART_ContentHost" Margin="{TemplateBinding Padding}" VerticalAlignment="{TemplateBinding VerticalContentAlignment}" Focusable="False" Background="Transparent"/>
		      <Border Height="2" Margin="12,0" VerticalAlignment="Bottom" Background="{DynamicResource AccentBrush}" RenderTransformOrigin="0,0.5"><Border.RenderTransform><ScaleTransform x:Name="Line" ScaleX="0"/></Border.RenderTransform></Border>
		    </Grid><ControlTemplate.Triggers>
		      <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Bd" Property="BorderBrush" Value="{DynamicResource SubTextBrush}"/></Trigger>
		      <Trigger Property="IsKeyboardFocused" Value="True">
		        <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Line" Storyboard.TargetProperty="ScaleX" To="1" Duration="0:0:0.26"><DoubleAnimation.EasingFunction><QuarticEase EasingMode="EaseOut"/></DoubleAnimation.EasingFunction></DoubleAnimation></Storyboard></BeginStoryboard></Trigger.EnterActions>
		        <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Line" Storyboard.TargetProperty="ScaleX" To="0" Duration="0:0:0.16"/></Storyboard></BeginStoryboard></Trigger.ExitActions>
		      </Trigger>
		      <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger>
		    </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
		  </Style>

		  <Style TargetType="CheckBox">
		    <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
		    <Setter Property="Cursor" Value="Hand"/>
		    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
		    <Setter Property="VerticalContentAlignment" Value="Center"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="CheckBox">
		          <Grid Background="Transparent">
		            <Grid.ColumnDefinitions><ColumnDefinition Width="Auto"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
		            <Grid Width="18" Height="18" VerticalAlignment="{TemplateBinding VerticalContentAlignment}">
		              <mm:CutBorder x:Name="Box" Cut="4" Background="{DynamicResource CardBrush}" BorderBrush="{DynamicResource SubTextBrush}" BorderThickness="1"/>
		              <mm:CutBorder x:Name="Fill" Cut="4" Background="{DynamicResource AccentBrush}" RenderTransformOrigin="0,0.5">
		                <mm:CutBorder.RenderTransform><ScaleTransform x:Name="FillX" ScaleX="0"/></mm:CutBorder.RenderTransform>
		              </mm:CutBorder>
		              <Path x:Name="Tick" Data="M4,9.2 L7.4,12.6 L13.6,5.4" Stroke="{DynamicResource AccentTextBrush}" StrokeThickness="2" StrokeDashArray="8" StrokeDashOffset="8"/>
		            </Grid>
		            <ContentPresenter Grid.Column="1" Margin="9,0,0,0" VerticalAlignment="{TemplateBinding VerticalContentAlignment}" RecognizesAccessKey="True"/>
		          </Grid>
		          <ControlTemplate.Triggers>
		            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Box" Property="BorderBrush" Value="{DynamicResource AccentBrush}"/></Trigger>
		            <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Box" Property="BorderBrush" Value="{DynamicResource AccentBrush}"/><Setter TargetName="Box" Property="BorderThickness" Value="2"/></Trigger>
		            <Trigger Property="IsChecked" Value="True">
		              <Trigger.EnterActions><BeginStoryboard><Storyboard>
		                <DoubleAnimation Storyboard.TargetName="FillX" Storyboard.TargetProperty="ScaleX" To="1" Duration="0:0:0.14"/>
		                <DoubleAnimation Storyboard.TargetName="Tick" Storyboard.TargetProperty="StrokeDashOffset" To="0" BeginTime="0:0:0.08" Duration="0:0:0.18"/>
		              </Storyboard></BeginStoryboard></Trigger.EnterActions>
		              <Trigger.ExitActions><BeginStoryboard><Storyboard>
		                <DoubleAnimation Storyboard.TargetName="Tick" Storyboard.TargetProperty="StrokeDashOffset" To="8" Duration="0:0:0.08"/>
		                <DoubleAnimation Storyboard.TargetName="FillX" Storyboard.TargetProperty="ScaleX" To="0" Duration="0:0:0.14"/>
		              </Storyboard></BeginStoryboard></Trigger.ExitActions>
		            </Trigger>
		            <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger>
		          </ControlTemplate.Triggers>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		  </Style>

		  <Style x:Key="MmSliderThumb" TargetType="Thumb">
		    <Setter Property="OverridesDefaultStyle" Value="True"/>
		    <Setter Property="Template"><Setter.Value>
		      <ControlTemplate TargetType="Thumb">
		        <Grid Width="16" Height="20" Background="Transparent"><mm:CutBorder x:Name="Bd" Shape="Slant" Cut="6" Width="13" Height="18" Background="{DynamicResource TextBrush}"/></Grid>
		        <ControlTemplate.Triggers>
		          <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Bd" Property="Background" Value="{DynamicResource AccentBrush}"/></Trigger>
		          <Trigger Property="IsDragging" Value="True"><Setter TargetName="Bd" Property="Background" Value="{DynamicResource AccentBrush}"/><Setter TargetName="Bd" Property="Width" Value="16"/></Trigger>
		        </ControlTemplate.Triggers>
		      </ControlTemplate>
		    </Setter.Value></Setter>
		  </Style>
		  <Style x:Key="MmSliderFill" TargetType="RepeatButton">
		    <Setter Property="OverridesDefaultStyle" Value="True"/><Setter Property="Focusable" Value="False"/><Setter Property="IsTabStop" Value="False"/>
		    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="RepeatButton"><Grid Background="Transparent"><Border Height="4" Background="{TemplateBinding Background}"/></Grid></ControlTemplate></Setter.Value></Setter>
		  </Style>
		  <Style TargetType="Slider">
		    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
		    <Style.Triggers>
		      <Trigger Property="Orientation" Value="Horizontal">
		        <Setter Property="MinHeight" Value="22"/>
		        <Setter Property="Template"><Setter.Value>
		          <ControlTemplate TargetType="Slider">
		            <Track x:Name="PART_Track">
		              <Track.DecreaseRepeatButton><RepeatButton Style="{StaticResource MmSliderFill}" Background="{DynamicResource AccentBrush}" Command="Slider.DecreaseLarge"/></Track.DecreaseRepeatButton>
		              <Track.Thumb><Thumb Style="{StaticResource MmSliderThumb}"/></Track.Thumb>
		              <Track.IncreaseRepeatButton><RepeatButton Style="{StaticResource MmSliderFill}" Background="{DynamicResource BorderBrush}" Command="Slider.IncreaseLarge"/></Track.IncreaseRepeatButton>
		            </Track>
		            <ControlTemplate.Triggers><Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger></ControlTemplate.Triggers>
		          </ControlTemplate>
		        </Setter.Value></Setter>
		      </Trigger>
		    </Style.Triggers>
		  </Style>

		  <Style x:Key="MmExpanderHead" TargetType="ToggleButton">
		    <Setter Property="OverridesDefaultStyle" Value="True"/><Setter Property="Cursor" Value="Hand"/>
		    <Setter Property="Template"><Setter.Value>
		      <ControlTemplate TargetType="ToggleButton">
		        <Border x:Name="Bd" Background="Transparent" BorderBrush="{DynamicResource LineBrush}" BorderThickness="0,0,0,1" Padding="2,2,8,2">
		          <DockPanel>
		            <Path x:Name="Arrow" DockPanel.Dock="Right" VerticalAlignment="Center" Data="M0,0 L5,5 L10,0" Stroke="{DynamicResource SubTextBrush}" StrokeThickness="1.6" RenderTransformOrigin="0.5,0.5"><Path.RenderTransform><RotateTransform x:Name="Rot"/></Path.RenderTransform></Path>
		            <ContentPresenter VerticalAlignment="Center"/>
		          </DockPanel>
		        </Border>
		        <ControlTemplate.Triggers>
		          <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Bd" Property="BorderBrush" Value="{DynamicResource AccentBrush}"/><Setter TargetName="Arrow" Property="Stroke" Value="{DynamicResource AccentBrush}"/></Trigger>
		          <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Bd" Property="BorderBrush" Value="{DynamicResource AccentBrush}"/></Trigger>
		          <Trigger Property="IsChecked" Value="True">
		            <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Rot" Storyboard.TargetProperty="Angle" To="180" Duration="0:0:0.2"/></Storyboard></BeginStoryboard></Trigger.EnterActions>
		            <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Rot" Storyboard.TargetProperty="Angle" To="0" Duration="0:0:0.2"/></Storyboard></BeginStoryboard></Trigger.ExitActions>
		          </Trigger>
		        </ControlTemplate.Triggers>
		      </ControlTemplate>
		    </Setter.Value></Setter>
		  </Style>
		  <Style TargetType="Expander">
		    <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
		    <Setter Property="Template"><Setter.Value>
		      <ControlTemplate TargetType="Expander">
		        <StackPanel>
		          <ToggleButton Style="{StaticResource MmExpanderHead}" Content="{TemplateBinding Header}" ContentTemplate="{TemplateBinding HeaderTemplate}" IsChecked="{Binding IsExpanded, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"/>
		          <ContentPresenter x:Name="Body" Margin="0,10,0,6" Visibility="Collapsed"><ContentPresenter.RenderTransform><TranslateTransform x:Name="Slide" Y="-8"/></ContentPresenter.RenderTransform></ContentPresenter>
		        </StackPanel>
		        <ControlTemplate.Triggers>
		          <Trigger Property="IsExpanded" Value="True">
		            <Setter TargetName="Body" Property="Visibility" Value="Visible"/>
		            <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Slide" Storyboard.TargetProperty="Y" From="-8" To="0" Duration="0:0:0.22"><DoubleAnimation.EasingFunction><QuarticEase EasingMode="EaseOut"/></DoubleAnimation.EasingFunction></DoubleAnimation></Storyboard></BeginStoryboard></Trigger.EnterActions>
		          </Trigger>
		        </ControlTemplate.Triggers>
		      </ControlTemplate>
		    </Setter.Value></Setter>
		  </Style>

		  <Style TargetType="ProgressBar">
		    <Setter Property="Background" Value="{DynamicResource CardHoverBrush}"/>
		    <Setter Property="Foreground" Value="{DynamicResource AccentBrush}"/>
		    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ProgressBar"><Grid>
		      <mm:CutBorder x:Name="PART_Track" Shape="Slant" Background="{TemplateBinding Background}"/>
		      <mm:CutBorder x:Name="PART_Indicator" Shape="Slant" HorizontalAlignment="Left" Background="{TemplateBinding Foreground}"/>
		      <mm:CutBorder x:Name="Run" Shape="Slant" Width="90" HorizontalAlignment="Left" Background="{TemplateBinding Foreground}" Visibility="Collapsed"><mm:CutBorder.RenderTransform><TranslateTransform x:Name="RunX"/></mm:CutBorder.RenderTransform></mm:CutBorder>
		    </Grid><ControlTemplate.Triggers>
		      <Trigger Property="IsIndeterminate" Value="True"><Setter TargetName="PART_Indicator" Property="Visibility" Value="Collapsed"/><Setter TargetName="Run" Property="Visibility" Value="Visible"/>
		        <Trigger.EnterActions><BeginStoryboard><Storyboard RepeatBehavior="Forever" AutoReverse="True"><DoubleAnimation Storyboard.TargetName="RunX" Storyboard.TargetProperty="X" From="0" To="420" Duration="0:0:1.4"><DoubleAnimation.EasingFunction><SineEase EasingMode="EaseInOut"/></DoubleAnimation.EasingFunction></DoubleAnimation></Storyboard></BeginStoryboard></Trigger.EnterActions>
		      </Trigger>
		    </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
		  </Style>

		  <Style TargetType="ToolTip">
		    <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
		    <Setter Property="Background" Value="{DynamicResource CardBrush}"/>
		    <Setter Property="BorderBrush" Value="{DynamicResource BorderBrush}"/>
		    <Setter Property="BorderThickness" Value="1"/>
		    <Setter Property="Padding" Value="10,6,14,7"/>
		    <Setter Property="MaxWidth" Value="380"/>
		    <Setter Property="HasDropShadow" Value="False"/>
		    <Setter Property="Template"><Setter.Value>
		      <ControlTemplate TargetType="ToolTip">
		        <mm:CutBorder Cut="6" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" Padding="{TemplateBinding Padding}">
		          <ContentPresenter><ContentPresenter.Resources><Style TargetType="TextBlock"><Setter Property="TextWrapping" Value="Wrap"/></Style></ContentPresenter.Resources></ContentPresenter>
		        </mm:CutBorder>
		      </ControlTemplate>
		    </Setter.Value></Setter>
		  </Style>

		  <Style TargetType="ContextMenu">
		    <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
		    <Setter Property="Background" Value="{DynamicResource PanelBrush}"/>
		    <Setter Property="BorderBrush" Value="{DynamicResource BorderBrush}"/>
		    <Setter Property="Template"><Setter.Value>
		      <ControlTemplate TargetType="ContextMenu">
		        <Border Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" Padding="0,4"><StackPanel IsItemsHost="True" KeyboardNavigation.DirectionalNavigation="Cycle"/></Border>
		      </ControlTemplate>
		    </Setter.Value></Setter>
		  </Style>
		  <Style TargetType="MenuItem">
		    <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
		    <Setter Property="Padding" Value="10,7,18,7"/>
		    <Setter Property="Template"><Setter.Value>
		      <ControlTemplate TargetType="MenuItem">
		        <Grid Background="Transparent">
		          <mm:CutBorder x:Name="Hl" Shape="Blade" Cut="10" Margin="0,0,4,0" Background="{DynamicResource AccentBrush}" Opacity="0"/>
		          <Grid Margin="{TemplateBinding Padding}">
		            <Grid.ColumnDefinitions><ColumnDefinition Width="22"/><ColumnDefinition Width="*"/><ColumnDefinition Width="Auto"/><ColumnDefinition Width="14"/></Grid.ColumnDefinitions>
		            <ContentPresenter ContentSource="Icon" VerticalAlignment="Center" HorizontalAlignment="Left"/>
		            <Path x:Name="Tick" Data="M0,4 L3.4,7.4 L9.6,0" Stroke="{TemplateBinding Foreground}" StrokeThickness="1.8" VerticalAlignment="Center" HorizontalAlignment="Left" Visibility="Collapsed"/>
		            <ContentPresenter Grid.Column="1" ContentSource="Header" VerticalAlignment="Center" RecognizesAccessKey="True"/>
		            <TextBlock Grid.Column="2" Margin="24,0,0,0" Text="{TemplateBinding InputGestureText}" Opacity="0.7" VerticalAlignment="Center"/>
		            <Path x:Name="More" Grid.Column="3" Data="M0,0 L4,4 L0,8" Stroke="{TemplateBinding Foreground}" StrokeThickness="1.4" VerticalAlignment="Center" HorizontalAlignment="Right" Visibility="Collapsed"/>
		          </Grid>
		          <Popup x:Name="PART_Popup" Placement="Right" AllowsTransparency="True" IsOpen="{Binding IsSubmenuOpen, RelativeSource={RelativeSource TemplatedParent}}" Focusable="False">
		            <Border Background="{DynamicResource PanelBrush}" BorderBrush="{DynamicResource BorderBrush}" BorderThickness="1" Padding="0,4" MaxHeight="520"><ScrollViewer VerticalScrollBarVisibility="Auto"><StackPanel IsItemsHost="True"/></ScrollViewer></Border>
		          </Popup>
		        </Grid>
		        <ControlTemplate.Triggers>
		          <Trigger Property="IsHighlighted" Value="True"><Setter TargetName="Hl" Property="Opacity" Value="1"/><Setter Property="Foreground" Value="{DynamicResource AccentTextBrush}"/></Trigger>
		          <Trigger Property="IsChecked" Value="True"><Setter TargetName="Tick" Property="Visibility" Value="Visible"/></Trigger>
		          <Trigger Property="HasItems" Value="True"><Setter TargetName="More" Property="Visibility" Value="Visible"/></Trigger>
		          <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger>
		        </ControlTemplate.Triggers>
		      </ControlTemplate>
		    </Setter.Value></Setter>
		  </Style>

		  <Style x:Key="MmComboToggle" TargetType="ToggleButton">
		    <Setter Property="OverridesDefaultStyle" Value="True"/>
		    <Setter Property="Focusable" Value="False"/>
		    <Setter Property="ClickMode" Value="Press"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="ToggleButton">
		          <mm:CutBorder x:Name="Bd" Cut="8" Background="{DynamicResource CardBrush}" BorderBrush="{DynamicResource BorderBrush}"
		                  BorderThickness="1" SnapsToDevicePixels="True">
		            <Path x:Name="Arrow" HorizontalAlignment="Right" VerticalAlignment="Center" Margin="0,1,11,0"
		                  Data="M0,0 L4.5,4.5 L9,0" Stroke="{DynamicResource SubTextBrush}" StrokeThickness="1.6"
		                  StrokeStartLineCap="Round" StrokeEndLineCap="Round" StrokeLineJoin="Round" RenderTransformOrigin="0.5,0.5">
		              <Path.RenderTransform><RotateTransform x:Name="Rot" Angle="0"/></Path.RenderTransform>
		            </Path>
		          </mm:CutBorder>
		          <ControlTemplate.Triggers>
		            <Trigger Property="IsMouseOver" Value="True">
		              <Setter TargetName="Bd" Property="Background" Value="{DynamicResource CardHoverBrush}"/>
		              <Setter TargetName="Arrow" Property="Stroke" Value="{DynamicResource AccentBrush}"/>
		            </Trigger>
		            <Trigger Property="IsChecked" Value="True">
		              <Setter TargetName="Bd" Property="BorderBrush" Value="{DynamicResource AccentBrush}"/>
		              <Setter TargetName="Arrow" Property="Stroke" Value="{DynamicResource AccentBrush}"/>
		              <Trigger.EnterActions>
		                <BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Rot" Storyboard.TargetProperty="Angle" To="180" Duration="0:0:0.18"/></Storyboard></BeginStoryboard>
		              </Trigger.EnterActions>
		              <Trigger.ExitActions>
		                <BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Rot" Storyboard.TargetProperty="Angle" To="0" Duration="0:0:0.18"/></Storyboard></BeginStoryboard>
		              </Trigger.ExitActions>
		            </Trigger>
		          </ControlTemplate.Triggers>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		  </Style>

		  <Style TargetType="ComboBox">
		    <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
		    <Setter Property="MinHeight" Value="32"/>
		    <Setter Property="Padding" Value="10,5,26,5"/>
		    <Setter Property="VerticalContentAlignment" Value="Center"/>
		    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
		    <Setter Property="ScrollViewer.HorizontalScrollBarVisibility" Value="Disabled"/>
		    <Setter Property="ScrollViewer.CanContentScroll" Value="True"/>
		    <Setter Property="MaxDropDownHeight" Value="360"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="ComboBox">
		          <Grid SnapsToDevicePixels="True">
		            <ToggleButton x:Name="Toggle" Style="{StaticResource MmComboToggle}"
		                          IsChecked="{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"/>
		            <ContentPresenter x:Name="Content" IsHitTestVisible="False" Margin="{TemplateBinding Padding}"
		                              HorizontalAlignment="Left" VerticalAlignment="{TemplateBinding VerticalContentAlignment}"
		                              Content="{TemplateBinding SelectionBoxItem}"
		                              ContentTemplate="{TemplateBinding SelectionBoxItemTemplate}"
		                              ContentTemplateSelector="{TemplateBinding ItemTemplateSelector}"
		                              ContentStringFormat="{TemplateBinding SelectionBoxItemStringFormat}"/>
		            <TextBox x:Name="PART_EditableTextBox" Visibility="Collapsed" Padding="0" Margin="7,3,26,3" Background="Transparent"
		                     BorderThickness="0" Foreground="{TemplateBinding Foreground}" CaretBrush="{DynamicResource TextBrush}"
		                     VerticalContentAlignment="Center" IsReadOnly="{TemplateBinding IsReadOnly}"/>
		            <Popup x:Name="PART_Popup" Placement="Bottom" IsOpen="{TemplateBinding IsDropDownOpen}"
		                   AllowsTransparency="True" Focusable="False" PopupAnimation="Fade">
		              <Border MinWidth="{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}"
		                      MaxHeight="{TemplateBinding MaxDropDownHeight}" Margin="0,4,8,8"
		                      Background="{DynamicResource PanelBrush}" BorderBrush="{DynamicResource BorderBrush}"
		                      BorderThickness="1" CornerRadius="0" Padding="0,4">
		                <Border.Effect><DropShadowEffect BlurRadius="18" ShadowDepth="5" Direction="270" Opacity="0.35" Color="Black"/></Border.Effect>
		                <ScrollViewer SnapsToDevicePixels="True">
		                  <ItemsPresenter KeyboardNavigation.DirectionalNavigation="Contained"/>
		                </ScrollViewer>
		              </Border>
		            </Popup>
		          </Grid>
		          <ControlTemplate.Triggers>
		            <Trigger Property="IsEditable" Value="True">
		              <Setter TargetName="PART_EditableTextBox" Property="Visibility" Value="Visible"/>
		              <Setter TargetName="Content" Property="Visibility" Value="Hidden"/>
		            </Trigger>
		            <Trigger Property="IsEnabled" Value="False">
		              <Setter Property="Opacity" Value="0.45"/>
		            </Trigger>
		          </ControlTemplate.Triggers>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		  </Style>

		  <Style TargetType="ComboBoxItem">
		    <Setter Property="Foreground" Value="{DynamicResource TextBrush}"/>
		    <Setter Property="Padding" Value="10,6"/>
		    <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="ComboBoxItem">
		          <Border x:Name="Bd" Background="Transparent" CornerRadius="0" Padding="{TemplateBinding Padding}" SnapsToDevicePixels="True">
		            <ContentPresenter/>
		          </Border>
		          <ControlTemplate.Triggers>
		            <Trigger Property="IsHighlighted" Value="True">
		              <Setter TargetName="Bd" Property="Background" Value="{DynamicResource CardHoverBrush}"/>
		            </Trigger>
		            <Trigger Property="IsSelected" Value="True">
		              <Setter TargetName="Bd" Property="Background" Value="{DynamicResource CardBrush}"/>
		              <Setter Property="Foreground" Value="{DynamicResource AccentBrush}"/>
		            </Trigger>
		            <Trigger Property="IsEnabled" Value="False">
		              <Setter Property="Opacity" Value="0.45"/>
		            </Trigger>
		          </ControlTemplate.Triggers>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		  </Style>

		  <Style x:Key="MmScrollThumb" TargetType="Thumb">
		    <Setter Property="OverridesDefaultStyle" Value="True"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="Thumb">
		          <Border x:Name="Bd" Background="{DynamicResource SubTextBrush}" Opacity="0.35" />
		          <ControlTemplate.Triggers>
		            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Bd" Property="Opacity" Value="0.6"/></Trigger>
		            <Trigger Property="IsDragging" Value="True">
		              <Setter TargetName="Bd" Property="Opacity" Value="0.9"/>
		              <Setter TargetName="Bd" Property="Background" Value="{DynamicResource AccentBrush}"/>
		            </Trigger>
		          </ControlTemplate.Triggers>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		  </Style>

		  <Style x:Key="MmScrollPage" TargetType="RepeatButton">
		    <Setter Property="OverridesDefaultStyle" Value="True"/>
		    <Setter Property="Focusable" Value="False"/>
		    <Setter Property="IsTabStop" Value="False"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="RepeatButton"><Border Background="Transparent"/></ControlTemplate>
		      </Setter.Value>
		    </Setter>
		  </Style>

		  <Style TargetType="ScrollBar">
		    <Setter Property="OverridesDefaultStyle" Value="True"/>
		    <Setter Property="SnapsToDevicePixels" Value="True"/>
		    <Setter Property="Width" Value="10"/>
		    <Setter Property="MinWidth" Value="10"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="ScrollBar">
		          <Grid Background="Transparent" Margin="3,4">
		            <Track x:Name="PART_Track" IsDirectionReversed="True">
		              <Track.DecreaseRepeatButton><RepeatButton Style="{StaticResource MmScrollPage}" Command="ScrollBar.PageUpCommand"/></Track.DecreaseRepeatButton>
		              <Track.Thumb><Thumb Style="{StaticResource MmScrollThumb}"/></Track.Thumb>
		              <Track.IncreaseRepeatButton><RepeatButton Style="{StaticResource MmScrollPage}" Command="ScrollBar.PageDownCommand"/></Track.IncreaseRepeatButton>
		            </Track>
		          </Grid>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		    <Style.Triggers>
		      <Trigger Property="Orientation" Value="Horizontal">
		        <Setter Property="Width" Value="Auto"/>
		        <Setter Property="MinWidth" Value="0"/>
		        <Setter Property="Height" Value="10"/>
		        <Setter Property="MinHeight" Value="10"/>
		        <Setter Property="Template">
		          <Setter.Value>
		            <ControlTemplate TargetType="ScrollBar">
		              <Grid Background="Transparent" Margin="4,3">
		                <Track x:Name="PART_Track" IsDirectionReversed="False">
		                  <Track.DecreaseRepeatButton><RepeatButton Style="{StaticResource MmScrollPage}" Command="ScrollBar.PageLeftCommand"/></Track.DecreaseRepeatButton>
		                  <Track.Thumb><Thumb Style="{StaticResource MmScrollThumb}"/></Track.Thumb>
		                  <Track.IncreaseRepeatButton><RepeatButton Style="{StaticResource MmScrollPage}" Command="ScrollBar.PageRightCommand"/></Track.IncreaseRepeatButton>
		                </Track>
		              </Grid>
		            </ControlTemplate>
		          </Setter.Value>
		        </Setter>
		      </Trigger>
		    </Style.Triggers>
		  </Style>
		</ResourceDictionary>
		""";

	public static void Install(Application app)
	{
		try
		{
			app.Resources.MergedDictionaries.Add(Create());
		}
		catch (Exception ex)
		{
			Log.Error("Стили интерфейса", ex);
		}
	}

	internal static ResourceDictionary Create()
	{
		ResourceDictionary styles = (ResourceDictionary)XamlReader.Parse(Xaml);
		styles["DisplayFont"] = Surfaces.Display;
		return styles;
	}
}
