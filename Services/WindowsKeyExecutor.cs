using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;

namespace MacroApp.Services;

/// <summary>
/// Windows implementation for executing key sequences
/// </summary>
public class WindowsKeyExecutor : IKeyExecutor
{
    // FIX 1: Make the dictionary Case-Insensitive! ("A" and "a" will both work)
    private static readonly Dictionary<string, byte> KeyMap = new(StringComparer.OrdinalIgnoreCase)
    {
        { "A", 0x41 }, { "B", 0x42 }, { "C", 0x43 }, { "D", 0x44 }, { "E", 0x45 },
        { "F", 0x46 }, { "G", 0x47 }, { "H", 0x48 }, { "I", 0x49 }, { "J", 0x4A },
        { "K", 0x4B }, { "L", 0x4C }, { "M", 0x4D }, { "N", 0x4E }, { "O", 0x4F },
        { "P", 0x50 }, { "Q", 0x51 }, { "R", 0x52 }, { "S", 0x53 }, { "T", 0x54 },
        { "U", 0x55 }, { "V", 0x56 }, { "W", 0x57 }, { "X", 0x58 }, { "Y", 0x59 },
        { "Z", 0x5A },
        { "0", 0x30 }, { "1", 0x31 }, { "2", 0x32 }, { "3", 0x33 }, { "4", 0x34 },
        { "5", 0x35 }, { "6", 0x36 }, { "7", 0x37 }, { "8", 0x38 }, { "9", 0x39 },
        { "F1", 0x70 }, { "F2", 0x71 }, { "F3", 0x72 }, { "F4", 0x73 }, { "F5", 0x74 },
        { "F6", 0x75 }, { "F7", 0x76 }, { "F8", 0x77 }, { "F9", 0x78 }, { "F10", 0x79 },
        { "F11", 0x7A }, { "F12", 0x7B },
        
        // Aliases to prevent silent failures
        { "Return", 0x0D }, { "Enter", 0x0D }, 
        { "Tab", 0x09 }, { "Space", 0x20 },
        { "Left", 0x25 }, { "Up", 0x26 }, { "Right", 0x27 }, { "Down", 0x28 },
        { "Escape", 0x1B }, { "Esc", 0x1B },
        { "Backspace", 0x08 }, { "Delete", 0x2E }, { "Del", 0x2E }
    };
    [DllImport("user32.dll", ExactSpelling = true, EntryPoint = "keybd_event", SetLastError = true)]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
    [DllImport("user32.dll", ExactSpelling = true, EntryPoint = "MapVirtualKeyW")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);

    private const uint KEYEVENTF_KEYDOWN = 0;
    private const uint KEYEVENTF_KEYUP = 2;
    private const uint MAPVK_VK_TO_VSC = 0; // Map Virtual Key to Scan Code

    async Task IKeyExecutor.ExecuteMacro(Macro macro, CancellationToken cancellationToken)
    {
        foreach (var shortcut in macro.Actions)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            await ExecuteShortcutInternal(shortcut, cancellationToken);
        }
    }

    async Task IKeyExecutor.ExecuteShortcut(Shortcut shortcut, CancellationToken cancellationToken)
    {
        await ExecuteShortcutInternal(shortcut, cancellationToken);
    }

    private async Task ExecuteShortcutInternal(Shortcut shortcut, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(shortcut.Key)) return;

        // If the key is missing from the dictionary, LOG it so you know exactly why it failed!
        if (!KeyMap.TryGetValue(shortcut.Key, out byte vkCode))
        {
            Console.WriteLine($"[EXECUTOR-ERROR] Key '{shortcut.Key}' is not recognized in the KeyMap!");
            return;
        }

        // Calculate the hardware scan code for target apps that ignore virtual keys
        byte scanCode = (byte)MapVirtualKey(vkCode, MAPVK_VK_TO_VSC);

        Console.WriteLine($"[EXECUTOR] Typing: {shortcut.Key} (VK: 0x{vkCode:X2}, Scan: 0x{scanCode:X2})");

        var modifierCodes = GetModifierCodes(shortcut.Modifiers);
        
        // Press modifiers first
        foreach (var modCode in modifierCodes)
        {
            byte modScan = (byte)MapVirtualKey(modCode, MAPVK_VK_TO_VSC);
            keybd_event(modCode, modScan, KEYEVENTF_KEYDOWN, UIntPtr.Zero);
            await Task.Delay(15, cancellationToken); 
        }

        // Press and release the main key with its Hardware Scan Code
        keybd_event(vkCode, scanCode, KEYEVENTF_KEYDOWN, UIntPtr.Zero);
        await Task.Delay(15, cancellationToken);
        keybd_event(vkCode, scanCode, KEYEVENTF_KEYUP, UIntPtr.Zero);

        // Release modifiers
        for (int i = modifierCodes.Count - 1; i >= 0; i--)
        {
            byte modScan = (byte)MapVirtualKey(modifierCodes[i], MAPVK_VK_TO_VSC);
            keybd_event(modifierCodes[i], modScan, KEYEVENTF_KEYUP, UIntPtr.Zero);
            await Task.Delay(15, cancellationToken);
        }

        // Wait for post-key delay
        if (shortcut.DelayMs > 0)
        {
            await Task.Delay(shortcut.DelayMs, cancellationToken);
        }
    }

    private List<byte> GetModifierCodes(List<string> modifiers)
    {
        var codes = new List<byte>();
        
        if (modifiers.Exists(m => string.Equals(m, "Control", StringComparison.OrdinalIgnoreCase))) codes.Add(0x11); // VK_CONTROL
        if (modifiers.Exists(m => string.Equals(m, "Alt", StringComparison.OrdinalIgnoreCase))) codes.Add(0x12);     // VK_MENU
        if (modifiers.Exists(m => string.Equals(m, "Shift", StringComparison.OrdinalIgnoreCase))) codes.Add(0x10);   // VK_SHIFT
        if (modifiers.Exists(m => string.Equals(m, "Win", StringComparison.OrdinalIgnoreCase)) || 
            modifiers.Exists(m => string.Equals(m, "Meta", StringComparison.OrdinalIgnoreCase))) codes.Add(0x5B);    // VK_LWIN
            
        return codes;
    }
}