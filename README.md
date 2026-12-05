<p align="center"><img src="app_runtime_icon.ico" width="96"></p>
<h1 align="center">KeyboardStreamDeck</h1>
<p align="center">
  <a href="#features">Features</a> •
  <a href="#how-to-use">How to Use</a> •
  <a href="#how-it-works">How It Works</a> •
  <a href="#system-requirements">Requirements</a> •
  <a href="#disclaimer">Disclaimer</a>
</p>

<p align="center">Turn any secondary USB keyboard into a customizable Stream Deck<br>for Windows — without interfering with your main keyboard</p>

![](docs/images/readme-main-image.png)

## Features

### Independent secondary keyboard input
* Reads raw HID reports directly from your secondary USB keyboard via **WinUSB**
* Zero conflict with your primary keyboard — pressing macro keys never types stray characters into active apps
* Supports multiple layouts: **Nav + Numpad**, **Numpad Only**, **StreamDeck 3x5**, **TKL 87**, and **Full Size 104**

### Powerful macro engine
* **Short Press** and **Long Press** triggers on every key
* 5 execution modes: **Once**, **Hold**, **Toggle**, **Repeat**, and **Sequence**
* Unlimited **Pages** and nested **Folders** per profile
* **Auto-Switch Profiles** based on the currently active Windows application (`.exe`)
* **Macro Library & Live Key Recorder** showing every key pressed and its delay (`ms`) in real time

### Built-in integrations & tools
* **OBS Studio** control via WebSocket (`ToggleStream`, `ToggleRecord`, `SwitchScene`, `MuteSource`)
* **Floating Countdown Timer** — draggable, always-on-top clock that counts down seconds live
* **Mini Deck** — compact, resizable virtual deck for mouse or touchscreen triggers
* **Soundboard** — play `.mp3`/`.wav` clips with custom volume and `Stop Others`
* **ClipboardSnippet** — instant fast paste via native Win32 Clipboard API
* **System Actions** — `MuteMic`, `AlwaysOnTop`, `MinimizeWindow`, `MaximizeWindow`, `Screenshot`, `LockScreen`, `Sleep`
* **100% Bilingual UI** (English & Vietnamese) + searchable in-app **Feature Guide** (`ℹ Guide`)
* **Hardware Utilities** — **Rename USB Device** (`FriendlyName` in Device Manager), **Zadig** quick launcher, and **Auto-start with Windows**

### Themeable
Easily switch between **6 curated themes** (**Default**, **Midnight Dark**, **Nordic Frost**, **Cyberpunk Neon**, **Emerald Forest**, and **Warm Espresso**) with instant live preview.

![](docs/images/themes-preview.jpg)

<br>

## How to Use

### Initial Setup
1. Download `KeyboardStreamDeck_Setup.exe` and `zadig.exe` from the **Releases** page and install KeyboardStreamDeck.
2. Plug in your **secondary** USB keyboard.
3. Run `zadig.exe` as Administrator → **Options → List All Devices** → select your **secondary** keyboard's HID interface → install the **WinUSB** driver.
4. Open **KeyboardStreamDeck**, verify `VID` / `PID` in **Settings** (`🔧`), and click **▶ Connect**.

### Everyday Workflow
* **Assigning Keys:** Click any key on the visual map → choose **SHORT PRESS** or **LONG PRESS** → pick a **Mode** → add steps via **+ Add Macro** or **Select from library** → click **Save Binding**.
* **Macro Library & Recording:** Click **📚 Macro Library** → **Record** → type your keys while watching them appear live → press **F10** or **Stop & Save**.
* **OBS Studio:** Enable WebSocket Server in OBS (`Tools → WebSocket Server Settings`) → add an **OBS Action** step with Host, Port (`4455`), Password, and Scene/Source name.
* **Auto-Switch Profile:** Select a profile → click **🎯** to bind an `.exe` → toggle **🔄 Auto-App: ON**.
* **Themes & Language:** Click **🎨** to preview/apply themes; click **🌐** to switch between English and Vietnamese; click **ℹ Guide** to search all features anytime.

<br>

## How It Works

```mermaid
flowchart LR
    A["🎹 Primary Keyboard"] --> B["Windows HID Driver"] --> C["Normal Typing (No Conflict)"]
    D["⌨️ Secondary USB Keyboard"] --> E["WinUSB Driver (Zadig)"]
    E --> F["WinUsbHidReader\n(Raw HID Reports)"]
    F --> G["HidKeyMap\n(Key Mapping)"]
    G --> H["MacroExecutionEngine\n(Short/Long Press & Modes)"]
    H --> I["⚡ SendInput\n(Hotkeys & Text)"]
    H --> J["🖥 Win32 APIs\n(Clipboard, Mic, Window)"]
    H --> K["🎥 OBS WebSocket\n(Stream, Record, Scenes)"]
    H --> L["🔊 NAudio\n(Soundboard)"]
    H --> M["⏱ Floating Timer\n& HUD Overlay"]
```

1. **USB Interception (`WinUsbNative` & `WinUsbHidReader`):** Opens the secondary keyboard's WinUSB interface directly and reads raw HID input reports in a background loop, bypassing the standard Windows keyboard driver.
2. **Key Mapping & Dispatch (`HidKeyMap` & `MacroExecutionEngine`):** Maps raw HID usage codes to key names and runs the configured Short/Long Press timing and execution mode.
3. **Action Execution:** Executes steps asynchronously via Windows `SendInput`, native Win32 APIs, `NAudio`, and OBS WebSockets, with `HudOverlayWindow` and `FloatingTimerWindow` for live visual feedback.

<br>

## System Requirements

* **OS:** Windows 10 or Windows 11 (64-bit)
* **Hardware:** A secondary USB keyboard (or numeric keypad)
* **Runtime:** Bundled inside `KeyboardStreamDeck_Setup.exe` (.NET 8 Windows Desktop Runtime is self-contained)

<br>

## Disclaimer

* **Zadig / WinUSB Driver Warning:** Installing WinUSB replaces the standard Windows keyboard driver for the selected USB interface. **Double-check that you select your secondary keyboard** in Zadig — installing WinUSB on your primary keyboard will stop it from typing normally until you revert the driver in Device Manager.
* **Administrator Privileges:** Features such as **Rename USB Device** and launching **Zadig** require Administrator privileges.
* This software is provided **"as is"**, without warranty of any kind.

<br>

## Side Note

This project is my **very first time vibecoding**. I built the entire application in **20 days** using only **Claude Sonnet 4.5**, **Claude Sonnet 5**, and **Gemini 4 Hydrogen** — all on **free accounts**.

Because of that, there are **definitely bugs** and rough edges in this repository. If I have more time in the future, I plan to polish the codebase and add more screenshots — but for now, this is good enough to share!
