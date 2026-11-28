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

        var lines = SplitMessageLines(macro.MessageText);
        if (lines.Count == 0)
        {
            BabelLog.Warn("MacroService", $"ExecuteMacroAsync: Slot {slotId} message text is empty.");
            return;
        }

        await SendBroadcastLinesAsync(slotId, lines, $"Executing Macro Slot {slotId} [{macro.Keybinding}]", macro.DoNotTranslate).ConfigureAwait(false);
    }

    public Task ExecuteChatMessageAsync(string messageText)
    {
        return ExecuteChatMessageAsync(messageText, false);
    }

    public async Task ExecuteChatMessageAsync(string messageText, bool doNotTranslate)
    {
        if (IsPaused)
        {
            BabelLog.Info("MacroService", "ExecuteChatMessageAsync ignored because Quick Chat or system is paused.");
            return;
        }

        var lines = SplitMessageLines(messageText);
        if (lines.Count == 0)
        {
            BabelLog.Warn("MacroService", "ExecuteChatMessageAsync: Message text is empty.");
            return;
        }

        await SendBroadcastLinesAsync(0, lines, "Executing Chat Broadcast", doNotTranslate).ConfigureAwait(false);
    }

    private static List<string> SplitMessageLines(string? messageText)
    {
        if (string.IsNullOrWhiteSpace(messageText))
        {
            return new List<string>();
        }

        return messageText
            .Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None)
            .Select(l => l.TrimEnd())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();
    }

    private async Task SendBroadcastLinesAsync(int slotId, IEnumerable<string> lines, string logPrefix, bool doNotTranslate = false)
    {
        int playerIndex = _getPlayerIndexFunc?.Invoke() ?? _translationEngine?.LocalPlayerIndex ?? 1;

        foreach (var rawLine in lines)
        {
            string line = doNotTranslate
                ? Utilities.IncomingTranslationHeuristics.DoNotTranslateWatermark + rawLine
                : rawLine;

            BabelLog.Info("MacroService", $"{logPrefix}: \"{line}\" (PipeConnected={_ipcServer.IsClientConnected}, Watermarked={doNotTranslate})");

            var broadcastPayload = new ExecuteBroadcastPayload
            {
                PlayerIndex = playerIndex,
                Message = line
            };

            if (_messageQueue != null)
            {
                string queuedLine = line;
                bool queued = _messageQueue.Enqueue(
                    broadcastPayload,
                    playSound: _config.SoundAlertEnabled,
                    onSent: () =>
                    {
                        if (_translationEngine != null)
                        {
                            _translationEngine.RegisterRecentBroadcast(queuedLine);
                        }
                        else
                        {
                            _onBroadcastSent?.Invoke(queuedLine);
                        }
                    });

                if (queued)
                {
                    MacroExecuted?.Invoke(slotId, queuedLine);
                }
            }
            else
            {
                var packet = IpcPacket.Create(IpcPacketType.ExecuteChatBroadcast, broadcastPayload);
                await _ipcServer.SendPacketAsync(packet).ConfigureAwait(false);

                if (_config.SoundAlertEnabled)
                {
                    var soundPacket = new IpcPacket(IpcPacketType.PlaySound, "ui_radio_chat");
                    await _ipcServer.SendPacketAsync(soundPacket).ConfigureAwait(false);
                }

                if (_translationEngine != null)
                {
                    _translationEngine.RegisterRecentBroadcast(line);
                }
                else
                {
                    _onBroadcastSent?.Invoke(line);
                }

                MacroExecuted?.Invoke(slotId, line);
            }
        }
    }
}
