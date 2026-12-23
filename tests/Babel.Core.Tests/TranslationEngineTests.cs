using Babel.Core.Interfaces;
using Babel.Core.Ipc;
using Babel.Core.Models;
using Babel.Core.Services;

namespace Babel.Core.Tests;

public class MockIpcServer : IIpcServer
{
    public bool IsClientConnected { get; set; } = true;
    public List<IpcPacket> SentPackets { get; } = new();

    public event Action<IpcPacket>? PacketReceived;
    public event Action? ClientConnected;
    public event Action? ClientDisconnected;

    public Task StartAsync(CancellationToken ct = default) => Task.CompletedTask;
    public Task StopAsync() => Task.CompletedTask;

    public Task SendPacketAsync(IpcPacket packet, CancellationToken ct = default)
    {
        SentPackets.Add(packet);
        return Task.CompletedTask;
    }

    public void TriggerPacketReceived(IpcPacket packet) => PacketReceived?.Invoke(packet);
    public void TriggerClientConnected() => ClientConnected?.Invoke();
    public void TriggerClientDisconnected() => ClientDisconnected?.Invoke();
}

public class MockTranslationProvider : ITranslationProvider
{
    public string ProviderId => "Mock";
    public string DisplayName => "Mock Provider";

    public List<TranslationRequest> ReceivedRequests { get; } = new();
    public Func<TranslationRequest, BabelConfig, TranslationResult>? TranslateFunc { get; set; }

    public Task<TranslationResult> TranslateAsync(TranslationRequest request, BabelConfig config, CancellationToken ct = default)
    {
        ReceivedRequests.Add(request);
        if (TranslateFunc != null)
        {
            return Task.FromResult(TranslateFunc(request, config));
        }

        return Task.FromResult(TranslationResult.Ok($"Translated: {request.Text}", "Russian", 50));
    }

    public Task<bool> ValidateCredentialsAsync(BabelConfig config, CancellationToken ct = default) => Task.FromResult(true);
}

public class TranslationEngineTests
{
    [Fact]
    public async Task IncomingMessage_WhenEnabledAndNotPaused_ShouldTranslateAndInject()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok("(Russian): Hello team", "Russian", 120)
        };
        var config = new BabelConfig
        {
            IncomingTranslationEnabled = true,
            TargetLanguage = "Portuguese (PT-BR)",
            SoundAlertEnabled = true
        };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        TranslationRequest? startedRequest = null;
        ChatMessage? translatedChatMessage = null;
        TranslationResult? translatedResult = null;

        engine.TranslationStarted += req => startedRequest = req;
        engine.MessageTranslated += (msg, res) =>
        {
            translatedChatMessage = msg;
            translatedResult = res;
        };

        var incomingPayload = new IncomingChatMessagePayload
        {
            PeerId = "peer123",
            PlayerIndex = 2,
            PlayerName = "Boris",
            R = 80,
            G = 160,
            B = 255,
            Message = "Привет команда"
        };
        var packet = IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingPayload);

        await engine.HandlePacketAsync(packet);

        Assert.NotNull(startedRequest);
        Assert.Equal("Привет команда", startedRequest.Text);
        Assert.Equal("Boris", startedRequest.PlayerName);

        Assert.NotNull(translatedChatMessage);
        Assert.Equal("Boris", translatedChatMessage.PlayerName);
        Assert.Equal("Привет команда", translatedChatMessage.MessageText);
        Assert.Equal("(Russian): Hello team", translatedChatMessage.ShortText);
        Assert.False(translatedChatMessage.IsOutgoing);

        Assert.NotNull(translatedResult);
        Assert.True(translatedResult.Success);
        Assert.Equal("Russian", engine.LastIncomingLanguage);

        // Verify InjectChatMessage packet was sent to pipe
        var injectPacket = mockIpc.SentPackets.FirstOrDefault(p => p.Type == IpcPacketType.InjectChatMessage);
        Assert.NotNull(injectPacket);
        var injectPayload = injectPacket.DeserializePayload<InjectChatMessagePayload>();
        Assert.NotNull(injectPayload);
        Assert.Equal("Boris", injectPayload.PlayerName);
        Assert.Equal("(Russian): Hello team", injectPayload.Message);
        Assert.Equal(80, injectPayload.R);
        Assert.Equal(160, injectPayload.G);
        Assert.Equal(255, injectPayload.B);
        Assert.True(injectPayload.PlaySound);
    }

    [Fact]
    public async Task IncomingMessage_WhenPaused_ShouldNotTranslateOrInject()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider();
        var config = new BabelConfig { IncomingTranslationEnabled = true };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);
        engine.SetPaused(true);

        var incomingPayload = new IncomingChatMessagePayload
        {
            PlayerName = "Boris",
            Message = "Привет"
        };
        var packet = IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingPayload);

        await engine.HandlePacketAsync(packet);

        Assert.Empty(mockProvider.ReceivedRequests);
        Assert.DoesNotContain(mockIpc.SentPackets, p => p.Type == IpcPacketType.InjectChatMessage);
    }

    [Fact]
    public async Task IncomingMessage_WhenDisabled_ShouldNotTranslateOrInject()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider();
        var config = new BabelConfig { IncomingTranslationEnabled = false };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        var incomingPayload = new IncomingChatMessagePayload
        {
            PlayerName = "Boris",
            Message = "Привет"
        };
        var packet = IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingPayload);

        await engine.HandlePacketAsync(packet);

        Assert.Empty(mockProvider.ReceivedRequests);
        Assert.DoesNotContain(mockIpc.SentPackets, p => p.Type == IpcPacketType.InjectChatMessage);
    }

    [Fact]
    public async Task OutgoingMessage_WithAutoReply_ShouldUseLastIncomingLanguage()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok("Нужна помощь на эвакуации", req.TargetLanguage, 90)
        };
        var config = new BabelConfig { OutgoingTranslationEnabled = true, OutgoingPrefix = ">>" };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider)
        {
            LastIncomingLanguage = "Russian"
        };

        ChatMessage? translatedChatMessage = null;
        engine.MessageTranslated += (msg, res) => translatedChatMessage = msg;

        var outgoingPayload = new OutgoingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "Helldiver",
            Message = ">>Need help at extraction"
        };
        var packet = IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, outgoingPayload);

        await engine.HandlePacketAsync(packet);

        Assert.Single(mockProvider.ReceivedRequests);
        var req = mockProvider.ReceivedRequests[0];
        Assert.Equal("Need help at extraction", req.Text);
        Assert.Equal("Russian", req.TargetLanguage);
        Assert.True(req.IsOutgoing);

        Assert.NotNull(translatedChatMessage);
        Assert.True(translatedChatMessage.IsOutgoing);

        var broadcastPacket = mockIpc.SentPackets.FirstOrDefault(p => p.Type == IpcPacketType.ExecuteChatBroadcast);
        Assert.NotNull(broadcastPacket);
        var broadcastPayload = broadcastPacket.DeserializePayload<ExecuteBroadcastPayload>();
        Assert.NotNull(broadcastPayload);
        Assert.Equal("Нужна помощь на эвакуации", broadcastPayload.Message);
        Assert.Equal(1, broadcastPayload.PlayerIndex);
    }

    [Fact]
    public async Task OutgoingMessage_WithExplicitLanguagePrefix_ShouldTranslateToSpecifiedLanguage()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok($"[FR]: {req.Text}", "French", 70)
        };
        var config = new BabelConfig { OutgoingTranslationEnabled = true, OutgoingPrefix = ">>" };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider)
        {
            LastIncomingLanguage = "Russian" // Should be ignored in favor of explicit french>>
        };

        var outgoingPayload = new OutgoingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "Helldiver",
            Message = "french>>Good game everyone!"
        };
        var packet = IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, outgoingPayload);

        await engine.HandlePacketAsync(packet);

        Assert.Single(mockProvider.ReceivedRequests);
        var req = mockProvider.ReceivedRequests[0];
        Assert.Equal("Good game everyone!", req.Text);
        Assert.Equal("french", req.TargetLanguage);

        var broadcastPacket = mockIpc.SentPackets.FirstOrDefault(p => p.Type == IpcPacketType.ExecuteChatBroadcast);
        Assert.NotNull(broadcastPacket);
        var broadcastPayload = broadcastPacket.DeserializePayload<ExecuteBroadcastPayload>();
        Assert.NotNull(broadcastPayload);
        Assert.Equal("[FR]: Good game everyone!", broadcastPayload.Message);
    }

    [Fact]
    public async Task OutgoingMessage_WhenNoIncomingMessagesYet_UsesConfiguredDefaultOutgoingLanguage()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok($"[EN]: {req.Text}", req.TargetLanguage, 45)
        };
        var config = new BabelConfig
        {
            OutgoingTranslationEnabled = true,
            OutgoingPrefix = ">>",
            TargetLanguage = "Portuguese (PT-BR)",
            DefaultOutgoingLanguage = "Spanish"
        };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);
        Assert.Equal(string.Empty, engine.LastIncomingLanguage);

        var outgoingPayload = new OutgoingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "Helldiver",
            Message = ">>olá"
        };
        var packet = IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, outgoingPayload);

        await engine.HandlePacketAsync(packet);

        Assert.Single(mockProvider.ReceivedRequests);
        var req = mockProvider.ReceivedRequests[0];
        Assert.Equal("olá", req.Text);
        Assert.Equal("Spanish", req.TargetLanguage);
        Assert.True(req.IsOutgoing);
    }

    [Fact]
    public async Task OutgoingMessage_WhenLastIncomingLanguageExists_PrioritizesLastIncomingOverDefaultOutgoingLanguage()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok("こんにちは", req.TargetLanguage, 45)
        };
        var config = new BabelConfig
        {
            OutgoingTranslationEnabled = true,
            OutgoingPrefix = ">>",
            DefaultOutgoingLanguage = "English"
        };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider)
        {
            LastIncomingLanguage = "Japanese"
        };

        var outgoingPayload = new OutgoingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "Helldiver",
            Message = ">>olá"
        };
        var packet = IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, outgoingPayload);

        await engine.HandlePacketAsync(packet);

        Assert.Single(mockProvider.ReceivedRequests);
        var req = mockProvider.ReceivedRequests[0];
        Assert.Equal("olá", req.Text);
        Assert.Equal("Japanese", req.TargetLanguage);
    }

    [Fact]
    public async Task OutgoingMessage_WhenLeaveOriginalMessageInChatEnabled_SendsInjectChatMessagePacketWithRawMessage()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok($"[ES]: {req.Text}", "Spanish", 60)
        };
        var config = new BabelConfig
        {
            OutgoingTranslationEnabled = true,
            OutgoingPrefix = ">>",
            LeaveOriginalMessageInChat = true
        };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        var outgoingPayload = new OutgoingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "FreedomFighter",
            Message = "spanish>>Follow me to the objective!"
        };
        var packet = IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, outgoingPayload);

        await engine.HandlePacketAsync(packet);

        // 1. Verify InjectChatMessage packet was dispatched locally for the raw original message
        var injectPacket = mockIpc.SentPackets.FirstOrDefault(p => p.Type == IpcPacketType.InjectChatMessage);
        Assert.NotNull(injectPacket);
        var injectPayload = injectPacket.DeserializePayload<InjectChatMessagePayload>();
        Assert.NotNull(injectPayload);
        Assert.Equal(2, injectPayload.PlayerIndex);
        Assert.Equal("FreedomFighter", injectPayload.PlayerName);
        Assert.Equal("spanish>>Follow me to the objective!", injectPayload.Message);
        Assert.False(injectPayload.PlaySound);
        var expectedColor = ColorDto.FromPlayerIndex(2);
        Assert.Equal(expectedColor.R, injectPayload.R);
        Assert.Equal(expectedColor.G, injectPayload.G);
        Assert.Equal(expectedColor.B, injectPayload.B);

        // 2. Verify ExecuteChatBroadcast was also sent for the translated text with RecordInHistory = true
        var broadcastPacket = mockIpc.SentPackets.FirstOrDefault(p => p.Type == IpcPacketType.ExecuteChatBroadcast);
        Assert.NotNull(broadcastPacket);
        var broadcastPayload = broadcastPacket.DeserializePayload<ExecuteBroadcastPayload>();
        Assert.NotNull(broadcastPayload);
        Assert.Equal("[ES]: Follow me to the objective!", broadcastPayload.Message);
        Assert.True(broadcastPayload.RecordInHistory);
    }

    [Fact]
    public async Task OutgoingMessage_WhenLeaveOriginalMessageInChatEnabled_UsesNativeColorWhenProvided()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok("I don't know", "English", 50)
        };
        var config = new BabelConfig
        {
            OutgoingTranslationEnabled = true,
            OutgoingPrefix = ">>",
            LeaveOriginalMessageInChat = true
        };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        var outgoingPayload = new OutgoingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "Helldiver",
            Message = ">>eu não sei",
            R = 255,
            G = 219,
            B = 93
        };
        var packet = IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, outgoingPayload);

        await engine.HandlePacketAsync(packet);

        var injectPacket = mockIpc.SentPackets.FirstOrDefault(p => p.Type == IpcPacketType.InjectChatMessage);
        Assert.NotNull(injectPacket);
        var injectPayload = injectPacket.DeserializePayload<InjectChatMessagePayload>();
        Assert.NotNull(injectPayload);
        Assert.Equal((byte)255, injectPayload.R);
        Assert.Equal((byte)219, injectPayload.G);
        Assert.Equal((byte)93, injectPayload.B);
        Assert.Equal(">>eu não sei", injectPayload.Message);
        Assert.False(injectPayload.PlaySound);

        var broadcastPacket = mockIpc.SentPackets.FirstOrDefault(p => p.Type == IpcPacketType.ExecuteChatBroadcast);
        Assert.NotNull(broadcastPacket);
        var broadcastPayload = broadcastPacket.DeserializePayload<ExecuteBroadcastPayload>();
        Assert.NotNull(broadcastPayload);
        Assert.Equal("I don't know", broadcastPayload.Message);
        Assert.True(broadcastPayload.RecordInHistory);
    }

    [Fact]
    public async Task OutgoingMessage_WhenLeaveOriginalMessageInChatDisabled_DoesNotSendInjectChatMessagePacket()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok($"[ES]: {req.Text}", "Spanish", 60)
        };
        var config = new BabelConfig
        {
            OutgoingTranslationEnabled = true,
            OutgoingPrefix = ">>",
            LeaveOriginalMessageInChat = false
        };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        var outgoingPayload = new OutgoingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "Helldiver",
            Message = ">>Retreat now!"
        };
        var packet = IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, outgoingPayload);

        await engine.HandlePacketAsync(packet);

        // Verify NO InjectChatMessage packet is sent when option is disabled
        Assert.DoesNotContain(mockIpc.SentPackets, p => p.Type == IpcPacketType.InjectChatMessage);

        // Verify ExecuteChatBroadcast was still sent
        var broadcastPacket = mockIpc.SentPackets.FirstOrDefault(p => p.Type == IpcPacketType.ExecuteChatBroadcast);
        Assert.NotNull(broadcastPacket);
    }

    [Fact]
    public async Task OutgoingMessage_WhenPaused_ShouldNotTranslateOrBroadcast()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider();
        var config = new BabelConfig { OutgoingTranslationEnabled = true };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);
        engine.TogglePause(); // Pauses

        var outgoingPayload = new OutgoingChatMessagePayload
        {
            PlayerName = "Helldiver",
            Message = ">>Need help"
        };
        var packet = IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, outgoingPayload);

        await engine.HandlePacketAsync(packet);

        Assert.Empty(mockProvider.ReceivedRequests);
        Assert.DoesNotContain(mockIpc.SentPackets, p => p.Type == IpcPacketType.ExecuteChatBroadcast);
    }

    [Fact]
    public async Task TogglePause_ShouldNotifySubscribersAndSendIpcPacket()
    {
        var mockIpc = new MockIpcServer();
        var config = new BabelConfig();
        using var engine = new TranslationEngine(mockIpc, config, new MockTranslationProvider());

        bool? stateReceived = null;
        engine.StateChanged += isPaused => stateReceived = isPaused;

        Assert.False(engine.IsPaused);

        engine.TogglePause();
        Assert.True(engine.IsPaused);
        Assert.True(stateReceived);

        var packet = mockIpc.SentPackets.LastOrDefault(p => p.Type == IpcPacketType.StateUpdate);
        Assert.NotNull(packet);
        var payload = packet.DeserializePayload<StateUpdatePayload>();
        Assert.NotNull(payload);
        Assert.True(payload.IsPaused);

        engine.TogglePause();
        Assert.False(engine.IsPaused);
        Assert.False(stateReceived);
    }

    [Fact]
    public async Task ProviderFailure_ShouldFireTranslationFailedEvent()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Failed("API Rate limit reached (429)", 20)
        };
        var config = new BabelConfig { IncomingTranslationEnabled = true };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        string? failedErrorMessage = null;
        engine.TranslationFailed += err => failedErrorMessage = err;

        var incomingPayload = new IncomingChatMessagePayload
        {
            PlayerName = "Boris",
            Message = "Привет"
        };
        var packet = IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingPayload);

        await engine.HandlePacketAsync(packet);

        Assert.NotNull(failedErrorMessage);
        Assert.Contains("429", failedErrorMessage);
        Assert.DoesNotContain(mockIpc.SentPackets, p => p.Type == IpcPacketType.InjectChatMessage);
    }

    [Theory]
    [InlineData(">>hello", "", "English", "English", "hello")]
    [InlineData(">>hello", "Russian", "English", "Russian", "hello")]
    [InlineData("russian>>hello", "Spanish", "English", "russian", "hello")]
    [InlineData("es>> hola mundo ", "", "English", "es", "hola mundo")]
    [InlineData(">>", "Russian", "English", "Russian", "")]
    [InlineData("", "", "English", "English", "")]
    public void ParseOutgoing_ShouldParseCorrectly(
        string input,
        string lastLang,
        string defaultLang,
        string expectedTargetLang,
        string expectedMessage)
    {
        var (targetLang, msg) = TranslationEngine.ParseOutgoing(input, lastLang, defaultLang);
        Assert.Equal(expectedTargetLang, targetLang);
        Assert.Equal(expectedMessage, msg);
    }

    [Fact]
    public async Task IncomingMessage_MatchingRecentBroadcast_SuppressesSelfTranslation()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider();
        var config = new BabelConfig { IncomingTranslationEnabled = true };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        engine.RegisterRecentBroadcast("Custom Broadcast Message");

        var incomingPayload = new IncomingChatMessagePayload
        {
            PlayerIndex = 3,
            PlayerName = "Someone",
            Message = "Custom Broadcast Message"
        };
        var packet = IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingPayload);

        await engine.HandlePacketAsync(packet);

        Assert.Empty(mockProvider.ReceivedRequests);
        Assert.DoesNotContain(mockIpc.SentPackets, p => p.Type == IpcPacketType.InjectChatMessage);
    }

    [Fact]
    public async Task IncomingMessage_Player1MatchingQuickChatMacro_SuppressesSelfTranslation()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider();
        var config = new BabelConfig { IncomingTranslationEnabled = true };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        var incomingPayload = new IncomingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "LocalPlayer",
            Message = "Affirmative / Roger that!"
        };
        var packet = IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingPayload);

        await engine.HandlePacketAsync(packet);

        Assert.Empty(mockProvider.ReceivedRequests);
        Assert.DoesNotContain(mockIpc.SentPackets, p => p.Type == IpcPacketType.InjectChatMessage);
    }

    [Fact]
    public async Task IncomingMessage_Player2SendingMacroText_TranslatesNormally()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider();
        var config = new BabelConfig { IncomingTranslationEnabled = true };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        var incomingPayload = new IncomingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "RemoteTeammate",
            Message = "Affirmative / Roger that!"
        };
        var packet = IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingPayload);

        await engine.HandlePacketAsync(packet);

        Assert.Single(mockProvider.ReceivedRequests);
        Assert.Contains(mockIpc.SentPackets, p => p.Type == IpcPacketType.InjectChatMessage);
    }

    [Fact]
    public async Task OutgoingMessage_RegistersBroadcastAndSuppressesSubsequentEcho()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok("Olá equipe!", "Portuguese (PT-BR)", 80)
        };
        var config = new BabelConfig
        {
            OutgoingTranslationEnabled = true,
            IncomingTranslationEnabled = true
        };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        // 1. Send outgoing message
        var outgoingPayload = new OutgoingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "LocalPlayer",
            Message = ">> Hello team!"
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, outgoingPayload));

        // Outgoing broadcast was dispatched
        Assert.Contains(mockIpc.SentPackets, p => p.Type == IpcPacketType.ExecuteChatBroadcast);
        mockProvider.ReceivedRequests.Clear();
        mockIpc.SentPackets.Clear();

        // 2. Game echoes back the broadcast via ChatMessageIncoming
        var echoPayload = new IncomingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "LocalPlayer",
            Message = "Olá equipe!"
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, echoPayload));

        // Suppressed! No translation request or injection
        Assert.Empty(mockProvider.ReceivedRequests);
        Assert.Empty(mockIpc.SentPackets);
    }

    [Fact]
    public async Task IncomingMessage_WhenFromLocalSenderAndOptionEnabled_ShouldSuppressTranslation()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider();
        var config = new BabelConfig
        {
            IncomingTranslationEnabled = true,
            DontTranslateStandardOutgoing = true
        };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        var incomingPayload = new IncomingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "LocalPlayer",
            Message = "Need ammo at extraction",
            IsLocal = true
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingPayload));

        // Suppressed! No translation request or injection
        Assert.Empty(mockProvider.ReceivedRequests);
        Assert.Empty(mockIpc.SentPackets);
    }

    [Fact]
    public async Task IncomingMessage_WhenFromLocalSenderAndOptionDisabled_ShouldTranslateAndInject()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok("Preciso de munição na extração", "English", 60)
        };
        var config = new BabelConfig
        {
            IncomingTranslationEnabled = true,
            DontTranslateStandardOutgoing = false,
            DontTranslateIncomingInTargetLanguage = false
        };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        var incomingPayload = new IncomingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "LocalPlayer",
            Message = "Need ammo at extraction",
            IsLocal = true
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingPayload));

        // Translated and injected because option is disabled
        Assert.Single(mockProvider.ReceivedRequests);
        Assert.Contains(mockIpc.SentPackets, p => p.Type == IpcPacketType.InjectChatMessage);
    }

    [Fact]
    public async Task IncomingMessage_WhenFromTeammate_ShouldTranslateNormallyRegardlessOfOption()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok("Vamos!", "Spanish", 60)
        };
        var config = new BabelConfig
        {
            IncomingTranslationEnabled = true,
            DontTranslateStandardOutgoing = true // Enabled, but message is from teammate
        };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        var incomingPayload = new IncomingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "TeammateCarlos",
            Message = "¡Vamos!",
            IsLocal = false
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingPayload));

        Assert.Single(mockProvider.ReceivedRequests);
        Assert.Contains(mockIpc.SentPackets, p => p.Type == IpcPacketType.InjectChatMessage);
    }

    [Fact]
    public async Task OutgoingStandardMessage_RegistersRecentBroadcast_AndSuppressesEcho()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider();
        var config = new BabelConfig
        {
            OutgoingTranslationEnabled = true,
            IncomingTranslationEnabled = true,
            DontTranslateStandardOutgoing = true
        };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        ChatMessage? recordedMsg = null;
        TranslationResult? recordedResult = null;
        engine.MessageTranslated += (msg, res) =>
        {
            recordedMsg = msg;
            recordedResult = res;
        };

        // 1. Send standard outgoing message (no >>)
        var outgoingPayload = new OutgoingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "LocalPlayer",
            Message = "Bora extrair pessoal"
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, outgoingPayload));

        // MessageTranslated should record the standard outgoing message
        Assert.NotNull(recordedMsg);
        Assert.Equal("LocalPlayer", recordedMsg!.PlayerName);
        Assert.Equal("Bora extrair pessoal", recordedMsg.MessageText);
        Assert.Equal("-", recordedMsg.ShortText);
        Assert.True(recordedMsg.IsOutgoing);
        Assert.NotNull(recordedResult);
        Assert.True(recordedResult!.Success);
        Assert.Equal("-", recordedResult.TranslatedText);
        Assert.Equal("-", recordedResult.DetectedSourceLanguage);
        Assert.True(recordedResult.LatencyMs < 0);

        // No outgoing broadcast packet created for standard message (vanilla game handled dispatch)
        Assert.DoesNotContain(mockIpc.SentPackets, p => p.Type == IpcPacketType.ExecuteChatBroadcast);

        // 2. Incoming echo arrives from game
        var echoPayload = new IncomingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "LocalPlayer",
            Message = "Bora extrair pessoal",
            IsLocal = false // Even if IsLocal was false, recent outbound cache catches it
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, echoPayload));

        // Suppressed! No translation request or injection
        Assert.Empty(mockProvider.ReceivedRequests);
        Assert.Empty(mockIpc.SentPackets);
    }

    [Fact]
    public async Task OutgoingStandardMessage_WhenOutgoingTranslationDisabled_StillRecordsInLog()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider();
        var config = new BabelConfig
        {
            OutgoingTranslationEnabled = false,
            OutgoingPrefix = ">>"
        };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        ChatMessage? recordedMsg = null;
        TranslationResult? recordedRes = null;
        engine.MessageTranslated += (msg, res) =>
        {
            recordedMsg = msg;
            recordedRes = res;
        };

        // 1. Standard outgoing message without prefix should still be recorded
        var standardPayload = new OutgoingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "Helldiver2",
            Message = "Defending beacon"
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, standardPayload));

        Assert.NotNull(recordedMsg);
        Assert.Equal("Helldiver2", recordedMsg!.PlayerName);
        Assert.Equal("Defending beacon", recordedMsg.MessageText);
        Assert.True(recordedMsg.IsOutgoing);
        Assert.NotNull(recordedRes);
        Assert.Equal("-", recordedRes!.TranslatedText);
        Assert.Equal("-", recordedRes.DetectedSourceLanguage);
        Assert.True(recordedRes.LatencyMs < 0);
        Assert.Empty(mockProvider.ReceivedRequests);

        // Reset recorded
        recordedMsg = null;
        recordedRes = null;

        // 2. Prefixed translation request with OutgoingTranslationEnabled = false should be ignored
        var prefixedPayload = new OutgoingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "Helldiver2",
            Message = ">>Defending beacon"
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, prefixedPayload));

        Assert.Null(recordedMsg);
        Assert.Null(recordedRes);
        Assert.Empty(mockProvider.ReceivedRequests);
        Assert.Empty(mockIpc.SentPackets);
    }

    [Fact]
    public async Task IncomingMessage_WhenTranslationFails_FiresTranslationFailedEvent()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Failed("API quota exceeded", 150)
        };
        var config = new BabelConfig
        {
            IncomingTranslationEnabled = true
        };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        string? failedError = null;
        engine.TranslationFailed += error => failedError = error;

        var incomingPayload = new IncomingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "Teammate",
            Message = "Incoming bugs!",
            IsLocal = false
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingPayload));

        Assert.NotNull(failedError);
        Assert.Equal("API quota exceeded", failedError);
    }

    [Fact]
    public async Task IncomingMessage_WhenAlreadyInTargetLanguageAndOptionEnabled_SuppressesInGameInjectionButLogsMessage()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok("Hello teammates!", "English", 70)
        };
        var config = new BabelConfig
        {
            IncomingTranslationEnabled = true,
            TargetLanguage = "English",
            DontTranslateIncomingInTargetLanguage = true
        };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        ChatMessage? translatedChatMessage = null;
        TranslationResult? translatedResult = null;
        engine.MessageTranslated += (msg, res) =>
        {
            translatedChatMessage = msg;
            translatedResult = res;
        };

        var incomingPayload = new IncomingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "Teammate",
            Message = "Hello teammates!"
        };

        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingPayload));

        // 1. Provider was called and LastIncomingLanguage was NOT polluted by TargetLanguage
        Assert.Single(mockProvider.ReceivedRequests);
        Assert.Equal(string.Empty, engine.LastIncomingLanguage);

        // 2. In-game injection was suppressed
        Assert.DoesNotContain(mockIpc.SentPackets, p => p.Type == IpcPacketType.InjectChatMessage);

        // 3. Desktop log / table event was still fired
        Assert.NotNull(translatedChatMessage);
        Assert.Equal("Hello teammates!", translatedChatMessage.MessageText);
        Assert.NotNull(translatedResult);
        Assert.True(translatedResult.Success);
    }

    [Fact]
    public async Task IncomingMessage_WhenAlreadyInTargetLanguageAndOptionDisabled_TranslatesAndInjects()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok("Hello teammates!", "English", 70)
        };
        var config = new BabelConfig
        {
            IncomingTranslationEnabled = true,
            TargetLanguage = "English",
            DontTranslateIncomingInTargetLanguage = false
        };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        var incomingPayload = new IncomingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "Teammate",
            Message = "Hello teammates!"
        };

        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingPayload));

        // In-game injection packet was sent
        Assert.Contains(mockIpc.SentPackets, p => p.Type == IpcPacketType.InjectChatMessage);
    }

    [Fact]
    public async Task IncomingMessage_WhenDifferentLanguageAndOptionEnabled_TranslatesAndInjectsNormally()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok("(Russian): Hello team", "Russian", 90)
        };
        var config = new BabelConfig
        {
            IncomingTranslationEnabled = true,
            TargetLanguage = "English",
            DontTranslateIncomingInTargetLanguage = true
        };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        var incomingPayload = new IncomingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "Teammate",
            Message = "Привет команда"
        };

        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingPayload));

        // In-game injection packet was sent because Russian != English
        Assert.Contains(mockIpc.SentPackets, p => p.Type == IpcPacketType.InjectChatMessage);
        Assert.Equal("Russian", engine.LastIncomingLanguage);
    }

    [Fact]
    public async Task IncomingMessage_Failure_FiresTranslationRequestFailedWithAccurateMetadata()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Failed("Network timeout", 500)
        };
        var config = new BabelConfig { IncomingTranslationEnabled = true, TargetLanguage = "English" };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        TranslationRequest? failedReq = null;
        string? failedError = null;
        engine.TranslationRequestFailed += (req, err) =>
        {
            failedReq = req;
            failedError = err;
        };

        var incomingPayload = new IncomingChatMessagePayload
        {
            PlayerIndex = 3,
            PlayerName = "Boris",
            R = 180,
            G = 80,
            B = 255,
            Message = "Need help!"
        };

        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingPayload));

        Assert.NotNull(failedReq);
        Assert.Equal(3, failedReq.PlayerIndex);
        Assert.Equal("Boris", failedReq.PlayerName);
        Assert.Equal("Need help!", failedReq.Text);
        Assert.Equal(180, failedReq.PlayerColor.R);
        Assert.Equal(80, failedReq.PlayerColor.G);
        Assert.Equal(255, failedReq.PlayerColor.B);
        Assert.False(failedReq.IsOutgoing);
        Assert.Equal("Network timeout", failedError);
    }

    [Fact]
    public async Task OutgoingMessage_Failure_FiresTranslationRequestFailedWithAccurateMetadata()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Failed("API Quota Exceeded (429)", 20)
        };
        var config = new BabelConfig { OutgoingTranslationEnabled = true, OutgoingPrefix = ">>" };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider)
        {
            LastIncomingLanguage = "Russian"
        };

        TranslationRequest? failedReq = null;
        string? failedError = null;
        engine.TranslationRequestFailed += (req, err) =>
        {
            failedReq = req;
            failedError = err;
        };

        var outgoingPayload = new OutgoingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "Diego",
            Message = ">>Retreat to extraction!"
        };

        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, outgoingPayload));

        Assert.NotNull(failedReq);
        Assert.Equal(2, failedReq.PlayerIndex);
        Assert.Equal("Diego", failedReq.PlayerName);
        Assert.Equal("Retreat to extraction!", failedReq.Text);
        Assert.True(failedReq.IsOutgoing);
        Assert.Equal("API Quota Exceeded (429)", failedError);
    }

    [Fact]
    public async Task LocalPlayerTracking_UpdatesFromIncomingAndOutgoingPackets()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider();
        var config = new BabelConfig { IncomingTranslationEnabled = true, OutgoingTranslationEnabled = true };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        Assert.Equal(1, engine.LocalPlayerIndex);
        Assert.Equal(string.Empty, engine.LocalPlayerName);

        // 1. Incoming local chat from Player 3
        var incomingLocal = new IncomingChatMessagePayload
        {
            PlayerIndex = 3,
            PlayerName = "PlayerThree",
            IsLocal = true,
            Message = "Hello from local slot 3"
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingLocal));

        Assert.Equal(3, engine.LocalPlayerIndex);
        Assert.Equal("PlayerThree", engine.LocalPlayerName);

        // 2. Outgoing chat from Player 4
        var outgoingChat = new OutgoingChatMessagePayload
        {
            PlayerIndex = 4,
            PlayerName = "PlayerFour",
            Message = "Standard chat without prefix"
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, outgoingChat));

        Assert.Equal(4, engine.LocalPlayerIndex);
        Assert.Equal("PlayerFour", engine.LocalPlayerName);
    }

    [Fact]
    public async Task QuickChatMacro_Suppression_RespectsDynamicLocalPlayerIndex()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok("Translated", "English", 50)
        };
        var config = new BabelConfig
        {
            IncomingTranslationEnabled = true,
            DontTranslateStandardOutgoing = true,
            QuickChatMacros = new List<QuickChatMacro>
            {
                new() { SlotId = 1, MessageText = "Affirmative!", IsEnabled = true }
            }
        };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider)
        {
            LocalPlayerIndex = 2
        };

        // Incoming message matching quick chat from P2 (which is LocalPlayerIndex): should be suppressed!
        var incomingFromP2 = new IncomingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "LocalGuest",
            Message = "Affirmative!"
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingFromP2));
        Assert.Empty(mockProvider.ReceivedRequests);

        // Incoming message from P1 (host teammate): should NOT be suppressed as local quick chat!
        var incomingFromP1 = new IncomingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "HostPlayer",
            Message = "Affirmative!"
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incomingFromP1));
        Assert.Single(mockProvider.ReceivedRequests);
    }

    [Fact]
    public async Task IncomingMessage_FastPathTerm_ResolvesAtZeroMs_AndSuppressesInjection()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider();
        var config = new BabelConfig
        {
            TargetLanguage = "English",
            IncomingTranslationEnabled = true,
            DontTranslateIncomingInTargetLanguage = true
        };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        ChatMessage? receivedChat = null;
        TranslationResult? receivedResult = null;
        engine.MessageTranslated += (chat, res) =>
        {
            receivedChat = chat;
            receivedResult = res;
        };

        var incoming = new IncomingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "SiX",
            Message = "GG!"
        };

        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incoming));

        // Fast-path should resolve without calling the provider!
        Assert.Empty(mockProvider.ReceivedRequests);

        // Suppressed from in-game chat injection!
        Assert.DoesNotContain(mockIpc.SentPackets, p => p.Type == IpcPacketType.InjectChatMessage);

        // Event fired with 0ms latency and language-neutral detected
        Assert.NotNull(receivedChat);
        Assert.NotNull(receivedResult);
        Assert.Equal("-", receivedResult.DetectedSourceLanguage);
        Assert.Equal(0, receivedResult.LatencyMs);
        Assert.Equal("GG!", receivedResult.TranslatedText);
    }

    [Fact]
    public async Task IncomingMessage_IdenticalTranslation_NormalizesLanguage_AndSuppressesInjection()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok("(Russian): watch top left", "Russian", 850)
        };
        var config = new BabelConfig
        {
            TargetLanguage = "English",
            IncomingTranslationEnabled = true,
            DontTranslateIncomingInTargetLanguage = true
        };
        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        ChatMessage? receivedChat = null;
        TranslationResult? receivedResult = null;
        engine.MessageTranslated += (chat, res) =>
        {
            receivedChat = chat;
            receivedResult = res;
        };

        var incoming = new IncomingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "SiX",
            Message = "watch top left"
        };

        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, incoming));

        // Provider was called
        Assert.Single(mockProvider.ReceivedRequests);

        // Suppressed from in-game chat injection because normalized to English!
        Assert.DoesNotContain(mockIpc.SentPackets, p => p.Type == IpcPacketType.InjectChatMessage);

        // Result normalized; LastIncomingLanguage must NOT be polluted by TargetLanguage
        Assert.NotNull(receivedChat);
        Assert.NotNull(receivedResult);
        Assert.Equal("English", receivedResult.DetectedSourceLanguage);
        Assert.Equal("watch top left", receivedResult.TranslatedText);
        Assert.Equal(string.Empty, engine.LastIncomingLanguage);
    }

    [Fact]
    public async Task IncomingMessage_AcronymOrEmoji_PreservesLastIncomingLanguageAndEnablesCorrectAutoReply()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) =>
            {
                if (req.IsOutgoing)
                {
                    return TranslationResult.Ok("let's go", req.TargetLanguage, 50);
                }
                return TranslationResult.Ok("cuidado no canto superior esquerdo", "English", 80);
            }
        };

        var config = new BabelConfig
        {
            IncomingTranslationEnabled = true,
            OutgoingTranslationEnabled = true,
            TargetLanguage = "Portuguese (PT-BR)"
        };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        // 1. Teammate sends English message
        var msg1 = new IncomingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "Boris",
            Message = "watch top left"
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, msg1));

        Assert.Equal("English", engine.LastIncomingLanguage);

        // 2. Teammate sends acronyms, emoticons, and emojis
        string[] neutralMessages = new[] { "XD", "gg", "lol", ":)", "👍" };
        foreach (var neutral in neutralMessages)
        {
            var msgNeutral = new IncomingChatMessagePayload
            {
                PlayerIndex = 2,
                PlayerName = "Boris",
                Message = neutral
            };
            await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, msgNeutral));

            // CRITICAL: LastIncomingLanguage must remain English, NOT overwritten by Portuguese (PT-BR)
            Assert.Equal("English", engine.LastIncomingLanguage);
        }

        // 3. User auto-replies with >> operator
        var outgoingPayload = new OutgoingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "LocalPlayer",
            Message = ">>vamos nessa"
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, outgoingPayload));

        // The outgoing request should target English (the preserved last language), NOT Portuguese
        var outgoingReq = mockProvider.ReceivedRequests.LastOrDefault(r => r.IsOutgoing);
        Assert.NotNull(outgoingReq);
        Assert.Equal("English", outgoingReq.TargetLanguage);
        Assert.Equal("vamos nessa", outgoingReq.Text);

        // Verify broadcast packet was sent with translated English text
        var broadcast = mockIpc.SentPackets.LastOrDefault(p => p.Type == IpcPacketType.ExecuteChatBroadcast);
        Assert.NotNull(broadcast);
        var broadcastPayload = broadcast.DeserializePayload<ExecuteBroadcastPayload>();
        Assert.Equal("let's go", broadcastPayload?.Message);
    }

    [Fact]
    public async Task IncomingMessage_InitialMessageIsAcronymOrEmoji_DoesNotSetTargetLanguage()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider();
        var config = new BabelConfig
        {
            IncomingTranslationEnabled = true,
            TargetLanguage = "Portuguese (PT-BR)"
        };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        var msg = new IncomingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "Boris",
            Message = "gg"
        };
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, msg));

        // Initial neutral message should leave LastIncomingLanguage empty, not Portuguese
        Assert.Equal(string.Empty, engine.LastIncomingLanguage);
    }

    [Fact]
    public async Task IncomingMessage_WatermarkedDoNotTranslate_BypassesAIAndSuppressesInGameInjection()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider();
        var config = new BabelConfig
        {
            IncomingTranslationEnabled = true,
            TargetLanguage = "Portuguese (PT-BR)",
            DontTranslateIncomingInTargetLanguage = false // Even if user wanted all messages injected
        };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        ChatMessage? receivedChat = null;
        TranslationResult? receivedResult = null;
        engine.MessageTranslated += (chat, res) =>
        {
            receivedChat = chat;
            receivedResult = res;
        };

        var watermarkedMsg = Utilities.IncomingTranslationHeuristics.DoNotTranslateWatermark + @"¯\_(ツ)_/¯";
        var payload = new IncomingChatMessagePayload
        {
            PlayerIndex = 3,
            PlayerName = "Helldiver",
            Message = watermarkedMsg
        };

        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, payload));

        // 1. Provider must NOT be called
        Assert.Empty(mockProvider.ReceivedRequests);

        // 2. In-game chat injection must be suppressed
        Assert.DoesNotContain(mockIpc.SentPackets, p => p.Type == IpcPacketType.InjectChatMessage);

        // 3. UI log must receive clean stripped text
        Assert.NotNull(receivedChat);
        Assert.Equal(@"¯\_(ツ)_/¯", receivedChat.MessageText);
        Assert.NotNull(receivedResult);
        Assert.Equal("-", receivedResult.DetectedSourceLanguage);
    }

    [Fact]
    public async Task IncomingMessage_NormalizedToTargetLanguage_PreservesPreviousForeignLastIncomingLanguage()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) =>
            {
                if (req.IsOutgoing)
                {
                    return TranslationResult.Ok("my translator messed up", req.TargetLanguage, 60);
                }
                if (req.Text == "favela?")
                {
                    // Identical translation normalized to user's TargetLanguage (Portuguese)
                    return TranslationResult.Ok("(Portuguese (PT-BR)): favela?", "Portuguese (PT-BR)", 80);
                }
                return TranslationResult.Ok("(English): vamos nessa", "English", 80);
            }
        };

        var config = new BabelConfig
        {
            IncomingTranslationEnabled = true,
            OutgoingTranslationEnabled = true,
            TargetLanguage = "Portuguese (PT-BR)",
            DefaultOutgoingLanguage = "English"
        };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        // 1. English teammate speaks English -> LastIncomingLanguage becomes English
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, new IncomingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "scn049",
            Message = "let's go"
        }));
        Assert.Equal("English", engine.LastIncomingLanguage);

        // 2. Same teammate types "favela?" -> detected/normalized as Portuguese (user's TargetLanguage)
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageIncoming, new IncomingChatMessagePayload
        {
            PlayerIndex = 2,
            PlayerName = "scn049",
            Message = "favela?"
        }));

        // LastIncomingLanguage must remain English, NOT overwritten by Portuguese (PT-BR)
        Assert.Equal("English", engine.LastIncomingLanguage);

        // 3. User replies with >> -> must target English
        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, new OutgoingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "difinim",
            Message = ">>mas a culpa foi do meu tradutor"
        }));

        var outgoingReq = mockProvider.ReceivedRequests.Last(r => r.IsOutgoing);
        Assert.Equal("English", outgoingReq.TargetLanguage);
    }

    [Fact]
    public async Task OutgoingMessage_ChineseMissingCjk_RetriesWithStrictPromptAndBroadcastsRecoveredTranslation()
    {
        var mockIpc = new MockIpcServer();
        int attempt = 0;
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) =>
            {
                attempt++;
                if (attempt == 1)
                {
                    // First attempt fails by rephrasing in Portuguese
                    return TranslationResult.Ok("hellbox tá bombando dms mano", "", 800);
                }
                // Strict retry succeeds with actual Chinese
                return TranslationResult.Ok("hellbox现在超火的", "", 650);
            }
        };

        var config = new BabelConfig
        {
            OutgoingTranslationEnabled = true,
            TargetLanguage = "Portuguese (PT-BR)"
        };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, new OutgoingChatMessagePayload
        {
            PlayerIndex = 3,
            PlayerName = "difinim",
            Message = "chinese>>o hellbox está fazendo o maior sucesso ein"
        }));

        Assert.Equal(2, mockProvider.ReceivedRequests.Count);
        Assert.False(mockProvider.ReceivedRequests[0].StrictRetry);
        Assert.True(mockProvider.ReceivedRequests[1].StrictRetry);

        var broadcast = mockIpc.SentPackets.Single(p => p.Type == IpcPacketType.ExecuteChatBroadcast);
        var payload = broadcast.DeserializePayload<ExecuteBroadcastPayload>();
        Assert.Equal("hellbox现在超火的", payload?.Message);
    }

    [Fact]
    public async Task OutgoingMessage_ChineseStillMissingCjkAfterRetry_AbortsBroadcastAndFiresTranslationFailed()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok("o problema não foram as minas", "", 700)
        };

        var config = new BabelConfig
        {
            OutgoingTranslationEnabled = true,
            TargetLanguage = "Portuguese (PT-BR)"
        };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        string? failedMessage = null;
        engine.TranslationFailed += err => failedMessage = err;

        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, new OutgoingChatMessagePayload
        {
            PlayerIndex = 3,
            PlayerName = "difinim",
            Message = "chinese>>o problema não foram as minas"
        }));

        Assert.Equal(2, mockProvider.ReceivedRequests.Count);
        Assert.True(mockProvider.ReceivedRequests[1].StrictRetry);
        Assert.DoesNotContain(mockIpc.SentPackets, p => p.Type == IpcPacketType.ExecuteChatBroadcast);
        Assert.NotNull(failedMessage);
        Assert.Contains("MissingExpectedScript:Cjk", failedMessage);
    }

    [Fact]
    public async Task OutgoingMessage_SoftVerbatimEchoAlreadyInTargetLanguage_RetriesOnceThenBroadcasts()
    {
        var mockIpc = new MockIpcServer();
        var mockProvider = new MockTranslationProvider
        {
            TranslateFunc = (req, cfg) => TranslationResult.Ok("hard spawn tho", "", 500)
        };

        var config = new BabelConfig
        {
            OutgoingTranslationEnabled = true,
            TargetLanguage = "Portuguese (PT-BR)",
            DefaultOutgoingLanguage = "English"
        };

        using var engine = new TranslationEngine(mockIpc, config, mockProvider);

        await engine.HandlePacketAsync(IpcPacket.Create(IpcPacketType.ChatMessageOutgoing, new OutgoingChatMessagePayload
        {
            PlayerIndex = 1,
            PlayerName = "difinim",
            Message = ">>hard spawn tho"
        }));

        Assert.Equal(2, mockProvider.ReceivedRequests.Count);
        Assert.True(mockProvider.ReceivedRequests[1].StrictRetry);

        // Soft failure after retry is accepted and broadcast
        var broadcast = mockIpc.SentPackets.Single(p => p.Type == IpcPacketType.ExecuteChatBroadcast);
        var payload = broadcast.DeserializePayload<ExecuteBroadcastPayload>();
        Assert.Equal("hard spawn tho", payload?.Message);
    }
}
