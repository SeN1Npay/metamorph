using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Metamorph.App.Infrastructure;
using Metamorph.App.Music;
using Metamorph.App.Reminders;
using Metamorph.Core.Localization;
using Metamorph.Core.Services;

namespace Metamorph.App.Plus;

// Доступ к темам и обоям Metamorph через отражение — чтобы не зависеть от внутренних сигнатур App.
internal static class AppBridge
{
	private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

	private static object? Prop(object? target, string name)
	{
		try
		{
			return target?.GetType().GetProperty(name, Flags)?.GetValue(target);
		}
		catch
		{
			return null;
		}
	}

	private static object? Profiles => Prop(Prop(App.Current, "Services"), "Profiles");

	public static object? ActiveProfile => Prop(Prop(App.Current, "Session"), "Active");

	public static string? NameOf(object? profile) => Prop(profile, "Name") as string ?? Prop(profile, "Id") as string;

	public static List<(string Name, object Profile)> Themes()
	{
		List<(string, object)> result = new List<(string, object)>();
		try
		{
			object? store = Profiles;
			MethodInfo? load = store?.GetType().GetMethod("LoadAll", Flags, Type.EmptyTypes);
			if (load?.Invoke(store, null) is IEnumerable list)
			{
				foreach (object? item in list)
				{
					string? name = NameOf(item);
					if (item != null && !string.IsNullOrWhiteSpace(name))
					{
						result.Add((name, item));
					}
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("Плюс: список тем — " + ex.Message);
		}
		return result.OrderBy(t => t.Item1, StringComparer.CurrentCultureIgnoreCase).ToList();
	}

	public static async Task<bool> ApplyAsync(object profile)
	{
		MethodInfo? apply = typeof(App).GetMethods(Flags).FirstOrDefault(m => m.Name == "ApplyThemeAsync" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsInstanceOfType(profile));
		if (apply == null)
		{
			return false;
		}
		if (apply.Invoke(App.Current, new[] { profile }) is Task task)
		{
			await task;
		}
		return true;
	}

	public static string? WallpaperPath()
	{
		try
		{
			object? store = Profiles;
			object? active = ActiveProfile;
			if (store == null || active == null)
			{
				return null;
			}
			MethodInfo? resolve = store.GetType().GetMethods(Flags).FirstOrDefault(m => m.Name == "ResolveWallpaperPath" && m.GetParameters().Length == 1);
			return resolve?.Invoke(store, new[] { active }) as string;
		}
		catch
		{
			return null;
		}
	}
}

// Тема по времени суток (с плавным «переливом») и акцент из обоев.
internal static class PlusLook
{
	private static string? _slot;

	private static string? _wallpaper;

	private static bool _busy;

	public static string SlotAt(PlusSettings s, int hour)
	{
		if (hour >= s.NightHour || hour < s.DayHour)
		{
			return "night";
		}
		return hour >= s.EveningHour ? "evening" : "day";
	}

	public static void Tick(PlusSettings s)
	{
		if (s.TimeThemes)
		{
			string slot = SlotAt(s, DateTime.Now.Hour);
			if (_slot == null)
			{
				_slot = slot;
			}
			else if (slot != _slot)
			{
				_slot = slot;
				_ = ApplySlotAsync(s, slot);
			}
		}
		else
		{
			_slot = null;
		}
		UpdateWallpaperAccent(s);
	}

	public static Task ApplyNowAsync(PlusSettings s)
	{
		_slot = SlotAt(s, DateTime.Now.Hour);
		return ApplySlotAsync(s, _slot);
	}

	private static async Task ApplySlotAsync(PlusSettings s, string slot)
	{
		string wanted = slot == "night" ? s.NightTheme : (slot == "evening" ? s.EveningTheme : s.DayTheme);
		if (_busy || string.IsNullOrWhiteSpace(wanted) || string.Equals(AppBridge.NameOf(AppBridge.ActiveProfile), wanted, StringComparison.CurrentCultureIgnoreCase))
		{
			return;
		}
		object? profile = AppBridge.Themes().FirstOrDefault(t => string.Equals(t.Name, wanted, StringComparison.CurrentCultureIgnoreCase)).Profile;
		if (profile == null)
		{
			Log.Warn("Плюс: тема «" + wanted + "» не найдена");
			return;
		}
		_busy = true;
		try
		{
			await FadeOverlay.RunAsync(async () =>
			{
				if (!await AppBridge.ApplyAsync(profile))
				{
					Log.Warn("Плюс: не удалось применить тему");
				}
			});
			App.Current.Session?.Announce(slot == "night" ? "🌙" : (slot == "evening" ? "🌇" : "☀"), slot == "night" ? "Ночная тема" : (slot == "evening" ? "Вечерняя тема" : "Дневная тема"), wanted);
		}
		catch (Exception ex)
		{
			Log.Error("Плюс: тема по времени", ex);
		}
		finally
		{
			_busy = false;
		}
	}

	private static void UpdateWallpaperAccent(PlusSettings s)
	{
		if (!s.WallpaperAccent)
		{
			ReminderTheme.AccentOverride = null;
			_wallpaper = null;
			return;
		}
		string? path = AppBridge.WallpaperPath();
		if (path == _wallpaper)
		{
			return;
		}
		_wallpaper = path;
		string ext = Path.GetExtension(path ?? "").ToLowerInvariant();
		if (path == null || !File.Exists(path) || !new[] { ".jpg", ".jpeg", ".png", ".bmp", ".webp", ".gif", ".tif", ".tiff" }.Contains(ext))
		{
			return;
		}
		try
		{
			BitmapImage image = new BitmapImage();
			image.BeginInit();
			image.UriSource = new Uri(path);
			image.DecodePixelWidth = 48;
			image.CacheOption = BitmapCacheOption.OnLoad;
			image.EndInit();
			image.Freeze();
			ColorTools.FromCover(image, color =>
			{
				Color vivid = ColorTools.Vivid(color, ReminderTheme.IsDark);
				ReminderTheme.AccentOverride = "#" + vivid.R.ToString("X2") + vivid.G.ToString("X2") + vivid.B.ToString("X2");
			});
		}
		catch (Exception ex)
		{
			Log.Warn("Плюс: акцент из обоев — " + ex.Message);
		}
	}
}

// Плавный «перелив»: экран мягко затемняется, тема меняется под затемнением, затем проявляется.
internal static class FadeOverlay
{
	public static async Task RunAsync(Func<Task> action)
	{
		if (Motion.Reduced)
		{
			await action();
			return;
		}
		Window veil = new Window
		{
			WindowStyle = WindowStyle.None,
			AllowsTransparency = true,
			ResizeMode = ResizeMode.NoResize,
			Background = new SolidColorBrush(Color.FromRgb(10, 10, 16)),
			Topmost = true,
			ShowInTaskbar = false,
			ShowActivated = false,
			IsHitTestVisible = false,
			Left = SystemParameters.VirtualScreenLeft,
			Top = SystemParameters.VirtualScreenTop,
			Width = SystemParameters.VirtualScreenWidth,
			Height = SystemParameters.VirtualScreenHeight,
			Opacity = 0.0
		};
		veil.Show();
		await Animate(veil, 0.9, 420.0);
		try
		{
			await action();
			await Task.Delay(450);
		}
		finally
		{
			await Animate(veil, 0.0, 950.0);
			veil.Close();
		}
	}

	private static Task Animate(Window window, double to, double ms)
	{
		TaskCompletionSource done = new TaskCompletionSource();
		DoubleAnimation animation = new DoubleAnimation(to, new Duration(TimeSpan.FromMilliseconds(ms))) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
		animation.Completed += delegate
		{
			done.TrySetResult();
		};
		window.BeginAnimation(UIElement.OpacityProperty, animation);
		return done.Task;
	}
}

// «Пересобрать и обновить»: находит исходники рядом с exe, делает git pull (если есть),
// собирает в ту же папку, копирует темы и запускает новую версию.
internal static class SelfUpdater
{
	public static string? FindSourceRoot()
	{
		DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
		for (int i = 0; i < 7 && dir != null; i++, dir = dir.Parent)
		{
			if (File.Exists(Path.Combine(dir.FullName, "src", "Metamorph.App", "Metamorph.App.csproj")))
			{
				return dir.FullName;
			}
		}
		return null;
	}

	public static void Rebuild()
	{
		PlusDialogStrings.Ensure();
		string? root = FindSourceRoot();
		if (root == null)
		{
			MetaDialog.Show(Loc.T("Не нашла исходники Metamorph рядом с программой. Кнопка работает, когда Metamorph запущен из папки artifacts внутри проекта."), "Metamorph", MessageBoxButton.OK, MessageBoxImage.Information);
			return;
		}
		if (MetaDialog.Show(Loc.F("Metamorph закроется, соберётся из исходников в:\n{0}\nи запустится снова (обычно 30–90 секунд). Продолжить?", root), "Metamorph", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
		{
			return;
		}
		string output = AppContext.BaseDirectory.TrimEnd('\\', '/');
		string script = Path.Combine(Path.GetTempPath(), "metamorph-update.ps1");
		string q(string s) => "'" + s.Replace("'", "''") + "'";
		StringBuilder sb = new StringBuilder();
		sb.AppendLine("$Host.UI.RawUI.WindowTitle = 'Metamorph — обновление'");
		sb.AppendLine("Write-Host 'Обновляю Metamorph…' -ForegroundColor Cyan");
		sb.AppendLine("Start-Sleep -Seconds 2");
		sb.AppendLine("Get-Process Metamorph -ErrorAction SilentlyContinue | Stop-Process -Force");
		sb.AppendLine("Set-Location -LiteralPath " + q(root));
		sb.AppendLine("if ((Test-Path '.git') -and (Get-Command git -ErrorAction SilentlyContinue)) { git pull }");
		sb.AppendLine("dotnet publish src/Metamorph.App/Metamorph.App.csproj -c Release -r win-x64 --self-contained false -o " + q(output));
		sb.AppendLine("if ($LASTEXITCODE -ne 0) { Write-Host ''; Write-Host 'Сборка не удалась — пришлите строки с error ассистенту.' -ForegroundColor Red; Read-Host 'Enter — закрыть'; exit 1 }");
		sb.AppendLine("if (Test-Path 'themes') { New-Item -ItemType Directory -Force -Path (Join-Path " + q(output) + " 'themes') | Out-Null; Copy-Item -Path 'themes\\*' -Destination (Join-Path " + q(output) + " 'themes') -Recurse -Force }");
		sb.AppendLine("Start-Process -FilePath (Join-Path " + q(output) + " 'Metamorph.exe')");
		File.WriteAllText(script, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
		try
		{
			Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\"") { UseShellExecute = true });
			Application.Current.Shutdown();
		}
		catch (Exception ex)
		{
			MetaDialog.Show(Loc.T("Не удалось запустить обновление: ") + ex.Message, "Metamorph", MessageBoxButton.OK, MessageBoxImage.Warning);
		}
	}
}
