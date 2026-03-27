using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;

namespace MacroApp.Services;

/// <summary>
/// Windows implementation of global hotkey listening
/// </summary>
public class WindowsGlobalHotkeyListener : IGlobalHotkeyListener
{
    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    // Virtual key codes for F13-F24
    private static readonly Dictionary<string, uint> KeyMap = new()
    {
        { "F13", 0x7C }, { "F14", 0x7D }, { "F15", 0x7E }, { "F16", 0x7F },
        { "F17", 0x80 }, { "F18", 0x81 }, { "F19", 0x82 }, { "F20", 0x83 },
        { "F21", 0x84 }, { "F22", 0x85 }, { "F23", 0x86 }, { "F24", 0x87 },
    };

    // Modifier key codes
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_SHIFT = 0x0004;
    private const uint MOD_WIN = 0x0008;

    private IntPtr _windowHandle = IntPtr.Zero;
    private Dictionary<uint, GlobalHotkey> _registeredHotkeys = new();

    public event EventHandler<HotkeyPressedEventArgs>? HotkeyPressed = null;

    public WindowsGlobalHotkeyListener(IntPtr windowHandle = default)
    {
        // Note: In a real implementation, you'd need a hidden window to receive WM_HOTKEY messages
        // For now, this is a placeholder that shows the design
        _windowHandle = windowHandle;
    }

    public bool RegisterHotkey(GlobalHotkey hotkey)
    {
        try
        {
            if (!KeyMap.TryGetValue(hotkey.KeyName ?? "F13", out uint vkCode))
                return false;

            uint modifiers = 0;
            if (hotkey.Modifiers.Contains("Control")) modifiers |= MOD_CONTROL;
            if (hotkey.Modifiers.Contains("Alt")) modifiers |= MOD_ALT;
            if (hotkey.Modifiers.Contains("Shift")) modifiers |= MOD_SHIFT;
            if (hotkey.Modifiers.Contains("Win")) modifiers |= MOD_WIN;

            if (_windowHandle != IntPtr.Zero)
            {
                if (RegisterHotKey(_windowHandle, (int)hotkey.Id, modifiers, vkCode))
                {
                    hotkey.IsRegistered = true;
                    _registeredHotkeys[hotkey.Id] = hotkey;
                    return true;
                }
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    public bool UnregisterHotkey(uint hotkeyId)
    {
        try
        {
            if (_windowHandle != IntPtr.Zero && _registeredHotkeys.TryGetValue(hotkeyId, out var hotkey))
            {
                if (UnregisterHotKey(_windowHandle, (int)hotkeyId))
                {
                    hotkey.IsRegistered = false;
                    _registeredHotkeys.Remove(hotkeyId);
                    return true;
                }
            }
            return false;
        }
        catch
        {
            return false;
        }
    }

    public void StartListening()
    {
        // This would be called from the main window message loop
        // The actual WM_HOTKEY message handling would be done in the window's WndProc
    }

    public void StopListening()
    {
        foreach (var hotkey in _registeredHotkeys.Values)
        {
            UnregisterHotkey(hotkey.Id);
        }
        _registeredHotkeys.Clear();
    }

    /// <summary>
    /// Call this from the window's message handler when WM_HOTKEY is received
    /// </summary>
    public void OnHotkeyPressed(uint hotkeyId)
    {
        if (_registeredHotkeys.TryGetValue(hotkeyId, out var hotkey))
        {
            HotkeyPressed?.Invoke(this, new HotkeyPressedEventArgs
            {
                HotkeyId = hotkeyId,
                KeyName = hotkey.KeyName
            });
        }
    }
}