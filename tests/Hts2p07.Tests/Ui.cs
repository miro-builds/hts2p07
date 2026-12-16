using System.Windows;
using System.Windows.Threading;
using Hts2p07.Desktop;

namespace Hts2p07.Tests;

/// <summary>One window thread for the tests, with the application and its theme: WPF allows one application per process.</summary>
internal static class Ui
{
    private static readonly Lazy<Dispatcher> Thread = new(Start);

    public static void Run(Func<Task> test) => Thread.Value.InvokeAsync(test).Task.Unwrap().GetAwaiter().GetResult();

    /// <summary>Opens the window out of sight and waits until it is drawn.</summary>
    public static MainWindow Open(MainViewModel vm)
    {
        var window = new MainWindow(vm)
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -32000,
            Top = -32000,
            ShowActivated = false,
            ShowInTaskbar = false,
        };
        window.Show();
        Idle(window);
        window.UpdateLayout();
        Idle(window);
        return window;
    }

    private static void Idle(DispatcherObject o) => o.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static Dispatcher Start()
    {
        var ready = new TaskCompletionSource<Dispatcher>();
        var thread = new Thread(() =>
        {
            try
            {
                var dispatcher = Dispatcher.CurrentDispatcher;
                // The application posts its own start, which would open the main window on the screen: that is dropped.
                var posted = new List<DispatcherOperation>();
                DispatcherHookEventHandler collect = (_, e) => posted.Add(e.Operation);
                dispatcher.Hooks.OperationPosted += collect;
                var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                dispatcher.Hooks.OperationPosted -= collect;
                posted.ForEach(o => o.Abort());
                app.InitializeComponent();
                ready.SetResult(dispatcher);
            }
            catch (Exception ex)
            {
                ready.SetException(ex);
                return;
            }
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.GetAwaiter().GetResult();
    }
}
