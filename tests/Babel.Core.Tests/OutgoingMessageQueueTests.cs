using Babel.Core.Interfaces;
using Babel.Core.Ipc;
using Babel.Core.Models;
using Babel.Core.Services;

namespace Babel.Core.Tests;

public class OutgoingMessageQueueTests
{
    [Fact]
    public void Enqueue_WhenQueueNotFull_ReturnsTrue()
    {
        var mockIpc = new MockIpcServer();
        using var queue = new OutgoingMessageQueue(mockIpc, intervalMs: 100);

        var payload = new ExecuteBroadcastPayload { PlayerIndex = 1, Message = "Test" };
        bool result = queue.Enqueue(payload);

        Assert.True(result);
    }

    [Fact]
    public void Enqueue_WhenQueueReachesMaxSize_DiscardsAdditionalMessages()
    {
        var mockIpc = new MockIpcServer();
        // Use a long interval so nothing leaves the queue during the test
        using var queue = new OutgoingMessageQueue(mockIpc, intervalMs: 10000);

        for (int i = 0; i < OutgoingMessageQueue.MaxQueueSize; i++)
        {
            var p = new ExecuteBroadcastPayload { PlayerIndex = 1, Message = $"Msg {i}" };
            Assert.True(queue.Enqueue(p), $"Message {i} should be enqueued.");
        }

        // 6th message should be discarded
        var excess = new ExecuteBroadcastPayload { PlayerIndex = 1, Message = "Excess msg" };
        bool excessResult = queue.Enqueue(excess);

        Assert.False(excessResult);
    }

    [Fact]
    public async Task OutgoingMessageQueue_FlushesMessagesSequentiallyWithInterval()
    {
        var mockIpc = new MockIpcServer();
        // Use 50ms interval for fast test
        using var queue = new OutgoingMessageQueue(mockIpc, intervalMs: 50);

        int sentCount = 0;
        queue.Enqueue(new ExecuteBroadcastPayload { PlayerIndex = 1, Message = "M1" }, onSent: () => sentCount++);
        queue.Enqueue(new ExecuteBroadcastPayload { PlayerIndex = 1, Message = "M2" }, onSent: () => sentCount++);

        // Wait enough for both to flush (at least 50ms interval)
        await Task.Delay(200);

        Assert.Equal(2, sentCount);
        Assert.Equal(2, mockIpc.SentPackets.Count(p => p.Type == IpcPacketType.ExecuteChatBroadcast));
    }

    [Fact]
    public async Task OutgoingMessageQueue_PlaysSound_WhenRequested()
    {
        var mockIpc = new MockIpcServer();
        using var queue = new OutgoingMessageQueue(mockIpc, intervalMs: 20);

        queue.Enqueue(new ExecuteBroadcastPayload { PlayerIndex = 1, Message = "M1" }, playSound: true);

        await Task.Delay(100);

        Assert.Contains(mockIpc.SentPackets, p => p.Type == IpcPacketType.PlaySound);
    }
}
