using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Metamorph.Core.Mascot;

namespace Metamorph.Core.Assistant;

public sealed record ExtensionTool(LlmTool Tool, Func<JsonObject, AssistantSource, Task<string>> Run);

// Точка расширения Меты: приложение добавляет свои команды (напоминания, задачи, фокус)
// и инструменты для языковой модели. AssistantEngine спрашивает их раньше своих команд.
public static class AssistantExtensions
{
	public static readonly List<Func<string, AssistantSource, Task<AssistantReply?>>> Handlers = new List<Func<string, AssistantSource, Task<AssistantReply?>>>();

	public static readonly List<ExtensionTool> Tools = new List<ExtensionTool>();

	public static async Task<AssistantReply?> TryHandleAsync(string text, AssistantSource source)
	{
		foreach (Func<string, AssistantSource, Task<AssistantReply?>> handler in Handlers.ToArray())
		{
			try
			{
				AssistantReply? reply = await handler(text, source);
				if ((object?)reply != null)
				{
					return reply;
				}
			}
			catch (Exception ex)
			{
				return new AssistantReply("Не получилось: " + ex.Message, IntentKind.Unknown, MascotAction.Think);
			}
		}
		return null;
	}

	public static async Task<string?> TryRunToolAsync(string name, JsonObject args, AssistantSource source)
	{
		foreach (ExtensionTool tool in Tools.ToArray())
		{
			if (tool.Tool.Name != name)
			{
				continue;
			}
			try
			{
				return await tool.Run(args, source);
			}
			catch (Exception ex)
			{
				return "error: " + ex.Message;
			}
		}
		return null;
	}
}
