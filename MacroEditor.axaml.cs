using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using MacroApp.Services;
using Avalonia.Input;

namespace MacroApp;

public partial class MacroEditor : Window
{
    private readonly KeyBindingViewModel _keyBinding;
    private readonly Func<int, string, Task>? _hardwareUploadCallback;

    public MacroEditor(KeyBindingViewModel keyBinding, IKeyExecutor executor, Func<int, string, Task>? hardwareUploadCallback = null)
    {
        InitializeComponent();
        _keyBinding = keyBinding;
        _hardwareUploadCallback = hardwareUploadCallback;
        
        DataContext = new MacroEditorViewModel(keyBinding, executor);
    }

    private void OnShortcutKeyDown(object? sender, KeyEventArgs e)
    {
        // 1. Prevent Avalonia from typing the letter or tabbing to the next control
        e.Handled = true; 

        if (sender is TextBox textBox && textBox.DataContext is ShortcutViewModel svm)
        {
            // 2. Ignore pure modifier key presses (we use the checkbox pills for those)
            if (e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl ||
                e.Key == Key.LeftAlt || e.Key == Key.RightAlt ||
                e.Key == Key.LeftShift || e.Key == Key.RightShift ||
                e.Key == Key.LWin || e.Key == Key.RWin)
            {
                return;
            }

            // 3. Convert Avalonia Key Enum to String
            string keyStr = e.Key.ToString();

            // Fix Avalonia Number Row (Avalonia calls '1' -> 'D1')
            if (keyStr.StartsWith("D") && keyStr.Length == 2 && char.IsDigit(keyStr[1]))
            {
                keyStr = keyStr[1].ToString();
            }
            // Fix Numpad numbers
            else if (keyStr.StartsWith("NumPad") && keyStr.Length == 7 && char.IsDigit(keyStr[6]))
            {
                keyStr = keyStr[6].ToString();
            }

            // 4. Set the KeyName instantly
            svm.KeyName = keyStr;

            // 5. UX BONUS: Auto-toggle the modifier pills if they were holding them!
            svm.Ctrl = (e.KeyModifiers & KeyModifiers.Control) != 0;
            svm.Alt = (e.KeyModifiers & KeyModifiers.Alt) != 0;
            svm.Shift = (e.KeyModifiers & KeyModifiers.Shift) != 0;
            svm.Win = (e.KeyModifiers & KeyModifiers.Meta) != 0;
        }
    }

    private async void OnUploadIconClicked(object? sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog 
        { 
            Title = "Select Smart Button Icon",
            AllowMultiple = false,
            Filters = new() { new FileDialogFilter { Name = "Images", Extensions = { "png", "jpg", "jpeg", "bmp" } } }
        };

        var result = await dialog.ShowAsync(this);

        if (result != null && result.Length > 0)
        {
            string selectedImagePath = result[0];
            var viewModel = (MacroEditorViewModel)DataContext!;

            viewModel.LoadIconPreview(selectedImagePath);

            if (_hardwareUploadCallback != null)
            {
                try
                {
                    viewModel.SetUploadStatus("Uploading to Keyboard...", "#FFB300"); 
                    int keyIndex = ExtractKeyIndex(_keyBinding.KeyName); 
                    await _hardwareUploadCallback(keyIndex, selectedImagePath);
                    viewModel.SetUploadStatus("Hardware Updated!", "#4CAF50"); 
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Upload failed: {ex.Message}");
                    viewModel.SetUploadStatus("Upload Failed", "#F44336"); 
                }
            }
        }
    }

    private int ExtractKeyIndex(string keyName)
    {
        // Extracts '1' from 'M1' and subtracts 1 so the index starts at 0 for the hardware
        if (keyName.StartsWith("M") && int.TryParse(keyName.Substring(1), out int index))
        {
            return index - 1; 
        }
        return 0; 
    }

    private void OnCloseClicked(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}