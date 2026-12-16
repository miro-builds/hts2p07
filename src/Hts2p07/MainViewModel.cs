using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using MaterialDesignThemes.Wpf;

namespace Hts2p07.Desktop;

/// <summary>What the window shows.</summary>
public enum ViewState
{
    /// <summary>No file yet: the drop zone.</summary>
    Empty,

    /// <summary>A ROM that can be converted (or brought up to date).</summary>
    Ready,

    /// <summary>A ROM that is already converted: nothing to do.</summary>
    AlreadyConverted,

    /// <summary>A file that cannot be converted, or a conversion that could not be written.</summary>
    Refused,

    /// <summary>The converted ROM is written.</summary>
    Done,
}

public enum OverwriteChoice { Replace, SaveAs, Cancel }

/// <summary>What the view model asks of the window: file pickers, the overwrite question, Explorer.</summary>
public interface IDialogs
{
    string? PickInput();

    Task<OverwriteChoice> AskOverwrite(string output);

    string? PickOutput(string suggested);

    void ShowInFolder(string path);

    void OpenLink(string url);
}

public sealed class MainViewModel : INotifyPropertyChanged
{
    public const string SourceUrl = "https://github.com/miro-builds/hts2p07";

    private ViewState _state = ViewState.Empty;
    private string? _inputPath;
    private string? _outputPath;
    private string _statusTitle = "";
    private string _statusText = "";
    private PackIconKind _statusIcon = PackIconKind.FileOutline;
    private string _details = "";
    private string _convertLabel = "Convert for P07 / P1G";
    private bool _isBusy;
    private bool _isDragOver;

    public MainViewModel()
    {
        Version = ShortVersion(typeof(MainViewModel).Assembly);
        BrowseCommand = new RelayCommand(Browse);
        ClearCommand = new RelayCommand(Clear);
        ConvertCommand = new RelayCommand(() => _ = ConvertAsync(), () => State == ViewState.Ready && !IsBusy);
        ShowInFolderCommand = new RelayCommand(() => { if (_outputPath is not null) Dialogs?.ShowInFolder(_outputPath); });
        OpenSourceCommand = new RelayCommand(() => Dialogs?.OpenLink(SourceUrl));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Set by the window.</summary>
    public IDialogs? Dialogs { get; set; }

    /// <summary>The version the user sees, such as "1.0".</summary>
    public string Version { get; }

    public string WindowTitle => $"hts2p07 {Version}";

    public string VersionLabel => $"v{Version}";

    public ICommand BrowseCommand { get; }

    public ICommand ClearCommand { get; }

    public RelayCommand ConvertCommand { get; }

    public ICommand ShowInFolderCommand { get; }

    public ICommand OpenSourceCommand { get; }

    public ObservableCollection<string> Warnings { get; } = [];

    public ViewState State
    {
        get => _state;
        private set
        {
            if (Set(ref _state, value))
            {
                OnPropertyChanged(nameof(IsEmpty));
                OnPropertyChanged(nameof(HasFile));
                OnPropertyChanged(nameof(IsReady));
                OnPropertyChanged(nameof(IsDone));
                OnPropertyChanged(nameof(ShowPickAnother));
                ConvertCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsEmpty => State == ViewState.Empty;

    public bool HasFile => State != ViewState.Empty;

    public bool IsReady => State == ViewState.Ready;

    public bool IsDone => State == ViewState.Done;

    /// <summary>A file that leads nowhere (refused, or already converted): the only way on is another file.</summary>
    public bool ShowPickAnother => State is ViewState.Refused or ViewState.AlreadyConverted;

    public string FileName => _inputPath is null ? "" : Path.GetFileName(_inputPath);

    public string Folder => _inputPath is null ? "" : Path.GetDirectoryName(Path.GetFullPath(_inputPath)) ?? "";

    public string StatusTitle { get => _statusTitle; private set => Set(ref _statusTitle, value); }

    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }

    public PackIconKind StatusIcon { get => _statusIcon; private set => Set(ref _statusIcon, value); }

    public string Details { get => _details; private set { if (Set(ref _details, value)) OnPropertyChanged(nameof(HasDetails)); } }

    public bool HasDetails => Details.Length > 0;

    public string ConvertLabel { get => _convertLabel; private set => Set(ref _convertLabel, value); }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (Set(ref _isBusy, value)) ConvertCommand.RaiseCanExecuteChanged();
        }
    }

    /// <summary>A file is being dragged over the window.</summary>
    public bool IsDragOver { get => _isDragOver; set => Set(ref _isDragOver, value); }

    /// <summary>Reads a file and shows what converting it would do. Nothing is written.</summary>
    public void Load(string path)
    {
        _inputPath = path;
        _outputPath = null;
        OnPropertyChanged(nameof(FileName));
        OnPropertyChanged(nameof(Folder));
        Warnings.Clear();

        var analysis = FileConversion.Analyze(path);
        if (analysis.Result is not { } result)
        {
            ShowRefused("This file cannot be converted", analysis.Error ?? "Unknown error.");
            Details = "";
            return;
        }

        Details = ConversionReport.Build(Version, path, null, result);
        if (result.AlreadyConverted)
        {
            State = ViewState.AlreadyConverted;
            StatusIcon = PackIconKind.CheckDecagramOutline;
            StatusTitle = "Already converted";
            StatusText = "This ROM already runs on a P07 / P1G board. Open it in HTS 2.22 and tune it as usual.";
            ShowWarnings(result);
            return;
        }

        var places = result.Sites.Count(s => s.Status != SiteStatus.AlreadyApplied);
        State = ViewState.Ready;
        if (result.Upgraded)
        {
            StatusIcon = PackIconKind.Update;
            StatusTitle = "Converted by an earlier hts2p07";
            StatusText = result.Notes.FirstOrDefault(n => n.Text.StartsWith("This ROM was converted", StringComparison.Ordinal))?.Text
                ?? "It will be brought up to date.";
            ConvertLabel = "Bring up to date";
        }
        else
        {
            StatusIcon = PackIconKind.CheckCircleOutline;
            StatusTitle = "Ready to convert";
            StatusText = $"{result.Base.Name}. The program changes at {places} places ({result.ChangedBytes} bytes); " +
                $"the calibration stays as it is. The new ROM is saved as {Path.GetFileName(FileConversion.DefaultOutput(path))}.";
            ConvertLabel = "Convert for P07 / P1G";
        }
        ShowWarnings(result);
    }

    /// <summary>Back to the drop zone.</summary>
    public void Clear()
    {
        _inputPath = null;
        _outputPath = null;
        OnPropertyChanged(nameof(FileName));
        OnPropertyChanged(nameof(Folder));
        Warnings.Clear();
        Details = "";
        State = ViewState.Empty;
    }

    /// <summary>Writes the converted ROM and its report. The window asks before replacing a file.</summary>
    public async Task ConvertAsync()
    {
        if (_inputPath is null || State != ViewState.Ready || IsBusy) return;
        IsBusy = true;
        try
        {
            var output = FileConversion.DefaultOutput(_inputPath);
            if (File.Exists(output))
            {
                var choice = Dialogs is null ? OverwriteChoice.Replace : await Dialogs.AskOverwrite(output);
                if (choice == OverwriteChoice.Cancel) return;
                if (choice == OverwriteChoice.SaveAs)
                {
                    var picked = Dialogs?.PickOutput(output);
                    if (picked is null) return;
                    output = picked;
                }
            }

            FileConversionOutcome outcome;
            try { outcome = FileConversion.Run(_inputPath, output, Version); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ShowRefused("The new ROM could not be written", ex.Message);
                return;
            }
            if (!outcome.Written)
            {
                ShowRefused("This file cannot be converted", outcome.Error ?? "Unknown error.");
                return;
            }

            _outputPath = outcome.Output;
            Details = outcome.Report;
            State = ViewState.Done;
            StatusIcon = PackIconKind.CheckCircle;
            StatusTitle = "Converted";
            StatusText = $"Saved as {Path.GetFileName(outcome.Output)}, with its report next to it. " +
                "Open it in HTS 2.22 and tune it as usual.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Browse()
    {
        var path = Dialogs?.PickInput();
        if (path is not null) Load(path);
    }

    private void ShowRefused(string title, string text)
    {
        State = ViewState.Refused;
        StatusIcon = PackIconKind.AlertCircleOutline;
        StatusTitle = title;
        StatusText = text;
    }

    /// <summary>The warnings of a conversion. The upgrade note is the status text, not a warning.</summary>
    private void ShowWarnings(ConversionResult result)
    {
        Warnings.Clear();
        foreach (var note in result.Notes.Where(n => n.Kind == NoteKind.Warning))
            Warnings.Add(note.Text);
    }

    internal static string ShortVersion(Assembly assembly)
    {
        var info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        var plus = info.IndexOf('+');
        if (plus >= 0) info = info.Substring(0, plus);
        return info.EndsWith(".0", StringComparison.Ordinal) && info.Count(c => c == '.') == 2 ? info.Substring(0, info.Length - 2) : info;
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>A command that runs an action.</summary>
public sealed class RelayCommand(Action execute, Func<bool>? canExecute = null) : ICommand
{
    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;

    public void Execute(object? parameter) => execute();

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
