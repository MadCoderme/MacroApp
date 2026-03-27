# Macro Keyboard Configurator

A clean, modern cross-platform application built with Avalonia for configuring programmable macro keys. Supports complex key sequences with timing control.

## Features

### 🎯 Key Features

- **16 Programmable Macro Keys**: Full 4x4 grid of customizable macro buttons (M1-M16)
- **Multi-Key Sequences**: Define sequences of multiple keystrokes (Ctrl+A, Delete, Ctrl+V, etc.)
- **Modifier Support**: Full support for Ctrl, Alt, Shift, and Win/Meta modifiers
- **Delay Control**: Add delays between keystrokes for timing-sensitive operations
- **Clean Modern UI**: Professional Avalonia-based interface with intuitive controls
- **Persistent Configuration**: Auto-save and load configurations via JSON

## How to Use

### Basic Setup

1. **Launch the Application**: Run `MacroApp.exe`
2. **Configure a Macro Key**: Click any macro button (M1-M16) to open the editor
3. **Add Key Actions**: Use the "Add Key Step" button to build your sequence
4. **Set Modifiers**: Select Ctrl, Alt, Shift, Win as needed for each keystroke
5. **Define Keys**: Enter the key name (e.g., "A", "Return", "Delete")
6. **Add Delays**: Specify delay in milliseconds between keystrokes
7. **Save**: Click "Save & Close" to save and the config auto-saves

### Example Sequences

#### Example 1: Select All and Delete
- **M1**: Ctrl+A (100ms delay) → Delete

#### Example 2: Copy and Paste
- **M2**: Ctrl+C (200ms delay) → End (100ms delay) → Ctrl+V

#### Example 3: Save All
- **M3**: Ctrl+Shift+S

#### Example 4: Find and Replace
- **M4**: Ctrl+H (0ms) → A (100ms) → Enter

## Configuration File Format

Configurations are saved as `config.json` in the application directory.

```json
{
  "KeyMacros": {
    "M1": {
      "Actions": [
        {
          "Modifiers": ["Control"],
          "Key": "A",
          "DelayMs": 100
        },
        {
          "Modifiers": [],
          "Key": "Delete",
          "DelayMs": 0
        }
      ]
    }
  }
}
```

### Modifier Names
- `"Control"` - Ctrl key
- `"Alt"` - Alt key
- `"Shift"` - Shift key
- `"Meta"` - Windows/Command key

## Supported Keys

Any standard keyboard key name is supported, including:
- Letter keys: `A`, `B`, `C`, etc.
- Number keys: `0`, `1`, `2`, etc.
- Function keys: `F1`, `F2`, etc.
- Navigation: `Up`, `Down`, `Left`, `Right`, `Home`, `End`, `PageUp`, `PageDown`
- Special keys: `Return`, `Escape`, `Tab`, `Delete`, `BackSpace`, `Space`

## UI Elements

### Main Window
- **4x4 Grid**: 16 macro buttons (M1-M16)
- **Action Count**: Shows number of keystrokes configured for each button
- **Save/Load**: Manual save and load options

### Macro Editor
- **Sequence Display**: Visual step-by-step editing
- **Step Indicator**: Blue badges showing sequence order
- **Modifier Checkboxes**: Easy modifier selection
- **Key Input**: Text field for entering key names
- **Delay Control**: NumericUpDown for millisecond-level timing
- **Remove Button**: Delete individual steps
- **Add Key Step**: Add more keystrokes to the sequence
- **Sequence Preview**: Information about how many actions will execute

## Development

### Technologies
- **Framework**: .NET 10.0
- **UI Framework**: Avalonia 11.3.12
- **Language**: C#
- **Serialization**: System.Text.Json

### Project Structure
```
MacroApp/
├── Models.cs              # Data models (Macro, Shortcut, KeyboardConfig)
├── MainViewModel.cs       # Main window view model
├── MainWindow.axaml       # Main window UI
├── MainWindow.axaml.cs    # Main window code-behind
├── MacroEditorViewModel.cs # Editor view models
├── MacroEditor.axaml      # Editor UI
├── MacroEditor.axaml.cs   # Editor code-behind
├── Program.cs             # Application entry point
└── App.axaml              # Application configuration
```

## Building

```bash
dotnet build
```

## Running

```bash
dotnet run
```

## Future Enhancements

- Keyboard input recording (detect keystrokes instead of typing)
- Action delay preview/simulation
- Import/Export configurations
- Keyboard shortcut assignments
- Profile management
- Mouse actions support
- Text typing actions
- Conditional execution logic
