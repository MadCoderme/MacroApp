using System;

namespace MacroApp.Services;

/// <summary>
/// Tracks the currently active window/application
/// </summary>
public interface IActiveWindowTracker
{
    /// <summary>
    /// Gets the executable name of the currently active window
    /// </summary>
    /// <returns>Process name (e.g., "notepad.exe") or null if cannot determine</returns>
    string? GetActiveWindowProcess();

    /// <summary>
    /// Gets the title of the currently active window
    /// </summary>
    /// <returns>Window title or empty string</returns>
    string GetActiveWindowTitle();

    /// <summary>
    /// Event fired when active window changes
    /// </summary>
    event EventHandler<ActiveWindowChangedEventArgs>? ActiveWindowChanged;
}

public class ActiveWindowChangedEventArgs : EventArgs
{
    public string? ProcessName { get; set; }
    public string? WindowTitle { get; set; }
}
