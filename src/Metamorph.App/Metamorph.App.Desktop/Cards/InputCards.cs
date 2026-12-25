using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Metamorph.Core.Desktop;
using Metamorph.Core.Localization;
using Metamorph.Core.Mascot;
using Metamorph.Core.Models;

namespace Metamorph.App.Desktop.Cards;

internal static class CardInput
{
	public static TextBox Box(CardTheme theme, double size)
	{
		return new TextBox
		{
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			Foreground = theme.Foreground,
			CaretBrush = theme.Accent,
			SelectionBrush = theme.Accent,
			FontFamily = theme.Font,
			FontSize = size,
			Padding = new Thickness(0.0),
			FocusVisualStyle = null
		};
	}

	public static TextBlock Placeholder(CardTheme theme, string text, double size)
	{
		TextBlock t = CardUi.Text(Loc.T(text), size, theme.Foreground, FontWeights.Normal, theme.Font);
		t.IsHitTestVisible = false;
		t.Opacity = 0.55;
		t.Margin = new Thickness(2.0, 0.0, 0.0, 0.0);
		return t;
	}

	public static FrameworkElement Header(CardTheme theme, string title, out TextBlock right)
	{
		Grid g = new Grid { Margin = new Thickness(0.0, 0.0, 0.0, 8.0) };
		g.Children.Add(CardUi.Text(Loc.T(title), 17.0, theme.Foreground, FontWeights.Normal, theme.Display));
		right = CardUi.Text("", 17.0, theme.Accent, FontWeights.Normal, theme.Display);
		right.HorizontalAlignment = HorizontalAlignment.Right;
		g.Children.Add(right);
		return g;
	}
}

internal sealed class NoteCard : CardView
{
	private readonly DispatcherTimer _save = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800.0) };

	private TextBox? _box;

	private bool _dirty;

	public override bool NeedsKeyboard => true;

	public NoteCard(CardContext context, CardSettings settings)
		: base(context, settings)
	{
		_save.Tick += delegate
		{
			Flush();
		};
	}

	public override FrameworkElement Build(double width, double height)
	{
		PaperScene paper = new PaperScene(Theme) { Top = 44.0, Opacity = Theme.SceneOpacity };
		Grid root = new Grid { Margin = new Thickness(20.0, 12.0, 18.0, 12.0) };
		root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
		root.Children.Add(CardInput.Header(Theme, "Заметка", out TextBlock _));
		TextBox box = CardInput.Box(Theme, 14.0);
		box.AcceptsReturn = true;
		box.AcceptsTab = true;
		TextBlock.SetLineHeight(box, PaperScene.Line);
		TextBlock.SetLineStackingStrategy(box, LineStackingStrategy.BlockLineHeight);
		box.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(delegate(object _, ScrollChangedEventArgs e)
		{
			paper.Offset = e.VerticalOffset;
			paper.InvalidateVisual();
		}));
		box.TextWrapping = TextWrapping.Wrap;
		box.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
		box.Text = Context.Data.GetNote(CardDataStore.KeyOf(Settings));
		TextBlock placeholder = CardInput.Placeholder(Theme, "Напишите что-нибудь…", 14.0);
		placeholder.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
		box.TextChanged += delegate
		{
			placeholder.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
			_dirty = true;
			_save.Stop();
			_save.Start();
		};
		box.LostKeyboardFocus += delegate
		{
			Flush();
		};
		Grid.SetRow(box, 1);
		Grid.SetRow(placeholder, 1);
		root.Children.Add(box);
		root.Children.Add(placeholder);
		_box = box;
		return new Grid { Children = { paper, root } };
	}

	private void Flush()
	{
		_save.Stop();
		if (_dirty && _box != null)
		{
			_dirty = false;
			Context.Data.SetNote(CardDataStore.KeyOf(Settings), _box.Text);
		}
	}

	public override void Dispose()
	{
		Flush();
		base.Dispose();
	}
}

internal sealed class TodoCard : CardView
{
	private List<CardTodo> _items = new List<CardTodo>();

	private readonly StackPanel _list = new StackPanel();

	private readonly ScrollViewer _scroll = new ScrollViewer
	{
		VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
		HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
	};

	private TextBlock _count = new TextBlock();

	private readonly System.Windows.Controls.Primitives.UniformGrid _steps = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Height = 6.0, Margin = new Thickness(-2.0, 0.0, 0.0, 10.0) };

	private CardMeta? _meta;

	private FrameworkElement _empty = new Grid();

	public override bool NeedsKeyboard => true;

	public TodoCard(CardContext context, CardSettings settings)
		: base(context, settings)
	{
	}

	public override FrameworkElement Build(double width, double height)
	{
		_items = Context.Data.GetTodos(CardDataStore.KeyOf(Settings));
		Grid root = new Grid { Margin = new Thickness(18.0, 12.0, 16.0, 12.0) };
		root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
		root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		root.Children.Add(new StackPanel { Children = { CardInput.Header(Theme, "Задачи", out _count), _steps } });
		// Пустой список не пустота: Мета ждёт первого дела.
		double free = Math.Max(60.0, height - 150.0);
		_meta = new CardMeta(Context, Math.Clamp(free / 240.0, 0.25, 0.7), MascotClip.Sit) { Height = free - 22.0, Width = 150.0 };
		TextBlock hint = CardUi.Text(Loc.T("Запишите первое дело ниже"), 12.5, Theme.Foreground, FontWeights.SemiBold, Theme.Font);
		hint.HorizontalAlignment = HorizontalAlignment.Center;
		hint.Opacity = 0.75;
		_empty = new StackPanel { VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, Children = { _meta, hint } };
		Grid.SetRow(_empty, 1);
		root.Children.Add(_empty);
		_scroll.Content = _list;
		Grid.SetRow(_scroll, 1);
		root.Children.Add(_scroll);
		TextBox input = CardInput.Box(Theme, 13.5);
		TextBlock placeholder = CardInput.Placeholder(Theme, "Новая задача…", 13.5);
		input.TextChanged += delegate
		{
			placeholder.Visibility = input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
		};
		input.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key != Key.Return)
			{
				return;
			}
			e.Handled = true;
			string text = input.Text.Trim();
			if (text.Length > 0)
			{
				_items.Add(new CardTodo { Text = text });
				input.Clear();
				Save();
				_scroll.ScrollToEnd();
				_meta?.Stop();
			}
		};
		Grid inputRow = new Grid
		{
			Margin = new Thickness(12.0, 8.0, 12.0, 8.0),
			Children = { input, placeholder }
		};
		Border field = new Border { CornerRadius = new CornerRadius(17.0), Background = Theme.Hover, Child = inputRow, Margin = new Thickness(-4.0, 8.0, -2.0, 0.0) };
		Grid.SetRow(field, 2);
		root.Children.Add(field);
		Render();
		return root;
	}

	private void Save()
	{
		Context.Data.SetTodos(CardDataStore.KeyOf(Settings), _items);
		Render();
	}

	private void Render()
	{
		_list.Children.Clear();
		foreach (CardTodo item in _items.ToList())
		{
			_list.Children.Add(Row(item));
		}
		int done = _items.Count(i => i.Done);
		_empty.Visibility = _items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
		// По делению на задачу: видно, сколько осталось, не считая.
		_steps.Children.Clear();
		for (int i = 0; i < Math.Min(_items.Count, 24); i++)
		{
			bool filled = i < (int)Math.Round(done * Math.Min(_items.Count, 24) / (double)_items.Count);
			_steps.Children.Add(new Border { Margin = new Thickness(2.0, 0.0, 0.0, 0.0), CornerRadius = new CornerRadius(3.0), Background = filled ? Theme.AccentGradient : Theme.Track });
		}
		_steps.Visibility = _items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
		_count.Text = _items.Count == 0 ? "" : $"{done.ToString(CultureInfo.InvariantCulture)}/{_items.Count.ToString(CultureInfo.InvariantCulture)}";
	}

	private FrameworkElement Row(CardTodo item)
	{
		Grid row = new Grid
		{
			Margin = new Thickness(0.0, 2.0, 0.0, 2.0),
			Background = Brushes.Transparent
		};
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		Border check = new Border
		{
			Width = 18.0,
			Height = 18.0,
			CornerRadius = new CornerRadius(9.0),
			BorderThickness = new Thickness(item.Done ? 0.0 : 1.5),
			BorderBrush = Theme.Accent,
			Background = item.Done ? Theme.AccentGradient : Brushes.Transparent,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
			Cursor = Cursors.Hand,
			Child = new TextBlock
			{
				Text = item.Done ? CardGlyphs.Check : "",
				FontFamily = Theme.Icons,
				FontSize = 10.0,
				Foreground = Theme.OnAccent,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			}
		};
		TextBlock text = CardUi.Text(item.Text, 13.5, Theme.Foreground, FontWeights.Normal, Theme.Font);
		text.VerticalAlignment = VerticalAlignment.Center;
		text.Cursor = Cursors.Hand;
		if (item.Done)
		{
			text.TextDecorations = TextDecorations.Strikethrough;
			text.Opacity = 0.5;
		}
		Grid.SetColumn(text, 1);
		Border delete = CardUi.IconButton(Theme, CardGlyphs.Close, delegate
		{
			_items.Remove(item);
			Save();
		}, 24.0, primary: false, Loc.T("Удалить задачу"));
		delete.Opacity = 0.0;
		Grid.SetColumn(delete, 2);
		row.MouseEnter += delegate
		{
			delete.Opacity = 1.0;
		};
		row.MouseLeave += delegate
		{
			delete.Opacity = 0.0;
		};
		MouseButtonEventHandler toggle = delegate(object _, MouseButtonEventArgs e)
		{
			e.Handled = true;
			item.Done = !item.Done;
			Save();
		};
		check.MouseLeftButtonUp += toggle;
		text.MouseLeftButtonUp += toggle;
		row.Children.Add(check);
		row.Children.Add(text);
		row.Children.Add(delete);
		return row;
	}
}
