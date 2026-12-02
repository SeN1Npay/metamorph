using System.Collections.Generic;
using System.Linq;

namespace Metamorph.Core.Services;

// Чистая, тестируемая логика секретных последовательностей клавиш (например Konami-код): копит
// виртуальные коды клавиш и проверяет, не завершилась ли одна из зарегистрированных последовательностей.
// Сравнение по vk-кодам, а не по символам — не зависит от раскладки клавиатуры.
public sealed class SecretSequenceMatcher
{
	private readonly List<(string Name, int[] Sequence)> _secrets = new List<(string, int[])>();

	private readonly List<int> _recent = new List<int>();

	public void Register(string name, int[] sequence)
	{
		_secrets.Add((name, sequence));
	}

	// Возвращает имя секрета, если он только что завершился этим нажатием, иначе null.
	public string? Push(int vkCode)
	{
		_recent.Add(vkCode);
		int maxLen = _secrets.Count == 0 ? 0 : _secrets.Max(s => s.Sequence.Length);
		if (_recent.Count > maxLen)
		{
			_recent.RemoveRange(0, _recent.Count - maxLen);
		}
		foreach ((string name, int[] sequence) in _secrets)
		{
			if (_recent.Count >= sequence.Length && _recent.Skip(_recent.Count - sequence.Length).SequenceEqual(sequence))
			{
				return name;
			}
		}
		return null;
	}
}
