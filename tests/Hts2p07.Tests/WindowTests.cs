using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Hts2p07.Desktop;
using MaterialDesignThemes.Wpf;

namespace Hts2p07.Tests;

public class WindowTests
{
    [Fact]
    public async Task The_view_model_walks_from_a_rom_to_its_conversion()
    {
        var dir = Directory.CreateTempSubdirectory("hts2p07-vm-");
        try
        {
            var input = Path.Combine(dir.FullName, "tune.bin");
            File.WriteAllBytes(input, SyntheticRom.Create(o2Input: 3));
            var vm = new MainViewModel();
            Assert.Equal(ViewState.Empty, vm.State);

            vm.Load(input);
            Assert.Equal(ViewState.Ready, vm.State);
            Assert.Equal("Ready to convert", vm.StatusTitle);
            Assert.Contains(vm.Warnings, w => w.StartsWith("Close Loop > O2 Input is O2 (d14)", StringComparison.Ordinal));
            Assert.True(vm.ConvertCommand.CanExecute(null));

            await vm.ConvertAsync();
            Assert.Equal(ViewState.Done, vm.State);
            Assert.True(File.Exists(Path.Combine(dir.FullName, "tune_P07.bin")));

            vm.Load(Path.Combine(dir.FullName, "tune_P07.bin"));
            Assert.Equal(ViewState.AlreadyConverted, vm.State);
            Assert.False(vm.ConvertCommand.CanExecute(null));

            File.WriteAllBytes(input, new byte[100]);
            vm.Load(input);
            Assert.Equal(ViewState.Refused, vm.State);

            vm.Clear();
            Assert.Equal(ViewState.Empty, vm.State);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void The_version_shown_drops_a_zero_patch_number()
    {
        Assert.Matches(@"^\d+\.\d+(\.\d+)?$", new MainViewModel().Version);
    }

    /// <summary>
    /// Renders the window in each of its states, light and dark, to PNG files in the folder <c>HTS2P07_RENDER</c> names,
    /// and fails if a resource the window uses is missing from the theme. Without the variable it does nothing.
    /// </summary>
    [Fact]
    public void The_window_renders_in_every_state()
    {
        if (Environment.GetEnvironmentVariable("HTS2P07_RENDER") is not { } folder) return;
        Directory.CreateDirectory(folder);
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { RenderAll(folder); }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    private static void RenderAll(string folder)
    {
        var app = new App();
        app.InitializeComponent();
        string[] keys = ["MaterialDesign.Brush.Background", "MaterialDesign.Brush.Foreground", "MaterialDesign.Brush.Primary",
            "MaterialDesignOutlinedButton", "MaterialDesignRaisedButton", "MaterialDesignIconButton", "MaterialDesignFlatButton"];
        var missing = keys.Where(k => app.TryFindResource(k) is null).ToList();
        if (missing.Count > 0) throw new InvalidOperationException("Missing resources: " + string.Join(", ", missing));

        // HTS2P07_RENDER_WORK: the folder the pictures show (a new folder, deleted afterwards); a temporary one otherwise.
        var shown = Environment.GetEnvironmentVariable("HTS2P07_RENDER_WORK");
        var work = shown is null ? Directory.CreateTempSubdirectory("hts2p07-render-") : Directory.CreateDirectory(shown);
        try
        {
            var tune = Path.Combine(work.FullName, "D16Z6 street.bin");
            File.WriteAllBytes(tune, SyntheticRom.Create(o2Input: 3));
            var good = Path.Combine(work.FullName, "B18C turbo.bin");
            File.WriteAllBytes(good, SyntheticRom.Create());
            var bad = Path.Combine(work.FullName, "stock P28.bin");
            var stock = SyntheticRom.Create();
            "XXXXXXXXXXXXXX"u8.CopyTo(stock.AsSpan(0x7FF2));
            File.WriteAllBytes(bad, stock);

            // The theme the app declares, switched the way Windows would switch it.
            var bundled = app.Resources.MergedDictionaries.OfType<BundledTheme>().Single();
            foreach (var dark in new[] { false, true })
            {
                bundled.BaseTheme = dark ? BaseTheme.Dark : BaseTheme.Light;
                var suffix = dark ? "dark" : "light";

                var vm = new MainViewModel();
                Render(vm, Path.Combine(folder, $"1-empty-{suffix}.png"));
                vm.Load(tune);
                Render(vm, Path.Combine(folder, $"2-ready-with-warning-{suffix}.png"));
                vm.Load(good);
                Render(vm, Path.Combine(folder, $"3-ready-{suffix}.png"));
                vm.ConvertAsync().GetAwaiter().GetResult();
                Render(vm, Path.Combine(folder, $"4-done-{suffix}.png"));
                vm.Load(Path.Combine(work.FullName, "B18C turbo_P07.bin"));
                Render(vm, Path.Combine(folder, $"5-already-{suffix}.png"));
                vm.Load(bad);
                Render(vm, Path.Combine(folder, $"6-refused-{suffix}.png"));
                File.Delete(Path.Combine(work.FullName, "B18C turbo_P07.bin"));
            }
        }
        finally { work.Delete(true); }
    }

    private static void Render(MainViewModel vm, string path)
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
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        window.UpdateLayout();
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

        var root = (FrameworkElement)window.Content;
        var dpi = VisualTreeHelper.GetDpi(window);
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(root.ActualWidth * dpi.DpiScaleX), (int)Math.Ceiling(root.ActualHeight * dpi.DpiScaleY),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(window.Background, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
            dc.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
        }
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (var stream = File.Create(path)) encoder.Save(stream);
        window.Close();
    }
}
