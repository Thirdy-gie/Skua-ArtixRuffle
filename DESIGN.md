# LoreForge Design System

## Identity & Aesthetic World

**LoreForge** is the Artix BattleOn Engine (Ruffle) desktop shell for AdventureQuest Worlds (AQW), built on the Skua C# scripting runtime. Its visual language belongs directly to AQW's **Artix Forge** world — dark forged obsidian steel surfaces, gilded gold armor trim, BattleOn crimson active/destructive states, and crisp parchment-ivory typography — engineered for **Operate** mode clarity around the live game canvas.

## Color Tokens (`Skua.WPF/XAML/ArtixTheme.xaml`)

| Token | Hex | Role |
|---|---|---|
| `ArtixCanvasColor` | `#0B0D12` | Primary obsidian window & content canvas |
| `ArtixChromeColor` | `#11141C` | Title bar, command menu, drawer, and tool headers |
| `ArtixSurfaceColor` | `#161A24` | Option rows, cards, inputs, and panels |
| `ArtixSurfaceElevatedColor` | `#1C212E` | Secondary buttons and elevated controls |
| `ArtixSurfaceHoverColor` | `#222838` | Interactive hover elevation |
| `ArtixBorderSubtleColor` | `#252A38` | Hairline structural separators |
| `ArtixBorderStrongColor` | `#343B4F` | Interactive control borders & dropdown frames |
| `ArtixBorderGoldColor` | `#524124` | Active toggle rows, popups, and tooltip rims |
| `ArtixGoldColor` | `#D9A74A` | Primary actions, active toggles, category highlights |
| `ArtixGoldTextColor` | `#F0C978` | Section headings, numeric inputs, keycap glyphs |
| `ArtixCrimsonColor` | `#C93338` | Destructive actions, Stop CTA, Lag Killer active override |
| `ArtixSuccessColor` | `#39B980` | Live docked engine status dot, active Auto badge |
| `ArtixInfoColor` | `#5B9BD5` | Standalone engine status dot, inbound packet tag |
| `ArtixTextPrimaryColor` | `#F3EFE6` | Primary parchment-ivory copy (16.2:1 on chrome) |
| `ArtixTextSecondaryColor` | `#A6ACBA` | Secondary labels & metadata (7.4:1 on chrome) |
| `ArtixTextMutedColor` | `#7D8496` | Placeholders & subtle hints (4.6:1 on chrome) |

## Typography

- **Display / Headings:** `Segoe UI Variable Display, Segoe UI` (Semibold, 12.5–20px)
- **UI Body & Controls:** `Segoe UI Variable Text, Segoe UI` (Regular/Medium, 11.5–13px)
- **Code, Telemetry & Keycaps:** `Cascadia Mono, Consolas, Courier New` with tabular numerals (`Typography.NumeralAlignment="Tabular"`)

## Motion & States

- **Duration:** `140–160ms` `CubicEase` (`EaseOut`) for toggle switch thumb glide and caption button color fills.
- **Live Telemetry:** Subtle breathing opacity pulse (`1.2s`) on the Engine Status indicator dot and active Auto indicator.
- **Popups:** Native WPF `PopupAnimation="Fade"` with `AllowsTransparency="True"` to cleanly float above `WindowsFormsHost`.

## Component & Layout Rules

- **Window Chrome (`CustomWindowTheme.xaml`):** 34px obsidian title bar with LoreForge heraldic emblem, gilded hairline divider, and animated caption buttons (BattleOn crimson close hover).
- **Game Options (`GameOptionsView.xaml`):** Grouped by player intent (`Combat & Movement`, `Visuals & Performance`, `Drops & Farming`, `Relogin & Timings`) with instant search and category pills. Unnecessary client-side vanity spoofs (`Upgrade`, `Staff`, `Custom Name`, `Custom Guild`) are excluded from the UI while preserving all `IScriptOption` C# properties.
- **HotKeys (`HotKeysView.xaml`):** Tactile monospace keycap buttons (`ArtixKeycapButton`) aligned cleanly against action labels.
- **Theme Integration:** `ThemeUserSettingsService` ships `"Artix Forge"` and `"BattleOn Crimson"` presets and tints MaterialDesign dark base surfaces to obsidian so every secondary tool view remains visually consistent.
