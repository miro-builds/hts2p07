using System.IO.Compression;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Hts2p07.Desktop;
using MaterialDesignThemes.Wpf;

namespace Hts2p07.Tests;

/// <summary>What the window does with a dropped file and with a file that exists, and what hts2p07.exe carries.</summary>
public class ProgramTests
{
    /// <summary>Every library the program needs that is not part of Windows is inside the exe, byte for byte.</summary>
    [Fact]
    public void The_exe_carries_every_library_it_needs()
    {
        var exe = typeof(App).Assembly;
        var checkedNames = new HashSet<string>();
        var todo = new Queue<Assembly>([exe]);
        while (todo.Count > 0)
            foreach (var name in todo.Dequeue().GetReferencedAssemblies())
            {
                var library = Assembly.Load(name);
                if (library.GlobalAssemblyCache || !checkedNames.Add(name.Name)) continue;
                using var packed = exe.GetManifestResourceStream(name.Name + ".dll.gz");
                Assert.True(packed is not null, $"{name.Name}.dll is not in hts2p07.exe");
                using var gzip = new GZipStream(packed, CompressionMode.Decompress);
                using var unpacked = new MemoryStream();
                gzip.CopyTo(unpacked);
                Assert.Equal(File.ReadAllBytes(library.Location), unpacked.ToArray());
                todo.Enqueue(library);
            }
        Assert.Contains("Hts2p07.Core", checkedNames);
        Assert.Contains("MaterialDesignThemes.Wpf", checkedNames);
    }

    [Fact]
    public void A_dropped_file_is_opened() => Ui.Run(() =>
    {
        var dir = TempFolder("hts2p07-drop-");
        try
        {
            var input = Path.Combine(dir.FullName, "tune.bin");
            File.WriteAllBytes(input, SyntheticRom.Create());
            var vm = new MainViewModel();
            var window = Ui.Open(vm);

            var over = Drag(window, DragDrop.DragOverEvent, new DataObject(DataFormats.FileDrop, new[] { input }));
            Assert.Equal(DragDropEffects.Copy, over.Effects);
            Assert.True(vm.IsDragOver);
            Drag(window, DragDrop.DropEvent, new DataObject(DataFormats.FileDrop, new[] { input }));
            Assert.False(vm.IsDragOver);
            Assert.Equal(ViewState.Ready, vm.State);
            Assert.Equal("tune.bin", vm.FileName);

            Assert.Equal(DragDropEffects.None, Drag(window, DragDrop.DragOverEvent, new DataObject("some text")).Effects);
            window.Close();
        }
        finally { dir.Delete(true); }
        return Task.CompletedTask;
    });

    [Fact]
    public void An_existing_rom_is_replaced_only_after_a_yes() => Ui.Run(async () =>
    {
        var dir = TempFolder("hts2p07-replace-");
        try
        {
            var input = Path.Combine(dir.FullName, "tune.bin");
            var output = Path.Combine(dir.FullName, "tune_P07.bin");
            File.WriteAllBytes(input, SyntheticRom.Create());
            File.WriteAllText(output, "tuned since");
            var vm = new MainViewModel();
            var window = Ui.Open(vm);
            vm.Load(input);

            await Answer(vm, "Cancel");
            Assert.Equal(ViewState.Ready, vm.State);
            Assert.Equal("tuned since", File.ReadAllText(output));

            await Answer(vm, "Replace");
            Assert.Equal(ViewState.Done, vm.State);
            Assert.Equal(P07Converter.Convert(SyntheticRom.Create()).Output, File.ReadAllBytes(output));
            window.Close();
        }
        finally { dir.Delete(true); }
    });

    /// <summary>Starts the conversion, and clicks a button of the question it asks.</summary>
    private static async Task Answer(MainViewModel vm, string button)
    {
        var conversion = vm.ConvertAsync();
        for (var i = 0; i < 100 && !DialogHost.IsDialogOpen("Root"); i++) await Task.Delay(20);
        var question = (StackPanel)DialogHost.GetDialogSession("Root")!.Content!;
        var choice = question.Children.OfType<StackPanel>().Single().Children.OfType<Button>().Single(b => Equals(b.Content, button));
        ((RoutedCommand)choice.Command).Execute(choice.CommandParameter, choice);
        await conversion;
    }

    /// <summary>Raises a drag event as Windows would: WPF keeps its constructor to itself.</summary>
    private static DragEventArgs Drag(UIElement target, RoutedEvent routed, IDataObject data)
    {
        var args = (DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs), BindingFlags.Instance | BindingFlags.NonPublic, null,
            [data, DragDropKeyStates.LeftMouseButton, DragDropEffects.All, target, new Point(10, 10)], null);
        args.RoutedEvent = routed;
        target.RaiseEvent(args);
        return args;
    }
}
