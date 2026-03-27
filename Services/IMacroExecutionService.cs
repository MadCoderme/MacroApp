using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace MacroApp.Services;

/// <summary>
/// Orchestrates macro execution based on active window and hotkey input
/// </summary>
public interface IMacroExecutionService
{
    void Initialize(KeyboardConfig config);
    Task StartAsync();
    Task StopAsync();
    string? GetActiveApp();
    event EventHandler<ServiceStatusChangedEventArgs>? StatusChanged;
}

public class ServiceStatusChangedEventArgs : EventArgs
{
    public bool IsRunning { get; set; }
    public string? Message { get; set; }
}

/// <summary>
/// Default implementation of macro execution service
/// </summary>
public class MacroExecutionService : IMacroExecutionService, IDisposable
{
    private readonly IActiveWindowTracker _windowTracker;
    private readonly IGlobalHotkeyListener _hotkeyListener;
    private readonly IKeyExecutor _keyExecutor;
    private readonly IHIDDeviceListener? _hidDeviceListener;
    
    private KeyboardConfig? _config;
    private string? _currentActiveApp;
    private CancellationTokenSource? _cancellationTokenSource;
    private bool _isRunning = false;
    private bool _isSyncingScreen = false;
    private bool _isHardwareInSoftwareMode = false;

    public event EventHandler<ServiceStatusChangedEventArgs>? StatusChanged;

    public MacroExecutionService(
        IActiveWindowTracker windowTracker,
        IGlobalHotkeyListener hotkeyListener,
        IKeyExecutor keyExecutor,
        IHIDDeviceListener? hidDeviceListener = null)
    {
        _windowTracker = windowTracker ?? throw new ArgumentNullException(nameof(windowTracker));
        _hotkeyListener = hotkeyListener ?? throw new ArgumentNullException(nameof(hotkeyListener));
        _keyExecutor = keyExecutor ?? throw new ArgumentNullException(nameof(keyExecutor));
        _hidDeviceListener = hidDeviceListener;
    }

    public void Initialize(KeyboardConfig config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    public async Task StartAsync()
    {
        if (_isRunning || _config == null) return;

        _cancellationTokenSource = new CancellationTokenSource();
        _isRunning = true;

        _windowTracker.ActiveWindowChanged += OnActiveWindowChanged;
        _hotkeyListener.HotkeyPressed += OnHotkeyPressed;

        if (_hidDeviceListener != null)
        {
            _hidDeviceListener.HIDKeyPressed += OnHIDKeyPressed;
            _hidDeviceListener.DeviceStatusChanged += OnHIDDeviceStatusChanged;
            
            if (_hidDeviceListener is WindowsHIDDeviceListener usbListener)
            {
                usbListener.HardwareModeChanged += OnHardwareModeChanged;
            }

            // FIX: Map hardware index 0 to "M1", index 1 to "M2", etc. (Matching your JSON)
            for (byte i = 0; i < 16; i++)
            {
                _hidDeviceListener.RegisterHIDKey(i, $"M{i + 1}");
            }

            _hidDeviceListener.RegisterHIDKey(101, "HW_Home");
            _hidDeviceListener.RegisterHIDKey(102, "HW_Fwd");
            _hidDeviceListener.RegisterHIDKey(103, "HW_Back");

            _hidDeviceListener.StartListening();
        }

        StatusChanged?.Invoke(this, new ServiceStatusChangedEventArgs { IsRunning = true, Message = "Service started" });
        _hotkeyListener.StartListening();
        await Task.CompletedTask;
    }

    private async void OnActiveWindowChanged(object? sender, ActiveWindowChangedEventArgs e)
    {
        string processPath = e.ProcessName ?? "";
        
        if (!string.IsNullOrEmpty(processPath))
        {
            // FIX: Extract "brave.exe" from "C:\...\brave.exe" so it matches the AppProfile Dictionary
            string processName = System.IO.Path.GetFileName(processPath);

            if (!processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                processName += ".exe";
            }
            
            if (_currentActiveApp != processName)
            {
                _currentActiveApp = processName;
                Console.WriteLine($"[SERVICE] Active window changed to: {_currentActiveApp}");
                
                if (_isHardwareInSoftwareMode)
                {
                    await SyncActiveProfileToDeviceAsync();
                }
            }
        }
    }

    private async void OnHardwareModeChanged(object? sender, HardwareModeChangedEventArgs e)
    {
        // Update our state tracker
        _isHardwareInSoftwareMode = e.IsSoftwareMode;

        // When the hardware connects and enters Software Mode, push the icons!
        if (_isHardwareInSoftwareMode)
        {
            await SyncActiveProfileToDeviceAsync();
        }
    }

    private async Task SyncActiveProfileToDeviceAsync()
    {
        if (_config == null || _hidDeviceListener is not WindowsHIDDeviceListener usbListener) return;
        if (_isSyncingScreen) return; 
        
        _isSyncingScreen = true;
        Console.WriteLine($"[SERVICE] Syncing screen for profile context: {_currentActiveApp ?? "Global"}");

        try
        {
            AppMacroProfile? activeProfile = null;
            if (!string.IsNullOrEmpty(_currentActiveApp))
            {
                _config.AppProfiles.TryGetValue(_currentActiveApp, out activeProfile);
            }

            for (byte i = 0; i < 16; i++) 
            {
                // FIX: Look up "M1", "M2", etc.
                string keyName = $"M{i + 1}";
                Macro? macro = null;

                activeProfile?.KeyMacros.TryGetValue(keyName, out macro);
                if (macro == null) _config.KeyMacros.TryGetValue(keyName, out macro);

                if (macro != null && !string.IsNullOrEmpty(macro.IconPath) && File.Exists(macro.IconPath))
                {
                    try
                    {
                        var bitmap = new Avalonia.Media.Imaging.Bitmap(macro.IconPath);
                        byte[] stm32ImageData = ImageProcessor.ConvertToRgb565(bitmap, 72, 72);
                        
                        await usbListener.TransferImageAsync(i, stm32ImageData);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[SERVICE] Failed to upload icon for {keyName}: {ex.Message}");
                    }
                }
            }

            await usbListener.CommitSoftwareScreenAsync();
        }
        finally
        {
            _isSyncingScreen = false;
        }
    }

    public async Task StopAsync()
    {
        if (!_isRunning)
            return;

        _hotkeyListener.StopListening();
        
        if (_hidDeviceListener != null)
        {
            _hidDeviceListener.StopListening();
            _hidDeviceListener.HIDKeyPressed -= OnHIDKeyPressed;
            _hidDeviceListener.DeviceStatusChanged -= OnHIDDeviceStatusChanged;
        }

        _windowTracker.ActiveWindowChanged -= OnActiveWindowChanged;
        _hotkeyListener.HotkeyPressed -= OnHotkeyPressed;

        _cancellationTokenSource?.Cancel();
        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = null;

        _isRunning = false;

        StatusChanged?.Invoke(this, new ServiceStatusChangedEventArgs
        {
            IsRunning = false,
            Message = "Macro execution service stopped"
        });

        await Task.CompletedTask;
    }

    public string? GetActiveApp()
    {
        return _currentActiveApp;
    }

    private void OnHotkeyPressed(object? sender, HotkeyPressedEventArgs e)
    {
        if (_config == null || _cancellationTokenSource?.Token.IsCancellationRequested == true)
            return;

        if (!string.IsNullOrEmpty(e.KeyName))
            ExecuteMacroForKey(e.KeyName);
    }

    private void OnHIDKeyPressed(object? sender, HIDKeyPressedEventArgs e)
    {
        if (_config == null || _cancellationTokenSource?.Token.IsCancellationRequested == true)
            return;

        if (!string.IsNullOrEmpty(e.MacroKeyName))
            ExecuteMacroForKey(e.MacroKeyName);
    }

    private void OnHIDDeviceStatusChanged(object? sender, HIDDeviceStatusChangedEventArgs e)
    {
        // Passthrough status updates. Handled in MainWindow.
    }

    private void ExecuteMacroForKey(string keyName)
    {
        if (_config == null) return;

        Macro? macroToExecute = null;

        // 1. Try to find an APP-SPECIFIC macro first based on the active window
        if (!string.IsNullOrEmpty(_currentActiveApp) &&
            _config.AppProfiles.TryGetValue(_currentActiveApp, out var appProfile))
        {
            appProfile.KeyMacros.TryGetValue(keyName, out macroToExecute);
        }

        // 2. If no app-specific macro exists, fall back to the GLOBAL macro
        if (macroToExecute == null || macroToExecute.Actions.Count == 0)
        {
            _config.KeyMacros.TryGetValue(keyName, out macroToExecute);
        }

        // 3. Execute the resulting macro chain
        if (macroToExecute != null && macroToExecute.Actions.Count > 0)
        {
            Console.WriteLine($"[SERVICE] Executing Macro for: {keyName} (Context: {_currentActiveApp ?? "Global"})");
            _ = _keyExecutor.ExecuteMacro(macroToExecute, _cancellationTokenSource?.Token ?? CancellationToken.None);
        }
        else
        {
            Console.WriteLine($"[SERVICE] No macro mapped for: {keyName}");
        }
    }

    public void Dispose()
    {
        StopAsync().Wait();
        (_windowTracker as IDisposable)?.Dispose();
        (_hotkeyListener as IDisposable)?.Dispose();
        (_hidDeviceListener as IDisposable)?.Dispose();
    }
}