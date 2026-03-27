using System;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MacroApp.Services;

/// <summary>
/// Windows implementation of active window tracking using Windows API
/// </summary>
public class WindowsActiveWindowTracker : IActiveWindowTracker, IDisposable
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    private string? _lastProcessName;
    private IntPtr _lastWindowHandle = IntPtr.Zero;
    private CancellationTokenSource? _cancellationTokenSource;
    private Task? _monitoringTask;

    public event EventHandler<ActiveWindowChangedEventArgs>? ActiveWindowChanged = null;

    public WindowsActiveWindowTracker()
    {
        StartMonitoring();
    }

    public string? GetActiveWindowProcess()
    {
        try
        {
            IntPtr hWnd = GetForegroundWindow();
            if (hWnd == IntPtr.Zero) return null;

            GetWindowThreadProcessId(hWnd, out uint processId);
            if (processId == 0) return null;

            Process? process = Process.GetProcessById((int)processId);
            string result = process?.MainModule?.FileName ?? (process?.ProcessName + ".exe");
            return result;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ActiveWindowTracker] Error getting process: {ex}");
            return null;
        }
    }

    public string GetActiveWindowTitle()
    {
        try
        {
            IntPtr hWnd = GetForegroundWindow();
            if (hWnd == IntPtr.Zero) return string.Empty;

            StringBuilder title = new StringBuilder(256);
            GetWindowText(hWnd, title, 256);
            return title.ToString();
        }
        catch
        {
            return string.Empty;
        }
    }

    private void StartMonitoring()
    {
        _cancellationTokenSource = new CancellationTokenSource();
        _monitoringTask = Task.Run(() => MonitorActiveWindow(_cancellationTokenSource.Token));
    }

    private void MonitorActiveWindow(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                IntPtr currentWindow = GetForegroundWindow();
                
                if (currentWindow != _lastWindowHandle)
                {
                    _lastWindowHandle = currentWindow;
                    string? processName = GetActiveWindowProcess();
                    string title = GetActiveWindowTitle();

                    if (processName != _lastProcessName)
                    {
                        _lastProcessName = processName;
                        ActiveWindowChanged?.Invoke(this, new ActiveWindowChangedEventArgs
                        {
                            ProcessName = processName,
                            WindowTitle = title
                        });
                    }
                }

                Thread.Sleep(500); // Check every 500ms
            }
            catch
            {
                Thread.Sleep(500);
            }
        }
    }

    public void Dispose()
    {
        _cancellationTokenSource?.Cancel();
        _cancellationTokenSource?.Dispose();
        try
        {
            _monitoringTask?.Wait(1000);
        }
        catch { }
    }
}
