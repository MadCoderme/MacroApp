using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using System.Threading;
using System.Threading.Tasks;
using MacroApp.Services;

namespace MacroApp;

public class MacroEditorViewModel : INotifyPropertyChanged
{
    public string KeyName { get; }
    public ObservableCollection<ShortcutViewModel> Shortcuts { get; } = new();
    
    private KeyBindingViewModel _keyBinding;
    private readonly IKeyExecutor _keyExecutor;

    private Bitmap? _iconPreview;
    public Bitmap? IconPreview
    {
        get => _iconPreview;
        set { _iconPreview = value; OnPropertyChanged(); }
    }

    private string _uploadStatus = "No custom icon set";
    public string UploadStatus
    {
        get => _uploadStatus;
        set { _uploadStatus = value; OnPropertyChanged(); }
    }

    private string _uploadStatusColor = "#999999";
    public string UploadStatusColor
    {
        get => _uploadStatusColor;
        set { _uploadStatusColor = value; OnPropertyChanged(); }
    }

    public MacroEditorViewModel(KeyBindingViewModel keyBinding, IKeyExecutor keyExecutor)
    {
        _keyBinding = keyBinding;
        _keyExecutor = keyExecutor;
        KeyName = keyBinding.KeyName;
        
        int index = 0;
        foreach (var shortcut in keyBinding.Macro.Actions)
        {
            Shortcuts.Add(new ShortcutViewModel(shortcut, index++));
        }

        if (!string.IsNullOrEmpty(_keyBinding.Macro.IconPath))
        {
            LoadIconPreview(_keyBinding.Macro.IconPath);
            SetUploadStatus("Icon Loaded from Config", "#4CAF50");
        }
    }

    public void LoadIconPreview(string imagePath)
    {
        try
        {
            IconPreview = new Bitmap(imagePath);
            _keyBinding.Macro.IconPath = imagePath; 
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to load image preview: {ex.Message}");
            SetUploadStatus("Invalid Image", "#F44336");
        }
    }

    public void SetUploadStatus(string message, string hexColor)
    {
        UploadStatus = message;
        UploadStatusColor = hexColor;
    }

    public ICommand TestMacro => new RelayCommand(async _ => 
    {
        if (_keyBinding.Macro.Actions.Count > 0)
        {
            await Task.Delay(500);
            await _keyExecutor.ExecuteMacro(_keyBinding.Macro, CancellationToken.None);
        }
    });

    public ICommand AddShortcut => new RelayCommand(_ => 
    {
        var newShortcut = new Shortcut();
        _keyBinding.Macro.Actions.Add(newShortcut);
        Shortcuts.Add(new ShortcutViewModel(newShortcut, Shortcuts.Count));
    });

    public ICommand RemoveShortcut => new RelayCommand(param => 
    {
        if (param is ShortcutViewModel svm)
        {
            _keyBinding.Macro.Actions.Remove(svm.Shortcut);
            Shortcuts.Remove(svm);
            for (int i = 0; i < Shortcuts.Count; i++)
            {
                Shortcuts[i].SequenceIndex = i;
            }
        }
    });

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}


public class ShortcutViewModel : INotifyPropertyChanged
{
    public Shortcut Shortcut { get; }
    private int _sequenceIndex;
    public int SequenceIndex
    {
        get => _sequenceIndex;
        set
        {
            _sequenceIndex = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SequenceDisplay));
        }
    }

    public ShortcutViewModel(Shortcut shortcut, int index = 0)
    {
        Shortcut = shortcut;
        _sequenceIndex = index;
    }

    public string SequenceDisplay => $"Step {SequenceIndex + 1}";

    public bool Ctrl
    {
        get => Shortcut.Modifiers.Contains("Control");
        set
        {
            if (value && !Shortcut.Modifiers.Contains("Control")) Shortcut.Modifiers.Add("Control");
            else if (!value) Shortcut.Modifiers.Remove("Control");
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayFormat));
        }
    }

    public bool Alt
    {
        get => Shortcut.Modifiers.Contains("Alt");
        set
        {
            if (value && !Shortcut.Modifiers.Contains("Alt")) Shortcut.Modifiers.Add("Alt");
            else if (!value) Shortcut.Modifiers.Remove("Alt");
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayFormat));
        }
    }

    public bool Shift
    {
        get => Shortcut.Modifiers.Contains("Shift");
        set
        {
            if (value && !Shortcut.Modifiers.Contains("Shift")) Shortcut.Modifiers.Add("Shift");
            else if (!value) Shortcut.Modifiers.Remove("Shift");
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayFormat));
        }
    }

    public bool Win
    {
        get => Shortcut.Modifiers.Contains("Meta");
        set
        {
            if (value && !Shortcut.Modifiers.Contains("Meta")) Shortcut.Modifiers.Add("Meta");
            else if (!value) Shortcut.Modifiers.Remove("Meta");
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayFormat));
        }
    }

    public string KeyName
    {
        get => Shortcut.Key;
        set
        {
            if (!string.IsNullOrEmpty(value))
            {
                Shortcut.Key = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayFormat));
            }
        }
    }

    public int DelayMs
    {
        get => Shortcut.DelayMs;
        set
        {
            if (value >= 0)
            {
                Shortcut.DelayMs = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayFormat));
            }
        }
    }

    public string DisplayFormat
    {
        get
        {
            var modifierStr = Shortcut.Modifiers.Count > 0 ? string.Join("+", Shortcut.Modifiers) + "+" : "";
            var result = $"{modifierStr}{Shortcut.Key}";
            if (Shortcut.DelayMs > 0)
                result += $" (delay {Shortcut.DelayMs}ms)";
            return result;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

public class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;

    public void Execute(object? parameter) => _execute(parameter);

    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }
}