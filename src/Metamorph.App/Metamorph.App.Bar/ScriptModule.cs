using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using Metamorph.App.Infrastructure;
using Metamorph.Core.Localization;
using Metamorph.Core.Models;
using Metamorph.Core.Services;

namespace Metamorph.App.Bar;

public sealed class ScriptModule : LabeledModule
{
	private readonly ScriptModuleSettings _s;

	private DateTime _lastRun;

	private bool _busy;

	private bool _approved;

	public override int IntervalTicks => 2;

	public ScriptModule(BarContext context, ScriptModuleSettings settings) : base(context, settings.Label ?? "")
	{
		_s = settings;
		_approved = ScriptApprovals.IsApproved(settings);
		if (_approved)
		{
			SetValue("…", context.Muted);
		}
		else
		{
			// Команда пришла из темы (в том числе чужой, из галереи или файла) — без согласия пользователя не запускаем.
			SetValue("?", context.Alert);
			base.TextView.ToolTip = Loc.T("Скрипт из темы ещё не разрешён. Нажмите, чтобы посмотреть команду и разрешить.");
		}
		Clickable(OnClick);
	}

	private void OnClick()
	{
		if (!_approved)
		{
			if (!ScriptApprovals.Ask(_s))
			{
				return;
			}
			_approved = true;
			base.TextView.ToolTip = null;
			SetValue("…", Context.Muted);
			_lastRun = default(DateTime);
			return;
		}
		if (!string.IsNullOrWhiteSpace(_s.OnClick))
		{
			ScriptRunner.Fire(_s.OnClick);
			_lastRun = default(DateTime);
		}
	}

	public override void Update()
	{
		if (_approved && !_busy && !(DateTime.UtcNow - _lastRun < TimeSpan.FromSeconds(Math.Max(1, _s.IntervalSeconds))))
		{
			_busy = true;
			_lastRun = DateTime.UtcNow;
			_ = RunAsync();
		}
	}

	private async Task RunAsync()
	{
		try
		{
			string text = ScriptRunner.FirstLine(await ScriptRunner.RunAsync(_s.Command, TimeSpan.FromSeconds(Math.Clamp(_s.IntervalSeconds, 2, 30))));
			SetVisible(text.Length > 0);
			SetValue(text);
		}
		catch (Exception ex)
		{
			SetValue("!", Context.Alert);
			base.TextView.ToolTip = ex.Message;
		}
		finally
		{
			_busy = false;
		}
	}
}

/// <summary>
/// Разрешённые пользователем команды модулей-скриптов. Хранится SHA-256 от команды и действия по клику:
/// если тема поменяет команду, разрешение придётся дать заново.
/// </summary>
public static class ScriptApprovals
{
	private static readonly object Sync = new object();

	private static HashSet<string>? _cache;

	private static string FilePath => Path.Combine(App.Current.Services.Paths.Root, "script-approvals.json");

	public static string Key(ScriptModuleSettings s)
	{
		byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes((s.Command ?? "") + "\n" + (s.OnClick ?? "")));
		return Convert.ToHexString(hash);
	}

	public static bool IsApproved(ScriptModuleSettings s)
	{
		lock (Sync)
		{
			return Load().Contains(Key(s));
		}
	}

	public static bool Ask(ScriptModuleSettings s)
	{
		string text = Loc.T("Тема хочет выполнять на этом компьютере команду PowerShell") + " («" + s.Name + "»):\n\n" + s.Command
			+ (string.IsNullOrWhiteSpace(s.OnClick) ? "" : "\n\n" + Loc.T("По клику:") + "\n" + s.OnClick)
			+ "\n\n" + Loc.T("Разрешайте, только если доверяете автору темы. Разрешить?");
		if (MetaDialog.Show(text, "Metamorph", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
		{
			return false;
		}
		lock (Sync)
		{
			HashSet<string> set = Load();
			set.Add(Key(s));
			try
			{
				string tmp = FilePath + ".tmp";
				File.WriteAllText(tmp, JsonSerializer.Serialize(set.OrderBy((string k) => k).ToList()));
				File.Move(tmp, FilePath, overwrite: true);
			}
			catch (Exception ex)
			{
				Log.Warn("Скрипты: разрешение не сохранено — " + ex.Message);
			}
		}
		return true;
	}

	private static HashSet<string> Load()
	{
		if (_cache != null)
		{
			return _cache;
		}
		_cache = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		try
		{
			if (File.Exists(FilePath))
			{
				foreach (string k in JsonSerializer.Deserialize<List<string>>(File.ReadAllText(FilePath)) ?? new List<string>())
				{
					_cache.Add(k);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Скрипты: список разрешений не прочитан — " + ex.Message);
		}
		return _cache;
	}
}