using System;
using System.Buffers.Binary;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Metamorph.App.Music;
using Metamorph.Core.Music;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// Discord Rich Presence через локальный канал discord-ipc-N: в профиле видно «Слушает Артист — Трек» с обложкой.
// Нужен Application ID (discord.com/developers → New Application) — вводится во вкладке «Музыка».
internal sealed class DiscordPresence : IDisposable
{
	private readonly SemaphoreSlim _lock = new SemaphoreSlim(1, 1);

	private NamedPipeClientStream? _pipe;

	private string? _lastKey;

	private DateTime _retryAt;

	private bool _disposed;

	public string ClientId { get; }

	public DiscordPresence(string clientId)
	{
		ClientId = clientId;
	}

	public void Update(MusicTrack? track, bool playing, TimeSpan position, TimeSpan duration)
	{
		if (_disposed)
		{
			return;
		}
		long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
		long start = now - (long)position.TotalSeconds;
		string key = track == null || !playing ? "idle" : track.Id + "|" + start / 4;
		if (key == _lastKey)
		{
			return;
		}
		_lastKey = key;
		object? activity = null;
		if (track != null && playing)
		{
			activity = new
			{
				type = 2,
				details = Cut(track.FullTitle, 120),
				state = Cut(track.ArtistText.Length > 0 ? track.ArtistText : "Яндекс Музыка", 120),
				timestamps = duration > TimeSpan.Zero ? (object)new { start, end = start + (long)duration.TotalSeconds } : new { start },
				assets = new
				{
					large_image = track.Cover(400),
					large_text = Cut(track.AlbumTitle.Length > 0 ? track.AlbumTitle : track.FullTitle, 120),
					small_text = "Metamorph"
				},
				buttons = LocalMusic.IsLocal(track) ? null : new[] { new { label = "Слушать в Яндекс Музыке", url = "https://music.yandex.ru/album/" + track.AlbumId + "/track/" + track.Id } }
			};
		}
		object payload = new
		{
			cmd = "SET_ACTIVITY",
			args = new { pid = Environment.ProcessId, activity },
			nonce = Guid.NewGuid().ToString()
		};
		string json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull });
		Task.Run(() => SendAsync(json));
	}

	private static string Cut(string s, int max) => s.Length <= max ? s : s.Substring(0, max - 1) + "…";

	private async Task SendAsync(string json)
	{
		await _lock.WaitAsync().ConfigureAwait(false);
		try
		{
			if (!await EnsureAsync().ConfigureAwait(false))
			{
				_lastKey = null;
				return;
			}
			await WriteAsync(1, json).ConfigureAwait(false);
		}
		catch (Exception ex)
		{
			Log.Warn("Discord: " + ex.Message);
			ClosePipe();
			_lastKey = null;
		}
		finally
		{
			_lock.Release();
		}
	}

	private async Task<bool> EnsureAsync()
	{
		if (_pipe != null && _pipe.IsConnected)
		{
			return true;
		}
		ClosePipe();
		if (_disposed || DateTime.UtcNow < _retryAt)
		{
			return false;
		}
		for (int i = 0; i < 10 && _pipe == null; i++)
		{
			NamedPipeClientStream pipe = new NamedPipeClientStream(".", "discord-ipc-" + i, PipeDirection.InOut, PipeOptions.Asynchronous);
			try
			{
				await pipe.ConnectAsync(250).ConfigureAwait(false);
				_pipe = pipe;
			}
			catch
			{
				pipe.Dispose();
			}
		}
		if (_pipe == null)
		{
			_retryAt = DateTime.UtcNow.AddSeconds(30.0);
			return false;
		}
		await WriteAsync(0, JsonSerializer.Serialize(new { v = 1, client_id = ClientId })).ConfigureAwait(false);
		NamedPipeClientStream reading = _pipe;
		_ = Task.Run(() => ReadLoopAsync(reading));
		return true;
	}

	private async Task WriteAsync(int op, string json)
	{
		NamedPipeClientStream pipe = _pipe ?? throw new InvalidOperationException("нет соединения");
		byte[] body = Encoding.UTF8.GetBytes(json);
		byte[] frame = new byte[8 + body.Length];
		BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(0, 4), op);
		BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(4, 4), body.Length);
		body.CopyTo(frame, 8);
		await pipe.WriteAsync(frame).ConfigureAwait(false);
		await pipe.FlushAsync().ConfigureAwait(false);
	}

	// Читаем и выбрасываем ответы Discord, чтобы канал не забился.
	private async Task ReadLoopAsync(NamedPipeClientStream pipe)
	{
		byte[] header = new byte[8];
		try
		{
			while (pipe.IsConnected && !_disposed)
			{
				if (!await FillAsync(pipe, header).ConfigureAwait(false))
				{
					break;
				}
				int length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4, 4));
				if (length < 0 || length > 1 << 20 || !await FillAsync(pipe, new byte[length]).ConfigureAwait(false))
				{
					break;
				}
			}
		}
		catch
		{
		}
		if (ReferenceEquals(pipe, _pipe))
		{
			ClosePipe();
			_lastKey = null;
		}
	}

	private static async Task<bool> FillAsync(NamedPipeClientStream pipe, byte[] buffer)
	{
		int read = 0;
		while (read < buffer.Length)
		{
			int n = await pipe.ReadAsync(buffer.AsMemory(read)).ConfigureAwait(false);
			if (n <= 0)
			{
				return false;
			}
			read += n;
		}
		return true;
	}

	private void ClosePipe()
	{
		try
		{
			_pipe?.Dispose();
		}
		catch
		{
		}
		_pipe = null;
	}

	public void Dispose()
	{
		_disposed = true;
		ClosePipe();
	}
}
