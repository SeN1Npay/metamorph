using Metamorph.Core.Models;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Mascot;
using Metamorph.Core.Native;
using Metamorph.Core.Services;

namespace Metamorph.App.Assistant;

internal sealed class AssistantWindow : Window
{
	private readonly App _app;

	private readonly StackPanel _messages = new StackPanel
	{
		Margin = new Thickness(0.0, 0.0, 10.0, 0.0)
	};

	private readonly ScrollViewer _scroll;

	private readonly TextBox _input = new TextBox
	{
		FontSize = 14.0,
		Padding = new Thickness(6.0, 5.0, 6.0, 5.0),
		VerticalContentAlignment = VerticalAlignment.Center
	};

	private readonly Button _send;

	private readonly Button _mic;

	private readonly WrapPanel _chips = new WrapPanel
	{
		Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
	};

	private readonly Grid _root;

	private readonly TextBlock _title = new TextBlock
	{
		FontFamily = Surfaces.Display,
		FontStretch = FontStretches.SemiCondensed,
		FontSize = 24.0,
		FontWeight = FontWeights.SemiBold,
		VerticalAlignment = VerticalAlignment.Center
	};

	private bool _busy;

	private bool _closingForReal;

	private readonly Metamorph.App.Views.StageBackdrop _stage = new Metamorph.App.Views.StageBackdrop();

	private readonly Metamorph.App.Mascot.MascotCanvas _meta = new Metamorph.App.Mascot.MascotCanvas { IsHitTestVisible = false };

	private void ShowStage()
	{
		ThemeProfile? active = _app.Session.Active;
		_stage.Show(active);
		MascotAnimator pose = new MascotAnimator();
		pose.Play(MascotClip.Wave, restart: true);
		MascotPose p = pose.Update(0.05);
		for (int i = 0; i < 8; i++)
		{
			p = pose.Update(0.05);
		}
		_meta.SetItems(MascotRig.Render(p, MascotColors.From(_app.Services.Settings.Current.Mascot, active?.Palette), Affine.Scale(0.95, 0.95).Then(Affine.Translate(236.0, 206.0))));
	}

	public AssistantWindow(App app)
	{
		_app = app;
		base.Title = "Metamorph — " + Loc.T("Помощник");
		base.WindowStyle = WindowStyle.None;
		base.AllowsTransparency = true;
		base.Background = Brushes.Transparent;
		base.ResizeMode = ResizeMode.NoResize;
		base.ShowInTaskbar = false;
		base.Topmost = true;
		base.Width = 432.0;
		base.Height = 560.0;
		base.FontSize = 13.0;
		DockPanel dockPanel = new DockPanel();
		_root = Surfaces.Raised(dockPanel, 20.0, new Thickness(20.0, 14.0, 20.0, 20.0));
		_root.Margin = new Thickness(26.0);
		DockPanel head = new DockPanel { Background = Brushes.Transparent, Margin = new Thickness(0.0, 0.0, -10.0, 12.0) };
		Button close = Surfaces.IconButton("\ue8bb", Loc.T("Закрыть (Esc)"), Hide);
		Button setup = Surfaces.IconButton("\ue713", Loc.T("Настройки помощника"), delegate
		{
			Hide();
			_app.ShowMascotTab();
		});
		DockPanel.SetDock(close, System.Windows.Controls.Dock.Right);
		DockPanel.SetDock(setup, System.Windows.Controls.Dock.Right);
		head.Children.Add(close);
		head.Children.Add(setup);
		_title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		_title.FontFamily = Surfaces.Display;
		_title.FontSize = 26.0;
		_title.VerticalAlignment = VerticalAlignment.Center;
		head.Children.Add(_title);
		head.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
		{
			if (e.ButtonState == MouseButtonState.Pressed)
			{
				DragMove();
			}
		};
		// Шапка чата: кусочек сцены в цветах темы, Мета выглядывает из-за её края.
		Grid stage = new Grid { Height = 128.0, Margin = new Thickness(-19.0, -13.0, -19.0, 12.0) };
		stage.SizeChanged += delegate
		{
			stage.Clip = new RectangleGeometry(new Rect(0.0, 0.0, stage.ActualWidth, stage.ActualHeight + 40.0), 24.0, 24.0);
		};
		_stage.Sun = 0.62;
		stage.Children.Add(_stage);
		stage.Children.Add(new Border { Child = _meta, ClipToBounds = true });
		head.VerticalAlignment = VerticalAlignment.Top;
		head.Margin = new Thickness(20.0, 12.0, 8.0, 0.0);
		stage.Children.Add(head);
		DockPanel.SetDock(stage, System.Windows.Controls.Dock.Top);
		dockPanel.Children.Add(stage);
		DockPanel entry = new DockPanel();
		_send = new Button
		{
			Content = Surfaces.ButtonGlyph("\ue724", 16.0),
			Padding = new Thickness(16.0, 6.0, 16.0, 6.0),
			Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
			ToolTip = Loc.T("Отправить (Enter)")
		};
		_send.Style = (Style)Application.Current.FindResource("PrimaryButton");
		System.Windows.Automation.AutomationProperties.SetName(_send, Loc.T("Отправить (Enter)"));
		_send.Click += delegate
		{
			Send(_input.Text);
		};
		_mic = Surfaces.IconButton("\ue720", Loc.T("Сказать голосом (экспериментально)"), async delegate
		{
			await ListenAsync();
		});
		_mic.Margin = new Thickness(4.0, 0.0, 0.0, 0.0);
		DockPanel.SetDock(_send, System.Windows.Controls.Dock.Right);
		DockPanel.SetDock(_mic, System.Windows.Controls.Dock.Right);
		entry.Children.Add(_send);
		entry.Children.Add(_mic);
		entry.Children.Add(_input);
		StackPanel element = new StackPanel
		{
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0),
			Children =
			{
				_chips,
				entry
			}
		};
		DockPanel.SetDock(element, System.Windows.Controls.Dock.Bottom);
		dockPanel.Children.Add(element);
		_scroll = new ScrollViewer
		{
			Content = _messages,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		};
		dockPanel.Children.Add(_scroll);
		base.Content = _root;
		string[] array = new string[5] { "Удиви меня", "Что играет?", "Таймер на 5 минут", "Пошути", "Что ты умеешь?" };
		foreach (string ru in array)
		{
			string text = Loc.T(ru);
			Button button3 = new Button
			{
				Content = text,
				Padding = new Thickness(10.0, 4.0, 13.0, 5.0),
				Margin = new Thickness(0.0, 0.0, 6.0, 6.0),
				FontSize = 12.0
			};
			button3.Click += delegate
			{
				Send(text);
			};
			_chips.Children.Add(button3);
		}
		_input.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				e.Handled = true;
				Send(_input.Text);
			}
		};
		base.PreviewKeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				e.Handled = true;
				Hide();
			}
		};
		base.SourceInitialized += delegate
		{
			WindowEffects.MakeToolWindow(new WindowInteropHelper(this).Handle, noActivate: false);
		};
		base.Closing += delegate(object? _, CancelEventArgs e)
		{
			if (!_closingForReal)
			{
				e.Cancel = true;
				Hide();
			}
		};
	}

	public new void Close()
	{
		_closingForReal = true;
		base.Close();
	}

	public void Toggle()
	{
		if (base.IsVisible && base.IsActive)
		{
			Hide();
			return;
		}
		AppSettings current = _app.Services.Settings.Current;
		_title.Text = current.Mascot.Name;
		_mic.Visibility = ((!current.Assistant.VoiceInput) ? Visibility.Collapsed : Visibility.Visible);
		if (_messages.Children.Count == 0)
		{
			Add(Loc.F("Привет! Я {0}. Напиши команду или просто поболтаем.", current.Mascot.Name) + (current.Assistant.Llm.Enabled ? "" : (" " + Loc.T("(Для свободного разговора подключите языковую модель в настройках.)"))), mine: false);
		}
		ShowStage();
		Place();
		Show();
		Activate();
		_input.Focus();
		Keyboard.Focus(_input);
		Surfaces.Open(_root);
	}

	private void Place()
	{
		Rect workAreaDip = Display.PrimaryDisplay.WorkAreaDip;
		MascotBrain mascotBrain = _app.MascotBrain;
		double value;
		double num;
		if (mascotBrain != null)
		{
			value = mascotBrain.X - base.Width / 2.0;
			num = mascotBrain.Y - mascotBrain.Height - base.Height - 20.0;
			if (num < workAreaDip.Top)
			{
				num = workAreaDip.Top + 10.0;
			}
		}
		else
		{
			value = workAreaDip.Right - base.Width - 20.0;
			num = workAreaDip.Bottom - base.Height - 20.0;
		}
		base.Left = Math.Clamp(value, workAreaDip.Left, Math.Max(workAreaDip.Left, workAreaDip.Right - base.Width));
		base.Top = Math.Clamp(num, workAreaDip.Top, Math.Max(workAreaDip.Top, workAreaDip.Bottom - base.Height));
	}

	private async void Send(string text)
	{
		text = text.Trim();
		if (text.Length == 0 || _busy)
		{
			return;
		}
		_busy = true;
		_input.Text = "";
		_chips.Visibility = Visibility.Collapsed;
		Add(text, mine: true);
		TextBlock typing = Add("", mine: false);
		Border reply = (Border)typing.Parent;
		reply.Child = Typing();
		try
		{
			typing.Text = (await _app.AskAssistantAsync(text)).Text;
		}
		catch (Exception ex)
		{
			Log.Error("Чат помощника", ex);
			typing.Text = Loc.T("Ой, что-то пошло не так.");
		}
		finally
		{
			_busy = false;
			reply.Child = typing;
			reply.UpdateLayout();
			Reveal.Wipe(reply, 260.0);
			_scroll.ScrollToEnd();
			_input.Focus();
		}
	}

	private async Task ListenAsync()
	{
		if (_busy)
		{
			return;
		}
		_mic.IsEnabled = false;
		_mic.SetResourceReference(Control.ForegroundProperty, "AccentBrush");
		_app.MascotBrain?.Say(Loc.T("Слушаю…"), 6.0);
		try
		{
			var (text, text2) = await Voice.ListenOnceAsync();
			if (text != null)
			{
				Send(text);
			}
			else if (text2 != null)
			{
				Add(text2, mine: false);
			}
		}
		finally
		{
			_mic.IsEnabled = true;
			_mic.ClearValue(Control.ForegroundProperty);
		}
	}

	private TextBlock Add(string text, bool mine)
	{
		TextBlock textBlock = new TextBlock
		{
			Text = text,
			TextWrapping = TextWrapping.Wrap,
			FontSize = 13.5,
			LineHeight = 19.0
		};
		textBlock.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
		CutBorder element = new CutBorder
		{
			Child = textBlock,
			Cut = 9.0,
			Padding = new Thickness(13.0, 8.0, 16.0, 9.0),
			Margin = (mine ? new Thickness(48.0, 4.0, 0.0, 4.0) : new Thickness(0.0, 4.0, 48.0, 4.0)),
			HorizontalAlignment = (mine ? HorizontalAlignment.Right : HorizontalAlignment.Left)
		};
		element.SetResourceReference(Border.BackgroundProperty, mine ? "AccentSoftBrush" : "CardBrush");
		_messages.Children.Add(element);
		while (_messages.Children.Count > 60)
		{
			_messages.Children.RemoveAt(0);
		}
		_scroll.ScrollToEnd();
		return textBlock;
	}

	// «Мета печатает»: три образца загораются по очереди.
	private static StackPanel Typing()
	{
		StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Height = 19.0 };
		for (int i = 0; i < 3; i++)
		{
			CutBorder part = new CutBorder { Shape = CutShape.Slant, Cut = 4.0, Width = 13.0, Height = 11.0, Margin = new Thickness(0.0, 0.0, 1.0, 0.0), VerticalAlignment = VerticalAlignment.Center };
			part.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
			if (!Motion.Reduced)
			{
				part.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.25, 1.0, new Duration(TimeSpan.FromMilliseconds(420.0)))
				{
					AutoReverse = true,
					RepeatBehavior = RepeatBehavior.Forever,
					BeginTime = TimeSpan.FromMilliseconds(140.0 * i)
				});
			}
			row.Children.Add(part);
		}
		return row;
	}
}
