# Product

<!-- impeccable:product-schema 1 -->

## Platform

adaptive

## Users

AdventureQuest Worlds (AQW) players running the Artix BattleOn Engine (Ruffle) inside a desktop automation and utility client on Windows. They spend long sessions farming, bossing, running C# automation scripts, managing skills, checking drops, and toggling client options while keeping full AQW animations, VFX, and SFX active.

## Product Purpose

**LoreForge** (built on the Skua C# scripting runtime and Artix BattleOn Engine / Ruffle) is a native Windows WPF game client shell and scripting workstation for AdventureQuest Worlds. It eliminates Flash lag by embedding the native Ruffle engine directly inside the app while keeping full C# script execution, global hotkeys, Auto Attack/Hunt, Jump, Packet tools, and Game Options immediately accessible around the live game canvas.

## Positioning

Unlike legacy CleanFlash-based AQW clients that require stripping graphics and animations to stay playable, LoreForge runs AQW natively on the smooth Artix BattleOn Engine (Ruffle) with full VFX/SFX enabled by default and an optional one-click Lag Killer override. Its desktop chrome is designed specifically to match AQW's obsidian, forged-gold, and BattleOn-crimson visual world rather than generic utility defaults.

## Operating Context

- Native Windows desktop WPF application (`.NET 10`, `Skua.App.WPF` + `Skua.WPF` + `Skua.Core`).
- Primary viewport is dominated by the embedded Win32 Ruffle game canvas (`WindowsFormsHost`), so the top chrome (title bar, command menu, engine status toolbar) must remain compact, high-contrast, and visually integrated with the game HUD underneath.
- Secondary tool surfaces (`Game Options`, `Application Options`, `HotKeys`, `Scripts`, `Auto`, `Jump`, `Packet Interceptor`, `Packet Logger`, `Console`, `Advanced Skills`, `BotWindow`) open as lightweight popups or docked/floating tool windows alongside active gameplay.

## Capabilities and Constraints

- **Design-only constraint:** All C# scripting APIs (`IScriptInterface`, `IScriptOption`, `IScriptLite`), `RuffleFlashUtil` bridge RPCs, `HotKeyService` global hooks, 3-way Lag Killer sync, `%APPDATA%\Skua` settings format, and `Skua.exe` binary/namespace compatibility MUST remain 100% intact.
- **Win32 HWND Airspace:** WPF controls cannot paint over `WindowsFormsHost`; overlays above the game canvas must use native WPF `<Popup>` or separate `Window` hosts.
- **Unnecessary settings trimmed from UI:** Client-side vanity spoofs (`Upgrade`, `Staff`, `Custom Name`, `Custom Guild`) are omitted from the Game Options UI while retaining their underlying C# properties on `IScriptOption` for script compatibility.
- **AutomationIds preserved:** `EngineStatusText`, `PopOutButton`, `AllowLagKillerCheckBox`, `ReloadEngineButton`, `AutoToggle`, `JumpToggle`, `SearchBox`.

## Brand Commitments

- **Brand Name:** LoreForge (user delegated naming with full creative autonomy, matching the Artix / AQW world).
- **Aesthetic World:** Artix / AdventureQuest Worlds — forged obsidian steel, gilded gold armor trim, BattleOn crimson accents, crisp parchment ivory typography, custom heraldic dragonblade/forge crest emblem.

## Evidence on Hand

- Live AQW gameplay screenshot showing in-game HUD chrome (dark steel frames, gold bar, crimson accents, dark translucent chat dock).
- Complete WPF XAML codebase at `Skua.App.WPF/` and `Skua.WPF/`.
- Automated 46-check E2E regression suite (`verify_e2e.ps1`) verifying engine startup, docking, hotkeys, Lag Killer sync, Game Options, and clean shutdown.

## Product Principles

1. **The game viewport owns the stage:** Keep top chrome sleek, low-profile, and atmospheric so AQW remains the visual centerpiece.
2. **Instant scanability over walls of controls:** Group options by player intent (Combat, Drops & Farming, Visuals & Performance, Relogin & Timings) with instant search and clear status indicators.
3. **Purposeful, crisp motion:** Fast 140–220 ms state transitions and subtle live status indicators; never slow down gameplay workflows.
4. **Zero functional regressions:** Every visual upgrade preserves exact command bindings, settings persistence, and script API compatibility.
