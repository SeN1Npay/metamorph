using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Services;

namespace Metamorph.App.Views;

/// <summary>
/// «Сообщить о сбое» (2.0, E5): показывает пользователю ровно тот текст, что уйдёт в форму Issue на GitHub —
/// версия, Windows, сводка падения и последние строки журнала, с замаскированными токенами, e-mail и путями профиля.
/// Ничего не отправляется само: кнопка открывает предзаполненную форму в браузере, токенов в клиенте нет.
/// Открывается из «Настроек» → «Диагностика» и само — после запуска, следующего за падением.
/// </summary>
internal sealed class CrashReportWindow : Window
{
	private static bool _strings;

	private static CrashReportWindow? _open;

	private CrashReportWindow(string? crash)
	{
		EnsureStrings();
		Title = Loc.T("Metamorph — сообщить о сбое");
		Width = 760.0;
		Height = 620.0;
		MinWidth = 520.0;
		MinHeight = 380.0;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		SetResourceReference(BackgroundProperty, "BaseBrush");
		SetResourceReference(ForegroundProperty, "TextBrush");
		(string title, string body) = BugReport.BuildCrashReport(App.VersionText, App.EditionName, Environment.OSVersion.VersionString, BugReport.LogTail(Log.FilePath, 40), crash);
		DockPanel root = new DockPanel { Margin = new Thickness(18.0), LastChildFill = true };
		StackPanel top = new StackPanel();
		top.Children.Add(Ui.Header(crash != null ? "Metamorph завершился с ошибкой" : "Сообщить о сбое"));
		top.Children.Add(Ui.Hint("Ниже — весь текст, который попадёт в отчёт. Токены, ключи, e-mail и имя пользователя в путях уже скрыты. Отредактируйте его, если нужно: опишите, что делали, перед тем как случился сбой. Отчёт отправляется только вами — кнопкой открывается форма на GitHub."));
		TextBox titleBox = Ui.TextBox(title);
		top.Children.Add(Ui.Row("Заголовок", titleBox));
		DockPanel.SetDock(top, System.Windows.Controls.Dock.Top);
		root.Children.Add(top);
		TextBox bodyBox = new TextBox
		{
			Text = body,
			AcceptsReturn = true,
			AcceptsTab = false,
			TextWrapping = TextWrapping.NoWrap,
			FontFamily = new FontFamily("Consolas, Cascadia Mono, Courier New"),
			FontSize = 12.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			Margin = new Thickness(0.0, 6.0, 0.0, 10.0)
		};
		WrapPanel buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
		TextBlock status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0.0, 0.0, 12.0, 8.0), TextWrapping = TextWrapping.Wrap };
		status.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
		buttons.Children.Add(status);
		buttons.Children.Add(Ui.Button("Скопировать текст", delegate
		{
			try
			{
				Clipboard.SetText(titleBox.Text + "\n\n" + bodyBox.Text);
				status.Text = Loc.T("Скопировано");
			}
			catch (Exception ex)
			{
				status.Text = ex.Message;
			}
		}));
		buttons.Children.Add(Ui.Button("Открыть форму на GitHub", delegate
		{
			// Текст мог быть отредактирован — маскируем ещё раз перед ссылкой.
			string url = BugReport.BuildIssueUrl(BugReport.MaskSecrets(titleBox.Text), BugReport.MaskSecrets(bodyBox.Text));
			try
			{
				Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
				status.Text = Loc.T("Форма открыта в браузере — проверьте текст и нажмите «Submit new issue».");
			}
			catch (Exception ex)
			{
				status.Text = Loc.T("Не удалось открыть браузер: ") + ex.Message;
			}
		}, primary: true));
		buttons.Children.Add(Ui.Button("Закрыть", Close));
		DockPanel.SetDock(buttons, System.Windows.Controls.Dock.Bottom);
		root.Children.Add(buttons);
		root.Children.Add(bodyBox);
		Content = root;
		Closed += delegate
		{
			if (ReferenceEquals(_open, this))
			{
				_open = null;
			}
		};
	}

	public static void ShowReport(string? crash)
	{
		try
		{
			if (_open != null)
			{
				_open.Activate();
				return;
			}
			_open = new CrashReportWindow(crash);
			_open.Show();
			_open.Activate();
		}
		catch (Exception ex)
		{
			Log.Error("Окно «Сообщить о сбое»", ex);
		}
	}

	private static void EnsureStrings()
	{
		if (_strings)
		{
			return;
		}
		_strings = true;
		Loc.AddEnglish(
			("Metamorph — сообщить о сбое", "Metamorph — report a crash"),
			("Metamorph завершился с ошибкой", "Metamorph closed with an error"),
			("Сообщить о сбое", "Report a crash"),
			("Сообщить о сбое…", "Report a crash…"),
			("Ниже — весь текст, который попадёт в отчёт. Токены, ключи, e-mail и имя пользователя в путях уже скрыты. Отредактируйте его, если нужно: опишите, что делали, перед тем как случился сбой. Отчёт отправляется только вами — кнопкой открывается форма на GitHub.", "Below is the entire text that will go into the report. Tokens, keys, e-mails and the user name in paths are already hidden. Edit it if you like: describe what you were doing before the crash. Only you send the report — the button opens a form on GitHub."),
			("Заголовок", "Title"),
			("Скопировать текст", "Copy text"),
			("Скопировано", "Copied"),
			("Открыть форму на GitHub", "Open the GitHub form"),
			("Форма открыта в браузере — проверьте текст и нажмите «Submit new issue».", "The form is open in your browser — check the text and press “Submit new issue”."),
			("Закрыть", "Close"));
	}
}
