using System;

namespace MacroApp.Services;

/// <summary>
/// Listens for HID (Human Interface Device) custom key reports
/// </summary>
public interface IHIDDeviceListener
{
    /// <summary>
    /// Start monitoring HID devices for custom key reports
    /// </summary>
    void StartListening();

    /// <summary>
    /// Stop monitoring HID devices
    /// </summary>
    void StopListening();

    /// <summary>
    /// Register a custom HID key code
    /// </summary>
    void RegisterHIDKey(byte hidKeyCode, string macroKeyName);

    /// <summary>
    /// Unregister a custom HID key code
    /// </summary>
    void UnregisterHIDKey(byte hidKeyCode);

    /// <summary>
    /// Event fired when a registered HID key is detected
    /// </summary>
    event EventHandler<HIDKeyPressedEventArgs>? HIDKeyPressed;

    /// <summary>
    /// Event fired when HID device connection status changes
    /// </summary>
    event EventHandler<HIDDeviceStatusChangedEventArgs>? DeviceStatusChanged;
}

public class HIDKeyPressedEventArgs : EventArgs
{
    public byte HIDKeyCode { get; set; }
    public string? MacroKeyName { get; set; }
}

public class HIDDeviceStatusChangedEventArgs : EventArgs
{
    public string? DeviceName { get; set; }
    public bool IsConnected { get; set; }
    public string? Message { get; set; }
}
