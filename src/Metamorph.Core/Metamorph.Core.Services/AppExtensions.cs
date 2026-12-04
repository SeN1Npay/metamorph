using System;
using System.Collections.Generic;
using System.Linq;

namespace Metamorph.Core.Services;

// Действие необязательного модуля: пункт в трее и кнопка в «Настройках»; Command — команда лаунчера/IPC.
public sealed record ExtensionAction(string Title, Action Run, string? Command = null, string? Hint = null);

// Ярлык необязательного модуля в меню «Пуск»: создаётся при установке, удаляется при удалении.
public sealed record ExtensionShortcut(string FileName, string Arguments, string Description);

// Точка подключения необязательных модулей локальной сборки. В публичной сборке все списки пусты.
public static class AppExtensions
{
	private static readonly object Gate = new object();

	private static readonly List<ExtensionAction> _actions = new List<ExtensionAction>();

	private static readonly List<ExtensionShortcut> _shortcuts = new List<ExtensionShortcut>();

	private static readonly List<Func<string[], bool>> _startup = new List<Func<string[], bool>>();

	public static IReadOnlyList<ExtensionAction> Actions
	{
		get
		{
			lock (Gate)
			{
				return _actions.ToArray();
			}
		}
	}

	public static IReadOnlyList<ExtensionShortcut> Shortcuts
	{
		get
		{
			lock (Gate)
			{
				return _shortcuts.ToArray();
			}
		}
	}

	public static void AddAction(ExtensionAction action)
	{
		ArgumentNullException.ThrowIfNull(action);
		lock (Gate)
		{
			_actions.Add(action);
		}
	}

	public static void AddShortcut(ExtensionShortcut shortcut)
	{
		ArgumentNullException.ThrowIfNull(shortcut);
		lock (Gate)
		{
			_shortcuts.Add(shortcut);
		}
	}

	// Обработчик запуска: true — модуль сам обработал аргументы, обычный старт программы не нужен.
	public static void AddStartupHandler(Func<string[], bool> handler)
	{
		ArgumentNullException.ThrowIfNull(handler);
		lock (Gate)
		{
			_startup.Add(handler);
		}
	}

	public static bool HandleStartup(string[] args)
	{
		Func<string[], bool>[] handlers;
		lock (Gate)
		{
			handlers = _startup.ToArray();
		}
		string[] safeArgs = args ?? Array.Empty<string>();
		return handlers.Any((Func<string[], bool> h) => h(safeArgs));
	}

	public static bool TryRunCommand(string? command)
	{
		if (string.IsNullOrEmpty(command))
		{
			return false;
		}
		ExtensionAction? action = Actions.FirstOrDefault((ExtensionAction a) => string.Equals(a.Command, command, StringComparison.Ordinal));
		if ((object?)action == null)
		{
			return false;
		}
		action.Run();
		return true;
	}

	internal static void RemoveAction(ExtensionAction action)
	{
		lock (Gate)
		{
			_actions.Remove(action);
		}
	}
}
