using System.IO.Compression;
using System.Reflection;
using System.Windows;

namespace Hts2p07.Desktop;

public partial class App : Application
{
    /// <summary>The libraries are inside hts2p07.exe, compressed (see the project file), and are loaded from there: the
    /// program is one file, and nothing is unpacked on the disk.</summary>
    static App() => AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
    {
        using var packed = typeof(App).Assembly.GetManifestResourceStream(new AssemblyName(e.Name).Name + ".dll.gz");
        if (packed is null) return null;
        using var unpacked = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionMode.Decompress)) gzip.CopyTo(unpacked);
        return Assembly.Load(unpacked.ToArray());
    };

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
