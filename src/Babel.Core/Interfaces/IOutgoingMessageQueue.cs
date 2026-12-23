using Babel.Core.Ipc;

namespace Babel.Core.Interfaces;

public interface IOutgoingMessageQueue : IDisposable
{
    bool Enqueue(ExecuteBroadcastPayload payload, bool playSound = false, Action? onSent = null);
    void Clear();
    int Count { get; }
}
