# One customisable UI: remaining steps (3 to 8) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Finish the design: health bars, top row and window style, buffs/minimap/compass/nameplates options, fonts, presets with import/export, and Classic as a preset.

**Architecture:** Every part declares its options with `Layout.Options` (plan 1) and is rebuilt by `Plugin.Rebuild()` when one changes. Parts that were chosen by `Cfg.Minimal` read a piece option instead, so the look setting ends as nothing more than the name of the preset last loaded.

**Tech Stack:** C# net472, BepInEx 5, Harmony, Unity UI, TextMeshPro.

**Spec:** `docs/superpowers/specs/2026-11-27-layout-customisation-design.md`. The user asked for all steps built back to back and one review at the end.

## Global Constraints

Those of `2026-11-27-piece-options-and-bars.md`, unchanged: local commits on `release/next` with the co-author trailer; tests in gitignored `Dev/`, one `LAY <name>: PASS|FAIL` line each, run through `req.sh` on a hidden game (`HEADLESS=1 MEM=8G tools/play.sh <profile>`); no code after a `//` comment on a line; nothing moves an item; memory flat; design pixels on 1920x1080, y down.

## Review Focus

1. A character with no saved options sees the same Minimal screen as before each task (defaults reproduce today).
2. A vertical or very short health bar, or one with numbers off, must not throw or draw outside its piece.
3. An imported string that is truncated, from a newer version, or 1 MB long changes nothing and says why.
4. Loading a preset never moves an item and is one undo step.
5. A Classic character's first load after the update: its screen is the Classic preset, and its old Minimal-era layout is kept under a backup key.

---

### Task 3: Health, stamina, eitr

**Files:** Create `Hud/Vitals.cs`; modify `Hud/MinimalDock.cs` (vitals code moves out), `Layout/LayoutOptions.cs` (ids). Test `lay-vitals`.

**Interfaces — produces:**
```csharp
internal sealed class Vitals
{
    internal Vitals(Transform parent, ThemeData t, float x, float y);   // default top-left of the block
    internal void Tick(Player p, bool invOpen);
    internal void Gauges(List<float> ks);
    internal void Home(float x, float y);                                // the block's default place changed (tools bar up)
    internal RectTransform Root { get; }                                 // the "vitals" piece
    // pure: each meter's rect inside the block, and the block's size
    internal static Rect[] Rects(int meters, float len, float thick, bool vertical, bool numbers, out Vector2 size);
}
```
Pieces: `vitals` (the block, or health alone when split), `stamina`, `eitr`, `gauges` (the game's and other mods' gauges, as one piece, when split).
Options on `vitals`: `len` Length 400 (160..800), `thick` Thickness 1 (0.5..4, a multiplier of 6/4/4 px), `vertical` off, `flip` "Fill from the other end" off, `numbers` on, `text` 11.5 (8..20), `together` "Keep the bars together" on, `hideinv` "Hide with the inventory open" on. When split, `stamina`, `eitr` and `gauges` declare `len`, `thick`, `vertical`, `flip`, `numbers`, `text` of their own.
Defaults must give the block 400 x 62 at its present place.

**Test `lay-vitals`:** default `Layout.Design(vitals)` is 400 x 62; `Rects(3, 400, 1, false, true, …)` gives health at y 34 h 6, stamina y 46 h 4, eitr y 56 h 4; with `vertical` on the block is taller than wide and health's rect is 400 high; with `flip` the health fill is anchored to the far end; with `together` off pieces `stamina` and `eitr` exist with live rects and return to none when it is on again; `thick` 4 and `len` 160 with `numbers` off builds without an exception.

### Task 4: Top row and window style

**Files:** modify `Inventory/InventoryStyle.cs` (`MinTabs`), `Core/Settings.cs`, every `Cfg.Minimal` use inside `Inventory/`, `Crafting/`, `Pages/`, `Core/Knotwork.cs`, `Deeds/AchHud.cs`. Tests `lay-tabs`, `lay-window-style`.

**Interfaces — produces:** `Cfg.Compact` (`bool`): true for the Compact window style. Stored per character as option `style` (Choice: Compact, Roomy) on the `inventory` piece; until Task 8 it follows `Cfg.Minimal` when unset. Options on `tabs`: `show` Choice (Text, Icons, Both; default Text), `text` 13 (10..20), `icon` 18 (12..32), `gap` 18 (4..40). Entry order: saved in `LayoutData.tabOrder` (a list of entry names, written as one extra `|tabs:a;b;c` part), changed with up/down buttons in the options window; an entry not in the list goes last.

**Tests:** `lay-tabs`: with `show` Icons no entry's label is active and each has an active icon; with a saved order of the first two entries swapped their x order is swapped; an unknown name in the saved order is ignored. `lay-window-style`: with `style` Roomy and the Minimal HUD the Bag's slot is 60 px and the crafting list has its category chips; with Compact 50 px and none; both open without an exception.

### Task 5: Buffs, minimap, compass, nameplates

**Files:** modify `Hud/HudView.cs` (buff strips), `Hud/MinimapFrame.cs`, `Hud/Compass.cs`, `Hud/EnemyBars.cs`, `Core/Settings.cs`. Test `lay-parts`.

Options. `buffs`, `debuffs`: `size` 48 (24..80), `cols` 12 (1..24), `gap` 6 (0..24), `grow` Choice (Left, Right; default as today), `frame` off, `text` 11 (8..20). `food-pips`: `size` 24 (16..48). `minimap`: `size` 220 (140..400), `round` off, `card` off, `biome` on, `coords` on, `clock` on. `compass`: `width` 480 (240..1200), `band` off, `text` 12 (8..20). `nameplates`: `width` 1 (0.5..2), `height` 1 (0.5..3), `numbers` on, `ornaments` on, `text` 1 (0.6..1.6). The config entries `BuffFrames`, `MinimapPanel`, `CompassMinimal`, `NameplateScale`, `NameplateOrnaments`, `NameplateNumbers` and the three `PartStyle` settings stop being read in the Minimal HUD; they stay in the file for the Classic HUD until Task 8.

**Test `lay-parts`:** each option set to a non-default value changes the measured thing (buff icon rect 64; minimap root 300 wide; compass root 800 wide; nameplate template bar width doubled) and the defaults measure as before the task.

### Task 6: Fonts

**Files:** modify `Core/Fonts.cs`, `Core/Kit.cs` (`Kit.Text`), `Core/Theme.cs` (`ThemeData.font`, `ThemeData.textScale`), `Layout/LayoutOptions.cs` (General). Test `lay-font`.

`ThemeData.font`: "Jatify" (default), "Norse", "Serif". `ThemeData.textScale` 1 (0.8..1.4). `Kit.Text` multiplies its size by `textScale` and swaps `Fonts.Medium`/`Bold` for the chosen face; `Fonts.Mono` and titles in `Fonts.Norse` are left alone. Per installation (`theme.json`), not in presets.

**Test `lay-font`:** with `textScale` 1.2 a text made by `Kit.Text(…, 10f, …)` has size 12; with font "Serif" its font is `Fonts.Lore`; a `Fonts.Mono` text keeps its font; defaults give 10 and `Fonts.Medium`.

### Task 7: Presets, import, export

**Files:** Create `Layout/Presets.cs`; modify `Layout/LayoutOptions.cs` (General), `Layout/LayoutData.cs`. Test `lay-preset`.

```csharp
internal static class Presets
{
    internal static readonly string[] Names = { "Minimal", "Classic" };
    internal static void Load(string name);              // one undo step; replaces the layout
    internal static string Export();                     // "JUI1:" + base64(deflate(LayoutData.Write()))
    internal static bool Import(string text, out string why);   // false and a reason; nothing changes
    internal static List<string> Characters();           // other characters on this installation with a layout
    internal static bool CopyFrom(string character, out string why);
}
```
`Import` refuses: no `JUI1:` prefix ("not a Jatify UI layout"), another version prefix ("made by a newer Jatify UI"), more than 64 KB, bad base64 or deflate, or a payload `LayoutData.Read` rejects. Unknown pieces and options are kept in the store but ignored by the UI (they are already). Minimal preset: an empty layout. Classic preset: `style` Roomy, `panel` on for every bar, `tile` on, `hideempty` off, `heldonly` off, `vitals.hideinv` off, buffs `frame` on, minimap `card` on, compass `band` on, tabs `show` Both.

**Test `lay-preset`:** `Import(Export())` leaves `LayoutData.Write()` unchanged; each bad input returns false with its reason and leaves the layout unchanged; `Load("Classic")` sets the options listed and `LayoutStore.Undo()` restores the previous layout exactly; no inventory cell changed across a preset load.

### Task 8: Classic as a preset

**Files:** modify `Core/Settings.cs` (`Cfg.Minimal` becomes constant true for the HUD), `Hud/HudView.cs` (Classic dock and side bars removed), `Inventory/InventoryStyle.cs` (single-panel Classic layout removed; Roomy is the multi-window layout with Classic's insides), `Layout/Layout.cs`, `Menus/UpdateWizard.cs`, `Inventory/SpecialRows.cs` (slot counts and one key set per character), `Menus/WhatsNew` text. Tests `lay-migrate`, `rows-percharacter`.

Migration once per character, marked by custom data `jatify.ui2` = `1`: look Classic → backup `jatify.layout` to `jatify.layout.old`, `Presets.Load("Classic")`, tool slots 6, keys from `Keys`; look Minimal → keep its layout, tool slots 4, keys from `Keys (Minimal)`; none → the wizard, offering the two presets.

**Tests:** `lay-migrate`: a character set to look Classic with a Minimal-era layout gets the Classic options, its old layout under `jatify.layout.old`, and the mark; run twice it changes nothing the second time. `rows-percharacter`: slot counts and keys read from the character, an item in tool slot 6 of a Classic character is still there and shown after migration.
