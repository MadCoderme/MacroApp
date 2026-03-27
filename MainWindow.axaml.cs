using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Interactivity;
using MacroApp.Services;

namespace MacroApp;

public partial class MainWindow : Window
{
    private MainViewModel ViewModel { get; } = new();
    private IMacroExecutionService? _executionService;
    private WindowsHIDDeviceListener? _hidDeviceListener;
    private IKeyExecutor? _keyExecutor;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = ViewModel;
        
        // Commands for top right buttons
        ViewModel.StartServiceCommand = new RelayCommand(_ => StartService());
        ViewModel.StopServiceCommand = new RelayCommand(_ => StopService());

        LoadConfig();
        InitializeServices();
    }

    private string GetConfigPath()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string appFolder = Path.Combine(appData, "MacroApp");
        if (!Directory.Exists(appFolder)) Directory.CreateDirectory(appFolder);
        return Path.Combine(appFolder, "config.json");
    }

    private void InitializeServices()
    {
        var windowTracker = new WindowsActiveWindowTracker();
        var hotkeyListener = new WindowsGlobalHotkeyListener();
        _keyExecutor = new WindowsKeyExecutor();
        _hidDeviceListener = new WindowsHIDDeviceListener();
        
        _hidDeviceListener.DeviceStatusChanged += (s, e) => 
        {
            Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => {
                ViewModel.ServiceStatusMessage = e.Message;
                ViewModel.StatusColor = e.IsConnected ? "#a6e3a1" : "#f38ba8";
            });
        };

        _executionService = new MacroExecutionService(windowTracker, hotkeyListener, _keyExecutor, _hidDeviceListener);

         _executionService.StatusChanged += (s, e) =>
        {
            Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => {
                ViewModel.ServiceStatusMessage = $"Service: {(e.IsRunning ? "Running" : "Stopped")}";
                // Optional: Force the dot green if it's running but HID is not connected yet
                if (e.IsRunning && ViewModel.StatusColor == "#f38ba8") ViewModel.StatusColor = "#a6e3a1";
            });
        };
        
        windowTracker.ActiveWindowChanged += (_, e) =>
        {
            Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => {
                ViewModel.ActiveAppName = Path.GetFileName(e.ProcessName ?? "Unknown");
            });
        };
        
        var initialProcess = windowTracker.GetActiveWindowProcess();
        ViewModel.ActiveAppName = Path.GetFileName(initialProcess ?? "Unknown");

        StartService();
    }

    private void StartService()
    {
        _executionService?.Initialize(ViewModel.Config);
        _executionService?.StartAsync();
    }

    private void StopService()
    {
        _executionService?.StopAsync();
    }

    private void LoadConfig()
    {
        var configPath = GetConfigPath();
        if (File.Exists(configPath))
        {
            var json = File.ReadAllText(configPath);
            ViewModel.Config = JsonSerializer.Deserialize(json, AppJsonContext.Default.KeyboardConfig) ?? new KeyboardConfig();
        }
        else
        {
            ViewModel.Config = new KeyboardConfig(); // Set default if no file exists
        }
    }

    private void SaveConfig()
    {
        var options = new JsonSerializerOptions { WriteIndented = true, TypeInfoResolver = AppJsonContext.Default };
        var json = JsonSerializer.Serialize(ViewModel.Config, options);
        File.WriteAllText(GetConfigPath(), json);
    }

    private async void OnBrowseAppClicked(object? sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Select Application (.exe)", AllowMultiple = false, Filters = new() { new FileDialogFilter { Name = "Executables", Extensions = { "exe" } } } };
        var result = await dialog.ShowAsync(this);

        if (result != null && result.Length > 0)
        {
            string filePath = result[0];
            string exeName = Path.GetFileName(filePath);
            string displayName = Path.GetFileNameWithoutExtension(filePath);
            ViewModel.AddNewAppProfile(exeName, displayName);
            SaveConfig();
        }
    }

    private async void OnKeyClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.DataContext is KeyBindingViewModel kbvm && _keyExecutor != null)
        {
            var editor = new MacroEditor(kbvm, _keyExecutor, async (keyIndex, imagePath) => 
            {
                try 
                {
                    var bitmap = new Avalonia.Media.Imaging.Bitmap(imagePath);
                    byte[] stm32ImageData = ImageProcessor.ConvertToRgb565(bitmap, 72, 72); 
                    
                    if (_hidDeviceListener != null) 
                    {
                        await _hidDeviceListener.TransferImageAsync((byte)keyIndex, stm32ImageData);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[MainWindow] Live Image Preview Error: {ex.Message}");
                }
            });

            await editor.ShowDialog(this);
            
            kbvm.RefreshImage();
            SaveConfig();
        }
    }
}

// Ensure the Source Generator Context is still here!
[JsonSerializable(typeof(KeyboardConfig))][JsonSerializable(typeof(Macro))]
[JsonSerializable(typeof(Shortcut))][JsonSerializable(typeof(Dictionary<string, Macro>))]
[JsonSerializable(typeof(List<Shortcut>))][JsonSerializable(typeof(List<string>))]
public partial class AppJsonContext : JsonSerializerContext
{
}