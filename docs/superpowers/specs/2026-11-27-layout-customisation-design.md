# Jatify UI: one customisable UI (design)

Date: 2026-11-27. Branch: `release/next` (local until publish). Status: awaiting the user's approval.

## Intent

The player decides how their UI looks, at the level of detail ElvUI gives a World of Warcraft player. Today Jatify UI
has two looks, Classic and Minimal, each with its own code and its own list of settings. A setting that belongs to one
look does nothing in the other, which the user ran into and rejected: "we should be able to pick and change things in
the layout mode, not a clear distinction between the two".

End state: one system of free pieces. Classic and Minimal are two ready-made setups of it that a player loads and then
changes.

## Goals

Decided by the user:

1. **Action bars.** Five bars: quiver, hotbar (1-8), tools, food, meads/potions. Per bar: position, size, rows and
   columns, vertical or horizontal, spacing between slots, opacity, back panel opacity and size.
   The slots on a bar are fixed by the game and the installed mods. Players cannot create bars and cannot move a slot
   from one bar to another.
2. **A bar API for other mods.** A mod that adds a bar registers it with us and gets every control above, so we do
   not chase each mod.
3. **Top row** (Crafting, Appearance, Achievements, ...): text only or with icons, size, position, order of entries.
4. **Health, stamina, eitr.** Horizontal or vertical. Tied together as one block or separate pieces placed anywhere.
5. **Fonts.** A font and text size for the UI.
6. **Classic becomes a preset.** One system only. Classic's single big inventory panel goes away.
7. **Import and export** of a setup, in this release.
8. **Everything ships in one release**, together with the finished bug fixes, Path of Valheiman compatibility and the
   MapTeleport host toggle.
9. Options show their effect at once, and no option is silently dead.

Proposed by Claude and accepted by the user (the table in the conversation, "agreed on the first"):

| Piece | Controls |
|---|---|
| Buffs, debuffs, food buffs (three pieces) | icon size, icons per row, spacing, growth direction, frame on/off, timer text size |
| Minimap | size, square or round, card on/off, which lines show (biome, coordinates, day and clock) |
| Compass | width, band or bare line, text size |
| Nameplates and boss bar | width, height, numbers on/off, ornaments on/off, text size |
| Windows (Bag, Character, Crafting, Chest, Pages, Build menu) | position, scale, opacity only |
| Small pieces (hover text, stagger bar, action progress, messages, save badge, chat, cheat flags, ship controls, PoV level) | position, scale, opacity only |
| Every piece | shown in play or not, text size override, back panel on/off where it has one |
| Whole UI | font, base text size, the six colours, the two presets, reset |

## Non-goals

- The insides of windows: slot size or columns in the Bag, the crafting panel's layout. Agreed with the user. The
  one exception is the single "Window style" choice below.
- Player-made bars, and moving slots between bars. Decided by the user ("keep the action bars simpler for now").
- Per-category colours. The UI has six colours; they stay global.
- Painted PNG chrome. The user set that for the release after this one.
- Controller support (a later session).
- ElvUI's nudge panel and its per-text x/y offsets, outlines and text colours. Not asked for.

## Anti-goals

- A setting that shows in the options and changes nothing.
- A setup that loses or misplaces items. Slots are only drawn differently; the inventory itself is never rearranged.
- Breaking the give-way rule: when another mod adds what we add, it keeps it and we only fit the UI.
- An update that leaves an existing player with a scrambled screen.

## Constraints

- BepInEx/Harmony mod, C#, net472, Unity UI and TextMeshPro. No new dependencies.
- Path of Valheiman 6.0.11 re-lays its own cells every frame; `Inventory/Pov.cs` places them over our rects. This
  fitting must keep working wherever the Character and Bag pieces are.
- Extra slots are rows of the player's inventory and must survive death and a load without the mod.
- Food and Meads slots are filled by the player only, never by pickups.
- ExtraSlots and AzuExtendedPlayerInventory positions must still line up after bars change shape.
- Layouts are saved in the character's save data (`jatify.layout`, `Layout/LayoutStore.cs`). An unreadable value
  falls back to defaults and is left alone.
- Memory stays flat: pools for icons, nothing rebuilt per frame.
- Hot reload (ScriptEngine) keeps objects of the previous load alive; rebuilt parts must not hold their sprites or fonts.

## Approaches

**A. Grow what Layout mode already has (chosen).** Each piece gets its own list of options, saved in the same
per-character record as its position. The options window and the piece card are generated from that list. The HUD is
converted one part at a time, and the old Classic code is removed last. The game stays playable and testable after
every step, and this week's movers, guides, options window and Path of Valheiman fitting are kept.
Cost: until the last step the old Classic code and the new pieces exist side by side.

**B. Rebuild the HUD from scratch** around generic building blocks and switch over in one go. Cleanest code at the
end, but nothing to see or test for a long stretch, and this week's work would be redone.

**C. Every option as a BepInEx config entry.** Shows up in config manager mods, but config is per installation, not
per character, it means several hundred entries, and export as a string becomes awkward.

The user picked A.

## Design

### Piece options

A piece declares its options when it registers with `Layout`: a key, a label, a kind (switch, whole number, slider,
choice), a default, and limits. Values are saved per character in the piece's `PieceState`, next to anchor, x, y,
scale, alpha, order and off. Missing values mean the default, so old saves read unchanged.

A piece reads its options when it is built and is rebuilt when one changes (the existing quarter-second rebuild after
the last change, held while the mouse is down). Undo and "Reset this piece" cover options as they cover position.

The options window (`Layout/LayoutOptions.cs`) and the piece card (`Layout/PieceCard.cs`) draw a piece's options from
its list. No option is written twice.

Existing BepInEx settings that describe a piece's look (BuffFrames, ActionBarPanels, MinimapPanel, PowerPanel,
CompassMinimal, NameplateScale, the three per-part style settings added today, and the like) move into piece options.
Their config entries are read once to seed the first layout of each character, then removed from the config file.
Settings about behaviour (key bindings, automation, notices) stay in the config file.

`Layout.Apply` works regardless of the old look setting. The look setting itself (`Cfg.Look`) is removed at the last
step and replaced by "load preset".

### Action bars

One bar component replaces the hand-built rows in `Hud/MinimalDock.cs` and `Hud/HudView.cs`. It takes a list of slots
and the bar's options, and lays them out:

- columns (1 to the slot count), rows follow from it; vertical is one column
- slot size, spacing
- back panel on/off, its opacity, its padding
- key label and count text size
- shown in play

Position, scale and opacity stay the piece's own. The quiver bar exists when a mod provides ammo slots (ExtraSlots);
with none it is absent, not empty.

Dropping an item on a slot, the selected-slot mark, durability, key labels and the Path of Valheiman cells follow the
slot's rect wherever the layout puts it.

With the inventory open the bars stay on screen and are the drop targets, as Minimal does today.

Minimal's automatic behaviours become per-bar options (user agreed), on in the Minimal preset and off in Classic:
"Hide empty slots" (the bar re-centres on what is left), "Show only while its key is held" (tools and Alt), and for
the health block "Hide with the inventory open". Food and meads no longer attach to the hotbar's ends: each bar has
its own place. The health block still moves up while a bar that sits over it is showing only if both are at their
preset positions; once the player places either, nothing moves by itself.

Slot counts and keys do not depend on a preset (user agreed). Each character keeps the tool, food and mead slot
counts and the key set it has today (`Inventory/SpecialRows.cs`: 3/6/3 from Classic, 3/4/3 from Minimal; `Keys` or
`Keys (Minimal)`). The count is a per-character setting; the two key sets become one, seeded from the set that
character used. A slot holding an item is never hidden and nothing is moved out of a slot by a preset or an option.
Loading a preset changes drawing only.

With Path of Valheiman: its arrows are a registered bar of their own (`pov-arrows`); its tools, food and potions
fill our `tools`, `food` and `meads` bars, so saved positions for those ids carry over. With ExtraSlots the quiver
bar is built by the shared component (today only the Classic HUD draws it).

### Bar API

In the public `Jatify.UI.Look` class, beside `AddStatusBar`:

```csharp
public static bool AddBar(string id, string label, int slots, Func<int, ItemDrop.ItemData> item,
                          Func<int, string> key, Action<int> use, int order);
public static void RemoveBar(string id);
public static RectTransform BarSlot(string id, int index);   // for a mod that draws its own content on our slot
```

A registered bar is a Layout piece with the same options as ours. Path of Valheiman's arrows and tools are moved onto
this API first, from our side, to prove it. The exact signature is the builder's to settle while doing that.

### Health, stamina, eitr

Three bars, each with: length, thickness, horizontal or vertical, fill direction, numbers on/off, text size. One
switch, "Keep together": on, they are one piece (as today); off, they are three pieces. Extra status bars added
through `AddStatusBar` (Path of Valheiman's shield) join the block, or become pieces of their own when it is split.
The mount bar and food pips keep their own pieces.

### Top row

Options: text, icons, or both; text size; icon size; spacing; and the order of entries, changed by dragging an entry
in Layout mode or with up/down buttons in the options window. Entries added by other mods or by Path of Valheiman's
tabs take part in the order by name; an entry not in the saved order goes to the end.

### Buffs, minimap, compass, nameplates

The controls in the table above. Buffs, debuffs and food buffs share one icon-strip component with the bar's layout
code. Nameplate options apply to the templates, as today.

### Window style

One choice for all windows together, part of each preset (user picked this over one design for everyone): **Roomy**
(today's Classic insides: 60 px slots, the wide crafting list with category chips, list/grid, "By availability", the
larger detail card, Pages inside the crafting window, knot ornaments) or **Compact** (today's Minimal insides). The
existing `Cfg.Minimal` branches inside `Inventory/`, `Crafting/`, `Pages/`, `Core/Knotwork.cs` and `Deeds/AchHud.cs`
are kept and read this choice instead of the look. Either style works with any HUD setup: the windows are separate
pieces and the bars stay on screen in both. Nothing inside a window is adjustable beyond this.

### Fonts

Whole UI: font (the bundled UI font, Valheim's Norse, Valheim's serif), base text size as a scale. Titles keep the
Norse font unless the player picks one font for everything. Per piece: a text size override.

The roughly 565 direct font uses are not rewritten one by one. `Kit.Text` and `Fonts` apply the global choice and
scale at creation; a piece's override scales the text under its root.

### Presets, import, export

A preset is a full layout: every piece's position and options. Classic and Minimal ship inside the mod. Loading one
replaces the current layout after a confirmation and is one undo step.

Export produces a text string (the layout as JSON, compressed, base64, with a version prefix) and copies it to the
clipboard. Import reads a pasted string, checks the prefix and that it parses, ignores pieces and options it does not
know, clamps values to their limits, and applies it as one undo step. A bad string changes nothing and says why.
"Copy from another character" lists the characters on this installation that have a layout.

Font, base text size and the six colours are per installation (colours are in `theme.json` today, and the title and
character screens are drawn with no character loaded). They are not part of presets or export strings. Claude's call.

### Classic's end

Last step: the Classic HUD code and the single inventory panel are removed. The Classic preset rebuilds its look from
pieces: back panels and frames on, the bars and windows where Classic had them.

Migration, once per character, by that character's own saved look (`jatify.look`, `Menus/UpdateWizard.cs`), Claude's
call:
- look Classic: the Classic preset, Roomy windows. Any `jatify.layout` it has from time spent in Minimal is ignored
  for placement (it described a look the player left) but kept in the save under a backup key.
- look Minimal: the Minimal preset, Compact windows, with its saved `jatify.layout` positions applied on top.
- no look yet: the first-run wizard, which now offers the two presets; "Set up my own" loads Minimal and opens
  Layout mode.
The old piece-look config values seed every character's first layout, so they stay in the config file, marked as
no longer used, until the release after this one. The What's new page says the inventory changed and where the presets are.

### Order of work

Each step leaves the game playable and is shown to the user before the next.

1. Piece options: storage, generated options window and card, live rebuild. `Layout.Apply` freed from the look setting.
2. Action bars on the shared component; the bar API; Path of Valheiman's bars through it.
3. Health, stamina, eitr.
4. Top row. Window style replaces the look inside windows.
5. Buffs, minimap, compass, nameplates.
6. Fonts.
7. Presets, import, export, copy from another character.
8. Classic removed, migration, What's new.
9. Release steps (version, notes, review, smoke run, compatibility runs), when the user says the features are done.

### Checks

- The existing dev test commands (`Dev/LayoutTest.cs`, `Dev/MinimalTest.cs`, `Dev/PovTest.cs`) grow one check per
  step: set an option by command, read back the piece's rect or child count, PASS or FAIL in the log.
- Export then import gives the same layout.
- A layout saved by today's build loads unchanged.
- Runs with Path of Valheiman, with ExtraSlots, with AzuExtendedPlayerInventory, and with no other mod.
- Death and a load without Jatify UI keep the extra-slot items.

## Left to the builder

- Names and limits of each option, and default values, as long as the two presets look like today's two looks.
- The bar component's internals and the final API signature.
- How the options window groups a long option list (sections, scrolling).
- The export string's exact encoding.
