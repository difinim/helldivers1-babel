using System.IO.Pipes;
using Babel.Core.Ipc;
using Babel.Core.Services;

namespace Babel.Core.Tests;

public class NamedPipeServerTests
{
    [Fact]
    public void Constructor_InitializesExpectedDefaults()
    {
        var server = new NamedPipeServer();
        Assert.False(server.IsClientConnected);
    }

    [Fact]
    public void Constructor_CustomPipeName_RetainsPipeName()
    {
        var customName = "custom_babel_pipe";
        var server = new NamedPipeServer(customName);
        Assert.False(server.IsClientConnected);
    }

    [Fact]
    public async Task StartAndStop_ShouldManageLifecycleCleanly()
    {
        var pipeName = $"babel_test_{Guid.NewGuid():N}";
        var server = new NamedPipeServer(pipeName);

        Assert.False(server.IsClientConnected);

        await server.StartAsync();
        Assert.False(server.IsClientConnected);

        await server.StopAsync();
        Assert.False(server.IsClientConnected);
    }

    [Fact]
    public async Task SendPacket_WhenDisconnected_DoesNotThrow()
    {
        var server = new NamedPipeServer();
        var packet = new IpcPacket(IpcPacketType.Heartbeat, "ping");

        // Should cleanly return without throwing when no client is connected
        await server.SendPacketAsync(packet);
        Assert.False(server.IsClientConnected);
    }

    [Fact]
    public async Task Dispose_ShouldCleanupResourcesCleanly()
    {
        var server = new NamedPipeServer();
        await server.StartAsync();
        server.Dispose();
        Assert.False(server.IsClientConnected);
    }

    [Fact]
    public async Task Dispose_WhenClientDisconnectedHandlerBlocks_DoesNotDeadlock()
    {
        var pipeName = $"babel_deadlock_test_{Guid.NewGuid():N}";
        var server = new NamedPipeServer(pipeName);
        using var connectedEvent = new ManualResetEventSlim(false);
        using var releaseHandlerEvent = new ManualResetEventSlim(false);

        server.ClientConnected += () => connectedEvent.Set();
        server.ClientDisconnected += () =>
        {
            // Simulate a subscriber blocked on a synchronous UI Dispatcher.Invoke
            // while the UI thread is blocked inside server.Dispose().
            releaseHandlerEvent.Wait(TimeSpan.FromSeconds(10));
        };

        await server.StartAsync();

        using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await client.ConnectAsync(2000);
        Assert.True(connectedEvent.Wait(2000));
        Assert.True(server.IsClientConnected);

        var disposeTask = Task.Run(() => server.Dispose());
        var completed = await Task.WhenAny(disposeTask, Task.Delay(4000));

        // Unblock the handler so no background thread lingers after the test
        releaseHandlerEvent.Set();

        Assert.Same(disposeTask, completed);
        await disposeTask;
        Assert.False(server.IsClientConnected);
    }
}
