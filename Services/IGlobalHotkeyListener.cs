using System;

namespace MacroApp.Services;

/// <summary>
/// Listens for global hotkey presses
/// </summary>
public interface IGlobalHotkeyListener
{
    /// <summary>
    /// Registers a hotkey
    /// </summary>
    bool RegisterHotkey(GlobalHotkey hotkey);

    /// <summary>
    /// Unregisters a hotkey
    /// </summary>
    bool UnregisterHotkey(uint hotkeyId);

    /// <summary>
    /// Event fired when a registered hotkey is pressed
    /// </summary>
    event EventHandler<HotkeyPressedEventArgs>? HotkeyPressed;

    /// <summary>
    /// Start listening for hotkey events
    /// </summary>
    void StartListening();

    /// <summary>
    /// Stop listening for hotkey events
    /// </summary>
    void StopListening();
}

public class HotkeyPressedEventArgs : EventArgs
{
    public uint HotkeyId { get; set; }
    public string? KeyName { get; set; }
}
