using System;
using System.Threading;
using System.Threading.Tasks;

namespace MacroApp.Services;

/// <summary>
/// Executes key sequences
/// </summary>
public interface IKeyExecutor
{
    /// <summary>
    /// Executes a key sequence (macro)
    /// </summary>
    Task ExecuteMacro(Macro macro, CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes a single shortcut
    /// </summary>
    Task ExecuteShortcut(Shortcut shortcut, CancellationToken cancellationToken = default);
}
