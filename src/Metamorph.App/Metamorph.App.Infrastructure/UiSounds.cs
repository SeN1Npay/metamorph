using System;
using System.Collections.Generic;
using System.IO;
using System.Media;

namespace Metamorph.App.Infrastructure;

// Тихие звуки интерфейса, синтезируются прямо в памяти (без файлов): щелчок, «пуф», колокольчик, «готово».
internal static class UiSounds
{
	private const int Rate = 44100;

	private static readonly Dictionary<string, SoundPlayer> Players = new Dictionary<string, SoundPlayer>();

	public static bool Enabled { get; set; } = true;

	public static void Click() => Play("click", () => Notes(0.16, (1700.0, 0.018)));

	public static void Pop() => Play("pop", () => Sweep(560.0, 1050.0, 0.11, 0.22));

	public static void Chime() => Play("chime", () => Notes(0.24, (880.0, 0.24), (1318.5, 0.42)));

	public static void Success() => Play("success", () => Notes(0.2, (660.0, 0.07), (990.0, 0.16)));

	public static void Soft() => Play("soft", () => Notes(0.14, (740.0, 0.16)));

	private static void Play(string key, Func<float[]> make)
	{
		if (!Enabled)
		{
			return;
		}
		try
		{
			if (!Players.TryGetValue(key, out SoundPlayer? player))
			{
				player = new SoundPlayer(new MemoryStream(Wav(make())));
				player.Load();
				Players[key] = player;
			}
			player.Play();
		}
		catch
		{
		}
	}

	private static float[] Notes(double volume, params (double Freq, double Seconds)[] notes)
	{
		List<float> samples = new List<float>();
		foreach ((double freq, double seconds) in notes)
		{
			int n = (int)(Rate * seconds);
			for (int i = 0; i < n; i++)
			{
				double t = (double)i / Rate;
				double attack = Math.Min(1.0, t / 0.004);
				double decay = Math.Exp(-t * 4.0 / seconds);
				double tone = Math.Sin(2.0 * Math.PI * freq * t) * 0.8 + Math.Sin(4.0 * Math.PI * freq * t) * 0.2;
				samples.Add((float)(tone * attack * decay * volume));
			}
		}
		return samples.ToArray();
	}

	private static float[] Sweep(double from, double to, double seconds, double volume)
	{
		int n = (int)(Rate * seconds);
		float[] samples = new float[n];
		double phase = 0.0;
		for (int i = 0; i < n; i++)
		{
			double k = (double)i / n;
			double freq = from + (to - from) * k * k;
			phase += 2.0 * Math.PI * freq / Rate;
			double env = Math.Min(1.0, k / 0.05) * Math.Pow(1.0 - k, 2.0);
			samples[i] = (float)(Math.Sin(phase) * env * volume);
		}
		return samples;
	}

	private static byte[] Wav(float[] samples)
	{
		using MemoryStream ms = new MemoryStream();
		using BinaryWriter w = new BinaryWriter(ms);
		int data = samples.Length * 2;
		w.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
		w.Write(36 + data);
		w.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E', (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
		w.Write(16);
		w.Write((short)1);
		w.Write((short)1);
		w.Write(Rate);
		w.Write(Rate * 2);
		w.Write((short)2);
		w.Write((short)16);
		w.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
		w.Write(data);
		foreach (float s in samples)
		{
			w.Write((short)Math.Round(Math.Clamp(s, -1.0f, 1.0f) * 32000.0f));
		}
		w.Flush();
		return ms.ToArray();
	}
}
