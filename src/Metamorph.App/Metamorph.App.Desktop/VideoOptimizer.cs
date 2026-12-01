using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Metamorph.Core.Services;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

namespace Metamorph.App.Desktop;

// Тяжёлое видео для обоев (4K, 60 кадров/с) один раз пережимаем средствами Windows под размер экрана
// и не больше 30 кадров/с. Дальше на рабочем столе играет лёгкая копия — декодер и видеокарта почти не заняты.
//
// v3: раньше источник читался через FileStream.AsRandomAccessStream(). На большом 4K-файле Media Foundation
// зависал навсегда уже в CreateFromStreamAsync и утягивал за собой всё видео процесса: ни один MediaElement
// больше не открывался, и на рабочем столе висел стоп-кадр (постер). Теперь:
//  * исходник сначала копируется в личный файл (никто другой его не открывает — нет спора за oplock
//    с проигрывателем обоев), и Windows читает его родным StorageFile;
//  * каждый шаг ограничен по времени — зависание становится обычной ошибкой (играем оригинал).
internal static class VideoOptimizer
{
	private const int Version = 3;

	private const int MaxCached = 6;

	private static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(30.0);

	private static readonly TimeSpan TranscodeTimeout = TimeSpan.FromMinutes(15.0);

	private static readonly object Gate = new object();

	private static readonly HashSet<string> Running = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	// Возвращает готовую лёгкую копию или null (тогда играем оригинал).
	// Если копии нет, а видео тяжёлое, — пережимает в фоне и по готовности вызывает onReady (с чужого потока).
	public static string? TryGet(string sourcePath, string cacheDir, int screenWidth, int screenHeight, Action<string>? onReady)
	{
		try
		{
			FileInfo fileInfo = new FileInfo(sourcePath);
			if (!fileInfo.Exists || screenWidth <= 0 || screenHeight <= 0)
			{
				return null;
			}
			string key = Key(fileInfo, screenWidth, screenHeight);
			string target = Path.Combine(cacheDir, key + ".mp4");
			string skip = Path.Combine(cacheDir, key + ".skip");
			if (File.Exists(target))
			{
				Touch(target);
				return target;
			}
			// Неудачу не повторяем каждый запуск, но через сутки пробуем снова.
			if (File.Exists(skip) && DateTime.UtcNow - File.GetLastWriteTimeUtc(skip) < TimeSpan.FromDays(1.0))
			{
				return null;
			}
			lock (Gate)
			{
				if (!Running.Add(key))
				{
					return null;
				}
			}
			Task.Run(async delegate
			{
				try
				{
					string? made = await OptimizeAsync(fileInfo, cacheDir, key, target, skip, screenWidth, screenHeight);
					if (made != null)
					{
						onReady?.Invoke(made);
					}
				}
				catch (Exception ex)
				{
					Log.Warn("Видеообои: не удалось облегчить «" + fileInfo.Name + "» — играю оригинал. " + ex.GetType().Name + ": " + ex.Message);
					TryWrite(skip, ex.ToString());
					TryDelete(Path.Combine(cacheDir, Path.GetFileName(target) + ".part"));
				}
				finally
				{
					lock (Gate)
					{
						Running.Remove(key);
					}
				}
			});
		}
		catch (Exception ex2)
		{
			Log.Warn("Видеообои: облегчение — " + ex2.Message);
		}
		return null;
	}

	private static async Task<string?> OptimizeAsync(FileInfo source, string cacheDir, string key, string target, string skip, int screenWidth, int screenHeight)
	{
		Directory.CreateDirectory(cacheDir);
		string tempDir = Path.Combine(cacheDir, "tmp");
		Directory.CreateDirectory(tempDir);
		string srcCopy = Path.Combine(tempDir, key + source.Extension);
		string partName = Path.GetFileName(target) + ".part";
		string partPath = Path.Combine(cacheDir, partName);
		try
		{
			// Личная копия исходника: проигрыватель обоев держит оригинал, а с копией Windows работает спокойно.
			TryDelete(srcCopy);
			using (FileStream input = new FileStream(source.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1048576, useAsync: true))
			using (FileStream copy = new FileStream(srcCopy, FileMode.Create, FileAccess.Write, FileShare.None, 1048576, useAsync: true))
			{
				await input.CopyToAsync(copy, 1048576);
			}
			StorageFile srcFile = await WithTimeout(StorageFile.GetFileFromPathAsync(srcCopy).AsTask(), StepTimeout, "открытие файла");
			MediaEncodingProfile srcProfile = await WithTimeout(MediaEncodingProfile.CreateFromFileAsync(srcFile).AsTask(), StepTimeout, "чтение параметров видео");
			VideoEncodingProperties? video = srcProfile.Video;
			if (video == null || video.Width == 0 || video.Height == 0)
			{
				TryWrite(skip, "no video stream");
				return null;
			}
			uint num = video.FrameRate?.Numerator ?? 0u;
			uint den = Math.Max(1u, video.FrameRate?.Denominator ?? 1u);
			double fpsIn = (num == 0) ? 0.0 : ((double)num / (double)den);
			double fps = fpsIn;
			uint outDen = den;
			while (fps > 32.0)
			{
				outDen *= 2;
				fps /= 2.0;
			}
			// «Заполнение» — берём больший из масштабов, чтобы картинка не стала мыльной ни по одной стороне.
			double scale = Math.Min(1.0, Math.Max((double)screenWidth / (double)video.Width, (double)screenHeight / (double)video.Height));
			bool tooBig = scale < 0.8;
			bool tooFast = outDen != den;
			if (!tooBig && !tooFast)
			{
				TryWrite(skip, $"light enough {video.Width}x{video.Height}@{fpsIn:0.##}");
				return null;
			}
			if (!tooBig)
			{
				scale = 1.0;
			}
			uint width = Even(video.Width * scale);
			uint height = Even(video.Height * scale);
			MediaEncodingProfile profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
			profile.Video.Width = width;
			profile.Video.Height = height;
			if (num != 0)
			{
				profile.Video.FrameRate.Numerator = num;
				profile.Video.FrameRate.Denominator = outDen;
			}
			profile.Video.PixelAspectRatio.Numerator = 1u;
			profile.Video.PixelAspectRatio.Denominator = 1u;
			double rate = (fps > 0.0) ? fps : 30.0;
			uint bitrate = (uint)Math.Clamp((double)width * (double)height * rate * 0.12, 2000000.0, 16000000.0);
			if (video.Bitrate != 0)
			{
				bitrate = Math.Min(bitrate, video.Bitrate);
			}
			profile.Video.Bitrate = bitrate;
			if (srcProfile.Audio == null)
			{
				profile.Audio = null;
			}
			TryDelete(partPath);
			StorageFolder folder = await WithTimeout(StorageFolder.GetFolderFromPathAsync(cacheDir).AsTask(), StepTimeout, "папка кэша");
			StorageFile dstFile = await WithTimeout(folder.CreateFileAsync(partName, CreationCollisionOption.ReplaceExisting).AsTask(), StepTimeout, "создание файла");
			MediaTranscoder transcoder = new MediaTranscoder
			{
				HardwareAccelerationEnabled = true
			};
			Log.Info($"Видеообои: «{source.Name}» {video.Width}x{video.Height}, {fpsIn:0.##} кадр/с — тяжело для экрана {screenWidth}x{screenHeight}, облегчаю до {width}x{height}, {fps:0.##} кадр/с (один раз, в фоне)…");
			Stopwatch stopwatch = Stopwatch.StartNew();
			PrepareTranscodeResult prepared = await WithTimeout(transcoder.PrepareFileTranscodeAsync(srcFile, dstFile, profile).AsTask(), StepTimeout, "подготовка пережатия");
			if (!prepared.CanTranscode)
			{
				TryDelete(partPath);
				TryWrite(skip, "cannot transcode: " + prepared.FailureReason);
				Log.Warn($"Видеообои: Windows не может пережать «{source.Name}» ({prepared.FailureReason}) — играю оригинал.");
				return null;
			}
			using (CancellationTokenSource cts = new CancellationTokenSource(TranscodeTimeout))
			{
				await WithTimeout(prepared.TranscodeAsync().AsTask(cts.Token), TranscodeTimeout + TimeSpan.FromSeconds(10.0), "пережатие");
			}
			FileInfo part = new FileInfo(partPath);
			if (!part.Exists || part.Length < 1024)
			{
				TryDelete(partPath);
				TryWrite(skip, "empty output");
				Log.Warn("Видеообои: пережатие «" + source.Name + "» дало пустой файл — играю оригинал.");
				return null;
			}
			File.Move(partPath, target, overwrite: true);
			Log.Info($"Видеообои: «{source.Name}» облегчено за {stopwatch.Elapsed.TotalSeconds:0} с: {source.Length / 1048576} МБ → {part.Length / 1048576} МБ, {width}x{height}, {fps:0.##} кадр/с.");
			Prune(cacheDir, target);
			return target;
		}
		finally
		{
			TryDelete(srcCopy);
		}
	}

	// Ждём шаг Windows не больше timeout: зависшая операция становится ошибкой, а не вечным ожиданием.
	private static async Task<T> WithTimeout<T>(Task<T> task, TimeSpan timeout, string stage)
	{
		if (await Task.WhenAny(task, Task.Delay(timeout)).ConfigureAwait(false) != task)
		{
			Observe(task);
			throw new TimeoutException($"шаг «{stage}» не уложился в {timeout.TotalSeconds:0} с");
		}
		return await task.ConfigureAwait(false);
	}

	private static async Task WithTimeout(Task task, TimeSpan timeout, string stage)
	{
		if (await Task.WhenAny(task, Task.Delay(timeout)).ConfigureAwait(false) != task)
		{
			Observe(task);
			throw new TimeoutException($"шаг «{stage}» не уложился в {timeout.TotalSeconds:0} с");
		}
		await task.ConfigureAwait(false);
	}

	private static void Observe(Task task)
	{
		task.ContinueWith(static t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);
	}

	private static string Key(FileInfo file, int screenWidth, int screenHeight)
	{
		string s = $"{file.FullName.ToLowerInvariant()}|{file.Length}|{file.LastWriteTimeUtc.Ticks}|{screenWidth}x{screenHeight}|v{Version}";
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).Substring(0, 16).ToLowerInvariant();
	}

	private static uint Even(double value)
	{
		uint num = (uint)Math.Round(value);
		return Math.Max(2u, num - num % 2u);
	}

	// Храним несколько последних копий, остальное удаляем.
	private static void Prune(string cacheDir, string keep)
	{
		try
		{
			foreach (FileInfo item in new DirectoryInfo(cacheDir).GetFiles("*.mp4").OrderByDescending((FileInfo f) => f.LastWriteTimeUtc).Skip(MaxCached))
			{
				if (!string.Equals(item.FullName, keep, StringComparison.OrdinalIgnoreCase))
				{
					TryDelete(item.FullName);
					TryDelete(Path.ChangeExtension(item.FullName, ".skip"));
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Видеообои: уборка облегчённых копий — " + ex.Message);
		}
	}

	private static void Touch(string path)
	{
		try
		{
			File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
		}
		catch
		{
		}
	}

	private static void TryWrite(string path, string text)
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllText(path, text);
		}
		catch
		{
		}
	}

	private static void TryDelete(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}
		catch
		{
		}
	}
}
