using Babel.Core.Interfaces;
using Babel.Core.Ipc;

namespace Babel.Core.Services;

public class OutgoingMessageQueue : IOutgoingMessageQueue
{
    public const int MaxQueueSize = 5;
    public const int MinIntervalMs = 1000;

    private readonly IIpcServer _ipcServer;
    private readonly Func<int> _intervalMsFunc;
    private readonly Queue<QueueItem> _queue = new();
    private readonly object _lock = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly AutoResetEvent _signal = new(false);
    private readonly Thread _workerThread;
    private bool _isDisposed;
    private bool _isSending;

    private record QueueItem(ExecuteBroadcastPayload Payload, bool PlaySound, Action? OnSent);

    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _queue.Count + (_isSending ? 1 : 0);
            }
        }
    }

    public OutgoingMessageQueue(IIpcServer ipcServer, int intervalMs = MinIntervalMs)
        : this(ipcServer, () => intervalMs)
    {
    }

    public OutgoingMessageQueue(IIpcServer ipcServer, Func<int> intervalMsFunc)
    {
        _ipcServer = ipcServer ?? throw new ArgumentNullException(nameof(ipcServer));
        _intervalMsFunc = intervalMsFunc ?? (() => MinIntervalMs);

        _workerThread = new Thread(ProcessQueueLoop)
        {
            IsBackground = true,
            Name = "BabelOutgoingMessageQueueWorker"
        };
        _workerThread.Start();
    }

    public bool Enqueue(ExecuteBroadcastPayload payload, bool playSound = false, Action? onSent = null)
    {
        ArgumentNullException.ThrowIfNull(payload);

        lock (_lock)
        {
            if (_isDisposed)
            {
                return false;
            }

            int totalInFlight = _queue.Count + (_isSending ? 1 : 0);
            if (totalInFlight >= MaxQueueSize)
            {
                BabelLog.Warn("OutgoingMessageQueue", $"Queue is full ({MaxQueueSize} messages). Discarding message: \"{payload.Message}\"");
                return false;
            }

            _queue.Enqueue(new QueueItem(payload, playSound, onSent));
            _signal.Set();
            return true;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _queue.Clear();
        }
    }

    private void ProcessQueueLoop()
    {
        while (!_cts.IsCancellationRequested)
        {
            QueueItem? item = null;
            lock (_lock)
            {
                if (_queue.Count > 0)
                {
                    item = _queue.Dequeue();
                    _isSending = true;
                }
            }

            if (item == null)
            {
                // Wait for an item to be enqueued or cancellation
                try
                {
                    WaitHandle.WaitAny(new WaitHandle[] { _signal, _cts.Token.WaitHandle });
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                continue;
            }

            // Dispatch message
            try
            {
                var packet = IpcPacket.Create(IpcPacketType.ExecuteChatBroadcast, item.Payload);
                _ipcServer.SendPacketAsync(packet).GetAwaiter().GetResult();

                if (item.PlaySound)
                {
                    var soundPacket = new IpcPacket(IpcPacketType.PlaySound, "ui_radio_chat");
                    _ipcServer.SendPacketAsync(soundPacket).GetAwaiter().GetResult();
                }

                item.OnSent?.Invoke();
            }
            catch (Exception ex)
            {
                BabelLog.Error("OutgoingMessageQueue", $"Failed to send queued broadcast: {ex.Message}");
            }

            // Await the interval before flushing the next message
            int interval = _intervalMsFunc();
            if (interval > 0)
            {
                if (_cts.Token.WaitHandle.WaitOne(interval))
                {
                    break;
                }
            }

            lock (_lock)
            {
                _isSending = false;
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _queue.Clear();
        }

        try
        {
            _cts.Cancel();
            _signal.Set();
            _workerThread.Join(500);
            _cts.Dispose();
            _signal.Dispose();
        }
        catch (Exception ex)
        {
            BabelLog.Warn("OutgoingMessageQueue", $"Dispose error: {ex.Message}");
        }
    }
}
