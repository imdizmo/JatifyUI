# Layout mode: design

Jatify UI, first project of the "ElvUI-style customization" programme. Date: 2026-10-27.

## Why

Players should be able to build the UI however they please (user: "want to move the action bars? Want to resize them? …
They want grid snapping, sure thing sir! Give Caesar what Caesar wants"). The Reddit launch post was dominated by "too
much on screen" and "doesn't feel like Valheim" comments; a layout that players arrange themselves answers both without
Jatify picking one taste. ElvUI (WoW) is the reference for depth of customization. It is a design reference only: its
licence forbids reusing any part of it.

## The programme (context: what Layout mode is the base for)

Agreed order, each its own design and build:

0. **The Minimal look** (user: "build Minimal first"): the redesign below, built as its own step before Layout mode, so
   Layout mode arranges Minimal's pieces.
1. **Layout mode** (this document), including per-character layouts, file export / import and the first-run wizard's
   layout step (moved in from 7 and 8, see below).
2. **Generic bars**: any number of action bars, a hotkey per slot, each bar optionally locked to item categories; items
   move into a bar like today (bars are backed by real inventory cells, so they stay safe through death and mod removal).
3. **Appearance**: colours (picker and on-screen colour edit mode partly built), fonts, text sizes, cooldown text,
   nameplates (on/off, size, colour), switches for accents, decorations (knotwork) and divider lines.
4. **Fading**: bars fade out of combat.
5. **Data texts**: small movable info panels (clock, FPS, coins, weight, durability, day, biome, wind).
6. **Tooltips, maps, chat, bag display options.**
7. **Installer**: the rest of the first-run wizard (beyond the layout step).
8. **Profiles**: export / import of everything above, and a copy-paste string format besides the file.

Layout mode stores its data so that 2–8 can attach their own settings to the same pieces and 8 can save all of it.

## The default look: the Minimal redesign

The starting layout is the **Minimal** variant of the redesign (artifact "Jatify UI · Minimal",
https://claude.ai/artifact/G9feL8KtqKJfXzmvBSpWco, boards "1 · HUD, minimal preset" and "2 · Inventory + crafting"), not
today's layout (user). At 1920×1080:

- Top left: the achievement tracker as a collapsed pill (goals count and its key).
- Top centre: the compass as one thin fading line; the boss bar under it (name, one thin bar, numbers), no ornaments.
- Top right: the minimap, 168 px, no frame, with biome and day under it; status effects left of it as bare icons with
  time left, no tiles.
- Enemies in the world: plain name and a hairline health bar.
- Bottom centre: one hotbar (52 px slots, empty slots hidden); above it slim health (6 px) and stamina (4 px) bars, 400
  px wide, with the three foods as small icons above the health bar (food in its separate, Valheim style).
- Right of the hotbar: the three mead quick slots (icon, count, key Z / X / C, no panels) and the Forsaken power (F).
- Inventory: two glass windows side by side, the inventory (character and bag) and crafting, with one slim navigation
  row in place of the seven big tab tiles.

Minimal is the default for new players. The boards are a loose match (user): their direction, layout and feel, not
pixel values; notable departures are shown to the user before they ship.
The Hearth and Vanilla variants on the same artifact are not part of this programme.

**The look is per character** (user: "It is per character"). Each character's choice is kept in its save; a character
loaded without one gets the wizard once, in the world, with three paths (user): keep the UI as it is (today's look stays
available), switch to Minimal, or follow the wizard to set up their own. Each look has its own set of slot keys, so
switching characters never rebinds anything.

**The Food, Tools and Meads rows** (settled in the design preview with the user): Minimal shows 3 food slots left of the
hotbar (Shift + Z / X / C), 3 mead slots right of it (Z / X / C), and 4 tool slots above it (Alt + Z / X / C / V) that show
only while Alt is held, pushing the vitals up while they show. Items in cells that a layout no longer shows are moved into
the bag, and into the hold when the bag is full (user). The same applies when a player lowers their inventory size.
Nothing is deleted: an item with nowhere else to go (bag and hold full) drops at the player's feet (user).

## What Layout mode is (decided by the user)

- **Turning it on and off**: a button on the Jatify UI settings page toggles Layout mode.
- **The real UI**: what the player arranges is the live UI with their own items, bars and buffs, not placeholder boxes.
  Pieces that are often absent (boss bar, mount frame, foods, buffs) show a **sample** while Layout mode is on, so they
  can be placed.
- **Windows**: while in Layout mode the player opens and closes the inventory windows as they would normally (as in
  ElvUI), and windows may overlap.
- **Moving**: drag a piece to move it. It **snaps** to a **grid** and to **other pieces' edges**; each kind of snapping
  can be switched on and off. There are no corner handles.
- **A piece's card**: selecting a piece opens a small card over it with:
  - **size** (slider): the box's dimensions. A bigger box keeps its contents at the same zoom and spreads them out
    with **wider gaps** (bag cells, bar slots, buff icons);
  - **scale** (slider): zooms the contents;
  - **opacity** (slider);
  - **front / back**: which piece or window draws over which;
  - that piece's own **ElvUI-style options** (for example buttons per row and spacing for bars; icon size, icons per
    row, growth direction and debuffs on their own row for buffs);
  - movers extras from ElvUI: nudging with the arrow keys and exact X / Y fields.
- **The layout panel**: lists every piece with an on / off switch, so a piece switched off can always be switched back
  on.
- **Getting back**: undo, reset one piece, reset everything (to the Minimal default).
- **Per character**: each character has its own layout. Layouts **export to a file** and import from one (a copy-paste
  string comes later, project 8).
- **New characters**: a first-run wizard starts them on the default layout or lets them import one. Existing players get
  the wizard once after updating (see "Players who already have the mod").
- **Inventory windows** included: the bag, crafting and its pages, and the **character and equipment** panel, which can
  stay **inside the inventory** window or be **its own window**. The character preview can be switched off.
- **Bag shape** is its own option: the number of **columns, up to 20 per row**. The total number of slots is **capped**
  because vanilla and other mods break past a certain inventory size.
- Pieces named by the user: action bars (today's 1–8, Tools, Food, Meads), health / stamina / eitr, the **boss bar**,
  the **mount frame**, **buffs**, and **food**.
- **Food** has two styles (user): mixed into the buffs, or **separate, Valheim style** (the Minimal default), a group of
  up to three food icons with their time left, which is then its own movable piece.

## Goals

- Every on-screen piece Jatify draws can be moved, sized, scaled, faded and switched off, and stays where the player
  put it, per character.
- A fresh install starts on the Minimal layout. An update asks once (keep, Minimal, or set up), and nothing breaks
  whichever is picked.
- Positions survive a different screen resolution, aspect ratio and UI scale sensibly (a piece placed at the bottom
  right stays at the bottom right).
- Each piece's card is where later projects (bars, appearance, fading, data texts) add their settings, instead of new
  screens.
- A layout made on one character can be exported to a file and imported on another, or on another player's machine.

## Non-goals

- Generic bars, bar locks and hotkeys (project 2); Layout mode only arranges the bars that exist.
- Colours, fonts, nameplates, fading, data texts, tooltips, chat (projects 3–6).
- The installer's steps other than the layout choice (project 7); exporting anything but the layout, and the
  copy-paste string (project 8).
- Party / raid unit frames (user: "no unit frames except the mount for now").
- Changing what an inventory cell is: bag shape is a display change, never a change to the saved inventory.
- The Hearth and Vanilla variants. (Today's look stays, for players who choose to keep it.)

## Anti-goals (would make it a failure even if it works)

- Any item lost, duplicated, dropped or hidden because of a layout change, a column change, a capacity change, an
  import, or loading a character without the mod. (Standing rule for this mod: extra slots are extra rows of the
  player inventory and must survive death and a load without Jatify.)
- A piece the player can no longer find or reach (dragged off screen, switched off with no way back, zero size).
- Layout mode that breaks gameplay input while not in it, or lets clicks through to the game while in it.
- An imported layout file that can do anything but arrange pieces (it is untrusted input from other players).
- Breaking other mods' UI that Jatify integrates (AzuEPI's slots and quick slots, EpicLoot's panels, AzuCraftyBoxes).

## Constraints

- Valheim / BepInEx mod in C#, Unity UI; Jatify draws its UI on its own canvas (`Root.Canvas`, 1920×1080 reference,
  theme `uiScale` on top) and restyles vanilla's inventory, crafting and HUD objects through its undo ledger. Layout
  changes must go through the same restyle path, which must stay safe to re-run live (fixed 2026-10-27: undone objects
  leave the tree at once).
- With AzuEPI installed, AzuEPI owns the inventory rows and slots; Jatify only draws them. Bag shape and capacity must
  defer to it in that case.
- Bounded memory, no per-frame allocations in the HUD tick; the user's machine is shared with heavy work. The build-menu
  slowdown fixed in 0.2.0 came from per-frame work: Layout mode's drag, snap and sample pieces must not add any while
  Layout mode is off.
- Dev builds hot reload with ScriptEngine; Layout mode must clean up fully on unload.
- Release builds carry no dev tools.

## Settled after the builder check (my calls)

- A layout file only arranges pieces: it carries the bag's column count but not the number of slots, which stays a
  setting. An imported layout can never repack an inventory.
- A "piece" is every on-screen element Jatify draws: besides the pieces named above, the compass, minimap, achievement
  tracker, Forsaken power, key hints, notices and banners, mod gauges (adrenaline, EpicLoot), and the chest, station and
  build-menu windows. Enemy health bars are drawn in the world and are not pieces.
- The size slider sets the gaps: bars and buffs have no separate spacing option, so the two can never disagree.

## Left to the builder

- How positions are stored (anchor plus offset per piece fits "stays at the bottom right"), where per-character layouts
  live (the character's save data or a file per character beside theme.json), the export file's format, and how later
  projects attach their settings.
- What the Layout mode toolbar holds beyond grid and snap switches, undo, the resets and done, and the grid sizes.
- The capacity cap's value: set it by testing against vanilla, AzuEPI, graves and containers, then state it in the
  settings text.
- How column count maps the 8-wide saved inventory onto a wider or narrower grid on screen, keeping cell positions,
  locks, favourites and AzuEPI's slots correct.
- Size and scale limits per piece, and how a piece that no longer fits a smaller screen is pulled back on screen.
- What the samples look like (taken from the Minimal boards where they exist).
