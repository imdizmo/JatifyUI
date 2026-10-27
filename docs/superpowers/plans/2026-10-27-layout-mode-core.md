# Layout mode (1a: core) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Players switch on Layout mode and drag every Minimal piece and window where they want it, with snapping, a card per piece (scale, opacity, front / back, nudge, X / Y), a panel to switch pieces on and off, undo and resets, saved per character.

**Architecture:** Owners keep placing their pieces exactly as today (that is the default layout); right after, they call `Layout.Apply(id, rt)`, which overrides position, scale, opacity and visibility only when the character has a saved state for that piece. States are stored as a screen anchor plus an offset in design pixels, so they survive other resolutions and aspect ratios. Layout mode itself is an overlay on Jatify's canvas: one mover per registered piece, a card, a panel and a toolbar; it costs nothing while off.

**Tech Stack:** C# / Unity UI (uGUI, TextMeshPro), BepInEx, Harmony; `JsonUtility` for the stored state (already used by `Core/Theme.cs`). Tests are dev-harness commands (`Dev/LayoutTest.cs`, run like `Dev/MinimalTest.cs` through `~/.cache/jatify/scratch/req.sh minimal-dev <cmd>`), each logging `LAY <cmd>: PASS` or `FAIL <why>`.

**Spec:** `docs/superpowers/specs/2026-10-27-layout-mode-design.md` (read its "What Layout mode is", Goals, Anti-goals and Constraints first).

**Split (my call, to confirm):** the spec is three plans. This one, **1a**, is the core above. **1b** (later plan): the size slider with gap spreading, per-piece ElvUI options (bar buttons per row, buff growth, etc.), bag columns and the capacity cap, the Character window inside the inventory or on its own (moving Character and Bag apart) with the preview switch, food mixed into buffs or separate. **1c** (later plan): layout export / import files and the first-run wizard's layout step (today "Set up my own" lands on Minimal with a note; 1c replaces that note with "opens Layout mode").

## Global Constraints

- Layout mode arranges the **Minimal** look's pieces. With the Classic look it is not offered (my call: Classic is "keep my UI as it is"; the settings button says "Layout mode needs the Minimal look").
- Turning it on and off: a button on the Jatify UI settings page (spec). Also leaves on Esc and on a "Done" button.
- The real UI: live pieces with the player's own items; absent pieces show a **sample** while Layout mode is on (boss bar, mount frame, buffs, food pips).
- Windows open and close as normal while in Layout mode; windows may overlap.
- Drag to move; **snaps** to a **grid** and to **other pieces' edges**, each switchable. **No corner handles.**
- Per character: stored in the character's `m_customData["jatify.layout"]` as `JsonUtility` JSON.
- Getting back: undo, reset one piece, reset everything (to the Minimal default).
- No per-frame allocations, and **no per-frame work at all while Layout mode is off** beyond `Layout.Apply`'s dictionary lookup (spec: the 0.2.0 build-menu slowdown came from per-frame work).
- Dev builds hot reload: Layout mode's overlay, CanvasGroups and input block are removed on unload (`Plugin` unload path), and the game's input works after a reload taken while Layout mode was on.
- Release builds carry no dev tools: `Dev/LayoutTest.cs` sits under `Dev/` (JATIFY_DEV only).
- Never name or depend on another UI mod; ElvUI is a reference only, no code or assets from it.

## Review Focus

1. **A piece dragged to the screen edge, then the resolution or UI scale shrinks:** the piece is pulled back fully on screen, never lost (Task 2 `lay-clamp`).
2. **Opacity slid to the minimum or a piece switched off:** it can always be found again. Opacity floor 0.1; in Layout mode every piece draws at least at 0.35 with its mover outlined, and off pieces stay in the panel list (Task 5 `lay-ghost`).
3. **Esc while in Layout mode with the inventory open:** Esc leaves Layout mode only (inventory stays, game menu doesn't open); a second Esc closes the inventory as usual (Task 3 `lay-esc`).
4. **Switching character or leaving the world while in Layout mode:** Layout mode closes, nothing from one character is saved into the other (Task 1 `lay-switch`).
5. **A hand-edited or damaged `jatify.layout` string:** ignored with one log line, defaults used, the string left untouched until the player changes something (Task 1 `lay-bad`).

---

### Task 1: Layout state, anchors and the per-character store

**Files:**
- Create: `Layout/LayoutData.cs`, `Layout/LayoutStore.cs`
- Create: `Dev/LayoutTest.cs`; Modify: `Dev/DevShot.cs` (chain `LayoutTest.Run(what)` like `MinimalTest.Run`)

**Interfaces:**
- Produces:
  - `[Serializable] class PieceState { string id; int anchor; float x, y; float scale = 1f; float alpha = 1f; int order; bool off; }`. `anchor` is 0..8 row-major (0 top-left, 1 top-centre, 2 top-right, 3 middle-left, 4 centre, 5 middle-right, 6 bottom-left, 7 bottom-centre, 8 bottom-right); `x, y` is the piece's own anchor point minus the canvas's anchor point, in design pixels, y down.
  - `[Serializable] class LayoutData { int v = 1; List<PieceState> pieces; bool grid = true; int gridSize = 16; bool snapPieces = true; }`
  - `static class Anchors { static PieceState From(string id, Rect design, Vector2 canvas); static Vector2 TopLeft(PieceState s, Vector2 size, Vector2 canvas); }`. `From` picks the anchor by the thirds of the canvas the piece's centre falls in.
  - `static class LayoutStore { const string Key = "jatify.layout"; static LayoutData Data; static void Load(Player p); static void Save(); static PieceState Get(string id); static void Set(PieceState s); static void Remove(string id); static void Clear(); static void Push(); static bool Undo(); }`. `Push` snapshots `Data` (JSON string) onto an undo stack capped at **50**; `Load` clears the stack.

- [ ] **Step 1: Write the failing tests** in `Dev/LayoutTest.cs`:
  - `lay-anchor`: `Anchors.From("t", new Rect(760, 924, 400, 60), new Vector2(1920, 1080))` gives `anchor == 7`, `x == 0`, `y == -96`; `Anchors.TopLeft(that, (400, 60), (2560, 1080))` is `(1080, 924)`; a piece at `(20, 20, 100, 40)` gives anchor 0, `x == 20`, `y == 20`.
  - `lay-store`: set two states on mintest, `Save`, reload with `Load(Player.m_localPlayer)`, both read back equal; `Push` 60 times then `Undo` 60 times returns `true` exactly 50 times.
  - `lay-bad`: put `"{not json"` in `m_customData["jatify.layout"]`, `Load` gives an empty `pieces` list, the log has one `layout: unreadable, using defaults` line, and the customData string is unchanged.
  - `lay-switch`: with a state saved on mintest, `Load` a second test character (`mk-char:laytest2` via TitleDrive is fine) and its `Data.pieces` is empty; mintest's string unchanged.
- [ ] **Step 2: Run** `req.sh minimal-dev lay-anchor` (and the others). Expected: FAIL (types missing: build error is the failure).
- [ ] **Step 3: Implement** the four types. `Save` writes `JsonUtility.ToJson(Data)` to the character; `Load` is called from `UpdateWizard.Tick`'s "character loaded" branch (same place the look is read).
- [ ] **Step 4: Run** all four. Expected: PASS.
- [ ] **Step 5: Commit** "Layout: state, anchors and the per-character store".

### Task 2: `Layout.Apply` and the pieces

**Files:**
- Create: `Layout/Layout.cs`
- Modify: `Hud/MinimalDock.cs` (Vitals, Hotbar, Food, Meads, Power, Abilities, Tools), `Hud/HudView.cs` (Buffs, key bar), `Hud/Compass.cs`, `Hud/MinimapFrame.cs`, `Hud/RaidBanner.cs`, `Hud/MountFrame.cs`, `Hud/Notices.cs` (banner area), `Deeds/AchHud.cs` (Tracker, Banners), `Hud/EnemyBars.cs` (the boss bar root), `Inventory/InventoryStyle.cs` (`Layout()`: inventory frame, crafting, page window, tab row), `Chests/ChestPanel.cs`, `Building/BuildMenu.cs`

**Interfaces:**
- Consumes: Task 1.
- Produces:
  - `static class Layout { static void Apply(string id, RectTransform rt, float baseScale = 1f); static Rect Design(RectTransform rt); static Vector2 Canvas { get; } static IReadOnlyList<Piece> Pieces { get; } static void Reapply(string id); static void SampleFor(string id, Action<bool> sample); }`
  - `class Piece { string Id; string Label; RectTransform Rt; Rect Default; float BaseScale; Action<bool> Sample; CanvasGroup Group; }`
  - Piece ids and labels (fixed; labels are what the panel shows): `vitals` Health and stamina, `hotbar` Hotbar, `food` Food slots, `meads` Meads, `power` Forsaken power, `abilities` Abilities (only with EpicLoot), `tools` Tools (Alt), `buffs` Buffs, `compass` Compass, `minimap` Minimap, `boss` Boss bar, `mount` Mount, `raid` Raid banner, `notices` Messages, `tracker` Achievement tracker, `banners` Achievement banners, `keys` Key bar, `inventory` Character and bag, `crafting` Crafting, `pages` Pages, `tabs` Tab row, `chest` Chest, `build` Build menu.
- Rule for owners: position the piece as today, then call `Layout.Apply(id, rt)` (passing the scale the owner itself just set, if any). A piece positioned once at build calls it once; one the owner moves every tick (meads, power, abilities, vitals on Alt, all inventory windows) calls it after each move.
- `Apply` with no saved state: records `Default = Design(rt)` and `BaseScale`, touches nothing else. With a state: moves `rt` in world space so its design top-left is `Anchors.TopLeft(state, Default.size * scale, Canvas)`, sets `localScale = baseScale * state.scale`, and its own `CanvasGroup` (added once, `Group`) to `alpha = off ? 0 : state.alpha`, `blocksRaycasts = !off`. Then clamps (below). `Reapply(id)` does the same for build-once pieces when their state changes, and puts `Default` back on reset.
- Clamp: after placing, if `Design(rt)` is not fully inside `(0, 0, Canvas)`, shift it in by the overflow; the stored state is not changed (the piece returns to its spot when the screen is big enough again).

- [ ] **Step 1: Write the failing tests:**
  - `lay-apply`: for `hotbar`, set a state at anchor 7, offset `(-300, -40)`, scale 1.5, alpha 0.5; after one tick `Design(rt)` top-left equals `Anchors.TopLeft(...)` within 0.5 px, its `localScale.x` is 1.5, its group alpha 0.5. Remove the state: after one tick it is back at `Default` within 0.5 px.
  - `lay-ids`: with the inventory open and Minimal, `Layout.Pieces` contains every id in the list above except `abilities` (no EpicLoot in minimal-dev), `chest` and `build` (not opened); each has a non-empty label.
  - `lay-clamp`: state for `minimap` at anchor 2, offset `(+400, 0)` (off the right edge); after a tick its design rect is inside the canvas; the stored offset is still `+400`.
  - `lay-cost`: with Layout mode off and no states, the `cost:` log line's `layout` share stays under 0.05 ms (read the next cost line).
- [ ] **Step 2: Run them.** Expected: FAIL.
- [ ] **Step 3: Implement `Layout` and add the `Apply` calls** listed above. Inventory windows: `InventoryStyle.Layout()` calls `Apply("inventory", _frame, k)` after `PlaceFrame`, and `Apply` for crafting / pages / tabs after their `Place` / `PlaceBy`. The grid: `PlaceGrid` places the vanilla grid relative to `_frame` after the frame's final position (move the `PlaceGrid()` call after the `Apply`).
- [ ] **Step 4: Run them.** Expected: PASS. Then screenshot (`asis`) with no states: identical to before (compare with a shot taken before this task).
- [ ] **Step 5: Commit** "Layout: pieces and Apply (owners place, Layout overrides)".

### Task 3: Layout mode on and off, movers, drag and snap

**Files:**
- Create: `Layout/LayoutMode.cs` (toggle, overlay, movers, drag, snap, input)
- Modify: `Menus/ConfigPage.cs` (button in the nav, under the sections, above Back: "Layout mode"; disabled text with Classic), `Core/Typing.cs` (`TextVisible` and `ChatFocus` true while `LayoutMode.On`), `Core/Plugin.cs` (tick and unload)

**Interfaces:**
- Consumes: Tasks 1–2.
- Produces: `static class LayoutMode { static bool On; static void Enter(); static void Exit(); static string Selected; static void Tick(); static void Esc(); }` (`Tick` calls `Esc()` on the Esc key; the test calls it directly); `static class Snap { static Vector2 Move(Rect moving, Vector2 wantedTopLeft, IEnumerable<Rect> others, bool grid, int gridSize, bool pieces, Vector2 canvas); }` (8 px threshold; edges to edges and edge to canvas edge and centre lines; grid applies to the top-left).
- Enter: closes the settings page, `LayoutStore.Push()` once, builds the overlay under `Root.Canvas` as last sibling (`jatify-layout`), calls every piece's `Sample(true)`. Exit: `Sample(false)`, `LayoutStore.Save()`, destroys the overlay.
- Mover: a transparent image per piece, matched to `Layout.Design(piece.Rt)` each frame while on, a 1 px accent outline, the label in mono 10 on hover; drag moves the piece: `LayoutStore.Set(Anchors.From(id, snapped rect, Canvas))` keeping the piece's scale, alpha, order and off, then `Reapply`. A click without movement (under 4 px) selects it (Task 4's card). `LayoutStore.Push()` on drag start.
- Input: while on, game input is blocked (Typing patch) and the cursor is free; Esc exits Layout mode only. Valheim's own Esc handling (InventoryGui closing, the pause menu) must not also fire that frame: block it the way the update wizard does, and prove it with `lay-esc` plus one real Esc press in a screenshot run.

- [ ] **Step 1: Write the failing tests:**
  - `lay-snap`: `Snap.Move` with a 100×40 rect wanted at `(203, 101)`, grid 16 on, pieces off gives `(208, 96)`; with an `other` rect `(310, 100, 50, 50)`, grid off, pieces on, wanted `(207, 300)` gives `x == 210` (its right edge meets the other's left edge); wanted `(500, 500)` with nothing within 8 px is unchanged.
  - `lay-drag`: `LayoutMode.Enter()`, simulate a drag on the `hotbar` mover by `(+120, -80)` (call the mover's drag handler with synthetic `PointerEventData`), Exit; the stored state for `hotbar` resolves to the dragged position within the snap; re-entering and `Undo` restores the previous one.
  - `lay-esc`: inventory open, Enter, then `LayoutMode.Esc()` → `LayoutMode.On == false`, `InventoryGui.IsVisible() == true`, `Menu.IsVisible() == false`.
  - `lay-input`: while on, `TextInput.IsVisible()` is true (game input blocked); after Exit, false.
  - `lay-unload`: Enter, then `tools/dev.sh` (hot reload); after it, `TextInput.IsVisible()` is false and no `jatify-layout` node exists.
- [ ] **Step 2: Run them.** Expected: FAIL.
- [ ] **Step 3: Implement** `LayoutMode`, `Snap`, the ConfigPage button and the Typing / Plugin hooks.
- [ ] **Step 4: Run them.** Expected: PASS. Screenshot Layout mode on (`asis`) for the user.
- [ ] **Step 5: Commit** "Layout mode: movers, drag, grid and edge snapping".

### Task 4: The piece card

**Files:**
- Create: `Layout/PieceCard.cs`
- Modify: `Layout/LayoutMode.cs` (open on select, arrow keys)

**Interfaces:**
- Consumes: Tasks 1–3.
- Produces: `sealed class PieceCard { PieceCard(Transform overlay, Piece p, ThemeData t); void Close(); }`; later plans add options by `PieceCard.Extra` (a `RectTransform` area under the common rows, empty in 1a).
- Card contents (Minimal panel style: glass, 12 px radius, no knots), placed beside the selected piece and kept on screen: title (the label), **Scale** slider 0.5–2.0 (step 0.05), **Opacity** slider 0.1–1.0 (step 0.05), **Front / Back** buttons (move `order` among pieces with the same parent; applied with `SetSiblingIndex`; both disabled when the piece has no sibling piece), **X / Y** fields (the design top-left, whole pixels, applied on Enter or focus loss), **Reset** (removes the state), **Hide** (sets `off`).
- Arrow keys nudge the selected piece 1 px (Shift: 10 px), snapping off for nudges. Each slider drag, button press, field change or nudge burst pushes one undo step.

- [ ] **Step 1: Write the failing tests:**
  - `lay-card`: select `minimap`; set Scale 1.5 and Opacity 0.4 through the sliders' `onValueChanged`; the state has `scale 1.5`, `alpha 0.4`; the piece shows them after a tick. Type `X 100` / `Y 200`: its design top-left is `(100, 200)`.
  - `lay-nudge`: select `hotbar`, three Right presses and one Shift+Down: top-left moved `(+3, +10)`; one `Undo` puts it back where it was before the nudges (one step for the burst).
  - `lay-order`: `vitals` and `hotbar` share a parent; Front on `vitals` gives it the higher sibling index; Front / Back are disabled for `minimap` if it has no sibling piece.
  - `lay-floor`: Opacity can't go below 0.1 (slider min), and in Layout mode the piece's group alpha is at least 0.35.
- [ ] **Step 2: Run them.** Expected: FAIL.
- [ ] **Step 3: Implement `PieceCard`** and the key handling.
- [ ] **Step 4: Run them.** Expected: PASS. Screenshot the card open.
- [ ] **Step 5: Commit** "Layout mode: the piece card".

### Task 5: The layout panel and toolbar

**Files:**
- Create: `Layout/LayoutPanel.cs`
- Modify: `Layout/LayoutMode.cs`

**Interfaces:**
- Consumes: Tasks 1–4.
- Produces: `sealed class LayoutPanel { LayoutPanel(Transform overlay, ThemeData t); void Refresh(); }`.
- The toolbar, top centre (where the tab row sits; the tab row's mover sits under it): **Grid** on / off, grid size **8 / 16 / 32**, **Snap to pieces** on / off, **Undo**, **Reset all** (asks once: "Put every piece back where Minimal has it?"), **Done**. Grid lines draw over the screen while Grid is on (one texture, not one image per line).
- The panel, right side, scrolling list of every piece by label with an on / off switch; clicking a label selects the piece (card opens). Off pieces stay listed; switching on restores them with their last state.

- [ ] **Step 1: Write the failing tests:**
  - `lay-panel`: the panel lists exactly `Layout.Pieces`' labels; switching `compass` off sets its state `off` and its group alpha to the Layout-mode ghost (0.35) while on, 0 after Exit; switching it back on restores alpha 1.
  - `lay-ghost`: a piece switched off and with opacity 0.1 is still listed and still has a mover while Layout mode is on.
  - `lay-resetall`: with three states set, Reset all → `LayoutStore.Data.pieces` empty and every piece at its `Default` after a tick; `Undo` brings the three back.
  - `lay-grid`: grid size 32 then a drag snaps the top-left to multiples of 32; the toolbar's state is saved in `LayoutData` (`grid`, `gridSize`, `snapPieces`).
- [ ] **Step 2: Run them.** Expected: FAIL.
- [ ] **Step 3: Implement** the panel, toolbar and grid texture.
- [ ] **Step 4: Run them.** Expected: PASS. Screenshot for the user.
- [ ] **Step 5: Commit** "Layout mode: panel, toolbar, grid, undo and resets".

### Task 6: Samples for absent pieces

**Files:**
- Modify: `Hud/EnemyBars.cs` (boss), `Hud/MountFrame.cs`, `Hud/HudView.cs` (buffs), `Hud/MinimalDock.cs` (food pips)

**Interfaces:**
- Consumes: `Piece.Sample` from Task 2 (each owner sets it when it calls `Apply` the first time, through `Layout.SampleFor(string id, Action<bool> sample)`).
- Samples (Minimal styles, static data, nothing touches the player or the world): boss bar "The Elder" at 70 %; mount frame "Lox" with full health and stamina; buffs: Rested, Wet and one food-style buff with times; food pips: three foods (Cooked meat, Queens jam, Carrot soup icons) with time lines at 80 / 50 / 20 %. A sample shows only while Layout mode is on and only while the real thing is absent.

- [ ] **Step 1: Write the failing test** `lay-samples`: with no boss, no mount, no buffs and no food, Enter → `boss`, `mount`, `buffs` and the vitals' food pips are visible with non-empty contents; Exit → all four hidden again; with a real buff active, the buffs piece shows the real one, not the sample.
- [ ] **Step 2: Run it.** Expected: FAIL.
- [ ] **Step 3: Implement the four samples.**
- [ ] **Step 4: Run it.** Expected: PASS. Screenshot Layout mode with samples.
- [ ] **Step 5: Commit** "Layout mode: samples for the boss bar, mount, buffs and food".

### Task 7: Whole-branch check

- [ ] Run every `lay-*` and `MIN` test; all PASS.
- [ ] Resolution check: with states set, switch the game to 1280×720 and 2560×1080 (Valheim's own setting through the TitleDrive harness or `Screen.SetResolution` in a dev command); screenshot each; every piece on screen, bottom-anchored pieces still at the bottom.
- [ ] Peak RSS and cost: a 10-minute session with Layout mode toggled 20 times; the `cost:` lines with it off match the pre-branch numbers; RSS flat (no growth across toggles).
- [ ] Show the user the screenshots; they decide what's next (1b or fixes). No release steps.
