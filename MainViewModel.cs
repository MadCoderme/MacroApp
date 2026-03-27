using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Avalonia.Media.Imaging;

namespace MacroApp;

public class MainViewModel : INotifyPropertyChanged
{
    private KeyboardConfig _config = new();
    private ProfileViewModel? _selectedProfile;
    private string _serviceStatusMessage = "Service: Stopped";
    private string _activeAppName = "Unknown";
    private string _statusColor = "#f38ba8"; 
    private string? _selectedRunningApp;

    public ObservableCollection<ProfileViewModel> Profiles { get; } = new();
    public ObservableCollection<string> RunningApps { get; } = new();

    public ICommand StartServiceCommand { get; set; }
    public ICommand StopServiceCommand { get; set; }
    public ICommand RemoveProfileCommand { get; }

    public ProfileViewModel? SelectedProfile
    {
        get => _selectedProfile;
        set { _selectedProfile = value; OnPropertyChanged(); }
    }

    public KeyboardConfig Config
    {
        get => _config;
        set
        {
            _config = value;
            LoadProfilesFromConfig();
        }
    }

    public string ServiceStatusMessage
    {
        get => _serviceStatusMessage;
        set { _serviceStatusMessage = value; OnPropertyChanged(); }
    }

    public string StatusColor
    {
        get => _statusColor;
        set { _statusColor = value; OnPropertyChanged(); }
    }

    public string ActiveAppName
    {
        get => _activeAppName;
        set { _activeAppName = value; OnPropertyChanged(); }
    }

    public string? SelectedRunningApp
    {
        get => _selectedRunningApp;
        set
        {
            _selectedRunningApp = value;
            OnPropertyChanged();
            if (!string.IsNullOrEmpty(value))
            {
                AddNewAppProfile(value, value.Replace(".exe", "", StringComparison.OrdinalIgnoreCase));
                _selectedRunningApp = null;
                OnPropertyChanged(nameof(SelectedRunningApp));
            }
        }
    }

    public MainViewModel()
    {
        StartServiceCommand = new RelayCommand(_ => { });
        StopServiceCommand = new RelayCommand(_ => { });
        
        RemoveProfileCommand = new RelayCommand(param =>
        {
            if (param is ProfileViewModel pvm && !pvm.IsGlobal)
            {
                _config.AppProfiles.Remove(pvm.ProcessName);
                Profiles.Remove(pvm);
                SelectedProfile = Profiles.FirstOrDefault();
            }
        });

        LoadRunningApps();
    }

    private void LoadProfilesFromConfig()
    {
        Profiles.Clear();
        Profiles.Add(new ProfileViewModel("Global (Default)", "All Applications", _config.KeyMacros, true));

        foreach (var kvp in _config.AppProfiles)
        {
            Profiles.Add(new ProfileViewModel(kvp.Value.AppDisplayName, kvp.Key, kvp.Value.KeyMacros, false));
        }

        SelectedProfile = Profiles.FirstOrDefault();
    }

    public void AddNewAppProfile(string processName, string displayName)
    {
        if (_config.AppProfiles.ContainsKey(processName))
        {
            SelectedProfile = Profiles.FirstOrDefault(p => p.ProcessName == processName);
            return;
        }

        if (displayName.Length > 0) displayName = char.ToUpper(displayName[0]) + displayName.Substring(1);

        var newProfile = new AppMacroProfile { AppName = processName, AppDisplayName = displayName };
        _config.AppProfiles[processName] = newProfile;
        
        var pvm = new ProfileViewModel(displayName, processName, newProfile.KeyMacros, false);
        Profiles.Add(pvm);
        SelectedProfile = pvm;
    }

    private void LoadRunningApps()
    {
        RunningApps.Clear();
        try
        {
            var processes = Process.GetProcesses()
                .Where(p => p.MainWindowHandle != IntPtr.Zero)
                .Select(p => p.ProcessName + ".exe")
                .Distinct()
                .OrderBy(n => n);
            foreach (var app in processes) RunningApps.Add(app);
        }
        catch { }
    }

    public void RefreshCurrentProfileImages()
    {
        if (SelectedProfile != null)
        {
            foreach(var key in SelectedProfile.KeyBindings) key.RefreshImage();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public class ProfileViewModel : INotifyPropertyChanged
{
    public string DisplayName { get; }
    public string ProcessName { get; }
    public bool IsGlobal { get; }
    public ObservableCollection<KeyBindingViewModel> KeyBindings { get; } = new();

    public ProfileViewModel(string displayName, string processName, Dictionary<string, Macro> macroDict, bool isGlobal)
    {
        DisplayName = displayName;
        ProcessName = processName;
        IsGlobal = isGlobal;

        // Force exactly 6 keys for the 2x3 grid
        for (int i = 1; i <= 6; i++)
        {
            string keyName = $"M{i}";
            if (!macroDict.TryGetValue(keyName, out var macro))
            {
                macro = new Macro();
                macroDict[keyName] = macro; 
            }
            KeyBindings.Add(new KeyBindingViewModel(keyName, macro));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public class KeyBindingViewModel : INotifyPropertyChanged
{
    public Macro Macro { get; }
    public string KeyName { get; }
    public string MacroDisplay => Macro.Actions.Count > 0 ? Macro.GetDisplayText() : "Unassigned";
    public string TextColor => Macro.Actions.Count > 0 ? "#ffffff" : "#a6adc8";
    public bool HasImage => IconBitmap != null;

    private Bitmap? _iconBitmap;
    public Bitmap? IconBitmap
    {
        get => _iconBitmap;
        set { _iconBitmap = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasImage)); }
    }

    public KeyBindingViewModel(string keyName, Macro macro)
    {
        KeyName = keyName;
        Macro = macro;
        RefreshImage();
    }

    public void RefreshImage()
    {
        if (!string.IsNullOrEmpty(Macro.IconPath) && File.Exists(Macro.IconPath))
        {
            try { IconBitmap = new Bitmap(Macro.IconPath); } catch { IconBitmap = null; }
        }
        else
        {
            IconBitmap = null;
        }
        OnPropertyChanged(nameof(MacroDisplay));
        OnPropertyChanged(nameof(TextColor));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}