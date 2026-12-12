using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using MaterialDesignThemes.Wpf;
using Microsoft.Win32;

namespace Hts2p07.Desktop;

public partial class MainWindow : Window, IDialogs
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _viewModel.Dialogs = this;
        DataContext = viewModel;
        DragEnter += OnDragOver;
        DragOver += OnDragOver;
        DragLeave += (_, _) => _viewModel.IsDragOver = false;
        Drop += OnDrop;
    }

    public string? PickInput()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose an HTS 2.22 ROM",
            Filter = "HTS ROM (*.bin)|*.bin|All files (*.*)|*.*",
        };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    public string? PickOutput(string suggested)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Save the P07 / P1G ROM as",
            Filter = "HTS ROM (*.bin)|*.bin",
            InitialDirectory = Path.GetDirectoryName(suggested),
            FileName = Path.GetFileName(suggested),
            OverwritePrompt = true,
        };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    public async Task<OverwriteChoice> AskOverwrite(string output)
    {
        var content = new StackPanel { Margin = new Thickness(24, 22, 24, 14), MaxWidth = 420 };
        content.Children.Add(new TextBlock
        {
            Text = $"{Path.GetFileName(output)} already exists",
            FontSize = 18,
            FontWeight = FontWeights.Medium,
            TextWrapping = TextWrapping.Wrap,
        });
        content.Children.Add(new TextBlock
        {
            Text = "If you tuned it in HTS 2.22 since the last conversion, replacing it loses that work. Replace it, or save the new ROM under another name?",
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.8,
            Margin = new Thickness(0, 10, 0, 18),
        });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(DialogButton("Cancel", OverwriteChoice.Cancel, "MaterialDesignFlatButton"));
        buttons.Children.Add(DialogButton("Save as…", OverwriteChoice.SaveAs, "MaterialDesignFlatButton"));
        buttons.Children.Add(DialogButton("Replace", OverwriteChoice.Replace, "MaterialDesignFlatButton"));
        content.Children.Add(buttons);

        var result = await DialogHost.Show(content, "Root");
        return result is OverwriteChoice choice ? choice : OverwriteChoice.Cancel;
    }

    public void ShowInFolder(string path) =>
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });

    public void OpenLink(string url) =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    private Button DialogButton(string text, OverwriteChoice choice, string style) => new()
    {
        Content = text,
        Style = (Style)FindResource(style),
        Command = DialogHost.CloseDialogCommand,
        CommandParameter = choice,
        Margin = new Thickness(4, 0, 0, 0),
    };

    private void OnDragOver(object sender, DragEventArgs e)
    {
        var isFile = e.Data.GetDataPresent(DataFormats.FileDrop) && !_viewModel.IsBusy;
        e.Effects = isFile ? DragDropEffects.Copy : DragDropEffects.None;
        _viewModel.IsDragOver = isFile;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        _viewModel.IsDragOver = false;
        if (_viewModel.IsBusy || e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: > 0 } files) return;
        var file = files.FirstOrDefault(File.Exists);
        if (file is not null) _viewModel.Load(file);
    }
}
