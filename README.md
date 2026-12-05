# KeyboardStreamDeck

Turn any secondary USB keyboard (such as an external numpad, a spare mechanical keyboard, or an old office keyboard) into a **fully customizable Stream Deck** for Windows — without interfering with your primary keyboard.

---

## 1. Key Features

### Standout Features
- **Independent Secondary Keyboard Input (WinUSB):** Reads raw HID reports directly from your secondary USB keyboard via WinUSB so pressing macro keys never types stray characters into your active window.
- **Multi-Mode Macro Execution:** Supports **Short Press** and **Long Press** per key, with 5 execution modes: **Once**, **Hold** (repeat while held), **Toggle** (on/off loop), **Repeat** (N times), and **Sequence** (cycle through steps).
- **OBS Studio Integration:** Control OBS remotely via OBS WebSocket (`ToggleStream`, `ToggleRecord`, `SwitchScene`, `MuteSource`).
- **Floating Countdown Timer:** Start countdown timers with a compact, draggable, always-on-top floating clock that displays remaining seconds live and auto-hides when finished.
- **Mini Deck (Virtual Floating Deck):** An always-on-top virtual Stream Deck window you can resize, click with a mouse/touchscreen, and use to monitor key press counts.
- **Macro Library & Live Key Recorder:** Record keyboard sequences globally with a live overlay showing every key pressed and its delay (`ms`) in real time, then save and reuse them across profiles.
- **Auto-Switch Profiles:** Automatically switches key profiles based on the currently active Windows application (`.exe`).
- **6 Curated UI Themes:** Switch between **Default** (crisp light), **Midnight Dark**, **Nordic Frost**, **Cyberpunk Neon**, **Emerald Forest**, and **Warm Espresso** with instant live preview.
- **100% Bilingual UI (English & Vietnamese):** Switch languages on the fly from the toolbar.
- **Built-in Feature Guide:** Searchable in-app documentation (`ℹ Guide`) explaining every button, action, and tip.

### All Supported Actions & Tools
- **Macro Action Steps:**
  - `Hotkey` (send keyboard shortcuts like `Ctrl+C`, `Alt+Tab`, `Win+Shift+S`)
  - `Launch App` (open `.exe` or scripts with optional arguments)
  - `Type Text` (auto-type text at the cursor)
  - `Single Key Press` (individual key down/up events)
  - `Open URL` (open web links in your default browser)
  - `Media Key` (Play/Pause, Next, Previous, Volume Up/Down, Mute)
  - `Soundboard` (play `.mp3`/`.wav` audio clips with custom volume and `Stop Others` option)
  - `Timer / Countdown` (background countdown with HUD notification & optional floating clock)
  - `OBS Action` (OBS WebSocket control)
  - `Switch Page`, `Switch Profile`, and `Open Folder / Back` (nested key folders & unlimited pages per profile)
- **System Actions:**
  - `ClipboardSnippet` (instant fast paste via native Win32 Clipboard API + `Ctrl+V`)
  - `MuteMic` (toggle default Windows microphone mute)
  - `AlwaysOnTop`, `MinimizeWindow`, `MaximizeWindow`
  - `Screenshot` (`Win+Shift+S`), `LockScreen`, `Sleep`
- **Hardware & Profile Utilities:**
  - Multiple keyboard layouts (`Nav + Numpad`, `Numpad Only`, `StreamDeck 3x5`, `TKL 87`, `Full Size 104`)
  - Profile management (Create, Rename, Delete, Export/Import `.json`)
  - Key customization (Emoji or image icon, custom background/border colors, Copy/Paste/Clear key bindings)
  - **Rename USB Device** (`FriendlyName` editor in Windows Device Manager)
  - **Zadig** quick launcher for WinUSB driver setup
  - **Auto-start with Windows** & System Tray background mode

---

## 2. How to Use

### Initial Setup (Connecting Your Secondary Keyboard)
1. Download `KeyboardStreamDeck_Setup.exe` and `zadig.exe` from the **Releases** page and install KeyboardStreamDeck.
2. Plug in your **secondary** USB keyboard.
3. Run `zadig.exe` as Administrator → **Options → List All Devices** → carefully select your **secondary** keyboard's HID interface → install the **WinUSB** driver.
4. Open **KeyboardStreamDeck**, click **Settings** (`🔧`) to verify the `VID` / `PID` (and optionally use **Rename USB Device** to label your keyboards), then click **▶ Connect**.

### Using Core Features
- **Assigning Keys:** Click any key on the visual keyboard map, choose **SHORT PRESS** or **LONG PRESS**, pick an execution **Mode**, add steps via **+ Add Macro** or **Select from library**, customize its icon/color, and click **Save Binding**.
- **Pages & Folders:** Use `◀ / ▶` and `+ Page` to organize keys across multiple pages, or add an **Open Folder** step to group sub-menus behind a single key.
- **Macro Library & Recording:** Click **📚 Macro Library** → click **Record** → type your keys while watching them appear live → press **F10** or click **Stop & Save**.
- **OBS Studio:** Enable WebSocket Server in OBS (`Tools → WebSocket Server Settings`), then add an **OBS Action** step with your Host, Port (`4455`), Password, and target Scene/Source name.
- **Soundboard:** Add a **Soundboard** step, pick an audio file, and use **🔇 Stop Audio** on the toolbar anytime to stop playback.
- **Auto-Switch Profile:** Select a profile → click **🎯** to bind an `.exe` → toggle **🔄 Auto-App: ON**.
- **Themes & Language:** Click **🎨** on the toolbar to preview and apply themes; click **🌐** to switch between English and Vietnamese.
- **In-App Guide:** Click **ℹ Guide** on the toolbar to search and read usage tips for every feature at any time.

---

## 3. How It Works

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

1. **USB Interception (`WinUsbNative` & `WinUsbHidReader`):** When connected, KeyboardStreamDeck opens the secondary keyboard's WinUSB device interface directly and reads raw HID input reports in a dedicated background loop. Because Windows no longer binds the standard HID keyboard driver to that interface, keystrokes on the secondary keyboard are captured exclusively by the app.
2. **Key Mapping & Dispatch (`HidKeyMap` & `MacroExecutionEngine`):** Raw HID usage codes are mapped to key names and routed to `MacroExecutionEngine`, which handles Short Press vs. Long Press timing and runs the configured execution mode (`Once`, `Hold`, `Toggle`, `Repeat`, `Sequence`).
3. **Action Execution:** Steps are executed asynchronously using Windows `SendInput` APIs (for hotkeys/text), native Win32 APIs (for `ClipboardSnippet` and window/mic control), `NAudio` / Windows media APIs (for Soundboard), and WebSockets (for OBS Studio), while `HudOverlayWindow` and `FloatingTimerWindow` provide non-intrusive visual feedback.

---

## 4. System Requirements

- **OS:** Windows 10 or Windows 11 (64-bit)
- **Hardware:** A secondary USB keyboard (or numeric keypad) dedicated to macro/Stream Deck use
- **Runtime:** Included in `KeyboardStreamDeck_Setup.exe` (.NET 8 Windows Desktop Runtime is self-contained; no separate installation required)

---

## 5. Disclaimer

- **Zadig / WinUSB Driver Warning:** Installing the WinUSB driver replaces the standard Windows keyboard driver for the selected USB interface. **Double-check that you select your secondary keyboard** in Zadig — if you accidentally install WinUSB on your primary keyboard, it will stop typing normally until you uninstall/revert the driver in Windows Device Manager.
- **Administrator Privileges:** Features such as **Rename USB Device** (which writes `FriendlyName` to `HKLM\SYSTEM\CurrentControlSet\Enum\USB`) and launching **Zadig** require Administrator privileges.
- This software is provided **"as is"**, without warranty of any kind. Use it at your own risk.

---

## 6. Side Note (Behind the Scenes)

This project is my **very first time vibecoding**. I built the entire application in **20 days** using only **Claude Sonnet 4.5**, **Claude Sonnet 5**, and **Gemini 4 Hydrogen** — all on **free accounts**.

Because of that, there are **definitely bugs** and rough edges in this repository. If I have more time in the future, I plan to polish the codebase, fix remaining edge cases, and add more screenshots and documentation — but for now, this is good enough to share!
