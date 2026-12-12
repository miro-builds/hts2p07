using System.Windows;

namespace Hts2p07.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var viewModel = new MainViewModel();
        var window = new MainWindow(viewModel);
        MainWindow = window;
        window.Show();

        // A file dropped on hts2p07.exe, or passed on the command line, is opened at once.
        if (e.Args.Length > 0 && File.Exists(e.Args[0]))
            viewModel.Load(e.Args[0]);
    }
}
