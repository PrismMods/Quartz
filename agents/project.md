# Project Agent Guide

This is the high-level map for AI agents working in this repo. Read this first, then read the narrower guides in this folder when they match the task:

- `agents/commits.md` — commit format and staging rules.
- `agents/i18n.md` — localization keys, JSON parity, and translation audits.
- `agents/release.md` — full GitHub release flow and changelog de-duplication.
- `agents/docs.md` — documentation site (quartzz.xyz/docs) styling and the per-release docs update.

## What this project is

Quartz is an all-in-one mod for **A Dance of Fire and Ice**. It builds one shared C# runtime for two loader targets:

- **MelonLoader**: primary/recommended build, packaged as `dist/Quartz.zip` with `Mods/Quartz.dll` plus `UserData/Quartz/*`.
- **UnityModManager**: alternate build, packaged as `dist/QuartzUmm.zip` as a self-contained `Quartz/` mod folder — `QuartzUmm.dll` + `Info.json` at the top, everything the mod reads/writes under `Quartz/UserData/*` (the data root, mirroring MelonLoader's split). Pre-`UserData` flat installs are pulled in one level on first launch by `QuartzRuntime.MigrateModRootDataIntoDataRoot`.

The codebase was formerly KorenResourcePack v2 and still contains migration/self-heal code for old `Koren` user data and `Koren.dll` installs. Treat this as intentional compatibility unless the task is explicitly about removing legacy support.

## Tech stack and build model

- Language: C# with `netstandard2.1` for the mod (`Quartz/Quartz.csproj`).
- Tests: small plain .NET console test project targeting `net10.0` (`Quartz.Tests/Quartz.Tests.csproj`).
- SDK pin: `global.json` asks for .NET SDK `10.0.100` with `rollForward: latestFeature`.
- Formatting: `.editorconfig` uses 4-space C# indentation, tabs for project files, 2-space JSON/Markdown.
- Nullable: mod uses `<Nullable>warnings</Nullable>`; tests use nullable enabled.
- C# style seen in repo: file-scoped namespaces, opening braces on the same line, explicit static feature classes, settings objects with public fields and manual JSON serialize/deserialize.

Local game DLL references come from `Directory.Build.props` / `Directory.Build.example.props` and point at the user's ADOFAI install. Do not assume the project builds on a clean CI machine without the game assemblies.

## Important commands

From repo root:

```sh
./test.sh
```

Runs the console tests in Release:

```sh
dotnet run --project Quartz.Tests/Quartz.Tests.csproj -c Release
```

Build and auto-install/package both loader targets:

```sh
./build.sh [Debug|Release] [ML|UMM|both]
```

Defaults are `Release` and `both`. (`build.sh`'s own header comment only documents the first argument — it's stale; the second one works.)

Examples:

```sh
./build.sh Debug ML
./build.sh Release both
```

Direct builds:

```sh
dotnet build Quartz/Quartz.csproj -c Debug -p:LoaderTarget=ML
dotnet build Quartz/Quartz.csproj -c Debug -p:LoaderTarget=UMM
```

Release publishing is handled by `tools/release.sh`; read `agents/release.md` before using it.

## Repo map

Top level:

- `README.md` / `README.kr.md` — user-facing install/readme; screenshots in `readme/`.
- `AGENTS.md`, `CLAUDE.md` — agent entry points that point here.
- `CREDITS.md` — attribution.
- `Quartz.slnx` — solution file (no `.sln`; some older docs said `Koren.slnx` — that never existed).
- `Quartz/` — main mod source.
- `Quartz.Tests/` — plain .NET tests for Unity-free code (see Tests below).
- `sdk/` — addon SDK shipped to modders (see Addons system).
- `lib/` — gitignored per-developer drop folder for reference assemblies the game install lacks (MelonLoader on a UMM-only box, and vice versa). The install always wins; `lib/` is a fallback search path only, and `Assembly-CSharp*` is never taken from it. Builds also need `lib/Facet.0.2.dll` (the Facet UI engine, shipped beside `Quartz.dll`); run `tools/update-facet.sh` first (`tools/release.sh` runs it itself). They also need `lib/PrismLib.dll` and `lib/PrismLib.UI.dll` (PrismLib, shipped as `PrismLib.bundle` and beside `Quartz.dll`): run `tools/update-prismlib.sh` (`DEV=1` copies a local PrismLib build instead of the published release).
- `scripts/` — `i18n_sync.py`, `validate_i18n.py`.
- `tools/release.sh` — GitHub release automation.
- `build.sh` — local build/auto-install/package script.
- `test.sh` — test runner.
- `build.json` — per-version/channel build counter; generated/read by build and release tooling.
- `dist/` — generated release zips; do not hand-edit.
- `agents/` — workflow docs for AI agents.
- `.github/workflows/` — CI plus the `i18n-push` / `i18n-pull` sync jobs (see `agents/commits.md`).

Main `Quartz/` layout:

- `Loader.cs` — MelonLoader entry point, compiled only when `LoaderTarget != UMM`.
- `LoaderUmm.cs` — UnityModManager entry point, compiled only when `LoaderTarget=UMM`.
- `Core/` — runtime lifecycle, version info, keybinds, service/tick orchestration.
- `Compat/` — small host abstraction interfaces used by both loaders.
- `IO/` — settings persistence, atomic files, profile manager, path utilities.
- `Localization/` — language loader and TMP text localization behavior.
- `Resource/` — embedded images/fonts, exported fonts/lang/presets, resource managers.
- `UI/` — in-game settings UI, page factories, reusable controls, drag/resize/reorganize utilities.
- `Features/` — feature modules and their settings/patches/overlays.
- `Addons/` — user addon system (precompiled `.qaddon`/`.dll` loaded from the data root, built against the `sdk/` reference assembly; separate from built-in `Features/`).
- `Update/` — self-update logic against GitHub releases.
- `Async/`, `Tween/`, `GTweens/`, `Utility/` — supporting runtime utilities.

## Runtime architecture

`Loader.cs` and `LoaderUmm.cs` are thin host bridges. Both call `MainCore.Initialize(IQuartzHost)`, which creates a `QuartzRuntime`.

Key files:

- `Quartz/Core/MainCore.cs` — static facade used throughout the mod (`MainCore.Conf`, `MainCore.Tr`, `MainCore.Log`, `MainCore.Root`, etc.). It null-guards teardown paths.
- `Quartz/Core/QuartzRuntime.cs` — owns the lifecycle. It creates paths/config/resources/root object, initializes services, registers ticks, toggles features, and disposes in reverse order.
- `Quartz/Core/RuntimeServices.cs` — service initialize/dispose list with startup timing logs.
- `Quartz/Core/RuntimeTicks.cs` — per-frame tick list.
- `Quartz/Core/FeatureRegistry.cs` — collects per-feature enable/disable steps; `EnableAll()`/`DisableAll()` run them when the mod is toggled on/off.
- `Quartz/Core/Service/*` — `PathService`, `LocalizationService`, `LangUpdateService` (pulls newer lang files from the `Quartz-i18n` repo at runtime), `UIService`, `TweenService`, `HarmonyService`.
- `Quartz/Core/Info.cs` — project identity (`Version`, `Channel`, GitHub repo info). `Build` comes from generated `BuildInfo.g.cs` based on `build.json`.

`QuartzRuntime.Initialize()` is where most global feature setup happens. Before adding another startup hook, check that file for the existing ordering and disposal expectations.

## Loader-specific behavior

MelonLoader (`Loader.cs`):

- Data root is `<game>/UserData/Quartz`.
- Installed DLL is `<game>/Mods/Quartz.dll`.
- Self-update downloads `Quartz.zip` and extracts over the game root.
- Has `[assembly: HarmonyDontPatchAll]`; `HarmonyService` owns patch lifecycle to avoid double patching.

UnityModManager (`LoaderUmm.cs`):

- Data root is the mod's own folder (`.../Quartz/`).
- Build defines `QUARTZ_UMM` and outputs assembly name `QuartzUmm` while keeping root namespace `Quartz`.
- Entry method is `Quartz.LoaderUmm.Load` via `Quartz/Resource/Umm/Info.json`.
- No UMM IMGUI settings panel; settings live in Quartz's own uGUI menu.
- Self-update downloads `QuartzUmm.zip` and extracts over the UMM mods directory.

When changing loader behavior, check both loader files and the packaging targets in `Quartz/Quartz.csproj`.

## Feature modules

Most features live under `Quartz/Features/<Name>/` and commonly have:

- `<Feature>.cs` — runtime/static feature logic.
- `<Feature>Settings.cs` — persisted settings object.
- `<Feature>Patches.cs` or focused patch files — Harmony patches.
- `<Feature>Overlay.cs` — UI shown during gameplay/editor.
- `Page<Feature>.cs` — the feature's settings page, in the feature folder and namespace.

Every file's namespace matches its folder (`Quartz/Features/KeyViewer/Editor/` is `Quartz.Features.KeyViewer.Editor`). Exceptions: `Quartz/GTweens` (vendored), and the `[Obsolete]` forwarding shim `Game/Stats/LegacyStatusShim.cs` (`Quartz.Features.Status`).

Current feature areas include:

- `AutoDeafen` — Discord/RPC-driven deafen behavior.
- `Combo`, `Judgement`, `ProgressBar`, `SongTitle`, `Panels` — gameplay HUD overlays.
- `Editor` — editor-focused tweaks/readouts/BGA/difficulty behavior.
- `EffectRemover`, `PlanetColors`, `UiHider`, `Tweaks` — visual/gameplay presentation tweaks.
- `InGameOverlay` — applies the mod font to three specific pieces of the game's own native HUD text (song title, countdown, per-hit judgement); replaces an earlier scene-scanning `GameOverlayFont` that was removed for performance.
- `KeyLimiter`, `Restriction` — input/gameplay restrictions. `KeyLimiter` also holds the chatter blocker (`ChatterBlocker.json`).
- `Calibration` — input-offset calibration flow: per-device float offsets, on-death calibration popup, and a detailed timing readout.
- `KeyViewer` — key display overlay and DM Note-compatible CSS parser/rendering.
- `Optimizer` — performance/background execution/process priority toggles.
- `OttoIcon` — Otto icon customization.
- `PlayCount` — run/play count tracking service.
- `Status` — live stat calculations used by panels and overlays.
- `Tuf` — in-game browser for TUF community levels and packs. Contains HTTP API clients (`TufApiClient`, `TufPackApiClient`), zip extraction/asset recovery (`TufArchive`), a shared download cache, and launchers that open levels directly into the live editor scene (`TufLevelLauncher`, `TufLevelActionRunner`). It is the only feature that performs network I/O — all requests go through `TufNetworkPolicy` — and it is wired as a runtime service, not a simple patch module. Its pages form their **own** sidebar category (Levels / Packs / Settings); the backing enum members are named `NostalgiaTuf*` for historical reasons but are not children of the Nostalgia category.
- `Interop` — compatibility bridges/importers for other mods such as XPerfect and UMM settings.

Before editing a feature, trace all three places: the feature module, its settings class, and the page factory that exposes it.

## UI system

The in-game menu is built in code under `Quartz/UI`. It is a two-column sidebar (categories → child pages), not a flat row of tabs.

- `Quartz/UI/UICore.cs` creates the top-level canvas, panel, sidebar, first-run helper, reorganize mode, resize handle, tooltips, and global open/close behavior. It also defines `OriginalMenuState`, the ordered list of built-in pages.
- `Quartz/UI/Factory/MenuFactory.cs` groups `OriginalMenuState` values into sidebar categories via `CategoryChildren`; each category's first value is its representative state. The enum is never persisted by name, so pages can be reordered/regrouped without corrupting saved settings.
- `Quartz/UI/Factory/PageFactory.cs` wires each state to its page builder.
- `Quartz/UI/Factory/Page/Page*.cs` are the core settings pages; feature pages live in `Quartz/Features/<Feature>/Page*.cs`. Several build more than one state via static methods (e.g. `PageGameplay`, `PageVisuals`, `PageTweaks`, `PageEditor`), so one file can back a whole sidebar category.
- `Quartz/UI/Panes/PaneHost.cs` — docked context/live-preview panes shown beside a page (currently wired for Key Viewer).
- `Quartz/UI/Generator/GenerateUI*.cs` creates common rows/controls: toggles, buttons, sliders, inputs, dropdowns, color pickers, keybinds, collapsibles.
- `Quartz/UI/Objects/Impl/*` are backing objects for those controls.
- `Quartz/UI/Utility/Reorganizer.cs` and related utility files handle draggable overlay layout.

The new menu (Facet, UI Toolkit; Unity 6 builds only, never the KeyViewer flavour):

- **Builds without the classic menu.** The classic uGUI menu above compiles only with `QUARTZ_CLASSIC_UI`, which `Quartz.csproj` sets for the KeyViewer flavour (its `<Compile Remove>` list drops the classic files elsewhere). Mono ML and UMM builds use `UICore.Lean.cs`: the new menu is the only menu, the hotkey opens the shortcut menu or the new menu, and without Facet or the suite shell Quartz logs `No Quartz menu this session` once and runs with overlays only. In those builds the notes below about the classic menu, hand-offs, `fromClassic` and classic cards apply only to the classic flavours; a custom addon page shows a "can't be drawn" note. The plan to delete classic everywhere is PrismLib's `docs/superpowers/plans/2026-11-16-20-quartz-remove-classic-ui.md`.

- **The switch and the hotkey.** `Conf.ExperimentalNewMenu` ("Experimental: new menu", `PRISM_NEW_MENU`) turns it on. `UICore.NewMenuWanted` is the switch AND `FacetBridge.MenuAvailable()` (Facet loads, and the PrismLib.UI that loaded has the suite shell). `UICore.Toggle`, which the menu hotkey calls, opens the reorganize hub either way, as it always has. The hub's Settings button opens the new menu when it is wanted (out of reorganize mode, through the `fromClassic` hand-off), and the classic panel when it is not or the new one failed to build. Closing the new menu, or Escape, goes back to the hub; the hotkey over it shuts everything. With the switch on, the game's start shows the new menu instead of the classic one. Why: the hotkey keeps the layout screen it has always opened, so the new menu sits one button in, where the classic panel sits.
- **Single writers.** Every row that writes the switch calls `UICore.SetNewMenuSwitch` (saves, builds the new menu ahead when on, rebuilds the classic pages). Every row that writes the menu hotkey outside the classic keybind row calls `UICore.TrySetMenuHotkey`: it refuses Prism's chords, bare modifiers and mouse buttons with one log line, else saves and rebinds PrismLib's key registry. Do not write either field anywhere else.
- **The window** is PrismLib.UI's suite shell (`SuiteShell`), the menu Quartz shares with the other Prism mods. The shell owns the window and its look, the rail (three ruled groups, icons, the three sidebar modes), the tab row, search, the last page, Escape, the Edit layout round trip, the page frame, the classic and stub cards, and the Settings rows it has (Sidebar, Smooth scrolling, the Prism link, Scroll Speed, Classic menu). Quartz owns its pages.
  - `QuartzSuite` (`FacetUi/QuartzSuite.cs`) is the adapter and the only Quartz class built on a shell type. It maps `NavRegistry` onto the shell: each category is a rail item in its `ShellModel.RailGroup`, a category with a submenu shows its pages as tabs, `BuildPage` draws a page as below, search adds `QuartzShell.ClassicRows`, and every shell word is translated through `QuartzSuite.Key` onto Quartz's existing Lang keys (the shell adds none). It also supplies the scale, opacity and input block from the settings, `Keybind.Capturing` as the Escape guard, and the menu hand-off around Edit layout (`OnLeaving`, `OnReturning`).
  - `QuartzShell` (`Quartz/UI/FacetUi/QuartzShell*.cs`) is a thin facade with the members the pages and self-tests use. It holds the shell as `object`; each member checks for it and calls a NoInlining `…Impl` helper, so no code names a shell type until the gate has passed. With no shell, page helpers build nothing and `Header`/`SettingsCard` return null. `QuartzShell.Go(pageKey)` opens a page. A page is drawn by its builder in `QuartzShell.Moved` (every page but Credits and custom addon pages), by `AddonForm` for an addon settings tab, as a "feature is off" page for a stub, or as a classic card whose "Open" opens that page in the classic menu (custom addon pages; `QuartzShell.IsClassic`). Moving another page into the new menu is one more `Moved` entry. Call `QuartzShell.Changed()` when something a page shows changes without a `NavRegistry.Version` bump: the open page rebuilds.
- **Look.** The window's scale is `UIScale / 0.85 * QuartzShell.BaseScale` (1.2): at the classic menu's default it is larger than that menu, whose text it would otherwise match. Each rail entry shows its category's icon as the classic sidebar picks it (`QuartzShell.CategoryIcon`: an addon's `IconAsset` wins over the built-in sprite). The Sidebar setting (`QuartzShell.SidebarMode`, Settings > Appearance) is Toggleable (default: the rail's button folds it to its icons and `menu.compact` keeps the fold), Always visible, or Always hidden (Facet's compact strip, which widens over the page on hover): old Quartz's rail always folded; folding stays the player's choice, not forced. Cursors are the OS's own, as the classic menu's resize cursors were: `QuartzHost` sets Facet's `HostOptions.Cursor` hook to `NativeCursor` (resize arrows, I-beam, arrow) on Windows and macOS, and Facet draws its own elsewhere. NativeCursor is GPL code by another author, so it stays in Quartz and Facet only takes the hook.
- **Spacing** is the suite look's (PrismLib.UI `Suite.cs`), not Quartz's: rows 38 tall with 6 px above and below text that wraps (`Sizes.RowPadY`), 20 between the tab row and the page (`Sizes.TabGap`), and a 64 px value box, because rows read cramped, the page sat tight under its tabs and "1000 px/s" overflowed its box. In a card, labels start and controls end Pad in from the edge, and the page header's switch ends on the same edge; the 22 px arrow slot exists only in a card with a row that opens a page, because an always-empty slot was why the switches never lined up.
- **Scrolling.** The wheel moves the page Scroll Speed (`C.ScrollSpeed`) as far on screen as the classic menu does: `QuartzHost.WheelSpeed` feeds Facet's `HostOptions.WheelSpeed`, asked on every scroll so the setting applies live. Facet's own steps (60 px a notch, a trackpad's fraction ×400) scrolled about 5× the classic distance.
- **Smooth scrolling** is PrismLib's `scroll.smooth`, one switch for every Prism window: `PrismBridge.Tick` copies it into Facet's shared flag each frame outside the UI half (`FacetBridge.SetSmoothScroll`, which never takes the new menu down), and `UIScrollController` jumps when it is off. With no PrismLib, Facet's flag and the classic menu are both on; with one loaded, even one Quartz could not wire to (Register threw, or another mod's copy is below Quartz's floor), the stored value decides both, and if reading it fails (only a PrismLib older than Config, where every mod's read fails alike) both are on. The bridge reads `Config.Get(Prism.SmoothKey)` through `PrismRules.SmoothOn`, never `Prism.SmoothScroll`, because a published PrismLib lacks that member.
- **Feature pages.** `ShellPage.Feature` frames a moved feature page: a header with the feature's switch and a one-line description, then the cards; given an overlay id, two columns: the header and the cards left, so the header's switch ends over the rows' switches, and that overlay's preview right, stacked below 760. `ShellRows` holds the rows the Overlay pages share (switch, slider, text, colour, anchor, font, shadow group, reset position, status line), each the classic row's twin: the same field, then the overlay's own apply and save, bound through `QuartzShell.Writes`. A switch given the classic toggle's id shares its hotkey, set or cleared from the row's right-click menu (`ShellRows.SetHotkey`), so a hotkey bound in either menu fires the classic toggle and the row shows the new value.
  - **The header switch's hotkey.** A feature page's header switch ("Use this feature") pauses the feature through `FeatureService.SetActive` and has its own hotkey, `feature_active_<id>`; the Features tile loads or unloads it (`Handle.Enabled`, hotkey `feature_<id>`), which also shows or hides its tab: a right-click on the header sets or clears it (`ShellRows.HeaderHotkey`), a write shows on the classic toggle (`ToggleBinds.Show`), and the key flips the feature from either menu.
  - **Destructive buttons are held.** `ShellRows.Hold` is the classic menu's `HoldToConfirm`: a click does nothing, holding fills the button red and confirms. `ShellRows.Btn(danger: true)` uses it; do not use Facet's two-click `Controls.Danger`.
  - **A builder writes nothing and subscribes only while attached.** The search index builds every moved page into a detached element, so a builder never writes a setting, starts a scan or a poll, or subscribes to an event at build. It calls its feature's `EnsureConf()` first (which loads, never saves); subscriptions and polls go through `Ui.WhileAttached` or `Ui.Every`.
- **Form pages** (`Quartz/UI/FacetUi/VisualsPages/`, `GameplayPages/`, `TweaksPages/`, `EditorPages/`, `TufPages/`, and Settings' `ShellSettings*.cs`): Visuals (Hide Judgements, Tile Arc, Visual Tweaks, Planet Colors, Otto Icon, UI Hiding; Effect Remover was first), Gameplay (Key Limiter, Chatter, Judgement Restriction, Countdown, Death Limit, Auto Deafen, Practice), Tweaks (General, Special Days, Optimizer, Main Menu), Editor (Tile Readout, BGA, Flip & Rotate, Deco Preview), TUF's Settings tab and all of Settings, Updates and Font included. Each is built with `ShellPage.Feature` and Facet's Forms parts, row for row as the classic page: a row's Id is its classic Lang key (`<KEY>#<n>` inside a list item), ranges, defaults, visibility and live apply are the classic page's, and every classic toggle id keeps its hotkey. Their self-test checks share the helpers in `FacetSelfTestChecks.FormPages.cs` (`FeatureFormPage<T>` for a feature's page). No page is moved in part: `PartlyMoved` and Settings' classic-rows branch (`LeftClassic`) are gone. Adding or removing a Judgement Restriction section or a Practice binding marks the search index stale (`QuartzShell.Changed()`, which also rebuilds the open page in place); Key Limiter does not, because that rebuild would end a running key capture.
- **Overlay pages** (`Quartz/UI/FacetUi/OverlayPages/`, one per tab): General, Key Viewer, Progress Bar, Combo, Judgement, Song Title, Panels and Calibration, row for row as the classic pages. The Panels list (`PanelsList.cs`, `PanelsStats.cs`) is a `Reorder<PanelConfig>` dragged by a panel's name, each panel's rows in a shut section. Panel names are the player's, so the list is read only while the page is attached; search finds a panel's rows through `PanelsList.SearchRows`, one entry per row Lang key on this page, never a name. Fold states are stored under Ids numbered by place, so a move or delete carries each panel's and stat's states to its new number (`PanelsList.FoldsFollow`). Calibrating itself still runs on the game's own screen.
- **Non-form pages** (`CoreMenuPages/` — Developer, Profiles, Import, Addons and `AddonForm`; `TufPages/` — Levels and Packs; the Panels list above), row for row as the classic pages (spec G4).
  - **One seam for side effects.** Every button that writes, deletes, launches, opens a dialog or file browser, or reaches the network calls `QuartzShell.Do("<name>", run)`, and `run` holds the whole effect, work deferred with `MainThread.Enqueue` included (`Do(name, () => MainThread.Enqueue(…))`, never the other way round): only the button's own disable and status text sit outside. In DEBUG a self-test sets `QuartzShell.Doing` to record the name and skip `run`, so a check proves which effect a click asks for without doing it; a deferred effect outside `run` would escape that and really run. Release builds run `run` and nothing else. Destructive buttons arm first as classic does (Profiles and Addons delete on the second click; TUF delete lapses after 4 s).
  - **A page reads lists that need reflection, disk or player-supplied names on attach and on its own refresh, not at build**, so the search index's detached build shows them empty and a player's text is never a search row. Player text is drawn literally, not through Words.
  - **`UICore.Reopen`**: after a launch that failed, the menu `UICore.Dismiss` closed comes back, the new one on its page; with no Dismiss since (a menu still showing) it does nothing, and from the classic menu it is classic's `Open(true)`.
  - **Addons.** `RegisterSettingsTab` and `RegisterTopLevelSettingsTab` also record the tab in `AddonSettingsTabs`; the new menu draws a recorded tab with `AddonForm`, mapping its members to Form fields by the BCL rules in `AddonFieldRules`. A custom `RegisterTab` page has no record and keeps the classic card: only its addon can draw it. `PageRules.StaysClassic` gives the reason for each page that stays classic (that, and Credits, which is off the rail and drawn as the Settings page's Credits card).
  - **`SelfTestDoor`** (`Quartz/Core/`, DEBUG only; Release compiles none of it) is installed for every self-test run: it answers TUF's fetches and thumbnails from fixtures, holds back TUF's daily update check and the addon update check, and counts and blocks any request a run still reaches (`self-test run: no request left the machine`). TUF fixture ids are `int.MaxValue - n`, which no real level has.
  - **Fixture pages.** `FacetSelfTestFixture` registers, only for the checks that use them, `addon.selftest.classic` (owner `selftest`), which stands in for a custom addon page so the hand-off checks still have a classic page, and an addon settings tab whose rows save to a counter.
- **The Key Viewer page** has two columns (`OverlayPages/KeyViewer.cs`, stacked below 760): the settings cards of the classic page left, and the layout editor right, filling the page: PrismLib.UI's `KeyLayoutEditor` (menu bar, Hands and Feet tab strips, canvas, inspector, status line) over Quartz's layouts. The classic editor stays for the KeyViewer flavour, and keeps working beside the new one.
  - **The door.** `KvEditorDoor` (`FacetUi/KeyViewerEditor/`) is the only way in: `Build`, `Tick`, `OpenSwitcher`, `ToggleSwitcher`, `Usable`. Each entry checks `Usable` (false in the KeyViewer flavour, without `PrismBridge.UiAvailable`, or once a probe of the editor's types failed: an older PrismLib.UI from another mod may lack them) and calls a NoInlining `…Impl` in a try. When `Build` returns false the right column is a fallback card whose Open shows the classic editor on that page. A failed load turns the door off for the session with one log line. `FacetBridge.KvSwitcherUsable` is the door's `Usable` for code outside FacetUi (the hub). The editor ticks only while the new menu shows.
  - **The model.** `KvLayoutModel` is the editor's view of `KvStore.Current`, one per session (`KvEditorPage.Model`) so its epoch outlives a page rebuild. Every edit mutates the current document in place inside one undo step: a snapshot of the edited tab plus the document without its embedded images (`Capture`), and `Restore` replaces the document with `KvStore.Replace`, keeping the live image table. `KvEditEpoch` binds each step to the document it was made on: a profile switch, the classic editor or a foreign `Replace` makes earlier steps stale, and the header stops naming them. Live press counts survive a restore (`KvDocument.KeepCountsFrom`); only an explicit count edit records counts. `Committed` saves and asks the overlay to rebuild at most once a frame, on release, never per drag frame.
  - **The switcher** (`KeyLayoutSwitcher`) shows every layout as a card grouped Hands and Feet, the shown ones marked: a click switches at once (one undo step), a double-click opens it in the editor, right-click has Edit, Rename, Duplicate, Delete and Export. Three ways in: the Layouts button on the reorganize hub (shown only while the door is usable; the hub hides under the switcher and comes back when it closes), the Layouts button on the editor's menu bar, and the switcher hotkey.
  - **`KvSwitcherHotkey`** (`Quartz/UI/`, every flavour): `CoreSettings.KvSwitcherKey`/`KvSwitcherModifier`, unbound by default and set on the Key Viewer card. `TrySet` refuses Prism's chords, the menu's own hotkey (also when either side has no modifier) and Escape. It does nothing while a level plays and hides an open switcher when play starts; paused, in a menu or in the level editor it toggles the switcher.
- **Previews.** `OverlayPreview` (`Quartz/Overlay/`; it names only UnityEngine and UIElements types, and every flavour has `Register`/`Unregister`) lends an overlay's own canvas to one shown pane at a time. `Take` switches the canvas to world space, parks it far off-world on a layer no camera draws (31, else the highest spare) and renders it with a private camera into a texture the stage shows; `Release` puts back render mode, transform and layers and destroys the camera and texture. A hidden pane holds nothing and ticks nothing.
  - An overlay registers its canvas, the rects to frame and the object it shows, plus begin/end hooks when it builds on demand (the calibration popup). It calls `Unregister` first in `Dispose`, so a borrowed canvas goes back before the overlay keeps its position or is destroyed. While `OverlayPreview.Is(id)` it shows itself, with sample values outside a level; in a level, paused or not, it shows the real ones. Its end hook hides the element at once where it rests hidden: given back as lent, it would flash on the real screen until the overlay's next Update. Panels frames only the last panel shown, at true size, so the font the page edits stays legible.
  - Safety nets, because a canvas left borrowed is an element gone from the player's screen: the lease gives back on arranging (`UICore.OnArrangingChanged` fires in the same frame), on a scene change, when its canvas is destroyed or has nothing left to frame, and when a begin, canvas or frame call throws (the overlay still hears its end). Objects made under a lent canvas (a shadow switched on) are moved onto the preview layer, and the restore puts back every object on that layer. The pane asks again every frame while it has no lease, with a note under the stage saying why it is empty.
- **Hand-off.** `MenuHandOff.ReturnTo` says which menu a user's close goes back to. Opening one menu from the other sets it, and a new value replaces the old, so at most one hand-back is ever pending. Code that closes the classic menu to get it out of the way (a level launch, an overlay, a shared layout session) calls `UICore.Dismiss()`, never `Close`: it clears the hand-back and hides the new menu too.
- **Stale classic pages.** A classic toggle never reads its field again. A new-menu row that writes a field the classic menu shows binds through `QuartzShell.Writes(get, set)`, which sets `UICore.ClassicStale`; `UICore.FreshenClassic()` rebuilds the classic menu once before it next shows, and any rebuild clears the flag.
- **Saved state** lives in the host store (`QuartzHost.Host.Read`/`Write`, kept in the settings' `FacetWindows` map). The suite shell reads and writes the same keys the old window did (`window.quartz.menu`, `menu.page`, `menu.sidebar`, `menu.compact`), so a player's window, page and sidebar mode carry over. `menu.page` is the page the window last showed; a page that is gone opens Home. `menu.sidebar` is the Sidebar setting (missing: Toggleable, "1" Always visible, "2" Always hidden) and `menu.compact` is "1" while Toggleable's fold is kept. `home.switches` is the comma-separated feature ids of Home's quick switches: a missing key gives the defaults, an empty string none, and unknown ids and repeats drop. The page, tab and sidebar rules are BCL-only in PrismLib.UI's `SuiteModel` and tested there; Quartz's own (the rail groups, Home's switches) are in `ShellModel` and unit-tested.
- **Home** draws one status row per `HomeCard` that has `Lines` (the classic Home draws the same lines). A `Lines` that throws shows `HOME_CARD_FAILED` and logs once.
- **Edit layout** hides the window and opens PrismLib's shared layout editor; the window comes back when that session ends, and after no other. `LayoutEditorProbe` (`Quartz/UI/`) sees the editor by its `PrismLayoutEditor` UIDocument without naming a PrismLib type; the Ctrl+Z gate in `PrismWindows` asks it too. Edit layout and the Prism · Settings link show when `PrismBridge.UiAvailable`. Without a usable PrismLib.UI there is no new menu at all: the classic menu alone, as in the KeyViewer flavour.
- **The menu hotkey** (Alt+K by default), with the new menu on, opens `QuartzShortcut` (`FacetUi`, Facet types only, reached through `FacetBridge`): the Quartz logo and wordmark, then Settings, Edit layout and Close. It wears PrismLib.UI's shared hotkey-menu look (`HubLook`, through `PrismBridge.WearHubLook`), and keeps a plain card with an older PrismLib.UI. Settings opens the new menu; its Edit layout opens the shared editor on Quartz's tab and the shortcut menu comes back when that session ends. `LayoutHotkey` (`Quartz/UI/`) holds the route, the hold-to-reset rule and the way back, decided by the pure `PrismRules.ShortcutTrip` (tested offline); with the door shut (new menu off, or the filter off) the hotkey opens the classic hub as before. DEBUG `LayoutHotkey.ForceHub` keeps the hub self-tests on the hub. `LayoutEditorProbe` follows every `PrismLayoutEditor` document, since each host builds its own; Quartz's openers call `Forget()` so a document built later is found.
- **Search** is Facet's `Nav` index over the window's pages plus two extra sources: `QuartzShell.ClassicRows`, the rows of the pages still in the classic menu (custom addon pages), each opening its classic page, and `PanelsList.SearchRows`. Those rows come from `SettingsSearch.Rows()`, which builds every classic page once and keeps the rows until `NavRegistry.Version` moves. So the first search pays about half a second, and so does the first search after anything that bumps the version, such as switching a feature on or off.
- **Strings.** New-menu keys use the `MENU_` prefix (`Quartz/Resource/Export/Lang/KEY_PREFIXES.md`). Labels are Lang keys, translated live by `QuartzHost`.
- All of Quartz's Facet code lives in `Quartz/UI/FacetUi/`, with one exception: `PrismBridge.Menu.cs`'s `WearSuiteImpl` names `Facet.Theme` to hand it to PrismLib.UI's suite skin, reached only past `UiAvailable` (which means Facet loaded). Outside that folder, reach Facet only through `FacetBridge`'s wrappers, which return a safe default when Facet is missing. A direct Facet call in a per-frame path (`UICore.HandleUpdate`) throws at JIT time on an install without Facet and kills the uGUI menu.
- DEBUG builds run an in-game self-test when the marker file `UserData/Quartz/facet-selftest` exists: about 25 s after launch it writes PASS/FAIL/INFO lines and `DONE pass=N fail=M` to `UserData/Quartz/facet-selftest.log`, then quits the game. The runner removes the marker when it ends; one left behind means a run that never finished. A check that throws logs `FAIL runner` with the exception and ends only that check's iterator; the run goes on. Its sections (`FacetSelfTestChecks.*.cs`, run in this order): Suite (the look), Shell (first open at most 50 ms, closed tick at most 2 µs, rail, pages, hand-off, a feature flipped while open, last page, language, wheel), Effect Remover, the switch's hand-off (HandOff), Search, Home (`Pages`; it also pins that a switched-off feature keeps its name after a language change), Features, Settings, Polish (the default scale, rail icons, the OS cursor, edges, switches that keep still), Previews (the lease on a scratch window), one per Overlay page (`OverlayPages.*`: rows against the classic page, classic-sees, hotkeys on the first of F13-F15 that no bind of the player's uses, the preview pane), the key viewer editor (`Kv*`: page, canvas, inspector, files, switcher and the 108-key budgets, each inside `KvGuard`, which puts the player's layout and editor settings back exactly and clears History before and after), then Escape, text focus, the input block, Chinese text and teardown. It powers Quartz on for the run without saving the switch, and turns on the features its checks open (Effect Remover, Otto Icon, Visual Tweaks) through the DEBUG-only `FeatureService.SetEnabledForRun`, which never writes Features.json; it puts every switch back after and checks that the file kept its bytes. With the new menu it logs `MODE menu-present`. Without it, it logs `MODE menu-absent reason=<facet|prismlib-ui|shell>` (the first missing of Facet, PrismLib.UI and PrismLib.UI's suite shell), checks that reason's one log line, and checks with the switch on that the hotkey keeps the classic menu, that neither the Settings page nor a menu page offers the new menu, and that `OpenNewMenu` shows nothing. Arm one marker per launch: a runner that finds another of `facet-selftest`, `prism-selftest`, `facet-level-selftest` and `facet-pages-selftest` armed logs `FAIL one marker per launch` and quits, keeping its marker so every armed runner refuses (remove the extras before the next launch), because two runs interleave and the first DONE quits before the other puts things back.
- The marker `facet-pages-selftest` runs the form pages' checks on their own (`FacetSelfTestChecks.FormPages.cs` and one file per category: `VisualsPages`, `GameplayForms`, `GameplayLists`, `TweaksEditor`, `TufSettings`, `SettingsUpdatesFont`, then the non-form pages: `CorePages`, `Addons`, `PanelsList`, `Tuf`, `TufPacks`, and `Coverage` last, which checks that every page is drawn natively or stays classic for a recorded reason and that the classic menu still opens each moved page), one of the "one marker per launch" set, and logs `DONE pass=N fail=M` to `facet-pages-selftest.log`. It first builds every form page detached, as the search index does, and checks that no setting changed in memory or on disk, no event gained a listener and no TUF library scan ran. Then, per page: its rows against the classic page's (`Parity`, by Id, shown and hidden), that every classic row is covered, that search finds each row on that page, Korean for every key, a value saved to its file, the header switch's `feature_active_<id>` hotkey, and the page's own cases (lists and their undo, captures, mode regions, previews). Each page's settings file is put back exactly. It logs `[perf] page <key> first build` and `[perf] index build with every form page moved` as INFO.
- The marker `facet-level-selftest` runs on its own (`FacetSelfTestChecks.InLevel.cs`): it enters 1-1 from the level select and checks the Combo preview in a level (the live count, paused too, the element off every camera, back on screen with nothing left on the preview layer a frame after leaving the page). It fails at once unless it starts from the level select. Entering a level counts as a run in Quartz's play stats: the test puts 1-1's `PlayCount.json` entry back itself (DEBUG `PlayCount.Snapshot`/`Restore`) and checks the attempts end as they began, in memory and in the file's bytes. The game's own save still moves (`User/data.sav` and `data.sav.old`, the current level), so put those back after it.
- Prism's shared windows (Alt+D debug, Alt+P settings) are drawn by `Quartz/Prism/PrismWindows.cs`; Quartz keeps their geometry in its own settings file (`FacetWindows`) under the debounced save, not in a file of its own.
- `tools/update-facet.sh` builds Facet (`FACET_ROOT`, else `../../Facet` from the main checkout, found through the git common dir so it works from a worktree) and copies `Facet.0.2.dll` into `lib/`; it refuses a Facet tree with uncommitted changes unless `FORCE=1`.

PrismLib (the suite's shared library; Unity 6 builds only, never the KeyViewer flavour). Quartz has no IL2CPP flavour: the game is Mono, and the two IL2CPP configurations (which neither CI nor the development Mac could build) were removed on 2026-12-23:

- Every file that names a PrismLib or PrismLib.UI type lives in `Quartz/Prism/`, and `PrismBridge` is the only door to it from the rest of Quartz. Two exceptions. The Key Viewer page's layout editor: FacetUi files that name PrismLib.UI types (`FacetUi/KeyViewerEditor/`, `FacetSelfTestChecks.Kv*.cs`) are `#if !QUARTZ_KEYVIEWER` and are reached only through `KvEditorDoor`'s NoInlining `…Impl` methods after `PrismBridge.UiAvailable`. And the new menu's suite shell: `PrismBridge.ShellAvailable` (PrismLib.UI loads and has `SuiteShell`, which an older copy another mod loaded first has not) and `FacetBridge.MenuAvailable()` are its gate; `QuartzShell` holds the shell as `object` and reaches it from NoInlining `…Impl` helpers under `#if !QUARTZ_KEYVIEWER`; `QuartzSuite` is the one class built on it. No PrismLib type in a field or a signature of the bridge: the CLR resolves those when the class loads, before the bootstrap has installed PrismLib. Handles are held as `object`, and every PrismLib call sits in a NoInlining `...Impl` method. Check `PrismBridge.Available` (PrismLib.dll loaded, Quartz registered) before PrismLib work and `UiAvailable` (Facet and PrismLib.UI load) before window work; a failure turns only that half off, with one log line. The shared layout editor's mod filter: `LayoutEditor.Filter`, `Layout.RequestOpen(owner)` and `Layout.RequestedOwner` are named only in NoInlining helpers in `PrismBridge.Layout.cs` and `QuartzLayout.cs`, reached after their reflection probes; a miss or a throw turns the filter off for the run with one line, and the hotkey then opens the hub (`PrismBridge.FilterReady`). PrismLib's `tools/check-bridge.sh <Quartz.dll> Quartz.Prism.PrismBridge <ungated methods>` proves the bridge loads without PrismLib.
- `PrismLib.UI.dll`, `PrismLib.bundle` (PrismLib.dll under a name no loader picks up) and `Facet.0.2.dll` ship only in the runtime store (`Runtime/versions/<ver>/`), beside `Quartz.dll`, never in `Mods/` or `UserLibs/`. At startup the bootstrap installs the bundle into the shared `PrismLib/` folder of the mods root when it is newer than the copy there.
- Run `tools/update-prismlib.sh` before building. The default fetches the published release and refuses one below `tools/prismlib-floor.txt`; `DEV=1` copies the local build (`PRISMLIB_ROOT`, else `../../PrismLib` from the main checkout) after PrismLib's `./dev.sh`.
- `vendor/PrismBootstrap.cs`, `vendor/PrismGate.cs` (the InputGate/FontFix Harmony adapter; `Quartz/Prism/PrismGate.cs` is Quartz's door to it, with the self-test hooks) and `vendor/PrismSettingRows.cs` (Prism · Settings rows and their key capture; `PrismWindows` sets its hooks) are verbatim copies of PrismLib's `bootstrap/` files. Change them in PrismLib and copy them over; `tools/update-prismlib.sh` with `DEV=1` fails when they differ (PrismLib's `tools/check-vendored.sh`).
- Layout: every element the reorganizer moves is a target in PrismLib's shared layout editor, under the ids in `Quartz/UI/Utility/LayoutIds.cs`. They are stable because another mod's editor keys its undo steps by them; `panel.N` is only a place in the list, and its target finds the panel by its config. `UICore.IsArranging` is reorganize mode or a shared session (`SharedLayoutOpen`), never both at once, and overlays show for either. A session is open while an editor reads Quartz's boxes: every target's `GetBox` calls `PrismBridge.TouchLayout()`, and the session ends `LayoutSession.Grace` frames after the last read. Quartz draws the editor itself (`QuartzLayout`) when it holds the LayoutEditor claim or PrismLib is absent.
- DEBUG builds run the PrismLib self-test when the marker `prism-selftest` exists in Quartz's data root (`UserData/Quartz/` under MelonLoader, `UMMMods/Quartz/UserData/` under UMM): it writes PASS/FAIL/INFO lines (`MODE …`, `[perf] …`) and `DONE pass=N fail=M` to `prism-selftest.log` beside the marker, removes the marker, then quits the game.

Localization convention for UI controls is important: many `GenerateUI` controls auto-localize by normalizing the control `id` into a key. Read `agents/i18n.md` before adding or changing user-facing strings.

## Addons system

`Quartz/Addons/` (namespace `Quartz.Addons`) is an addon loader: **precompiled** `.qaddon`/`.dll` assemblies in the data root's `Addons/` folder are loaded as `QuartzAddon` subclasses. Addons are built against `sdk/QuartzAddon.dll` (the mod's public reference assembly); there is no runtime C# compilation. It is registered like a service in `QuartzRuntime` (`AddonService.Service` + `AddonService.Ticker`), not as a `Features/` module.

- `AddonService.cs` — discovery, load/unload lifecycle, import/remove (`AddonsSettings` persists the per-addon enabled map). Precompiled addons are byte-loaded so their file stays unlocked (deletable/reloadable while loaded); the identity resolver unifies the `Quartz`/`QuartzUmm` reference so one `.qaddon` runs on both loaders.
- `QuartzAddon.cs` — base class addon authors subclass.
- `AddonContext.cs`, `AddonEvents.cs`, `AddonTags.cs` — API surface exposed to addons.
- `AddonSettings.cs` — per-addon persisted settings handle.
- `AddonUI.cs` — lets an addon register its own menu pages; these get dynamic menu states past the `OriginalMenuState` enum and appear as children of the Addons sidebar category.
- `sdk/` (repo root) — the addon SDK: `QuartzAddon.props`, `Directory.Build.props.example`, README. Modders build `.qaddon`s against it. `QuartzAddon.dll` (the reference assembly, regenerated by the build via `ProduceReferenceAssembly` + the `PublishAddonSdk` target) lands here too but is **gitignored** — a fresh MVID every build made the tree dirty after any `build.sh`. `tools/release.sh` attaches it to every release, so modders `curl` it from `latest-alpha`; see `sdk/README.md`.

## Settings and data files

Core settings:

- `Quartz/IO/CoreSettings.cs` persists main UI/mod settings to the loader data root.
- `MainCore.Conf` is the active `CoreSettings`; `MainCore.ConfMgr.RequestSave()` schedules writes.

Feature settings:

- Use `SettingsFile<T>` with settings classes implementing `ISettingsFile`.
- Most settings classes expose public fields and implement manual `Serialize()` / `Deserialize(JToken)` using `IOUtils.Read`.
- Save through each feature's `ConfMgr.RequestSave()` or helper, not by writing files directly.

Resources:

- Embedded resources: `Quartz/Resource/Embedded/**` are compiled into the DLL.
- Exported resources: `Quartz/Resource/Export/**` are copied into `UserData/Quartz` or UMM mod folder during packaging.
- Languages: `Quartz/Resource/Export/Lang/` ships `en-US.json`, `ko-KR.json` and `zh-CN.json`, plus a `KEY_PREFIXES.md` legend. Only **en-US ↔ ko-KR** parity is enforced (by test and by `scripts/validate_i18n.py`); other languages are translator-authored and may lag.
- Presets/fonts are shipped under `Quartz/Resource/Export/`.
- FAQ: the Help ▸ FAQ page reads `FAQ.json` from the data root. The questions are **maintainer-authored** — you edit `Quartz/Resource/Export/FAQ.json` in the repo, and the export pipeline ships it to the data root like `Lang/`, so a mod update refreshes it (local user edits are theirs to keep but get replaced on update). That one file is the single source: it is also embedded (`LogicalName` `Quartz.FAQ.Default.json`, in both `Quartz.csproj` and the test csproj) so `FaqDocument.Default` reads the embedded copy as the in-binary fallback when the on-disk file is missing or unreadable — never edit a second copy. `FaqFile` still seeds the embedded default if the on-disk file is absent. A parse error falls back to that default and shows the error on the page. `FaqDocument` is Unity-free so the parser is covered by tests.

## Tests

`Quartz.Tests/Program.cs` is only the **registry + runner** — a list of `(name, Action)` pairs. The test bodies live in `Quartz.Tests/{Core,IO,Localization,Features}/`; `Support/Assert.cs` is the assertion helper. Add a test by writing it in the matching subfolder and registering it in `Program.cs`.

Current coverage:

- `Core/SemVerTests.cs` — version parsing/formatting, channel and prerelease ordering.
- `IO/` — atomic file replacement, profile name sanitization, profile/preset bundle import.
- `Localization/LocalizationParityTests.cs` — `en-US`/`ko-KR` key parity (only those two; `zh-CN` is translator-owned and allowed to lag).
- `Features/KeyViewer/` — CSS parser (base + extended web effects), layout document round-trip, DM Note import contract, editor snap/zoom/pan, undo-redo history.
- `Features/Tuf/` — network policy, archive safety, difficulty/quantum filters, disk-space probe, install index and library-root guards, pack parsing.

Prefer putting tests here for logic that can be kept free of Unity/ADOFAI types. The test project links selected source files from `Quartz/` instead of referencing the whole Unity mod assembly. This is also the only project CI can build — the mod itself needs local game DLLs.

## Localization rules

Read `agents/i18n.md` before touching strings. Short version:

- Add every key to both `Quartz/Resource/Export/Lang/en-US.json` and `ko-KR.json`. Leave `zh-CN.json` alone — translators own it.
- Builder controls often derive keys from IDs; do not assume the visible label string is enough.
- Missing keys silently fall back to English, so tests may pass while Korean leaks English unless you audit.
- Preserve placeholders, TMP tags, acronyms, and brand terms.

## Build and packaging details

`Quartz/Quartz.csproj` contains important custom MSBuild targets:

- `GenerateBuildInfo` reads `Quartz/Core/Info.cs` and `build.json`, then emits `BuildInfo.g.cs` into `obj/`.
- MelonLoader `PostBuild` copies `Quartz.dll`, exported resources, and native files into package staging and writes `dist/Quartz.zip`.
- UMM `PostBuildUmm` creates a self-contained `Quartz/` mod folder with `Info.json`, exported files, native files, and writes `dist/QuartzUmm.zip`.
- UMM uses separate `obj/umm/...` and `bin/umm/...` paths so it does not clobber the MelonLoader output.

Do not hand-edit `build.json` or `Info.cs` for routine release bumps; use `tools/release.sh` per `agents/release.md`.

## Working-tree caution

This repo often has in-progress user edits. Before editing:

```sh
git status --short
git diff --stat
```

Do not overwrite or casually reformat unrelated work. If a file is already modified, inspect the diff before touching it.

## Common agent workflow

1. Read this file plus any task-specific guide in `agents/`.
2. Check `git status --short` and `git diff --stat`.
3. Locate the relevant feature/page/settings files with search before editing.
4. For UI/user-facing strings, update both language JSON files and run the i18n parity check or `./test.sh`.
5. For feature changes, update the feature logic, settings serialization, and UI page together when needed.
6. Run the narrowest useful verification:
   - `./test.sh` for Unity-free logic/localization/parser changes.
   - `dotnet build Quartz/Quartz.csproj -c Debug -p:LoaderTarget=ML` for mod code if local game references are available.
   - Add `-p:LoaderTarget=UMM` when loader/packaging/shared runtime changes may affect UMM.
7. Summarize changed paths and actual verification output. Do not commit or push unless the user asks.

## Quick path lookup

- Project identity/version: `Quartz/Core/Info.cs`, `build.json`.
- Runtime startup/teardown: `Quartz/Core/QuartzRuntime.cs`, `Quartz/Core/MainCore.cs`.
- MelonLoader host: `Quartz/Loader.cs`.
- UMM host: `Quartz/LoaderUmm.cs`, `Quartz/Resource/Umm/Info.json`.
- Packaging/build targets: `Quartz/Quartz.csproj`, `build.sh`.
- Release script: `tools/release.sh`, `agents/release.md`.
- Commit rules: `agents/commits.md`.
- Localization: `Quartz/Localization/*`, `Quartz/Resource/Export/Lang/*.json`, `agents/i18n.md`.
- Settings persistence: `Quartz/IO/SettingsFile.cs`, `Quartz/IO/CoreSettings.cs`, feature `*Settings.cs` files.
- Main UI: `Quartz/UI/UICore.cs`, `Quartz/UI/Factory/Page/*.cs` (core pages), `Quartz/UI/Generator/*.cs`.
- Feature modules: `Quartz/Features/<Feature>/`.
- Stat panels: `Quartz/Features/Panels/PanelsOverlay.cs`, `PanelsSettings.cs`, `PagePanels*.cs`.
- TUF browser: `Quartz/Features/Tuf/*`, UI in `TufBrowserUI.cs`, `TufPacksUI.cs`, `TufSettingsUI.cs` (same folder).
- Calibration: `Quartz/Features/Calibration/*`, `Quartz/Core/OverlayCalibration.cs`, `CalibrationPopupUI.cs` and `PageCalibration.cs` in the feature folder.
- Addon system: `Quartz/Addons/*` (service wired in `Quartz/Core/QuartzRuntime.cs`).
- Menu sidebar/pages: `Quartz/UI/UICore.cs` (`OriginalMenuState`), `Quartz/UI/Factory/MenuFactory.cs`, `Quartz/UI/Factory/PageFactory.cs`, `Quartz/UI/Factory/Page/*.cs`.
- Key viewer CSS parser: `Quartz/Features/KeyViewer/KeyViewerCss.cs`, tests in `Quartz.Tests/Program.cs`.
- Tests: `Quartz.Tests/Program.cs`, `test.sh`.
- Quartz's `Words` translator (PrismBridge) answers exact English strings globally, so words like "None" or "Menu" are translated for any mod drawing them. Acceptable while the languages agree.
