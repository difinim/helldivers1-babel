using Babel.Core.Interfaces;
using Babel.Core.Ipc;
using Babel.Core.Models;

namespace Babel.Core.Services;

public class MacroService : IMacroService
{
    private readonly IIpcServer _ipcServer;
    private readonly BabelConfig _config;
    private readonly IOutgoingMessageQueue? _messageQueue;
    private readonly Func<bool>? _isPausedFunc;
    private readonly ITranslationEngine? _translationEngine;
    private readonly Action<string>? _onBroadcastSent;
    private readonly Func<int>? _getPlayerIndexFunc;
    private readonly Dictionary<int, QuickChatMacro> _macros = new();
    private readonly object _lock = new();

    public event Action<int, string>? MacroExecuted;
    public event Action<bool>? StateChanged;
    private bool _isExplicitlyPaused;

    public bool IsPaused
    {
        get
        {
            if (_isExplicitlyPaused) return true;
            if (_isPausedFunc != null && _isPausedFunc()) return true;
            return false;
        }
    }

    public void SetPaused(bool paused)
    {
        if (_isExplicitlyPaused != paused)
        {
            _isExplicitlyPaused = paused;
            StateChanged?.Invoke(IsPaused);
        }
    }

    public void TogglePause()
    {
        SetPaused(!_isExplicitlyPaused);
    }

    public MacroService(
        IIpcServer ipcServer,
        BabelConfig config,
        Func<bool>? isPausedFunc = null,
        Action<string>? onBroadcastSent = null,
        Func<int>? getPlayerIndexFunc = null,
        IOutgoingMessageQueue? messageQueue = null)
    {
        _ipcServer = ipcServer ?? throw new ArgumentNullException(nameof(ipcServer));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _isPausedFunc = isPausedFunc;
        _onBroadcastSent = onBroadcastSent;
        _getPlayerIndexFunc = getPlayerIndexFunc;
        _messageQueue = messageQueue;

        UpdateMacros(_config.QuickChatMacros ?? BabelConfig.CreateDefaultMacros());
    }

    public MacroService(IIpcServer ipcServer, BabelConfig config, ITranslationEngine translationEngine, IOutgoingMessageQueue? messageQueue = null)
        : this(ipcServer, config, null, msg => translationEngine?.RegisterRecentBroadcast(msg), () => translationEngine?.LocalPlayerIndex ?? 1, messageQueue)
    {
        _translationEngine = translationEngine;
    }

    public void UpdateMacros(IEnumerable<QuickChatMacro> macros)
    {
        ArgumentNullException.ThrowIfNull(macros);

        lock (_lock)
        {
            _macros.Clear();
            var list = new List<QuickChatMacro>();
            foreach (var m in macros)
            {
                _macros[m.SlotId] = m;
                list.Add(m);
            }
            _config.QuickChatMacros = list;
        }
    }

    public QuickChatMacro? GetMacro(int slotId)
    {
        lock (_lock)
        {
            return _macros.TryGetValue(slotId, out var macro) ? macro : null;
        }
    }

    public IReadOnlyList<QuickChatMacro> GetAllMacros()
    {
        lock (_lock)
        {
            return _macros.Values.OrderBy(m => m.SlotId).ToList();
        }
    }

    public async Task ExecuteMacroAsync(int slotId)
    {
        if (IsPaused)
        {
            BabelLog.Info("MacroService", $"ExecuteMacroAsync(Slot {slotId}) ignored because Quick Chat or system is paused.");
            return;
        }

        QuickChatMacro? macro;
        lock (_lock)
        {
            _macros.TryGetValue(slotId, out macro);
        }

        if (macro == null)
        {
            BabelLog.Warn("MacroService", $"ExecuteMacroAsync: No macro defined for Slot {slotId}.");
            return;
        }

        if (!macro.IsEnabled)
        {
            BabelLog.Info("MacroService", $"ExecuteMacroAsync: Slot {slotId} ('{macro.MessageText}') is disabled.");
            return;
        }

        if (string.IsNullOrWhiteSpace(macro.MessageText))
        {
            BabelLog.Warn("MacroService", $"ExecuteMacroAsync: Slot {slotId} message text is empty.");
            return;
        }

        BabelLog.Info("MacroService", $"Executing Macro Slot {slotId} [{macro.Keybinding}]: \"{macro.MessageText}\" (PipeConnected={_ipcServer.IsClientConnected})");

        int playerIndex = _getPlayerIndexFunc?.Invoke() ?? _translationEngine?.LocalPlayerIndex ?? 1;

        var broadcastPayload = new ExecuteBroadcastPayload
        {
            PlayerIndex = playerIndex,
            Message = macro.MessageText
        };

        if (_messageQueue != null)
        {
            bool queued = _messageQueue.Enqueue(
                broadcastPayload,
                playSound: _config.SoundAlertEnabled,
                onSent: () =>
                {
                    if (_translationEngine != null)
                    {
                        _translationEngine.RegisterRecentBroadcast(macro.MessageText);
                    }
                    else
                    {
                        _onBroadcastSent?.Invoke(macro.MessageText);
                    }
                });

            if (queued)
            {
                MacroExecuted?.Invoke(slotId, macro.MessageText);
            }
            return;
        }

        var packet = IpcPacket.Create(IpcPacketType.ExecuteChatBroadcast, broadcastPayload);
        await _ipcServer.SendPacketAsync(packet).ConfigureAwait(false);

        if (_config.SoundAlertEnabled)
        {
            var soundPacket = new IpcPacket(IpcPacketType.PlaySound, "ui_radio_chat");
            await _ipcServer.SendPacketAsync(soundPacket).ConfigureAwait(false);
        }

        if (_translationEngine != null)
        {
            _translationEngine.RegisterRecentBroadcast(macro.MessageText);
        }
        else
        {
            _onBroadcastSent?.Invoke(macro.MessageText);
        }

        MacroExecuted?.Invoke(slotId, macro.MessageText);
    }

    public async Task ExecuteChatMessageAsync(string messageText)
    {
        if (IsPaused)
        {
            BabelLog.Info("MacroService", "ExecuteChatMessageAsync ignored because Quick Chat or system is paused.");
            return;
        }

        if (string.IsNullOrWhiteSpace(messageText))
        {
            BabelLog.Warn("MacroService", "ExecuteChatMessageAsync: Message text is empty.");
            return;
        }

        BabelLog.Info("MacroService", $"Executing Chat Broadcast: \"{messageText}\" (PipeConnected={_ipcServer.IsClientConnected})");

        int playerIndex = _getPlayerIndexFunc?.Invoke() ?? _translationEngine?.LocalPlayerIndex ?? 1;

        var broadcastPayload = new ExecuteBroadcastPayload
        {
            PlayerIndex = playerIndex,
            Message = messageText
        };

        if (_messageQueue != null)
        {
            bool queued = _messageQueue.Enqueue(
                broadcastPayload,
                playSound: _config.SoundAlertEnabled,
                onSent: () =>
                {
                    if (_translationEngine != null)
                    {
                        _translationEngine.RegisterRecentBroadcast(messageText);
                    }
                    else
                    {
                        _onBroadcastSent?.Invoke(messageText);
                    }
                });

            if (queued)
            {
                MacroExecuted?.Invoke(0, messageText);
            }
            return;
        }

        var packet = IpcPacket.Create(IpcPacketType.ExecuteChatBroadcast, broadcastPayload);
        await _ipcServer.SendPacketAsync(packet).ConfigureAwait(false);

        if (_config.SoundAlertEnabled)
        {
            var soundPacket = new IpcPacket(IpcPacketType.PlaySound, "ui_radio_chat");
            await _ipcServer.SendPacketAsync(soundPacket).ConfigureAwait(false);
        }

        if (_translationEngine != null)
        {
            _translationEngine.RegisterRecentBroadcast(messageText);
        }
        else
        {
            _onBroadcastSent?.Invoke(messageText);
        }

        MacroExecuted?.Invoke(0, messageText);
    }
}
