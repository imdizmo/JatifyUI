# Piece Options and Action Bars Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every Layout piece can carry its own saved options, shown in the options window and the piece card, and the action bars are rebuilt on one shared bar component that uses them, with a public API for other mods' bars.

**Architecture:** `PieceState` gains a small key/value bag saved with the layout (format `v2`, `v1` still reads). A piece declares its options when it registers; the options window and piece card draw them from that declaration. A new `Bar` class lays out N slots from a bar's options and replaces the hand-built rows in `Hud/MinimalDock.cs`; `Look.AddBar` registers a bar from outside through the same class.

**Tech Stack:** C# net472, BepInEx 5, Harmony, Unity UI, TextMeshPro. No new dependencies.

**Spec:** `docs/superpowers/specs/2026-11-27-layout-customisation-design.md`. This plan covers its steps 1 and 2 only. Steps 3 to 8 (health bars, top row and window style, buffs/minimap/compass/nameplates, fonts, presets with import/export, removing Classic) each get their own plan when reached, written against the code as it then stands.

## Global Constraints

- Branch `release/next`, local only. Commit after each task with the trailer `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`. Do not push.
- `Dev/` is gitignored: test code lives there and is not committed.
- Build and hot-reload: `~/.cache/jatify/scratch/minrun/build.sh "$PWD" pov-test` (prints compile errors; "Build succeeded." then "dropped into …/scripts"). Wait 10 s after it before sending a command.
- Run a dev test: `~/.cache/jatify/scratch/req.sh pov-test <command> "LAY" 10`. A test logs exactly one line `LAY <command>: PASS` or `LAY <command>: FAIL <why>` (see `Dev/LayoutTest.cs`, `Report`).
- The game must be running: `tools/play.sh pov-test` (character `povonly`, world Povtest). Never load the user's real character. If the user is at the keyboard in the game, do not open or close their inventory from a test without asking.
- Never put code on the same line after a `//` comment. After a scripted edit, grep the touched lines for `//.*;` and read the result.
- Slots are only drawn differently. No option or test may move an item between inventory cells, and a slot holding an item is never hidden.
- Food and Meads slots are filled by the player only.
- Memory stays flat: reuse slot objects, build nothing per frame. Hot reload keeps objects of the previous load alive, so a rebuilt bar creates its own sprites and font references.
- Until the spec's step 8, the Classic look keeps its own HUD (`Hud/HudView.cs` bars). The new bars run when `Cfg.Minimal` is true.
- All layout numbers are design pixels on a 1920x1080 canvas, y down.

## Review Focus

1. A layout saved by today's build (`v1|…`, 8 fields per piece) must load with every piece where it was. Test in Task 1.
2. A damaged or hand-edited option (unknown key, `NaN`, a value far outside its limits, 500 options on one piece) must fall back to the default or be dropped, never throw. Tests in Tasks 1 and 2.
3. An option that would hide or shrink a bar must never make a held item unreachable: "Hide empty slots" keeps every filled slot, and fewer columns means more rows, not fewer slots. Test in Task 6.
4. Another mod calling `Look.AddBar` at a bad moment: before the HUD exists, twice with one id, with 0 or 500 slots, or with a callback that throws. Expected: false or a clamped bar, a single warning in the log, our HUD unharmed. Test in Task 7.
5. After a hot reload, and after a setting change rebuilds the HUD inside Layout mode, each bar exists once, its piece is registered once, and slot icons are not blank. Test in Task 5.

---

## File Structure

| File | Responsibility |
|---|---|
| `Layout/LayoutData.cs` (modify) | `PieceState.opts`; write `v2`; read `v1` and `v2` |
| `Layout/PieceOptions.cs` (create) | `OptKind`, `PieceOption`, the per-piece declarations, `Layout.Opt` / `SetOpt` / `ResetOpts`, the debounced rebuild |
| `Layout/Layout.cs` (modify) | `Apply` no longer returns in Classic |
| `Layout/OptionRows.cs` (create) | Draws one piece's declared options into a parent; used by the window and the card |
| `Layout/LayoutOptions.cs`, `Layout/PieceCard.cs` (modify) | Call `OptionRows` |
| `Hud/Bar.cs` (create) | The bar component: declared options, `Cells`, slot objects, panel, behaviours |
| `Hud/MinimalDock.cs` (modify) | Hotbar, tools, food, meads and quiver become `Bar` instances |
| `Core/Look.cs` (modify) | `AddBar`, `RemoveBar`, `BarSlot` |
| `Inventory/Pov.cs` (modify) | Registers `pov-arrows` through `Look.AddBar`; its tools, food and potions sit on our bars |
| `Dev/LayoutTest.cs` (modify, not committed) | One test command per task |

---

### Task 1: Options saved with the layout

**Files:**
- Modify: `Layout/LayoutData.cs`
- Test: `Dev/LayoutTest.cs`

**Interfaces:**
- Produces: `PieceState.opts` (`Dictionary<string, float>`, never null); `PieceState.Copy()` copies it deeply; `LayoutData.Write()` returns `v2|…`; `LayoutData.Read(string)` accepts `v1` and `v2`.

Format: unchanged except the prefix `v2` and, per piece, optional fields after the eighth, each `key=value`. A key is 1 to 24 characters of `a-z0-9`. A value is a float written with `F` (invariant, `0.##`). At most 32 options per piece. `Read` returns null (whole layout rejected, as today) for a malformed key, an unparsable or NaN/infinite value, or more than 32 options; an unknown key is kept, since `Read` does not know the declarations.

- [ ] **Step 1: Write the failing test `lay-opt-store`**

```csharp
case "lay-opt-store":
{
    var d = new LayoutData(); var s = Anchors.From("hotbar", new Rect(731, 1000, 458, 52), new Vector2(1920, 1080));
    s.opts["cols"] = 4f; s.opts["gap"] = 6.5f; d.pieces.Add(s);
    var text = d.Write(); var back = LayoutData.Read(text);
    if (!text.StartsWith("v2|")) bad.Add("prefix " + text.Substring(0, 3));
    if (back == null || back.pieces.Count != 1) bad.Add("round trip lost the piece");
    else { var o = back.pieces[0].opts; if (o.Count != 2 || !Near(o["cols"], 4f) || !Near(o["gap"], 6.5f)) bad.Add("opts " + o.Count); }
    var old = LayoutData.Read("v1|1|16|1|hotbar,7,0,-28,1,1,0,0");
    if (old == null || old.pieces.Count != 1 || old.pieces[0].opts == null || old.pieces[0].opts.Count != 0 || !Near(old.pieces[0].y, -28f)) bad.Add("v1 did not read");
    foreach (var broken in new[] { "v2|1|16|1|hotbar,7,0,-28,1,1,0,0,Cols=4", "v2|1|16|1|hotbar,7,0,-28,1,1,0,0,cols=NaN", "v2|1|16|1|hotbar,7,0,-28,1,1,0,0,cols", "v2|1|16|1|hotbar,7,0,-28,1,1,0,0," + string.Join(",", Enumerable.Range(0, 33).Select(i => "k" + i + "=1")) })
        if (LayoutData.Read(broken) != null) bad.Add("accepted: " + broken.Substring(0, 60));
    var c = s.Copy(); c.opts["cols"] = 2f; if (!Near(s.opts["cols"], 4f)) bad.Add("Copy shares opts");
    Report(what, bad); return true;
}
```

- [ ] **Step 2: Build, run `lay-opt-store`, expect a compile error on `opts`**
- [ ] **Step 3: Implement** `public Dictionary<string, float> opts = new Dictionary<string, float>();` on `PieceState`, the deep `Copy()`, and the `v2` write and read described above.
- [ ] **Step 4: Run `lay-opt-store`** — expected `LAY lay-opt-store: PASS`. Also run the existing `lay-anchor` and `lay-store` tests; both PASS.
- [ ] **Step 5: Commit** `Layout: pieces can save options (v2 layout format, v1 still reads)`

---

### Task 2: Declaring, reading and setting options

**Files:**
- Create: `Layout/PieceOptions.cs`
- Modify: `Layout/Layout.cs` (`Unload` clears the declarations), `Layout/LayoutOptions.cs` (its private `Changed`/`Tick`/`_rebuildAt` move out), `Layout/LayoutMode.cs` (calls `Layout.TickRebuild()`)
- Test: `Dev/LayoutTest.cs`

**Interfaces:**
- Consumes: `PieceState.opts` (Task 1); `Plugin.Instance.Rebuild()`; `LayoutStore.Get/Set/Push/Save`.
- Produces, all in `namespace Jatify.UI`:

```csharp
internal enum OptKind { Switch, Whole, Slide, Choice }
internal sealed class PieceOption
{
    internal string Key, Label; internal OptKind Kind; internal float Def, Min, Max; internal string[] Choices;
    internal static PieceOption Switch(string key, string label, bool def);
    internal static PieceOption Whole(string key, string label, int def, int min, int max);
    internal static PieceOption Slide(string key, string label, float def, float min, float max);
    internal static PieceOption Choice(string key, string label, int def, params string[] choices);
}
// partial additions to static class Layout
internal static void Options(string id, params PieceOption[] options);   // replaces any earlier declaration for id
internal static IReadOnlyList<PieceOption> OptionsOf(string id);          // empty list when none
internal static float Opt(string id, string key);                         // saved value clamped to the declaration, else Def; 0 when undeclared
internal static bool On(string id, string key);                           // Opt != 0
internal static void SetOpt(string id, string key, float value);          // clamps, rounds Whole/Choice/Switch, stores, saves, schedules the rebuild
internal static void ResetOpts(string id);                                // drops every saved option of the piece
internal static void TickRebuild();                                        // the debounce: 0.25 s after the last SetOpt, held while the mouse is down
```

Rules: `SetOpt` to the default value removes the key (a layout only stores what differs). `SetOpt` on a piece with no `PieceState` yet creates one from the piece's current rect with `Anchors.From(id, Layout.Design(rt), Layout.Canvas)`, so setting an option never moves the piece. `SetOpt` pushes one undo step (`LayoutStore.Push()`) per change, except while the mouse is down, where only the first change of the drag pushes. `LayoutOptions` and `PieceCard`'s existing "Reset this piece" also calls `ResetOpts`.

- [ ] **Step 1: Write the failing test `lay-opt-api`**

```csharp
case "lay-opt-api":
{
    Layout.Options("t-opt", PieceOption.Whole("cols", "Columns", 8, 1, 8), PieceOption.Slide("gap", "Spacing", 6f, 0f, 24f), PieceOption.Switch("panel", "Back panel", false), PieceOption.Choice("grow", "Grows", 0, "Right", "Left"));
    LayoutStore.Remove("t-opt");
    if (!Near(Layout.Opt("t-opt", "cols"), 8f) || Layout.On("t-opt", "panel")) bad.Add("defaults");
    LayoutStore.Set(new PieceState { id = "t-opt", anchor = 4 });
    Layout.SetOpt("t-opt", "cols", 99f); if (!Near(Layout.Opt("t-opt", "cols"), 8f)) bad.Add("not clamped high");
    Layout.SetOpt("t-opt", "cols", 3.6f); if (!Near(Layout.Opt("t-opt", "cols"), 4f)) bad.Add("Whole not rounded");
    Layout.SetOpt("t-opt", "gap", float.NaN); if (!Near(Layout.Opt("t-opt", "gap"), 6f)) bad.Add("NaN kept");
    LayoutStore.Get("t-opt").opts["gap"] = 9000f; if (!Near(Layout.Opt("t-opt", "gap"), 24f)) bad.Add("saved value not clamped on read");
    LayoutStore.Get("t-opt").opts["nosuch"] = 1f; if (!Near(Layout.Opt("t-opt", "nosuch"), 0f)) bad.Add("undeclared key");
    Layout.SetOpt("t-opt", "cols", 8f); if (LayoutStore.Get("t-opt").opts.ContainsKey("cols")) bad.Add("default stored");
    Layout.SetOpt("t-opt", "panel", 1f); LayoutStore.Undo(); if (Layout.On("t-opt", "panel")) bad.Add("undo");
    Layout.SetOpt("t-opt", "grow", 1f); Layout.ResetOpts("t-opt"); if (LayoutStore.Get("t-opt").opts.Count != 0) bad.Add("reset");
    LayoutStore.Remove("t-opt"); Layout.Options("t-opt"); Report(what, bad); return true;
}
```

- [ ] **Step 2: Build, expect compile errors on `PieceOption` and `Layout.Options`**
- [ ] **Step 3: Implement `Layout/PieceOptions.cs`** as `internal static partial class Layout` (make the class in `Layout/Layout.cs` `partial`). Move the debounce out of `LayoutOptions` into `Layout.TickRebuild()` and have `LayoutOptions`'s config-setting widgets call a new `internal static void Layout.Changed()` that only schedules the rebuild.
- [ ] **Step 4: Run `lay-opt-api`** — expected PASS. Run `lay-rebuild` — expected `PASS still on`.
- [ ] **Step 5: Commit** `Layout: pieces declare options; Opt, SetOpt, ResetOpts with undo and a debounced rebuild`

---

### Task 3: Layout works in both looks

**Files:**
- Modify: `Layout/Layout.cs` (`Apply`: remove the `if (!Cfg.Minimal) return;` guard), and wherever Layout mode's entry (key and tab) is hidden in Classic
- Test: `Dev/LayoutTest.cs`

**Interfaces:**
- Produces: `Layout.Apply` registers and places a piece in either look. A piece with no saved state is left exactly where its owner put it (already true of `Place`).

- [ ] **Step 1: Write the failing test `lay-classic`.** It records `Layout.Design` of the minimap frame, the compass and the inventory frame in Classic with no saved layout (`LayoutStore.Clear()` on a copy: push an undo step first and `LayoutStore.Undo()` at the end), calls `Plugin.Instance.Rebuild()`, and asserts: each rect is unchanged within 0.5 px; `Layout.Pieces` contains `nameplates`; `LayoutMode.Enter()` sets `LayoutMode.On`. It switches `Cfg.Look` to Classic at the start and back to its previous value at the end, in a `try/finally`.
- [ ] **Step 2: Run it, expect FAIL** (`nameplates` not registered in Classic).
- [ ] **Step 3: Remove the guard.** Read every caller of `Layout.Apply` that runs in Classic (`grep -n "Layout.Apply" -r --include=*.cs .`) and check none passes a rect whose owner re-places it each frame without `holder:false`; fix any that does by passing `holder:false`.
- [ ] **Step 4: Run `lay-classic`** — expected PASS. Take one `asis` screenshot in Classic and compare by eye with one taken before the change: no piece moved.
- [ ] **Step 5: Commit** `Layout: pieces register and place in the Classic look too`

---

### Task 4: Options drawn from the declaration

**Files:**
- Create: `Layout/OptionRows.cs`
- Modify: `Layout/LayoutOptions.cs` (a piece's section draws its options after Size and Opacity), `Layout/PieceCard.cs` (the card grows by the rows' height)
- Test: `Dev/LayoutTest.cs`

**Interfaces:**
- Consumes: `Layout.OptionsOf`, `Layout.Opt`, `Layout.SetOpt` (Task 2).
- Produces:

```csharp
internal static class OptionRows
{
    // draws one row per declared option of the piece under parent, starting at y; returns the y after the last row.
    // Row height 30. Switch: a check box. Whole and Slide: a slider with the value at its right (Whole shows no decimals).
    // Choice: a button that cycles the choices. Every widget calls Layout.SetOpt and then onChanged.
    internal static float Draw(RectTransform parent, ThemeData t, string pieceId, float y, float width, Action onChanged);
    internal const float Row = 30f;
}
```

`LayoutOptions` keeps its own `Check`/`Slide` for config settings; `OptionRows` builds its widgets with the same `Kit` calls so both look alike. Do not merge the two in this task.

- [ ] **Step 1: Write the failing test `lay-opt-ui`.** Declare `t-opt` with the four options of Task 2, give it a `PieceState`, build a throwaway parent under `Root.Canvas`, call `OptionRows.Draw(parent, theme, "t-opt", 0f, 400f, () => changed++)`. Assert: the return value is `4 * OptionRows.Row`; the parent has one `Toggle`, two `Slider`s and one `Button` among its descendants; setting the `Toggle`'s `isOn = true` makes `Layout.On("t-opt", "panel")` true and `changed == 1`; setting the first `Slider`'s `value = 2` makes `Layout.Opt("t-opt", "cols") == 2`. Destroy the parent, remove the state and the declaration.
- [ ] **Step 2: Build, expect a compile error on `OptionRows`**
- [ ] **Step 3: Implement `OptionRows.Draw`, then call it** from `LayoutOptions.Fill` (per piece, after its Opacity slider, `onChanged` = nothing: the debounced rebuild refreshes) and from `PieceCard` (after its own Opacity row; the card's height becomes its current height plus the returned rows).
- [ ] **Step 4: Run `lay-opt-ui`** — expected PASS. Run `lay-options` and `lay-card` — both PASS.
- [ ] **Step 5: Commit** `Layout options and the piece card draw a piece's declared options`

---

### Task 5: The bar component

**Files:**
- Create: `Hud/Bar.cs`
- Test: `Dev/LayoutTest.cs`

**Interfaces:**
- Consumes: `Layout.Options`, `Layout.Opt`, `Layout.On`, `Layout.Apply`.
- Produces:

```csharp
internal sealed class Bar
{
    // registers the piece (Layout.Apply(id, Root, 1f)) and declares its options; held: the bar can be "shown only while its key is held"
    internal Bar(RectTransform parent, ThemeData t, string id, string label, int slots, bool held = false);
    internal readonly string Id; internal RectTransform Root { get; }
    internal int Count { get; }
    internal RectTransform Slot(int i);                    // null when out of range
    internal void Fill(int i, Sprite icon, string count, string key, float durability, bool selected);   // durability < 0: no bar
    internal void Clear(int i);                            // an empty slot
    internal bool Filled(int i);
    internal void Tick(bool keyHeld, bool layoutMode);     // applies hideEmpty / heldOnly; call once per frame from the owner
    internal void Destroy();
    // the layout rule, pure: top-left of each shown cell inside the bar's rect, and the rect's size
    internal static Vector2[] Cells(int shown, int cols, float slot, float gap, out Vector2 size);
}
```

Options declared for every bar, with these keys, defaults and limits (defaults reproduce today's Minimal hotbar: 52 px slots, 6 px apart, one row, no panel):

| Key | Label | Kind | Default | Limits |
|---|---|---|---|---|
| `cols` | Columns | Whole | slot count | 1 to slot count |
| `slot` | Slot size | Slide | 52 | 32 to 80 |
| `gap` | Spacing | Slide | 6 | 0 to 24 |
| `panel` | Back panel | Switch | off | |
| `panelalpha` | Panel opacity | Slide | 1 | 0.1 to 1 |
| `panelpad` | Panel size | Slide | 8 | 0 to 24 |
| `text` | Text size | Slide | 11 | 8 to 20 |
| `hideempty` | Hide empty slots | Switch | off | |
| `heldonly` | Show only while its key is held | Switch | off; declared only when `held` | |

`Cells`: row-major, `rows = ceil(shown / cols)`, cell `i` at `((i % cols) * (slot + gap), (i / cols) * (slot + gap))`, `size = (cols * slot + (cols - 1) * gap, rows * slot + (rows - 1) * gap)` with `cols` first clamped to `1..max(1, shown)`. A last row with fewer cells is left-aligned.

Behaviour: the bar's rect is always sized for all `Count` slots, so the piece does not jump as items come and go. With `hideempty` on, outside Layout mode, only filled slots are shown, laid out by `Cells(filledCount, …)` and centred in that rect. With `heldonly` on, outside Layout mode, the whole bar is hidden unless `keyHeld`, except that a filled slot's bar is never hidden while the inventory is open. In Layout mode every slot shows.

- [ ] **Step 1: Write the failing test `lay-bar-cells`**

```csharp
case "lay-bar-cells":
{
    var c = Bar.Cells(8, 8, 52f, 6f, out var size);
    if (!Near(size.x, 458f) || !Near(size.y, 52f) || !Near(c[7].x, 406f) || !Near(c[7].y, 0f)) bad.Add($"one row {size}");
    c = Bar.Cells(8, 4, 52f, 6f, out size);
    if (!Near(size.x, 226f) || !Near(size.y, 110f) || !Near(c[5].x, 58f) || !Near(c[5].y, 58f)) bad.Add($"two rows {size} {c[5]}");
    c = Bar.Cells(8, 1, 52f, 6f, out size);
    if (!Near(size.x, 52f) || !Near(size.y, 458f) || !Near(c[7].y, 406f)) bad.Add($"vertical {size}");
    c = Bar.Cells(5, 4, 46f, 0f, out size);
    if (c.Length != 5 || !Near(size.y, 92f) || !Near(c[4].x, 0f) || !Near(c[4].y, 46f)) bad.Add("ragged row");
    c = Bar.Cells(3, 99, 52f, 6f, out size); if (!Near(size.x, 168f)) bad.Add("cols above count");
    c = Bar.Cells(0, 0, 52f, 6f, out size); if (c.Length != 0) bad.Add("no slots");
    Report(what, bad); return true;
}
```

- [ ] **Step 2: Build, expect a compile error on `Bar`**
- [ ] **Step 3: Implement `Hud/Bar.cs`.** Take the slot's look (tile, icon, key label, count, durability line, selected mark) from the `Mini` class in `Hud/MinimalDock.cs`; the tile sprite and fonts are fetched in the constructor, never cached in statics.
- [ ] **Step 4: Write and run `lay-bar-build`.** It builds `new Bar(Root.Canvas rect, theme, "t-bar", "Test bar", 8)`, and asserts: `Layout.Pieces` has exactly one `t-bar`; `Layout.Design(bar.Root)` is 458 x 52; after `Layout.SetOpt("t-bar", "cols", 4)` and rebuilding the bar the same way it is 226 x 110 and `Slot(5)`'s top-left is (58, 58) inside the bar; with `hideempty` on and slots 1 and 6 filled, two slots are active after `Tick(false, false)` and all eight after `Tick(false, true)`; building it twice in a row without `Destroy()` in between still leaves one `t-bar` piece (hot reload); `Slot(3)`'s icon `Image.sprite` is the one passed to `Fill`. It destroys the bar and removes the state and declaration.
- [ ] **Step 5: Run `lay-bar-cells` and `lay-bar-build`** — both PASS.
- [ ] **Step 6: Commit** `Hud: a shared bar component laid out from its piece's options`

---

### Task 6: The five bars on the component

**Files:**
- Modify: `Hud/MinimalDock.cs` (hotbar, tools, food, meads rows and their `Mini`s; `PovBars`; the Alt-held and hide-empty code; the stand-in icons for Layout mode), `Inventory/SpecialRows.cs` only if a drop-target rect is read from the dock
- Test: `Dev/LayoutTest.cs`, `Dev/MinimalTest.cs`

**Interfaces:**
- Consumes: `Bar` (Task 5).
- Produces: `MinimalDock.BarOf(string id)` (`internal Bar`, null when absent) for the tests and for Task 7. Piece ids `hotbar`, `tools`, `food`, `meads`, `quiver`, unchanged for the first four so saved positions carry over.

Decisions:
- `hotbar`: 8 slots. `tools`: `SpecialRows.Shown(1)` slots, `held: true`. `food`: `SpecialRows.Shown(0)`. `meads`: `SpecialRows.Shown(2)`. `quiver`: the ExtraSlots ammo slots, built only when ExtraSlots provides them (take the source from `HudView.EsBars`); with none, no piece.
- Minimal's present behaviour becomes the options' values, seeded once per character the first time the new build loads it (a `jatify.bars` = `1` mark in the character's custom data): `hotbar.hideempty` on, `tools.heldonly` on. Everything else at its default.
- Default places are today's: hotbar centred at y 1000; tools and food/meads where `MinimalDock` puts them now. The code that re-places food, meads, power and abilities at the hotbar's ends is removed: each bar sits at its default place until the player moves it.
- The vitals still move up while the tools bar is showing only when neither `tools` nor `vitals` has a saved position.
- Dropping an item on a slot, using a slot by key, and the Path of Valheiman cell overlay (`HudCell.Pos`) read `Bar.Slot(i)`.
- A filled slot is never hidden: `hideempty` hides empty slots only, and `SpecialRows.Shown` is not changed by this task.

- [ ] **Step 1: Write the failing test `lay-bars`.** With the Minimal look and a cleared layout (undo step pushed first, restored at the end), assert: pieces `hotbar`, `tools`, `food`, `meads` each exist once; `MinimalDock.BarOf("hotbar").Count == 8`; `Layout.Design(hotbar.Root)` is 458 wide and centred on x 960 within 1 px at y 1000; after `Layout.SetOpt("hotbar", "cols", 4)` and `Plugin.Instance.Rebuild()` it is 226 x 110; after `Layout.SetOpt("tools", "cols", 1)` the tools bar is taller than wide; after `Layout.SetOpt("food", "slot", 64)` the food bar's first slot is 64 x 64; with `hotbar.panel` on, the bar has an active child named `Panel` whose rect is the bar's rect grown by `panelpad` on each side.
- [ ] **Step 2: Run it, expect FAIL** (`BarOf` missing).
- [ ] **Step 3: Convert the hotbar** to a `Bar`; build; run the existing Minimal tests that touch the bars (`hud-minimal`, `hud-count`, `drop-hud`, `rows-minimal`, `rows-keys` in `Dev/MinimalTest.cs`) and fix what they report.
- [ ] **Step 4: Convert tools, food and meads**, remove the attach code, add the once-per-character seed. Run `lay-bars`.
- [ ] **Step 5: Write and run `lay-bar-keep`** (Review Focus 3). It puts a known item in hotbar slot 7 (give the test character a Torch there through `Inventory.AddItem` at that cell, removed at the end), sets `hotbar.hideempty` on and `hotbar.cols` to 2, rebuilds, and asserts: slot 7's object is active and inside the screen; `BarOf("hotbar").Filled(6)`; the item is still at the same inventory cell; pressing the slot's key through `MinimalTest`'s key helper selects it. Then sets `tools.heldonly` on with an item in tools slot 1 and asserts the tools bar shows while the inventory is open.
- [ ] **Step 6: Build the quiver bar** from the ExtraSlots ammo slots. With ExtraSlots absent (profile `pov-test`), assert in `lay-bars` that no `quiver` piece exists. With it present (the `es-test` profile, if the user has one loaded; otherwise note it as not run), assert the piece exists with as many slots as ExtraSlots reports.
- [ ] **Step 7: Run every `lay-*` test and every test in `Dev/MinimalTest.cs`.** All PASS, or each FAIL is explained and either fixed or listed in the commit message as an expected change (the attach-to-the-hotbar tests are expected to go).
- [ ] **Step 8: Measure memory.** Note the game's RSS (`ps -o rss= -p <pid>`), run `lay-rebuild` 50 times in a loop with a 1 s pause, note it again: the growth is under 20 MB.
- [ ] **Step 9: Commit** `Hud: hotbar, tools, food, meads and quiver are bars with their own options`

---

### Task 7: The bar API, and Path of Valheiman on it

**Files:**
- Modify: `Core/Look.cs`, `Hud/MinimalDock.cs` (builds the registered bars with the others), `Inventory/Pov.cs` (`PovBars` use, `HudCell.Pos`)
- Test: `Dev/LayoutTest.cs`, `Dev/PovTest.cs`

**Interfaces:**
- Consumes: `Bar` (Task 5), `MinimalDock.BarOf` (Task 6).
- Produces, public, in `Jatify.UI.Look`, beside `AddStatusBar`:

```csharp
// A bar of `slots` slots that the player can place and shape like ours. item, key and use may be null: a mod that draws
// its own content on our slots passes null and uses BarSlot. Returns false (and logs one warning) for a null or empty id,
// an id of ours or one already registered, or slots < 1; slots above 16 are cut to 16.
public static bool AddBar(string id, string label, int slots, Func<int, ItemDrop.ItemData> item, Func<int, string> key, Action<int> use, int order);
public static void RemoveBar(string id);                       // nothing happens for an unknown id
public static RectTransform BarSlot(string id, int index);     // null until the HUD has built the bar, or out of range
```

Rules: a registration made before the HUD exists is kept and built with it; registrations survive `Root.Restyle`. A callback that throws is caught, logged once per bar, and treated as an empty slot. Registered bars are placed by default in a row above the hotbar, in `order`. The piece id is the `id` given.

Path of Valheiman: `Inventory/Pov.cs` registers `pov-arrows` (label "Arrows (Path of Valheiman)") with null callbacks and places PoV's arrow cells over `BarSlot("pov-arrows", i)`. Its tool cells go over our `tools` bar's slots, its food cells over `food`, its potion cells over `meads`; where PoV has more cells than our bar has slots, our bar is built with PoV's count while PoV is loaded. The `tools` and `food` pieces keep their ids, so saved positions apply.

- [ ] **Step 1: Write the failing test `lay-bar-api`** (Review Focus 4)

```csharp
case "lay-bar-api":
{
    if (Look.AddBar(null, "x", 4, null, null, null, 0) || Look.AddBar("", "x", 4, null, null, null, 0)) bad.Add("empty id accepted");
    if (Look.AddBar("hotbar", "x", 4, null, null, null, 0)) bad.Add("our id accepted");
    if (Look.AddBar("t-api", "x", 0, null, null, null, 0)) bad.Add("0 slots accepted");
    if (!Look.AddBar("t-api", "Test API bar", 500, i => throw new System.Exception("boom"), null, null, 0)) bad.Add("valid bar refused");
    if (Look.AddBar("t-api", "again", 4, null, null, null, 0)) bad.Add("same id twice");
    Plugin.Instance.Rebuild();
    var bar = MinimalDock.BarOf("t-api");
    if (bar == null || bar.Count != 16) bad.Add("not built or not cut to 16");
    if (Look.BarSlot("t-api", 15) == null || Look.BarSlot("t-api", 16) != null) bad.Add("BarSlot range");
    if (Layout.Pieces.Count(p => p.Id == "t-api") != 1 || Layout.OptionsOf("t-api").Count == 0) bad.Add("piece or options");
    if (MinimalDock.BarOf("hotbar") == null) bad.Add("our HUD harmed by a throwing callback");
    Look.RemoveBar("t-api"); Look.RemoveBar("nosuch"); Plugin.Instance.Rebuild();
    if (MinimalDock.BarOf("t-api") != null || Layout.Pieces.Any(p => p.Id == "t-api")) bad.Add("not removed");
    Report(what, bad); return true;
}
```

- [ ] **Step 2: Build, expect a compile error on `Look.AddBar`**
- [ ] **Step 3: Implement the three methods and the building of registered bars.** Run `lay-bar-api` — expected PASS, with exactly one warning line about the throwing callback in the log.
- [ ] **Step 4: Write the failing test `pov-bars`** in `Dev/PovTest.cs`. With PoV loaded and its arrow cells unlocked (`pov-unlock`): piece `pov-arrows` exists; for each PoV arrow cell, its world-corner centre is within 2 px of `Look.BarSlot("pov-arrows", i)`'s; the same for PoV's tool cells against `MinimalDock.BarOf("tools").Slot(i)`, food against `food`, potions against `meads`; after `Layout.SetOpt("pov-arrows", "cols", 1)` and a rebuild the cells still match.
- [ ] **Step 5: Move Path of Valheiman onto it** and remove `MinimalDock.PovBars`' own rows. Run `pov-bars` — expected PASS. Run `pov-cells` — PASS.
- [ ] **Step 6: Screenshot** (`shot.sh pov-test asis bars-pov`) in play and in Layout mode; read both: every PoV cell sits on a slot, no bar is doubled, names on the movers read "Hotbar", "Tools (Alt)", "Food slots", "Meads", "Arrows (Path of Valheiman)".
- [ ] **Step 7: Document the API** in `README.md`'s `Jatify.UI.Look` table (the row after `AddStatusBar`, line 401): the three signatures in one row, and a five-line example under the table.
- [ ] **Step 8: Commit** `Look.AddBar: other mods register bars; Path of Valheiman's arrows use it`

---

### Task 8: Show the user

- [ ] **Step 1:** Run every test in `Dev/LayoutTest.cs`, `Dev/MinimalTest.cs` and `Dev/PovTest.cs` once more (not `pov-max`: it freezes the game for minutes) and list the results.
- [ ] **Step 2:** Leave the game in the Minimal look with Layout mode open and the options window on "Action bars".
- [ ] **Step 3:** Tell the user what to try (columns, slot size, spacing, back panel, hide empty slots, the Alt-only switch on tools), what was not tested (the quiver bar if no ExtraSlots profile was run; clicking the widgets by hand), and that the next plan is the spec's step 3, the health bars.
