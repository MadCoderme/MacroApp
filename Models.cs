using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using Avalonia.Input;

namespace MacroApp;

public class Macro
{
    public List<Shortcut> Actions { get; set; } = new();
    public string IconPath { get; set; }

    public string GetDisplayText() =>
        Actions.Count == 0 ? "(empty)" : string.Join(" → ", Actions.Select(a => a.GetDisplayText()));
}

public class Shortcut
{
    public List<string> Modifiers { get; set; } = new();
    public string Key { get; set; } = "";
    public int DelayMs { get; set; } = 0; // Delay after this keystroke (milliseconds)

    public string GetDisplayText()
    {
        var modifierStr = Modifiers.Count > 0 ? string.Join("+", Modifiers.Select(m => m.Substring(0, 1))) + "+" : "";
        return $"{modifierStr}{Key}";
    }
}

public class KeyboardConfig
{
    public Dictionary<string, Macro> KeyMacros { get; set; } = new(); // Global macros
    public Dictionary<string, AppMacroProfile> AppProfiles { get; set; } = new(); // App-specific profiles
    public HIDKeyMapping? HIDMapping { get; set; } = new(); // HID key mappings
}

public class AppMacroProfile
{
    public string AppName { get; set; } = ""; // e.g., "notepad.exe", "Code.exe"
    public string AppDisplayName { get; set; } = ""; // User-friendly name
    public Dictionary<string, Macro> KeyMacros { get; set; } = new(); // App-specific macros
}

public class GlobalHotkey
{
    public uint Id { get; set; } // Hotkey ID for registration
    public string KeyName { get; set; } = ""; // M1-M16
    public List<string> Modifiers { get; set; } = new(); // Control, Alt, Shift, Win
    public bool IsRegistered { get; set; }
}

public class HIDKeyMapping
{
    /// <summary>
    /// Maps HID key codes (as bytes) to macro key names (M1, M2, etc.)
    /// Key: HID key code (byte value), Value: macro key name
    /// </summary>
    public Dictionary<string, string> KeyCodeToMacroName { get; set; } = new();

    /// <summary>
    /// Indicates whether HID listening is enabled
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Optional device filter - if set, only listen to devices with this name
    /// </summary>
    public string? DeviceNameFilter { get; set; }
}
