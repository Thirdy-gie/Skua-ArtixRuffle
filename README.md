# LoreForge — Artix BattleOn Engine (Ruffle) Edition for Skua

Run **Artix Entertainment's official BattleOn Engine (Ruffle)** directly inside **LoreForge** (an Artix-themed redesign of [auqw/Skua](https://github.com/auqw/Skua)) so you can play AQW with modern Ruffle performance (Vulkan/hybrid renderer, Smooth Motion, zero CleanFlash dependency) while running 100% of your standard **Skua C# scripts** (`CoreBots.cs`, `Scripts-Skua`, combat, skills, drops, packets, auras, and plugins).

Built on top of [auqw/Skua](https://github.com/auqw/Skua) without modifying Artix's closed-source engine binary or breaking any Skua script APIs.

### LoreForge UI Highlights
- **Artix Forge Aesthetic:** Custom obsidian steel, forged gold, and BattleOn crimson visual system (`Artix Forge` & `BattleOn Crimson` presets) with a custom heraldic emblem and multi-resolution icon.
- **Categorized Game & App Options:** Reorganized into **Combat & Movement**, **Visuals & Performance**, **Drops & Farming**, and **Relogin & Timings** with instant search, category filter pills, animated toggle switches, and unnecessary vanity spoofs removed from the UI (underlying C# `IScriptOption` properties remain 100% intact for scripts).
- **Upgraded Chrome & Tool Views:** Live pulsing engine telemetry bar, crimson-accented Lag Killer toggle switch, tactile monospace keycaps in **HotKeys**, and cohesive styling across **Auto**, **Jump**, **Scripts**, **Console**, **Packet Interceptor**, **Packet Logger**, **Logs**, and **LoreForge Hub**.

---

## What You Need

### To Run (Prebuilt Release — Recommended)
1. **Windows 10 or Windows 11 (64-bit)**
2. **Artix Games Launcher · The BattleOn Engine (Ruffle)** installed on your PC
   - Download the official Ruffle-based launcher from Artix Entertainment (`artix.com`).
   - Skua automatically detects it at:
     - `%LOCALAPPDATA%\Programs\Artix Games Launcher\versions\<latest>\Artix Games Launcher.exe`, or
     - `%USERPROFILE%\Documents\Artix Games Launcher.exe`, or
     - Next to `Skua.exe`, or
     - Any custom path set via the `SKUA_RUFFLE_ENGINE` environment variable.
3. **[.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)**
   - **No Adobe Flash / CleanFlash is required.**

### To Build From Source (Developers Only)
- **[.NET 10 SDK (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)**
- *(Optional — only needed if you modify ActionScript files in `Skua.AS3`)*: Java 8 JRE + Apache Flex SDK 4.16.1 (`mxmlc`) + `playerglobal.swc` (28.0). A precompiled Ruffle-bridged `Skua.AS3/skua/bin/skua.swf` is already included in this repo.

---

## Quick Start (Prebuilt Release)

1. Go to the **[Releases](https://github.com/Thirdy-gie/Skua-ArtixRuffle/releases)** page and download **`Skua-ArtixRuffle-win-x64.zip`**.
2. Extract the zip to a folder (for example, `C:\Skua\Skua-ArtixRuffle\`).
3. Make sure you have installed **Artix Games Launcher · The BattleOn Engine** and **.NET 10 Desktop Runtime (x64)**.
4. Run **`Skua.exe`**.
   - Skua will automatically launch Artix's BattleOn Engine, connect the local bridge, load AQW, and embed the game window inside Skua.
5. Log in to your AQW account inside the embedded game window.
6. Load and run your Skua scripts as usual (**Scripts → Load Script → Start**).
   - Your existing scripts, settings, accounts, and plugins in `%APPDATA%\Skua` work out of the box.

---

## Building From Source

```powershell
git clone https://github.com/Thirdy-gie/Skua-ArtixRuffle.git
cd Skua-ArtixRuffle
.\Build-ArtixRuffle.ps1
```

This builds `Skua.App.WPF` in `Release | x64` and outputs the ready-to-run client to `Build\x64\`.

If you edited files in `Skua.AS3` and want to recompile `skua.swf` too (requires `JAVA_HOME` and `FLEX_HOME` / `mxmlc`):

```powershell
.\Build-ArtixRuffle.ps1 -RebuildSwf
```

---

## Built-In Controls & Options

### Engine Toolbar (Top of Game Window)
- **Lag Killer (checkbox, unchecked by default):**
  - **Unchecked (default):** Full visuals, VFX, SFX, and all animations stay active across every script (blocking script anti-lag overrides, while manual toggles you click in **Options → Game** still work).
  - **Checked:** Immediately turns **Lag Killer ON** and turns off all animations, VFX, SFX, players, and monsters (and lets scripts control anti-lag options normally). Unchecking it immediately restores everything back on.
  - Synchronized across the toolbar checkbox, **`F6`** (`Toggle Lag Killer`), and **Options → Game → Lag Killer**, and persisted in `Skua.settings.json`.
- **Global Skua Hotkeys (`F2`–`F10` & custom bindings):** Powered by a dedicated Win32 keyboard hook so hotkeys (`Open Bank`, `Open Console`, `Auto Attack`, `Auto Hunt`, `Toggle Lag Killer`, `Load Script`, `Toggle Script`, and custom bindings) work reliably even while keyboard focus is inside the docked or popped-out Artix BattleOn Engine window.
- **Pop Out Engine / Dock Engine:** Detach Artix BattleOn Engine into its own standalone window or re-dock it inside Skua at any time. Scripts and hotkeys continue working seamlessly in both modes.
- **Reload Engine:** Cleanly restarts Artix BattleOn Engine and reconnects the Skua bridge.

### Full Visuals, VFX & SFX Always Active by Default
Because Artix BattleOn Engine runs AQW smoothly without Adobe Flash's lag, **Skua-ArtixRuffle keeps all animations, VFX, and SFX enabled by default across every script** (including `CoreBots.cs`, `CoreFarms.cs`, custom scripts, and hotkeys) without modifying your script files:
- Keeps `world.showAnimations = true`, `sCrowd = "off"`, and full frame rate (`stage.frameRate >= 30`).
- Blocks `LagKiller` (`killLag`), `DisableFX`, `HidePlayers`, `world.toggleMonsters`, and AQW Lite anti-lag/SFX flags (`bDisSkillAnim`, `bDisWepAnim`, `bDisMonAnim`, `bDisSelfMAnim`, `bDisAuraAnim`, `bDisDmgStrobe`, `bDisDmgDisplay`, `bDisHealBubble`, `bDisGround`, `bDisSoundFX`, `bCachePlayers`, `bFreezeMons`, `bHideMons`, `bHidePlayers`).
- Automatically restores full VFX, SFX, and animations on login (and immediately whenever you uncheck **Lag Killer**).
- Want to turn everything off on a slower PC? Just check **Lag Killer** in the top engine toolbar (or set `SKUA_ALLOW_LAGKILLER=1`).

### Environment Variables (Optional)
| Variable | Purpose |
| --- | --- |
| `SKUA_RUFFLE_ENGINE` | Custom full path to `Artix Games Launcher.exe` if installed in a non-standard folder. |
| `SKUA_ALLOW_LAGKILLER=1` | Re-enable legacy Lag Killer and anti-lag animation disabling (off by default on Ruffle). |
| `SKUA_USE_CLEANFLASH=1` | Fall back to legacy CleanFlash (`AxShockwaveFlash`) mode if needed. |

---

## How It Works

Instead of compiling a custom Rust fork of Ruffle or patching Artix's proprietary binary:

1. **AS3 Loopback TCP Bridge (`Skua.AS3`):** `Externalizer.as` replaces Flash `ExternalInterface` with an authenticated `flash.net.Socket` NDJSON RPC bridge to `127.0.0.1:<ephemeralPort>` using per-session FlashVars (`-P skuaPort=... -P skuaToken=...`).
2. **Ruffle AVM2 Compatibility Fixes:**
   - `SafeJson.as` prevents Ruffle's `JSON.stringify` from recursing into `Event.target` on SmartFox `SFSEvent` packets (`pext`).
   - `RuffleFlashUtil.cs` strips Ruffle's trailing `.0` from whole JSON numbers (e.g., `383618675.0` → `383618675`) outside quoted strings so C# script models deserialize identically to Adobe Flash.
   - Null/exception guards in `QuestRequirementWiki.as`, `Modules.as`, and `World.as` eliminate pre-login AVM2 frame errors.
3. **Win32 Window Embedding & Keyboard Focus (`RuffleWindowEmbedder.cs`):**
   - Launches unmodified `Artix Games Launcher.exe` with `--no-gui`, `--tcp-connections allow`, `--socket-allow 127.0.0.1:<port>`, `--spoof-url`, and `--dummy-external-interface`.
   - Embeds the engine HWND as a `WS_CHILD` window inside Skua once AQW loads and forwards Win32 keyboard focus (`SetFocus` on mouse clicks and window activation) so typing, WASD, and skill keys work inside the docked window.
   - Wraps the child engine in a Windows Job Object (`JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`) so closing or crashing Skua never leaves orphaned Ruffle processes behind.

---

## Troubleshooting

- **"Artix BattleOn Engine Missing" popup:** Install the official Ruffle-based **Artix Games Launcher · The BattleOn Engine**, or set `SKUA_RUFFLE_ENGINE` to the full path of your `Artix Games Launcher.exe`.
- **Keyboard input doesn't respond after clicking a Skua menu:** Click once inside the AQW game canvas to return focus to the game (or use **Pop Out Engine**).
- **Check diagnostic logs:**
  - Bridge log: `%LOCALAPPDATA%\Skua-ArtixRuffle\bridge.log`
  - Engine log: `%LOCALAPPDATA%\ruffle\log\ruffle.log`

---

## Credits & Disclaimer

- **[auqw/Skua](https://github.com/auqw/Skua)** & **[BrenoHenrike/Skua](https://github.com/BrenoHenrike/Skua)** — Original Skua client, scripting framework, and contributors (`SharpTheNightmare`, `BrenoHenrike`, `Lord Exelot`, `Tato`, and the Skua community).
- **[Ruffle](https://ruffle.rs/)** — Open-source Flash Player emulator (MIT / Apache-2.0).
- **Artix Entertainment, LLC** — AdventureQuest Worlds and Artix Games Launcher · The BattleOn Engine (not bundled in this repository; installed separately by the user).

> **Disclaimer:** Not affiliated with, endorsed by, or supported by Artix Entertainment or the Ruffle project. Using third-party automation/botting clients violates AdventureQuest Worlds' Terms of Service and carries a risk of account suspension. Use at your own risk.
