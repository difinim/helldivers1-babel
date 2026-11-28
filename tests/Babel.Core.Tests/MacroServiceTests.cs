using Babel.Core.Ipc;
using Babel.Core.Models;
using Babel.Core.Services;

namespace Babel.Core.Tests;

public class MacroServiceTests
{
    [Fact]
    public void Constructor_ShouldInitializeFromConfigMacros()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        var service = new MacroService(mockIpc, config);

        var macros = service.GetAllMacros();
        Assert.Equal(10, macros.Count);

        var slot1 = service.GetMacro(1);
        Assert.NotNull(slot1);
        Assert.Equal("Affirmative / Roger that!", slot1.MessageText);
    }

    [Fact]
    public async Task ExecuteMacroAsync_WhenEnabled_ShouldSendBroadcastAndFireEvent()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig { SoundAlertEnabled = true };
        var service = new MacroService(mockIpc, config);

        int executedSlot = 0;
        string executedText = string.Empty;
        service.MacroExecuted += (slot, text) =>
        {
            executedSlot = slot;
            executedText = text;
        };

        await service.ExecuteMacroAsync(1);

        Assert.Equal(1, executedSlot);
        Assert.Equal("Affirmative / Roger that!", executedText);

        var broadcastPacket = mockIpc.SentPackets.FirstOrDefault(p => p.Type == IpcPacketType.ExecuteChatBroadcast);
        Assert.NotNull(broadcastPacket);
        var broadcastPayload = broadcastPacket.DeserializePayload<ExecuteBroadcastPayload>();
        Assert.NotNull(broadcastPayload);
        Assert.Equal("Affirmative / Roger that!", broadcastPayload.Message);
        Assert.Equal(1, broadcastPayload.PlayerIndex);

        var soundPacket = mockIpc.SentPackets.FirstOrDefault(p => p.Type == IpcPacketType.PlaySound);
        Assert.NotNull(soundPacket);
        Assert.Equal("ui_radio_chat", soundPacket.Payload);
    }

    [Fact]
    public async Task ExecuteMacroAsync_WhenPaused_ShouldNotBroadcastOrFireEvent()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        bool isPaused = true;
        var service = new MacroService(mockIpc, config, () => isPaused);

        bool eventFired = false;
        service.MacroExecuted += (_, _) => eventFired = true;

        await service.ExecuteMacroAsync(1);

        Assert.False(eventFired);
        Assert.Empty(mockIpc.SentPackets);
    }

    [Fact]
    public async Task ExecuteMacroAsync_WhenMacroDisabled_ShouldNotBroadcastOrFireEvent()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        var service = new MacroService(mockIpc, config);

        service.UpdateMacros(new List<QuickChatMacro>
        {
            new(1, "NumPad1", "Test Message", isEnabled: false)
        });

        bool eventFired = false;
        service.MacroExecuted += (_, _) => eventFired = true;

        await service.ExecuteMacroAsync(1);

        Assert.False(eventFired);
        Assert.Empty(mockIpc.SentPackets);
    }

    [Fact]
    public async Task ExecuteMacroAsync_WhenSlotNotFound_ShouldNotThrowOrBroadcast()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        var service = new MacroService(mockIpc, config);

        bool eventFired = false;
        service.MacroExecuted += (_, _) => eventFired = true;

        await service.ExecuteMacroAsync(999);

        Assert.False(eventFired);
        Assert.Empty(mockIpc.SentPackets);
    }

    [Fact]
    public async Task ExecuteMacroAsync_WithQueue_QueuesSuccessiveExecutions()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        using var queue = new OutgoingMessageQueue(mockIpc, intervalMs: 50);
        var service = new MacroService(mockIpc, config, messageQueue: queue);

        int executionCount = 0;
        service.MacroExecuted += (_, _) => executionCount++;

        // Rapid successive calls get queued and flushed sequentially
        await service.ExecuteMacroAsync(1);
        await service.ExecuteMacroAsync(1);

        Assert.Equal(2, executionCount);

        await Task.Delay(200);
        Assert.Equal(2, mockIpc.SentPackets.Count(p => p.Type == IpcPacketType.ExecuteChatBroadcast));
    }

    [Fact]
    public async Task ExecuteMacroAsync_WithQueueFull_DiscardsExcessMessages()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        // 10s interval keeps items in queue
        using var queue = new OutgoingMessageQueue(mockIpc, intervalMs: 10000);
        var service = new MacroService(mockIpc, config, messageQueue: queue);

        int executionCount = 0;
        service.MacroExecuted += (_, _) => executionCount++;

        for (int i = 0; i < OutgoingMessageQueue.MaxQueueSize; i++)
        {
            await service.ExecuteMacroAsync(1);
        }

        Assert.Equal(OutgoingMessageQueue.MaxQueueSize, executionCount);

        // 6th execution exceeds MaxQueueSize and is discarded
        await service.ExecuteMacroAsync(1);
        Assert.Equal(OutgoingMessageQueue.MaxQueueSize, executionCount);
    }

    [Fact]
    public async Task ExecuteMacroAsync_WithCallback_NotifiesBroadcastRegistration()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        string registeredBroadcast = string.Empty;

        var service = new MacroService(mockIpc, config, null, msg => registeredBroadcast = msg);

        await service.ExecuteMacroAsync(1);

        Assert.Equal("Affirmative / Roger that!", registeredBroadcast);
    }

    [Fact]
    public void SetPaused_ShouldUpdateIsPausedAndFireStateChanged()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        var service = new MacroService(mockIpc, config);

        bool? stateFired = null;
        service.StateChanged += paused => stateFired = paused;

        Assert.False(service.IsPaused);

        service.SetPaused(true);
        Assert.True(service.IsPaused);
        Assert.True(stateFired);

        service.SetPaused(false);
        Assert.False(service.IsPaused);
        Assert.False(stateFired);
    }

    [Fact]
    public void TogglePause_ShouldInvertPauseState()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        var service = new MacroService(mockIpc, config);

        Assert.False(service.IsPaused);

        service.TogglePause();
        Assert.True(service.IsPaused);

        service.TogglePause();
        Assert.False(service.IsPaused);
    }

    [Fact]
    public async Task ExecuteMacroAsync_WhenExplicitlyPaused_ShouldNotBroadcastOrFireEvent()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        var service = new MacroService(mockIpc, config);

        service.SetPaused(true);

        bool eventFired = false;
        service.MacroExecuted += (_, _) => eventFired = true;

        await service.ExecuteMacroAsync(1);

        Assert.False(eventFired);
        Assert.Empty(mockIpc.SentPackets);
    }

    [Fact]
    public async Task ExecuteMacroAsync_WhenUnpausedAfterExplicitPause_ShouldBroadcast()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        var service = new MacroService(mockIpc, config);

        service.SetPaused(true);
        await service.ExecuteMacroAsync(1);
        Assert.Empty(mockIpc.SentPackets);

        service.SetPaused(false);
        await service.ExecuteMacroAsync(1);
        Assert.Single(mockIpc.SentPackets, p => p.Type == IpcPacketType.ExecuteChatBroadcast);
    }

    [Fact]
    public async Task ExecuteMacroAsync_WithDynamicPlayerIndex_UsesResolvedPlayerIndex()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        int currentPlayerIndex = 3;
        var service = new MacroService(
            mockIpc,
            config,
            isPausedFunc: null,
            onBroadcastSent: null,
            getPlayerIndexFunc: () => currentPlayerIndex);

        await service.ExecuteMacroAsync(1);

        var broadcastPacket = mockIpc.SentPackets.FirstOrDefault(p => p.Type == IpcPacketType.ExecuteChatBroadcast);
        Assert.NotNull(broadcastPacket);
        var broadcastPayload = broadcastPacket.DeserializePayload<ExecuteBroadcastPayload>();
        Assert.NotNull(broadcastPayload);
        Assert.Equal(3, broadcastPayload.PlayerIndex);
    }

    [Fact]
    public async Task ExecuteChatMessageAsync_WithMultiLineMessage_EnqueuesEachLineSeparately()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        using var queue = new OutgoingMessageQueue(mockIpc, intervalMs: 10000);
        var service = new MacroService(mockIpc, config, messageQueue: queue);

        var executedLines = new List<string>();
        service.MacroExecuted += (slot, text) =>
        {
            Assert.Equal(0, slot);
            executedLines.Add(text);
        };

        string multiline = "Line 1\r\nLine 2\r\nLine 3";
        await service.ExecuteChatMessageAsync(multiline);

        Assert.Equal(3, executedLines.Count);
        Assert.Equal(new[] { "Line 1", "Line 2", "Line 3" }, executedLines);
        Assert.Equal(3, queue.Count);
    }

    [Fact]
    public async Task ExecuteChatMessageAsync_WithEmptyAndWhitespaceLines_SkipsEmptyLines()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        using var queue = new OutgoingMessageQueue(mockIpc, intervalMs: 10000);
        var service = new MacroService(mockIpc, config, messageQueue: queue);

        var executedLines = new List<string>();
        service.MacroExecuted += (_, text) => executedLines.Add(text);

        string multiline = "  First callout  \r\n\r\n   \n  Second callout  \n";
        await service.ExecuteChatMessageAsync(multiline);

        Assert.Equal(2, executedLines.Count);
        Assert.Equal("  First callout", executedLines[0]);
        Assert.Equal("  Second callout", executedLines[1]);
        Assert.Equal(2, queue.Count);
    }

    [Fact]
    public async Task ExecuteChatMessageAsync_WithLeftPadSpaces_PreservesLeadingSpaces()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        using var queue = new OutgoingMessageQueue(mockIpc, intervalMs: 10000);
        var service = new MacroService(mockIpc, config, messageQueue: queue);

        var executedLines = new List<string>();
        service.MacroExecuted += (_, text) => executedLines.Add(text);

        await service.ExecuteChatMessageAsync("   Padded message with left spaces   ");

        Assert.Single(executedLines);
        Assert.Equal("   Padded message with left spaces", executedLines[0]);
    }

    [Fact]
    public async Task ExecuteChatMessageAsync_WithoutQueue_SendsEachPacketSeparately()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig { SoundAlertEnabled = true };
        var service = new MacroService(mockIpc, config);

        var executedLines = new List<string>();
        service.MacroExecuted += (_, text) => executedLines.Add(text);

        await service.ExecuteChatMessageAsync("Objective A\nObjective B");

        Assert.Equal(2, executedLines.Count);
        var broadcastPackets = mockIpc.SentPackets.Where(p => p.Type == IpcPacketType.ExecuteChatBroadcast).ToList();
        Assert.Equal(2, broadcastPackets.Count);
        Assert.Equal("Objective A", broadcastPackets[0].DeserializePayload<ExecuteBroadcastPayload>()?.Message);
        Assert.Equal("Objective B", broadcastPackets[1].DeserializePayload<ExecuteBroadcastPayload>()?.Message);

        var soundPackets = mockIpc.SentPackets.Where(p => p.Type == IpcPacketType.PlaySound).ToList();
        Assert.Equal(2, soundPackets.Count);
    }

    [Fact]
    public async Task ExecuteChatMessageAsync_WhenPaused_DoesNotSend()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        var service = new MacroService(mockIpc, config, isPausedFunc: () => true);

        bool executed = false;
        service.MacroExecuted += (_, _) => executed = true;

        await service.ExecuteChatMessageAsync("Line 1\nLine 2");

        Assert.False(executed);
        Assert.Empty(mockIpc.SentPackets);
    }

    [Fact]
    public async Task ExecuteChatMessageAsync_WithEmptyString_DoesNothing()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        var service = new MacroService(mockIpc, config);

        bool executed = false;
        service.MacroExecuted += (_, _) => executed = true;

        await service.ExecuteChatMessageAsync("   \r\n\n   ");

        Assert.False(executed);
        Assert.Empty(mockIpc.SentPackets);
    }

    [Fact]
    public async Task ExecuteMacroAsync_WhenDoNotTranslateIsTrue_PrependsWatermarkToAllLines()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig
        {
            QuickChatMacros = new List<QuickChatMacro>
            {
                new(1, "NumPad1", "Line 1\nLine 2\nLine 3", isEnabled: true, doNotTranslate: true)
            }
        };
        var service = new MacroService(mockIpc, config);

        var executedLines = new List<string>();
        service.MacroExecuted += (_, text) => executedLines.Add(text);

        await service.ExecuteMacroAsync(1);

        Assert.Equal(3, executedLines.Count);
        Assert.All(executedLines, line => Assert.StartsWith(Utilities.IncomingTranslationHeuristics.DoNotTranslateWatermark, line));

        var broadcastPackets = mockIpc.SentPackets.Where(p => p.Type == IpcPacketType.ExecuteChatBroadcast).ToList();
        Assert.Equal(3, broadcastPackets.Count);
        for (int i = 0; i < 3; i++)
        {
            var payload = broadcastPackets[i].DeserializePayload<ExecuteBroadcastPayload>();
            Assert.NotNull(payload);
            Assert.Equal($"{Utilities.IncomingTranslationHeuristics.DoNotTranslateWatermark}Line {i + 1}", payload.Message);
        }
    }

    [Fact]
    public async Task ExecuteChatMessageAsync_WhenDoNotTranslateIsTrue_PrependsWatermarkToAllLines()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        var service = new MacroService(mockIpc, config);

        await service.ExecuteChatMessageAsync("Top\nBottom", doNotTranslate: true);

        var broadcastPackets = mockIpc.SentPackets.Where(p => p.Type == IpcPacketType.ExecuteChatBroadcast).ToList();
        Assert.Equal(2, broadcastPackets.Count);
        Assert.Equal($"{Utilities.IncomingTranslationHeuristics.DoNotTranslateWatermark}Top", broadcastPackets[0].DeserializePayload<ExecuteBroadcastPayload>()?.Message);
        Assert.Equal($"{Utilities.IncomingTranslationHeuristics.DoNotTranslateWatermark}Bottom", broadcastPackets[1].DeserializePayload<ExecuteBroadcastPayload>()?.Message);
    }
}
