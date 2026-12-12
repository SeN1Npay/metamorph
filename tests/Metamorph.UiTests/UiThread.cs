using System;
using System.Threading;
using System.Windows.Threading;

namespace Metamorph.UiTests;

// Один STA-поток с диспетчером на все тесты: объекты WPF (шаблоны, кисти темы плеера) привязаны к потоку,
// в котором созданы, поэтому все проверки идут через него. Исключения из Invoke доходят до теста.
internal static class UiThread
{
	private static readonly Lazy<Dispatcher> Instance = new Lazy<Dispatcher>(() =>
	{
		Dispatcher? dispatcher = null;
		using ManualResetEventSlim ready = new ManualResetEventSlim();
		Thread thread = new Thread(() =>
		{
			dispatcher = Dispatcher.CurrentDispatcher;
			ready.Set();
			Dispatcher.Run();
		})
		{
			IsBackground = true,
			Name = "Metamorph.UiTests"
		};
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		ready.Wait();
		return dispatcher!;
	}, LazyThreadSafetyMode.ExecutionAndPublication);

	public static void Run(Action action) => Instance.Value.Invoke(action);

	// Прокрутить очередь диспетчера внутри теста: привязки в дереве, которое ещё не стоит в окне,
	// подключаются отложенно (приоритет DataBind) — в приложении это делает обычный цикл сообщений.
	public static void Flush()
	{
		Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
	}
}
