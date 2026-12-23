# ![Helldivers 1 Babel](docs/screenshots/logo.png)

[![Latest Version](https://img.shields.io/github/v/release/difinim/helldivers1-babel?logo=github&label=release)](https://github.com/difinim/helldivers1-babel/releases/latest)
[![Build Status](https://github.com/difinim/helldivers1-babel/actions/workflows/release.yml/badge.svg)](https://github.com/difinim/helldivers1-babel/actions/workflows/release.yml)
[![Tests](https://github.com/difinim/helldivers1-babel/actions/workflows/tests.yml/badge.svg?branch=main)](https://github.com/difinim/helldivers1-babel/actions/workflows/tests.yml?query=branch%3Amain)
[![CodeQL](https://github.com/difinim/helldivers1-babel/actions/workflows/codeql.yml/badge.svg?branch=main)](https://github.com/difinim/helldivers1-babel/actions/workflows/codeql.yml?query=branch%3Amain)
[![OSV-Scanner](https://github.com/difinim/helldivers1-babel/actions/workflows/osv-scanner.yml/badge.svg?branch=main)](https://github.com/difinim/helldivers1-babel/actions/workflows/osv-scanner.yml?query=branch%3Amain)
[![Dependabot](https://img.shields.io/badge/dependabot-enabled-025E8C?logo=dependabot&logoColor=white)](https://github.com/difinim/helldivers1-babel/network/updates)

*Dive together. Speak as one.*

**Helldivers 1 Babel** is an open-source, non-invasive chat translation and tactical communication assistant for *Helldivers (2015)*, because *sweet liberty sounds better when everyone understands the plan*.

![Communication Wheel Demo](docs/screenshots/comm-wheel.gif)

## Translations

[English](README.md) | [العربية](docs/README.ar.md) | [বাংলা](docs/README.bn.md) | [简体中文](docs/README.zh.md) | [Čeština](docs/README.cs.md) | [Nederlands](docs/README.nl.md) | [Français](docs/README.fr.md) | [Deutsch](docs/README.de.md) | [Ελληνικά](docs/README.el.md) | [हिन्दी](docs/README.hi.md) | [Magyar](docs/README.hu.md) | [Bahasa Indonesia](docs/README.id.md) | [Italiano](docs/README.it.md) | [日本語](docs/README.ja.md) | [한국어](docs/README.ko.md) | [Bahasa Melayu](docs/README.ms.md) | [فارسی](docs/README.fa.md) | [Polski](docs/README.pl.md) | [Português (PT-BR)](docs/README.pt-BR.md) | [Română](docs/README.ro.md) | [Русский](docs/README.ru.md) | [Español](docs/README.es.md) | [Svenska](docs/README.sv.md) | [Tagalog (Filipino)](docs/README.tl.md) | [ไทย](docs/README.th.md) | [Türkçe](docs/README.tr.md) | [Українська](docs/README.uk.md) | [Tiếng Việt](docs/README.vi.md)

> [!IMPORTANT]
> **Compatibility Disclaimer:**
> **Helldivers 1 Babel is strictly developed for Helldivers (2015) on PC (Steam).**
> **It is compatible with mods.**
> **It is NOT compatible with Helldivers 2 (2024)**, which is completely different and uses kernel-level anti-cheat.

## Table of Contents

- [1. Overview & Key Features](#1-overview--key-features)
- [2. Setup](#2-setup)
  - [Requirements](#requirements)
  - [Setup a free AI API Key](#setup-a-free-ai-api-key)
  - [Download & Installation (Pre-Built Release)](#download--installation-pre-built-release)
- [3. Usage Guide](#3-usage-guide)
  - [Getting Started](#getting-started)
  - [In-Game Communication & Use Cases](#in-game-communication--use-cases)
- [4. Development (Building from Source)](#4-development-building-from-source)
  - [Developer Requirements](#developer-requirements)
  - [Automated Environment Setup](#automated-environment-setup)
  - [Master Build & Release Packaging](#master-build--release-packaging)
  - [Manual Step-by-Step Build](#manual-step-by-step-build)
- [5. License](#5-license)

## 1. Overview & Key Features

[![Communication Wheel in action](docs/screenshots/dialer_thumb.png)](docs/screenshots/dialer.png) [![Communication Wheel Editor](docs/screenshots/dialer-wheel-editor_thumb.png)](docs/screenshots/dialer-wheel-editor.png) [![Slice Message Editing](docs/screenshots/slice-message-editing_thumb.png)](docs/screenshots/slice-message-editing.png) [![Layer Selector](docs/screenshots/layer-selector_thumb.png)](docs/screenshots/layer-selector.png)

- **Communication Wheel (Radial Dialer & Layers):** Send tactical callouts, expressions, and custom messages in the heat of battle with an intuitive radial overlay. Control it seamlessly with a **gamepad, mouse, or keyboard**—whichever fits your playstyle. Organize unlimited messages across **hierarchical layers**, freely customize and rearrange every slice to suit your workflow, and use **multi-line message support** to broadcast expressive **kaomojis** and structured callouts directly into in-game chat.

[![Helldivers 1 Babel in action](docs/screenshots/screenshot_thumb.png)](docs/screenshots/screenshot.png) [![Chat Logs](docs/screenshots/logs_thumb.png)](docs/screenshots/logs.png)

- **Real-Time Bidirectional Chat Translation:**
  - **Incoming Messages:** Automatically detects teammates' language, translates messages into your chosen target language (supports up to 28 target languages, including Portuguese PT-BR, English, Spanish, Russian, Chinese, Japanese, French, German, and more), and renders them **locally** into the in-game chat while **faithfully preserving the original teammate's player name and color code** (P1 Gold, P2 Blue, P3 Purple, P4 Cyan).
  - **Outgoing Messages:** Type `[target_language]>>message` or simply `>>message` to auto-reply in the language of the last incoming teammate message. Translated text is broadcasted over multiplayer RPC so international teammates read it natively.
- **In-Game Text Chat Usability Improvements:** Enhances the vanilla chat input with **Up / Down arrow message history** (last 20 outgoing messages with draft preservation), **horizontal input scrolling** (`HOME` / `END` / `Left` / `Right` and Windows IME cursor tracking on long messages), and **UTF-8 multi-byte crash protection** for long non-ASCII text.
- **Persistent Chat Logs & File Export:** Full session chat history tracking with timestamps, player names, colors, detected source languages, and translation latency. Logs persist in the table across application restarts via lightweight asynchronous batch disk writes (configurable), with one-click export to a `.txt` file.
- **Searchable Chat Logs:** Fully searchable chat history that filters any columns

- **Tactical Quick Chat (10 Custom Slots):** 10 customizable pre-defined tactical message slots, each bound to user-configurable hotkeys (e.g. Numpad 0-9 or custom combinations) to instantly transmit tactical callouts into in-game multiplayer chat.

[![Quick Chat](docs/screenshots/quick-chat_thumb.png)](docs/screenshots/quick-chat.png) [![Quick Chat Overlay](docs/screenshots/overlay_thumb.png)](docs/screenshots/overlay.png)

- **Auto-Welcome Quick Chat Message:** Automatically broadcasts a customizable welcome message to in-game chat when hosting a public lobby and a guest player joins.

- **On-Screen Quick Chat Reference Overlay:** Toggle a non-activating floating reference overlay on the right side of the screen with `Numpad +` (or your recorded shortcut) to quickly inspect all active tactical callouts and shortcuts in-game. *(Requires Helldivers to run in Borderless Fullscreen or Windowed mode).*

- **Multi-Language UI Support:** Supports 28 Languages.

[![Settings - General](docs/screenshots/settings-01_thumb.png)](docs/screenshots/settings-01.png) [![Settings - Translation](docs/screenshots/settings-02_thumb.png)](docs/screenshots/settings-02.png) [![Settings - Shortcuts](docs/screenshots/settings-03_thumb.png)](docs/screenshots/settings-03.png) [![Settings - Advanced](docs/screenshots/settings-04_thumb.png)](docs/screenshots/settings-04.png)

- **Provider Adapter Architecture:** Built with a modular AI provider interface. Comes with an optimized, zero-thinking adapter for **Google Gemini** (`gemini-flash-lite-latest` / `gemini-2.0-flash-lite`), with extensible provider contracts for OpenAI, Claude, and DeepSeek (not implemented yet).
- **Translation Tone Setting:** Casual: informal gaming slang and tactical gamer lingo / Normal: natural conversational tone without gaming slang.
- **Global Pause / Resume Hotkey:** Press `Ctrl + F10` (or your configured shortcut) anytime to toggle the assistant between **Active** and **Paused**. Pausing cleanly suspends both in-game chat translation and Quick Chat message broadcasts.
- **Dedicated Feature Hotkeys:**
  - **Toggle Translation Only:** Press `Ctrl + F11` (or your recorded shortcut) to instantly pause or resume chat translation without affecting Quick Chat (with on-screen toast feedback).
  - **Toggle Quick Chat Only:** Press `Ctrl + F12` (or your recorded shortcut) to instantly pause or resume Quick Chat callouts without affecting translation (with on-screen toast feedback).

- **Secure Credential Storage (DPAPI):** Sensitive preferences like AI provider API tokens are encrypted at rest using the Windows Data Protection API (DPAPI, `CurrentUser` scope). Credentials are never stored in plaintext in configuration files and can only be decrypted on your local machine by your Windows account.
- **Zero Telemetry & Complete Privacy:** This tool does not collect, log, or send any user data or telemetry data. All translation requests communicate directly and exclusively with your configured AI provider endpoint using your personal API credentials.
- **100% Non-Invasive (Zero Game File Modification):** No game archives are unpacked or modified. Your game files remain 100% vanilla and untampered.




## 2. Setup

### Requirements
If you are running the pre-compiled standalone release (`HD1-Babel.exe`):
- **Operating System:** Windows 10 / 11 64-bit (x64).
- **Desktop Runtime:** [Microsoft .NET 10 Desktop Runtime (x64)](https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe) (direct installer).
- **Target Game:** *Helldivers* (2015) on Steam (64-bit `helldivers.exe`).

### Setup a free AI API Key
- **AI Provider Credentials:** Google Gemini API Key (obtain free personal key from [Google AI Studio](https://aistudio.google.com/) ([See this tutorial video](https://www.youtube.com/watch?v=YHFMrZD-_3g)).
- **Internet Access:** Required for translation API calls.

### Download & Installation (Pre-Built Release)

You do **not** need to install developer tools or compile from source to use Babel ([but if you want to](#4-development-building-from-source)):
1. Navigate to the **[Releases](https://github.com/difinim/helldivers1-babel/releases)** section on the right side of the GitHub project page.
2. Under the latest release, expand the **Assets** list.
3. Download the standalone distribution archive: **`Helldivers1Babel-v<version>-win-x64.zip`**.
4. Extract the zip file anywhere on your computer (e.g. `C:\GamesTools\Helldivers1Babel`).
5. Open the folder and run **`HD1-Babel.exe`**.

> [!NOTE]
> **Prerequisite:** End-users only need the free [Microsoft .NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0). No C++ compiler, SDK, or toolchain is required to run the release.

> [!NOTE]
> **Be aware**: Because InjectorService.cs uses standard Windows process injection APIs (`VirtualAllocEx` + `WriteProcessMemory` + `CreateRemoteThread`), Windows Defender or third-party Antivirus _**may**_ trigger a heuristic detection (e.g. Generic HackTool). This is normal behavior for game mod injectors and can be safely allowlisted.



## 3. Usage Guide

### Getting Started
1. Start **Helldivers 1 Babel** (`HD1-Babel.exe`).
2. On first launch, open the **Settings** tab:
   - Enter your **Google Gemini API Key** (safely stored via Windows DPAPI encryption).
   - Select your target language (e.g. `Portuguese (PT-BR)`).
   - Click **Test API Connection** to verify your key and latency.
   - Customize the **Pause / Resume** shortcut if desired (defaults to `Ctrl + F10`).
3. Configure your tactical callouts in the **Quick Chat** tab (e.g. bind Numpad 0-9 to your preferred messages).
4. Launch **Helldivers** on Steam. Babel automatically detects `helldivers.exe`.

### In-Game Communication & Use Cases

#### 1. Automatic Incoming Translation
Incoming messages from teammates are detected and translated into your target language on-the-fly, displayed in in-game chat with the original player's name and color:
- Teammate (English): `so quiet`
- In-Game Chat: `Diveheller: (English): mó silêncio`

#### 2. Auto-Reply to Last Incoming Language (`>>message`)
Prefixing your chat message with `>>` automatically translates your text into the language of the last incoming teammate message:
- Your input in chat: `>>sim, está calmo demais`
- Teammate sees: `yes, it is too quiet`
If no incoming teammate messages have arrived yet, `>>message` falls back to your configured **Default Outgoing Language** in **Settings → General** (defaults to English).

#### 3. Explicit / Arbitrary Language Selection (`target language>>message`)
Direct your message to a specific language at any time by prefixing it with the language name followed by `>>`:

| Chat Input Command | Target Language | Example Result Broadcasted to Teammates |
| :--- | :--- | :--- |
| `russian>>bom dia!` | Russian | `доброе утро!` |
| `english>>minas ao norte` | English | `mines to the north` |
| `japanese>>cuidado com os tiros!` | Japanese | `射線に注意せよ！` |
| `spanish>>preciso de munição` | Spanish | `necesito munición` |
| `german>>recuem para o ponto de extração` | German | `Rückzug zum Extraktionspunkt` |
| `french>>vamos defender aqui` | French | `défendons cette position` |

#### 4. Standard Outgoing Messages, Local Original Message & In-Game Chat QoL
When typing a standard in-game chat message without `>>` (e.g. `need ammo`, `vamos lá`), your message is transmitted directly over vanilla multiplayer chat. With the **"Don't translate standard outgoing"** toggle enabled (ON by default in both the quick controls bar and Settings), Babel suppresses translating your own message back to you. If toggled OFF, Babel will process standard local messages through the incoming translation pipeline as well.

Additionally, when sending messages with `>>` to be translated, the **"Leave original message in chat"** toggle (OFF by default in the quick controls bar) leaves a local copy of your original message in the in-game text chat widget—matching your exact vanilla player color in both the 5-second left-side feed and the `Enter` chat history box—without broadcasting it to other players.

Babel also includes built-in **In-Game Text Chat Quality-of-Life** improvements (always active while typing in chat):
- **Up / Down Arrow Message History:** Press `Up` / `Down` inside the chat input box to cycle through your last 20 typed and translated outgoing messages (in-memory only, preserved across game states, with draft preservation). Pressing `Up` once recalls the translated message for quick edits; pressing `Up` twice recalls your original `>>` message to re-translate (or `Up` once immediately if a translation failed). Quick Chat macros and Welcome messages do not overwrite your typed history.
- **Horizontal Input Scrolling (`HOME` / `END` / `Left` / `Right`):** Long messages smoothly scroll horizontally inside the chat input box so the text cursor always remains visible when jumping with `HOME`/`END`, navigating with arrow keys, or typing with Windows IME.
- **UTF-8 Multi-Byte Crash Protection:** Hardens in-game chat text truncation (`short_text`) against crashes on long multi-byte UTF-8 messages (such as CJK, Cyrillic, or accented characters).

#### 5. Tactical Quick Chat Shortcuts
Press any configured quick chat hotkey (e.g., `NumPad 1`-`NumPad 9`) while playing to instantly broadcast preset callouts into multiplayer chat without opening the chat prompt. All keypresses seamlessly pass through to the game, ensuring your controls remain responsive.

#### 6. Tactical Quick Chat Reference Overlay (`Numpad +`)
Press `Numpad +` (or your recorded shortcut configured in the **Quick Chat** tab) at any time to toggle an on-screen reference overlay listing all active Quick Chat presets. The overlay appears right-aligned and centered vertically on the screen, showing each active preset in the pattern `[<shortcut>] <message>` (with messages truncated to 30 characters) using the same non-intrusive visual style as toasts.
> [!NOTE]
> **Display Mode Requirement:** Helldivers must be configured to run in **Borderless Fullscreen** (or Windowed) mode in the in-game Video settings for Windows overlay windows to render over the game.

#### 7. Pause, Resume & Feature Toggles
- **Global Pause / Resume (`Ctrl + F10`):** Master switch that cleanly suspends/resumes both translation interception and Quick Chat message broadcasting.
- **Toggle Translation Only (`Ctrl + F11`):** Toggles only the translation feature on or off with an on-screen toast notification. Quick Chat continues functioning normally.
- **Toggle Quick Chat Only (`Ctrl + F12`):** Toggles only Quick Chat message broadcasting on or off with an on-screen toast notification. In-game chat translation continues functioning normally.
*(All shortcuts can be customized in the **Settings** and **Quick Chat** tabs using the click-to-record shortcut buttons).*

#### 8. Exporting & Persistent Chat Logs
Click **Export Logs** in the Translation & Logs tab at any time to choose a location and export your chat history (with timestamps, player names, original messages, translations, and latencies) to a `.txt` document. Chat messages automatically persist in the table across app launches via asynchronous batch disk writes (storage limit is configurable from 0 to 100 MB in Settings, with a **Clear logs memory** button).

#### 9. Interactive Message Links
Squad chat messages containing `http://` or `https://` URLs are rendered as clickable links in the **Original Message** column. When clicked, a confirmation dialog prompts you to verify if you trust the link before opening it in your default web browser.



## 4. Development (Building from Source)

### Developer Requirements
If you are compiling and building the project from source:
- **Operating System:** Windows 10 / 11 64-bit (x64).
- **.NET 10 SDK:** [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`net10.0-windows`).
- **MSYS2 MinGW64 Toolchain (Clang++, GCC, Make):** [MSYS2](https://www.msys2.org/) with `mingw-w64-x86_64-clang`, `mingw-w64-x86_64-gcc`, and `mingw-w64-x86_64-make` packages - required for compiling the native hook library (`BabelHook.dll`) and building the official LuaJIT 2.0 submodule (`vendor/luajit`) to compile the in-game bootstrap script (`babel_bootstrap.lua`) into bytecode.
- **Git:** Git for Windows (with recursive submodules for MinHook amalgamation and LuaJIT 2.0).


### Automated Environment Setup
Double-click `setup.bat` (or run `setup.ps1` in PowerShell) in the repository root. It automatically verifies and installs missing prerequisites:
1. Verifies 64-bit Windows environment.
2. Checks for .NET 10 SDK (auto-installs via `winget` if missing).
3. Checks for the MSYS2 MinGW64 toolchain (Clang++, GCC, and Make). If missing, auto-installs MSYS2 via `winget` and installs the required packages (`mingw-w64-x86_64-clang`, `mingw-w64-x86_64-gcc`, and `mingw-w64-x86_64-make`) via `pacman`.
4. Initializes and builds the LuaJIT 2.0 compiler from the submodule (`vendor/luajit`).
5. Automatically ensures `C:\msys64\mingw64\bin` and `C:\msys64\usr\bin` are added to PATH.
6. Verifies MinHook amalgamation dependencies and runs an initial build sanity check.

### Master Build & Release Packaging
To clean previous artifacts, compile the native hook DLL, run all unit tests, and assemble the release package:
```powershell
pwsh -File build.ps1
```
The output directory will be packaged into `dist/Helldivers1Babel-vX.Y.Z/`.

### Manual Step-by-Step Build
```powershell
# 1. Build the native hook DLL (automatically compiles babel_bootstrap.lua with luajit)
pwsh -File src/Babel.Hook/build.ps1

# 2. Build the .NET 10 solution
dotnet build Helldivers1Babel.slnx

# 3. Run automated test suites
dotnet test
```



## 5. License

Distributed under the [MIT License](LICENSE).
