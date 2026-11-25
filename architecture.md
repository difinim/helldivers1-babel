```mermaid
flowchart TD
    subgraph HelldiversGame ["Helldivers (2015) - helldivers.exe (x64)"]
        EngineLua["LuaJIT 2.0 State (lua_State*)"]
        Widget["TextChat Widget (rpc_text_chat / send_text)"]
        HookDLL["BabelHook.dll (MinHook / x64)"]
        
        HookDLL <-->|"Hook RVA 0x6e4ed / Lua C API"| EngineLua
        EngineLua <--> Widget
    end

    subgraph IPC ["High-Speed Local IPC"]
        Pipe["Windows Named Pipe (\\\\.\\pipe\\helldivers1_babel)"]
    end

    subgraph DesktopApp ["Helldivers 1 Babel Host (C# .NET 10 / WPF)"]
        Injector["Process Monitor & Auto-Injector"]
        PipeServer["Named Pipe Server & Message Router"]
        Engine["Translation & Quick Chat Engine"]
        Hotkey["Global Hotkey Listener (WH_KEYBOARD_LL)"]
        
        subgraph Adapters ["AI Provider Adapters"]
            Gemini["GeminiAdapter (Active)"]
            OpenAI["OpenAiAdapter (Extensible)"]
            Claude["ClaudeAdapter (Extensible)"]
            DeepSeek["DeepSeekAdapter (Extensible)"]
        end
        
        subgraph UI ["Desktop WPF GUI & Overlays"]
            TabTrans["Chat Translation History & Safe Links"]
            TabQuick["Tactical Quick Chat Tab (10 Slots)"]
            TabSet["Settings & DPAPI Key Storage"]
            ToastOverlay["On-Screen Toast Overlay (Non-Activating)"]
            Tray["System Tray Notification Icon"]
        end
    end

    HookDLL <==>|JSON Event Packets| Pipe
    Pipe <==> PipeServer
    PipeServer <--> Engine
    Engine <--> Adapters
    Engine <--> UI
    Engine -->|"Status & Error Alerts"| ToastOverlay
    Injector -->|"Injects DLL"| HookDLL
    Hotkey -->|"Pause & Quick Chat Dispatch"| Engine
```