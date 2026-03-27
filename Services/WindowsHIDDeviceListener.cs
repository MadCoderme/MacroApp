using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HidSharp;

namespace MacroApp.Services;

public class HardwareModeChangedEventArgs : EventArgs
{
    public bool IsSoftwareMode { get; set; }
    public byte PageIndex { get; set; }
}

public class WindowsHIDDeviceListener : IHIDDeviceListener, IDisposable
{
    private const int HW_VID = 0x1209; 
    private const int HW_PID = 0x4D43; 

    private const byte REPORT_ID_RAW      = 0x03;
    private const byte CMD_GET_INFO       = 0x01;
    private const byte CMD_ENTER_CONFIG   = 0x10;
    private const byte CMD_EXIT_CONFIG    = 0x11;
    private const byte RSP_INFO           = 0x01;
    private const byte RSP_ACK            = 0x03;
    private const byte RSP_STATUS         = 0x05;
    private const byte CMD_IMAGE_DATA     = 0x30; 
    private const byte CMD_SW_PAGE_COMMIT = 0x21;

    private readonly Dictionary<int, string> _registeredHIDKeys = new();
    
    private bool _isListening = false;
    private bool _isConnecting = false;
    private readonly object _connectionLock = new object();
    
    private byte _lastBtnIdx = 0xFF; 
    private byte _lastPhysBtn = 0x00;

    private HidDevice? _device;
    private HidStream? _stream;
    private CancellationTokenSource? _cancellationTokenSource;
    private Task? _readTask;

    public event EventHandler<HIDKeyPressedEventArgs>? HIDKeyPressed;
    public event EventHandler<HIDDeviceStatusChangedEventArgs>? DeviceStatusChanged;

    public event EventHandler<HardwareModeChangedEventArgs>? HardwareModeChanged;
    private byte _lastSwMode = 0xFF; 
    private byte _lastPageIdx = 0xFF;

    public WindowsHIDDeviceListener()
    {
        DeviceList.Local.Changed += OnDeviceListChanged;
    }

    public void StartListening()
    {
        if (_isListening) return;
        _isListening = true;
        Task.Run(() => TryConnectToDevice());
    }

    public void StopListening()
    {
        if (!_isListening) return;
        _isListening = false;
        
        DisconnectDevice();

        DeviceStatusChanged?.Invoke(this, new HIDDeviceStatusChangedEventArgs
        {
            IsConnected = false,
            Message = "Keyboard listener stopped"
        });
    }

    private void TryConnectToDevice()
    {
        // Thread Safety: Prevent StartListening and OnDeviceListChanged from running this simultaneously
        lock (_connectionLock)
        {
            if (!_isListening || _stream != null || _isConnecting) return;
            _isConnecting = true;
        }

        try
        {
            var devices = DeviceList.Local.GetHidDevices(HW_VID, HW_PID);
            Console.WriteLine($"\n[HID-DEBUG] Found {devices.Count()} devices matching VID: 0x{HW_VID:X4} PID: 0x{HW_PID:X4}");

            foreach (var dev in devices)
            {
                int outLen = dev.GetMaxOutputReportLength();
                int inLen = dev.GetMaxInputReportLength();
                
                // Skip the standard keyboard interface
                if (outLen < 64) continue;

                Console.WriteLine($"[HID-DEBUG] Probing Interface: {dev.DevicePath} (OutLen: {outLen}, InLen: {inLen})");

                HidStream? stream = null;
                try
                {
                    if (dev.TryOpen(out stream))
                    {
                        // 1-second timeout so we don't freeze the app while waiting
                        stream.ReadTimeout = 1000;
                        stream.WriteTimeout = 1000;

                        byte[] writeBuf = new byte[outLen];
                        byte[] readBuf = new byte[inLen];

                        // --- STEP 1: WAKE UP (CMD_ENTER_CONFIG) ---
                        writeBuf[0] = REPORT_ID_RAW;
                        writeBuf[1] = CMD_ENTER_CONFIG;
                        Console.WriteLine("[HID-DEBUG] Handshake 1: Sending CMD_ENTER_CONFIG...");
                        stream.Write(writeBuf);

                        // Wait for ACK, dynamically throwing away stale packets
                        Console.WriteLine("[HID-DEBUG] Handshake 2: Waiting for RSP_ACK...");
                        if (!WaitForResponse(stream, readBuf, RSP_ACK, 2000))
                        {
                            Console.WriteLine("[HID-DEBUG] -> FAILED! Did not receive RSP_ACK.");
                            stream.Dispose();
                            continue;
                        }
                        Console.WriteLine("[HID-DEBUG] -> RSP_ACK Received!");

                        // --- STEP 3: GET INFO (CMD_GET_INFO) ---
                        Array.Clear(writeBuf, 0, writeBuf.Length);
                        writeBuf[0] = REPORT_ID_RAW;
                        writeBuf[1] = CMD_GET_INFO;
                        Console.WriteLine("[HID-DEBUG] Handshake 3: Sending CMD_GET_INFO...");
                        stream.Write(writeBuf);

                        // Wait for INFO
                        Console.WriteLine("[HID-DEBUG] Handshake 4: Waiting for RSP_INFO...");
                        if (!WaitForResponse(stream, readBuf, RSP_INFO, 2000))
                        {
                            Console.WriteLine("[HID-DEBUG] -> FAILED! Did not receive RSP_INFO.");
                            stream.Dispose();
                            continue;
                        }

                        byte pages = readBuf[2];
                        byte btns = readBuf[3];
                        byte activePage = readBuf[4];
                        Console.WriteLine($"[HID-DEBUG] -> SUCCESS! Handshake Complete. Pages: {pages}, Btns: {btns}, Active Page: {activePage}");
                        
                        // Set standard timeout for the continuous read loop
                        stream.ReadTimeout = 1000;
                        _device = dev;
                        _stream = stream;

                        DeviceStatusChanged?.Invoke(this, new HIDDeviceStatusChangedEventArgs
                        {
                            IsConnected = true,
                            Message = "MacroPad Connected"
                        });

                        _cancellationTokenSource = new CancellationTokenSource();
                        _readTask = Task.Run(() => ReadLoop(_cancellationTokenSource.Token), _cancellationTokenSource.Token);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[HID-DEBUG] Exception on interface: {ex.Message}");
                    stream?.Dispose();
                }
            }
            Console.WriteLine("[HID-DEBUG] Exhausted all devices. Handshake failed.");
        }
        finally
        {
            // Always release the connection lock
            _isConnecting = false; 
        }
    }

    /// <summary>
    /// Repeatedly reads from the HID stream to drain stale packets until it finds the exact response expected.
    /// </summary>
    private bool WaitForResponse(HidStream stream, byte[] readBuf, byte expectedCmd, int timeoutMs)
    {
        long startTime = Environment.TickCount64;
        while (Environment.TickCount64 - startTime < timeoutMs)
        {
            try
            {
                int bytesRead = stream.Read(readBuf);
                if (bytesRead >= 2)
                {
                    // Check if the Report ID and Command match what we want
                    if (readBuf[0] == REPORT_ID_RAW && readBuf[1] == expectedCmd)
                    {
                        return true; 
                    }
                    else
                    {
                        // DRAIN QUEUE: Print out what we are ignoring so we can debug it
                        Console.WriteLine($"[HID-DEBUG] Draining queued packet -> Expected: 0x{expectedCmd:X2}, Ignored: ID=0x{readBuf[0]:X2}, CMD=0x{readBuf[1]:X2}");
                    }
                }
            }
            catch (TimeoutException) { /* Stream read timed out, loop around until total timeoutMs is hit */ }
        }
        return false;
    }

    public async Task TransferImageAsync(byte keyIndex, byte[] rawImageData, CancellationToken cancellationToken = default)
    {
        if (_stream == null || _device == null)
            throw new InvalidOperationException("MacroPad is not connected.");

        int outLen = _device.GetMaxOutputReportLength();
        int payloadSize = 59; 
        int totalChunks = (int)Math.Ceiling(rawImageData.Length / (double)payloadSize);

        await Task.Run(() =>
        {
            for (int chunkIndex = 0; chunkIndex < totalChunks; chunkIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Byte array MUST equal outLen exactly
                byte[] report = new byte[outLen]; 
                
                report[0] = REPORT_ID_RAW;
                report[1] = CMD_IMAGE_DATA; 
                report[2] = keyIndex;
                report[3] = (byte)(chunkIndex >> 8);   
                report[4] = (byte)(chunkIndex & 0xFF); 

                int offset = chunkIndex * payloadSize;
                int bytesToCopy = Math.Min(payloadSize, rawImageData.Length - offset);
                Buffer.BlockCopy(rawImageData, offset, report, 5, bytesToCopy);

                try
                {
                    _stream.Write(report);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[HID-DEBUG] Image transfer failed at chunk {chunkIndex}: {ex.Message}");
                    DisconnectDevice();
                    break;
                }
            }
        }, cancellationToken);
    }

    private void DisconnectDevice()
    {
        _lastSwMode = 0xFF;
        _lastPageIdx = 0xFF;

        if (_stream != null && _device != null)
        {
            try 
            {
                byte[] exitConfig = new byte[_device.GetMaxOutputReportLength()];
                exitConfig[0] = REPORT_ID_RAW;
                exitConfig[1] = CMD_EXIT_CONFIG;
                _stream.Write(exitConfig);
            } 
            catch { }
        }

        _cancellationTokenSource?.Cancel();
        try { _readTask?.Wait(500); } catch { }

        _stream?.Dispose();
        _stream = null;
        _device = null;
        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = null;
    }

    private void ReadLoop(CancellationToken cancellationToken)
    {
        if (_device == null || _stream == null) return;

        byte[] buffer = new byte[_device.GetMaxInputReportLength()];

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                int bytesRead = _stream.Read(buffer);
                if (bytesRead > 0)
                {
                    ProcessInputReport(buffer);
                }
            }
            catch (TimeoutException) { continue; } 
            catch (Exception)
            {
                DisconnectDevice();
                DeviceStatusChanged?.Invoke(this, new HIDDeviceStatusChangedEventArgs { IsConnected = false, Message = "Device disconnected" });
                break;
            }
        }
    }

    private void ProcessInputReport(byte[] buffer)
    {
        if (buffer[0] == REPORT_ID_RAW && buffer[1] == RSP_STATUS)
        {
            byte swMode = buffer[2];
            byte pageIdx = buffer[3];
            byte btnIdx = buffer[4]; 
            byte physBtn = buffer[5]; 

            // Detect if the hardware just entered Software Mode or changed pages
            if (swMode != _lastSwMode || pageIdx != _lastPageIdx)
            {
                _lastSwMode = swMode;
                _lastPageIdx = pageIdx;
                
                Console.WriteLine($"[HID-DEBUG] Hardware State Changed -> SW Mode: {swMode == 1}, Page: {pageIdx}");
                
                HardwareModeChanged?.Invoke(this, new HardwareModeChangedEventArgs
                {
                    IsSoftwareMode = swMode == 1,
                    PageIndex = pageIdx
                });
            }

            // 1. Handle Smart Screen Buttons
            // CRITICAL FIX: Only fire software macros if the device is actually in Software Mode!
            if (swMode == 1) 
            {
                if (btnIdx != 0xFF && btnIdx != _lastBtnIdx)
                {
                    // NOTE: If your hardware is a 16-key pad (4x4), remove the (pageIdx * 6) 
                    // and just use `int absoluteKeyIndex = btnIdx;`
                    int absoluteKeyIndex = (pageIdx * 6) + btnIdx;
                    Console.WriteLine($"[HID-DEBUG] Button Edge Detected! Page: {pageIdx}, Btn: {btnIdx}, AbsoluteIndex: {absoluteKeyIndex}");

                    if (_registeredHIDKeys.TryGetValue(absoluteKeyIndex, out string? macroKeyName) && macroKeyName != null)
                    {
                        HIDKeyPressed?.Invoke(this, new HIDKeyPressedEventArgs
                        {
                            HIDKeyCode = (byte)absoluteKeyIndex,
                            MacroKeyName = macroKeyName
                        });
                    }
                }
            }
            // Always update the edge tracker so it doesn't fire instantly when switching modes
            _lastBtnIdx = btnIdx; 

            // 2. Handle Physical Buttons (Home, Fwd, Back)
            if (physBtn != 0x00 && physBtn != _lastPhysBtn)
            {
                Console.WriteLine($"[HID-DEBUG] Physical Key Edge Detected: {physBtn}");
                
                if (_registeredHIDKeys.TryGetValue(100 + physBtn, out string? hwKeyName) && hwKeyName != null)
                {
                    HIDKeyPressed?.Invoke(this, new HIDKeyPressedEventArgs
                    {
                        HIDKeyCode = (byte)(100 + physBtn),
                        MacroKeyName = hwKeyName
                    });
                }
            }
            _lastPhysBtn = physBtn;
        }
    }

    private void OnDeviceListChanged(object? sender, DeviceListChangedEventArgs e)
    {
        if (_isListening && _stream == null)
            Task.Delay(500).ContinueWith(_ => TryConnectToDevice());
    }

    public async Task CommitSoftwareScreenAsync()
    {
        if (_stream == null || _device == null) return;

        await Task.Run(() =>
        {
            try
            {
                byte[] report = new byte[_device.GetMaxOutputReportLength()];
                report[0] = REPORT_ID_RAW;
                report[1] = CMD_SW_PAGE_COMMIT; // 0x21
                _stream.Write(report);
                Console.WriteLine("[HID-DEBUG] Sent CMD_SW_PAGE_COMMIT to refresh screen.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[HID-DEBUG] Failed to commit screen: {ex.Message}");
            }
        });
    }

    public void RegisterHIDKey(byte hidKeyCode, string macroKeyName) => _registeredHIDKeys[(int)hidKeyCode] = macroKeyName;
    public void UnregisterHIDKey(byte hidKeyCode) => _registeredHIDKeys.Remove((int)hidKeyCode);
    public void SetWindowHandle(IntPtr windowHandle) { }
    
    public void Dispose()
    {
        DeviceList.Local.Changed -= OnDeviceListChanged;
        StopListening();
    }
}