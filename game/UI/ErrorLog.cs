using System.Collections.Generic;
using System.Threading;

using Godot;

namespace Game.UI;

/// <summary>
/// Every error Godot logs, engine and C# alike (an exception in any node, <c>GD.PushError</c>, <c>GD.PrintErr</c>),
/// kept as it came for <see cref="ErrorDialog"/> to show. Godot may log from any thread: the queue is locked, and
/// nothing here logs, so an error never logs again.
/// </summary>
public partial class ErrorLog : Logger
{
    /// <summary>Errors kept until shown; older ones are dropped past this.</summary>
    private const int MaxQueued = 50;

    private readonly Queue<string> _queued = new();
    private readonly Lock _lock = new();

    public override void _LogError(
        string function, string file, int line, string code, string rationale, bool editorNotify, int errorType,
        Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
    {
        if (errorType == (int)ErrorType.Warning)
        {
            return;
        }

        Add(string.IsNullOrEmpty(rationale) ? code : rationale);
    }

    public override void _LogMessage(string message, bool error)
    {
        if (error)
        {
            Add(message.TrimEnd());
        }
    }

    /// <summary>The oldest error not taken yet.</summary>
    public bool TryTake(out string error)
    {
        lock (_lock)
        {
            return _queued.TryDequeue(out error!);
        }
    }

    private void Add(string error)
    {
        lock (_lock)
        {
            if (_queued.Count == MaxQueued)
            {
                _queued.Dequeue();
            }

            _queued.Enqueue(error);
        }
    }
}
