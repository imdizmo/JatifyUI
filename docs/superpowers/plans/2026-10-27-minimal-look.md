# Minimal Look Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Jatify UI gets a second look, Minimal, which is the default for new players; the look is per character, and each character chooses once (in the world, on its first load) between keeping its UI, Minimal, or setting up its own.

**Changed during the build (user):** the look is per character (`jatify.look` in the character's save), the wizard shows in the world on a character's first load instead of once on the title screen, and each look has its own key set (`Keys`, `Keys (Minimal)`) instead of `ApplyLookKeys` rebinding one set. `Cfg.WizardDone` is gone.

**Architecture:** One setting, `Cfg.Look` (`Classic` | `Minimal`), read wherever a piece is built. The HUD, enemy bars and inventory windows build their Minimal variant from the same parts with different geometry and styling; changing the setting rebuilds through the existing restyle path (`Root.Restyle`), so a live switch and an unload stay clean. The Food / Tools / Meads rows stay real inventory rows. A look decides how many cells of each row are shown, and items in cells it hides move to the bag, then the hold, then the player's feet.

**Tech Stack:** C# (.NET Framework 4.x), BepInEx 5, HarmonyX, Unity UI + TextMeshPro, Valheim. Dev builds with `PROFILE=…/profiles/minimal-dev tools/dev.sh` from the worktree (ScriptEngine hot reload; profile `minimal-dev`: Jatify, AdminHammer, MapTeleport, UnityExplorer, no content mods).

**Spec:** `docs/superpowers/specs/2026-10-27-layout-mode-design.md` (sections "The default look: the Minimal redesign", "Players who already have the mod", "The Food, Tools and Meads rows"). Visual reference: the design preview https://claude.ai/artifact/EiTymLmCfxhGoAtF3PUo1a (HUD and Inventory views, Look: Minimal), which supersedes the Minimal boards (artifact G9feL8KtqKJfXzmvBSpWco) where they differ: a 3-slot food bar left of the hotbar, a 4-slot Tools bar above the hotbar shown only while Alt is held (the vitals move up while it shows), meads and the power right of the hotbar.

## Global Constraints

- Branch `feature/minimal` (worktree `~/.cache/jatify/scratch/wt-minimal`), from main after 0.2.0. Do not merge to main or push; the user publishes.
- Tests are dev-harness commands in `Dev/` (gitignored, never in a release build). A test is a `case` in a `Dev/MinimalTest.cs` `Run(string what)`, sent with `echo <cmd> > <profile>/BepInEx/cache/jatify.ui/shot.request`, and it logs one line ending in `PASS` or `FAIL`. Add `MinimalTest.Run(what) ||` to the chain in `Dev/DevShot.cs` (beside `AzuTest.Run`).
- Test characters only (throwaway, e.g. `MinTest`); every test clears the bag and the area first (`DevTest` `inv-clean-area`), never Rayla.
- Never delete an item. Bag, then hold (`AzuHold`), then dropped at the player's feet.
- Nothing per frame while not needed: no allocation in HUD ticks, no scans of the world on a timer.
- Never overwrite the DLL in place while Valheim runs (`tools/dev.sh` already copies by temp name + `mv`).
- Release check before calling a task done: `dotnet build -c Release` then `strings -el build/JatifyUI.dll | grep -ci minimaltest` prints `0`.
- Commit messages end with the two attribution lines (`Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`, `Claude-Session: https://claude.ai/code/session_017mQZvuoMKxjdUJJ9s3qQzw`).

## Review Focus

- **AzuEPI installed** (`Azu.Drives`, no Food / Tools / Meads rows of ours): Minimal must still draw its HUD, with AzuEPI's quick slots in the mead-slot place, and must never move AzuEPI's cells. Test in Task 3.
- **Switching Minimal → Classic → Minimal** with items around: nothing lost or duplicated, and rows that come back are simply empty. Test in Task 3.
- **An equipped item in a hidden cell** (a torch worn from the Tools row): it stays worn if it moves into the bag; if it must go to the hold or the ground it is unequipped first, as the hold does today. Test in Task 3.
- **The update wizard on a dedicated-server or headless start** (`Plugin.Headless`): it must not show or block. Test in Task 7.
- **Hot reload / unload while Minimal is on:** every Minimal object is gone and vanilla's HUD is back, as with Classic today. Test in Task 4, Step 5.

---

### Task 1: The Look setting and the update detection

**Files:**
- Modify: `Core/Settings.cs` (new entries in `Cfg`)
- Modify: `Core/Plugin.cs` (bind order: detect an existing config before binding; `Look.SettingChanged += Root.Restyle`)
- Create: `Dev/MinimalTest.cs` (untracked), hook it in `Dev/DevShot.cs`

**Interfaces:**
- Produces: `internal enum Cfg.LookKind { Classic, Minimal }`; `internal static ConfigEntry<LookKind> Cfg.Look` (section `"General"`, key `"Look"`, description: `"Minimal: the clean default. Classic: Jatify UI's look before 0.3.0."`); `internal static ConfigEntry<bool> Cfg.WizardDone` (section `"General"`, key `"UpdateWizardDone"`, hidden from the settings page); `internal static bool Cfg.Updated` (true when `jatify.ui.cfg` existed with at least one entry before this load's binds and had no `Look` key); `internal static bool Cfg.Minimal => Look.Value == LookKind.Minimal`.
- Defaults: a new install binds `Look = Minimal`, `WizardDone = true`. An update (`Updated`) binds `Look = Classic`, `WizardDone = false`, so nothing changes until the player chooses.

- [ ] **Step 1: Write the failing test** `case "min-cfg"` in `Dev/MinimalTest.cs`: logs `MIN cfg: look {Cfg.Look.Value}, updated {Cfg.Updated}, wizard done {Cfg.WizardDone.Value}. ` then `PASS` when `Cfg.Look != null && Cfg.WizardDone != null && (Cfg.Updated ? Cfg.Look.Value == Cfg.LookKind.Classic && !Cfg.WizardDone.Value : Cfg.Look.Value == Cfg.LookKind.Minimal && Cfg.WizardDone.Value)`, else `FAIL`.
- [ ] **Step 2: Run it, expect a build error** (`Cfg.Look` not defined): `tools/dev.sh` prints `error CS0117`.
- [ ] **Step 3: Implement the entries and `Updated`** (read the file with `File.ReadAllLines(Config.ConfigFilePath)` before the first `Bind`, `Updated` = any line matching `^\w+ = ` and none starting `Look = `).
- [ ] **Step 4: Run it twice.** In profile `minimal-dev` (which has a 0.2.0 config): `tools/dev.sh`, then `echo min-cfg > …/shot.request`; expect `look Classic, updated True, wizard done False. PASS`. Then with that profile's `jatify.ui.cfg` moved aside (restore it after): expect `look Minimal, updated False, wizard done True. PASS`.
- [ ] **Step 5: Commit** `Core/Settings.cs Core/Plugin.cs`: "Look setting (Classic / Minimal), update detection".

### Task 2: Stow: bag, then hold, then the player's feet

**Files:**
- Modify: `Inventory/Azu.cs` (class `AzuHold`: make `Hold` and `Free` internal)
- Create: `Inventory/Stow.cs`

**Interfaces:**
- Consumes: `AzuHold.For(Player)`, `AzuHold.Hold(Player, ItemDrop.ItemData) -> bool`, `AzuHold.Free(Inventory, int rows) -> Vector2i`.
- Produces: `internal static class Stow { internal static Where Put(Player p, Inventory from, ItemDrop.ItemData it); internal enum Where { Bag, Hold, Feet } }`. `Put` removes `it` from `from` only after it is safely in its new place. Bag: a free bag cell (`AzuHold.Free(inv, SpecialRows.Start)`), equipped state kept. Hold: unequip first. Feet: unequip, `ItemDrop.DropItem(it, it.m_stack, p.transform.position + p.transform.forward * 0.5f + Vector3.up, Quaternion.identity)`, and one `MessageHud` top-left line per call batch: `"{n} item(s) had no room and were dropped at your feet"`.

- [ ] **Step 1: Write the failing tests** in `Dev/MinimalTest.cs`:
  - `case "stow-bag"`: clean bag; give a `Torch` into tool-row cell (0, `SpecialRows.Start + 1`), equip it; `Stow.Put` it; `PASS` when it is in a bag row, still equipped, and the tool cell is empty.
  - `case "stow-hold"`: fill every bag cell with `Wood`; give `Flint` to a tool cell; `Put`; `PASS` when `AzuHold.For(p)` holds one more `Flint` and the result is `Where.Hold`.
  - `case "stow-feet"`: bag full, hold filled to 64 stacks; `Put` a `Flint`; `PASS` when the result is `Where.Feet`, an `ItemDrop` named `Flint(Clone)` lies within 3 m, and the total `Flint` in bag + hold + ground is unchanged.
  - Each test empties the hold and the area after itself.
- [ ] **Step 2: Run them, expect a build error** (`Stow` not defined).
- [ ] **Step 3: Implement `Stow.Put`.**
- [ ] **Step 4: Run the three, expect three `PASS` lines.**
- [ ] **Step 5: Commit** `Inventory/Azu.cs Inventory/Stow.cs`: "Stow: bag, hold, then the player's feet".

### Task 3: Row shapes and keys per look

**Files:**
- Modify: `Inventory/SpecialRows.cs`
- Modify: `Hud/HudView.cs` (only the Classic side bars read `Shown`; Minimal is Task 4)

**Interfaces:**
- Consumes: `Cfg.Minimal`, `Stow.Put`.
- Produces: `internal static int SpecialRows.Shown(int row)`: Classic `6, 6, 6`; Minimal `3, 4, 3` (Food, Tools, Meads). `internal static bool SpecialRows.Open(int row, int x) => x < Shown(row)`. `internal static void SpecialRows.ApplyLookKeys(Cfg.LookKind look)`: on Minimal sets `MeadSlot1..3 = Z, X, C`, `FoodSlot1..3 = Shift + Z, X, C`, `ToolSlot1..4 = Alt + Z, X, C, V`, the rest `None`; on Classic restores `Def(r, i)` for every slot.
- Behaviour:
  - `Accepts` returns false for a closed cell.
  - Tool auto-routing and the find-empty-slot patch skip closed cells.
  - A tick (beside the existing rescue, every 2 s, only when `Ready(p)`) moves every item in a closed cell with `Stow.Put`.
  - With `Azu.Drives`, none of this runs: AzuEPI owns its cells.
  - `ApplyLookKeys` runs only from the wizard (Task 7) and from a change of `Cfg.Look` on the settings page, never on load, so a player's own bindings survive restarts.

- [ ] **Step 1: Write the failing tests** in `Dev/MinimalTest.cs`:
  - `case "rows-minimal"`: set `Cfg.Look = Classic`; give `CookedMeat` to food cell 4, an equipped `Torch` to tool cell 5, `MeadHealthMinor` to mead cell 4. Set `Look = Minimal`; wait 3 s (a coroutine on `Plugin.Instance`). `PASS` when all three are in bag rows, the torch is still equipped, and the food, tool and mead-4 cells are empty.
  - `case "rows-roundtrip"`: from Minimal with the three items in the bag, set Classic, then Minimal again; `PASS` when the item count is unchanged and nothing is on the ground within 15 m.
  - `case "rows-keys"`: call `ApplyLookKeys` on Minimal; `PASS` when `MeadSlot1` is `Z` with no modifier, `FoodSlot1` is `Shift + Z` and `ToolSlot1` is `Alt + Z`. Then Classic: `PASS` when `FoodSlot1` is `Z` and `MeadSlot1` is `Shift + Z`.
  - `case "rows-azu"`, run in profile `azuepi-compat`: set Minimal; wait 3 s; `PASS` when the census of AzuEPI cells (`AzuTest` `census`, then `census-compare`) is unchanged.
- [ ] **Step 2: Run them, expect FAIL** (items stay in their rows).
- [ ] **Step 3: Implement `Shown`, `Open`, the closed-cell checks, the tick and `ApplyLookKeys`.**
- [ ] **Step 4: Run all four, expect `PASS`.**
- [ ] **Step 5: Commit** `Inventory/SpecialRows.cs Hud/HudView.cs`: "Row shapes per look: Minimal shows 3 meads; hidden cells empty into the bag".

### Task 4: Minimal HUD, bottom: vitals, foods, hotbar, meads, power

**Files:**
- Modify: `Hud/HudView.cs` (constructor splits into `BuildClassic(ThemeData t)` and `BuildMinimal(ThemeData t)`; `Bar`, `Slot` and `Buff` gain a `Minimal` style flag)

**Interfaces:**
- Consumes: `Cfg.Minimal`, `SpecialRows.Shown`.
- Produces: nothing new for other tasks. The geometry is fixed below, in 1080p pixels, from `Main.dc.html`:
  - Vitals: a 400 px column, left 760, bottom 96. Foods are 24 px icons with a 22×2 px time-left line, above the health bar, with the HP number right-aligned (`96 / 117`). Health is a 6 px bar, `#E5484D`. Stamina is 4 px, `#F5B942`. Eitr (when you have it) is 4 px, `t.eitr`. Bars are on `rgba(0,0,0,.42)` with no labels.
  - Hotbar: 52 px slots, gap 6, left 760, bottom 28, `rgba(12,13,14,.42)` tiles with 9 px corners. The key is top left in mono 10 px at 62 % white. Empty slots are hidden. The selected slot has a 1.5 px accent ring. Durability shows as a 2 px line only when below 30 %.
  - Meads: icon 34 px, count at the right, key under it, no panel; 16 px right of the hotbar's last shown slot, bottom 30, gap 18. Then a 1 × 30 px divider, then the power (34 px icon, key `F` under it).
  - Food: the same style as the meads, 3 slots, keys `Shift Z / X / C`, its right edge 16 px left of the hotbar.
  - Tools: 4 slots of 46 px (radius 8, key top left in mono 9 px), left 760, bottom 92, shown only while Alt is held (fades in over 0.12 s). While it shows, the vitals' bottom moves from 96 to 152.
  - The Classic sidebars and tools bar are not built in Minimal.
  - Gauges (adrenaline, EpicLoot) take the row under stamina, 4 px.

- [ ] **Step 1: Write the failing test** `case "hud-minimal"`: with Look Minimal, the HUD tree has `Hud/Vitals`, `Hud/Hotbar`, `Hud/Food`, `Hud/Meads`, `Hud/Tools` and `Hud/Power`, and no `Hud/Sidebars` or `Hud/Dock/ToolsBar`; `Hud/Tools` is inactive until Alt is held (the test sets the held state through `HudView.AltHeld` for one tick); with an empty hotbar slot 6, `Hud/Hotbar` has exactly as many active slots as filled ones. `PASS` / `FAIL` with the names that are missing or extra.
- [ ] **Step 2: Run it, expect FAIL.**
- [ ] **Step 3: Implement `BuildMinimal`'s bottom pieces and the `Minimal` style flags.**
- [ ] **Step 4: Run `hud-minimal`, expect PASS.** Then take a screenshot (`echo asis > …/shot.request`) and put it beside `Main.dc.html` for the user, as a loose-match check.
- [ ] **Step 5: Reload check:** with Minimal on, hot reload (`tools/dev.sh` again), then `DevDump` Jatify's canvas; expect exactly one node named `Hud` (the old build destroyed, not left behind).
- [ ] **Step 6: Commit** `Hud/HudView.cs`: "Minimal HUD: slim vitals, one hotbar, meads and power".

### Task 5: Minimal HUD, top and world: tracker pill, compass, boss bar, buffs, minimap, enemy names

**Files:**
- Modify: `Hud/Compass.cs`, `Hud/MinimapFrame.cs`, `Hud/EnemyBars.cs`, `Deeds/AchHud.cs`, `Hud/HudView.cs` (buffs)

**Interfaces:**
- Consumes: `Cfg.Minimal`.
- Produces: each class's constructor reads `Cfg.Minimal` and builds its Minimal variant. Positions in 1080p, from `Main.dc.html`:
  - Tracker: a collapsed pill at left 28, top 26, 34 px tall, radius 17. It shows a dot, "Goals", the count and the key cap. A click or the Tracker key opens today's tracker card.
  - Compass: at 720, 18, 480 × 36. One 1 px line at 50 % white, faded at both ends (mask 18 % / 82 %). It has letters only (N in `#F6B08A`), the pins as today, and no panel.
  - Boss bar (in `EnemyBars.Boss`): 600 px, centred, top 66. The name is in Norse 30 px; the bar is 6 px `#D9443F` on `rgba(0,0,0,.42)`; the numbers are right-aligned in mono 11 px. No ornaments.
  - Buffs: bare 28 px icons with time left under them in mono 10.5 px. No tiles. Right 222, top 28, gap 14, laid out right to left.
  - Minimap: 168 × 168, radius 12, no frame, right 28, top 26. Biome (13 px) and `Day N` (mono 11 px) under it.
  - Enemies in the world: the name in 13 px and a 90 × 3 px health line, no frame.

- [ ] **Step 1: Write the failing test** `case "hud-top"`: with Minimal, `PASS` when each of `Compass`, `Minimap`, `Buffs` and `AchHud` reports its Minimal variant built. Each class exposes `internal bool MinimalBuilt`. The test also checks that no `jatify-knot` decoration node is under them.
- [ ] **Step 2: Run it, expect FAIL.**
- [ ] **Step 3: Implement the five variants.**
- [ ] **Step 4: Run `hud-top`, expect PASS.** Then `t:boss` (TestKit: spawn the Elder far off, its bar shows), screenshot, and show it beside the board.
- [ ] **Step 5: Commit** the five files: "Minimal HUD: tracker pill, compass line, boss bar, buffs, minimap, enemy names".

### Task 6: Minimal inventory: two glass windows and a slim nav

**Files:**
- Modify: `Inventory/InventoryStyle.cs` (window frames, header tiles → nav), `Crafting/CraftingStyle.cs` (its window frame)

**Interfaces:**
- Consumes: `Cfg.Minimal`, `SpecialRows.Shown` (the Food / Tools / Meads cells under the grid show only open cells).
- Produces: in Minimal, positions from `Inventory.dc.html`:
  - The inventory window (character + bag): 860 × 880 at 144, 104, radius 14, `rgba(15,16,17,.8)` with a 12 px blur look and padding 28 / 32.
  - The crafting window: 740 × 880 at 1036, 104.
  - The page tiles (Crafting, Achievements, Trophies, Texts, New recipes, Compendium, Automation) become one row of text tabs at the top of the crafting window, 13 px Medium. The open one is in the accent colour with a 2 px underline. Unlock badges stay as small counts.
  - The belt labels ("FOOD", "TOOLS", "MEADS") show only for a row with open cells.
  - Classic keeps its current geometry, unchanged.

- [ ] **Step 1: Write the failing test** `case "inv-minimal"`: open the inventory with Minimal; `PASS` when the inventory frame's rect is 860 × 880 (±2) and the crafting frame's is 740 × 880 (±2) in 1080p canvas units, the nav has 7 tabs, and no `jatify-tile` node exists.
- [ ] **Step 2: Run it, expect FAIL.**
- [ ] **Step 3: Implement the Minimal frames and nav.**
- [ ] **Step 4: Run `inv-minimal`, expect PASS.** Then `inv-clean-area`, give a mixed kit (TestKit `t:kit`), open the inventory, screenshot, and show it beside `Inventory.dc.html`.
- [ ] **Step 5: Run `rows-minimal` and `rows-roundtrip` again** (Task 3): both PASS, with the inventory open during the switch.
- [ ] **Step 6: Commit**: "Minimal inventory: two glass windows, slim page nav".

### Task 7: The update wizard

**Files:**
- Create: `Menus/UpdateWizard.cs`
- Modify: `Core/Plugin.cs` (show it on the title screen once `FejdStartup` is up, when `Cfg.Updated && !Cfg.WizardDone.Value && !Plugin.Headless`)

**Interfaces:**
- Consumes: `Cfg.Look`, `Cfg.WizardDone` (changing `Cfg.Look` runs `SpecialRows.ApplyLookKeys` through its SettingChanged), `Kit` and `Theme` for the look.
- Produces: `internal static class UpdateWizard { internal static bool Visible; internal static void Show(); internal static void Choose(Path p); internal enum Path { Keep, Minimal, Own } }`.
- Copy, exact:
  - Title: "Jatify UI has a new look"
  - Body: "Minimal keeps the screen clear: one hotbar with food and meads beside it, your tools on Alt, and slimmer bars. Your items stay where they are; anything in a slot Minimal hides moves to your bag."
  - Buttons: "Keep my UI", "Switch to Minimal", "Set up my own"
  - Note under "Set up my own" (shown on choosing it, before closing): "Layout mode is coming in a later update: you start on Minimal and can arrange everything once it arrives."
- `Choose`:
  - Keep: `Look = Classic`.
  - Minimal and Own: `Look = Minimal`, `ApplyLookKeys()`.
  - Each then sets `WizardDone = true` and closes.
  - Esc does not close it: a choice is required, and "Keep my UI" is the safe one.

- [ ] **Step 1: Write the failing tests** `case "wiz-keep"`, `"wiz-min"` and `"wiz-own"`: each calls `UpdateWizard.Show()` then `Choose(…)`. `PASS` when `Look`, `WizardDone` and `MeadSlot1` match the path (Keep: Classic, true, unchanged; Minimal and Own: Minimal, true, `Z`) and `Visible` is false. `case "wiz-headless"`: with `Plugin.Headless` forced true for the call, `PASS` when `Show()` leaves `Visible` false.
- [ ] **Step 2: Run them, expect a build error** (`UpdateWizard` not defined).
- [ ] **Step 3: Implement the wizard** (a glass card centred on Jatify's canvas, over the title screen, with three buttons in a row, "Switch to Minimal" in the accent).
- [ ] **Step 4: Run the four, expect PASS.** Then put the 0.2.0 config back in `minimal-dev` with `UpdateWizardDone` removed, restart with `tools/play.sh minimal-dev --kill`, screenshot the title screen, and show it to the user.
- [ ] **Step 5: Commit** `Menus/UpdateWizard.cs Core/Plugin.cs`: "Update wizard: keep, Minimal, or set up your own".

### Task 8: Docs, changelog, package

**Files:**
- Modify: `package/CHANGELOG.md` (a new `## 0.3.0` section: "### New look: Minimal" with what changes and the wizard, "### Improvements", "### Bug fixes" holding the Campfire server-name fix already on main), `README.md` (the Look setting, the wizard, screenshots marked as to-do for the user), `package/manifest.json`, `thunderstore.toml`, `Core/Plugin.cs` version `0.3.0`

- [ ] **Step 1: Update the files;** the versions in the manifest, the toml, the changelog's top heading and `BepInPlugin` must all read `0.3.0`.
- [ ] **Step 2: Build the package** `tools/package.sh`; expect `dist/Jatify-JatifyUI-0.3.0.zip`, and `unzip -p dist/Jatify-JatifyUI-0.3.0.zip README.md | diff -q - README.md` prints nothing.
- [ ] **Step 3: Run every test in `Dev/MinimalTest.cs` once more** in `minimal-dev` and in `azuepi-compat`; all PASS.
- [ ] **Step 4: Commit**: "0.3.0: Minimal look, changelog and package". Do not push; the user reviews in game and says when to publish.
