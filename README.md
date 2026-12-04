# Jatify UI

[![Join the Discord](https://jatify.com/badges/discord.png)](https://discord.gg/Ru9t2KdfVK) [![Buy me a coffee](https://jatify.com/badges/coffee.png)](https://buymeacoffee.com/imdizmo)

A new interface for Valheim, from the title screen to the last boss: dark glass, Norse lettering, Celtic knotwork, and
a lot of small conveniences you stop noticing after an hour.

- **Needs:** BepInEx. Nothing else.
- **Better with:** [VNEI](https://thunderstore.io/c/valheim/p/MSchmoecker/VNEI/), which fills the Compendium with every
  creature, drop and station recipe in your game, modded ones included.
- **Works with** (tested versions in brackets): [EpicLoot](https://thunderstore.io/c/valheim/p/RandyKnapp/EpicLoot/) [0.15.2] (rarity, enchanting, ring slots and
  more in Jatify UI's look), [AzuExtendedPlayerInventory](https://thunderstore.io/c/valheim/p/Azumatt/AzuExtendedPlayerInventory/)
  [2.4.14] (its slots, quick slots, vanity, loadouts and stats drawn by Jatify UI) and
  [AzuCraftyBoxes](https://thunderstore.io/c/valheim/p/Azumatt/AzuCraftyBoxes/) [1.8.28] (it pays for crafting from chests; Jatify UI counts
  through it), [ExtraSlots](https://thunderstore.io/c/valheim/p/shudnal/ExtraSlots/) [1.2.21] (its slots in Jatify's panel and HUD in place of ours),
  [Backpacks](https://thunderstore.io/c/valheim/p/Smoothbrain/Backpacks/) [1.3.10], [AdventureBackpacks](https://thunderstore.io/c/valheim/p/Vapok/AdventureBackpacks/) [2.4.6] and
  [RustyBags](https://thunderstore.io/c/valheim/p/RustyMods/RustyBags/) [1.3.5] (a tab for each bag you wear),
  [Quick Stack Store](https://thunderstore.io/c/valheim/p/Goldenrevolver/Quick_Stack_Store_Sort_Trash_Restock/) [1.4.16] (Jatify's chest buttons use its
  actions), Valheim Enchantment System [1.9.18], [Advanced_Backpacks](https://thunderstore.io/c/valheim/p/Hypnogoogic/Advanced_Backpacks/) [1.1.0],
  [Fate Woven](https://valheim.hexium.gg/mods/processq/FateWoven) [0.2.1957] (its panel opens from a tab on the Bag's edge) and
  [Path of Valheiman](https://thunderstore.io/c/valheim/p/treextr/PathOfValheiman/) [6.0.11] (its slots, skill gems, character sheet, Salvage and
  Enchant inside Jatify UI's windows).
- **Language:** English only for now.
- **Version:** 0.5.1, made for Valheim 1.0.21.
- **Controls:** mouse and keyboard; there's no gamepad support yet.

Most parts can be switched off on their own, and taking the mod out keeps your character and items (see *Taking it
out*).

**One UI that you arrange yourself:** every part of the HUD and every window is a piece you can move, resize, hide and
set up in *Layout mode* (see *Make it your own*). Two ready-made layouts come with it: *Minimal* (the default: less on
screen, one hotbar, your tools on Alt) and *Classic* (the look up to 0.4.0). Each character keeps its own layout, and
the first time a character loads you choose where to start. The pictures below show Classic where the two differ.

![The Minimal layout: thick bars, one hotbar, food and meads beside it](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/hud-minimal.webp)

![Minimal's Bag and Crafting windows](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/inventory-minimal.webp)

![The inventory and crafting panel](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/inventory.webp)

---

## Install

- **With a mod manager** (r2modman, Gale, Thunderstore): install Jatify UI, and VNEI if you want the full Compendium.
- **By hand:** copy what is in the zip's `plugins` folder (`JatifyUI.dll` and its `campfire-loading` folder) into a
  new `BepInEx/plugins/JatifyUI` folder. Keep them together: the loading screen looks for its art beside the DLL.
- **On a dedicated server** (optional): the same DLL in the server's `BepInEx/plugins`. It draws nothing there; it only
  runs stations on Auto and answers players' Automation tabs (see *Servers and multiplayer*).

---

## A walk through it

### 1. Starting up

- **Title menu:** large centred entries, with *Mods* and *Jatify UI* among them, and the "modded" notice tucked into a card.
  Up to four of your characters wait at the fire behind it.

![The title menu, with four characters at the fire](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/title.webp)

- **Character screen (Campfire):** your characters stand at a campfire, their list on the right, your worlds and servers
  on the left. Every window you open from here is in the same look.
    - Drag characters to reorder them; the first four stand at the fire. The screen reopens on your last character,
      world or server.
    - The servers tab keeps your favourites, and can remember their passwords.
    - From here you also reach your Steam **achievements**, your character's **stats**, a world's **modifiers**, and
      **Manage saves** for backups, restoring and moving saves between your computer and the cloud.
    - Before Valheim deletes a save, a copy goes to a `campfire-backups` folder.

![The character screen: Sigrid at the fire, worlds on the left, characters on the right](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/charscreen.webp)

![A world's modifiers](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/cs-modifiers.webp)

![Manage saves: characters, their backups and where they're stored](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/cs-saves-chars.webp)

- **Loading screen:** a bar with the world's name and what it's loading, over one of Iron Gate's press-kit paintings.

![The loading screen: the world's name over Iron Gate's art](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/loading.webp)

> Settings: `Start Screen` → `TitleMenu`, `CharacterScreen`, `TitleParty`, `LoadingScreen`.
> With `CharacterScreen` off, `HUD` → `TitleScreen` restyles Valheim's own character and world panels instead.

### 2. Out in the world

![The HUD in the Meadows at dawn: the compass, the minimap, health, stamina, eitr and adrenaline, and the action bars](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/hud.webp)

- **Health, stamina and eitr:** rounded bars with numbers.
    - The **1–8** bar with the **tools** bar to its left; `ActionBarPanels` puts glass panels behind them.
    - **Food** and **meads** have a bar of their own right of the 1–8 bar, with their keys.
- **Minimap:** biome, coordinates, day and time, and the wind; it can also show your computer's clock.
- **Nameplates** over creatures and players:
    - A fine line with the name between two small knots and the creature's stars underneath.
    - Other players' names are red when their PvP is on and blue when it's off.
- **Bosses** get a long bar under the compass, with their portrait at its end if you turn on `BossIcon`.
- **Sailing:** the ship's controls and the wind are restyled while you steer.
- **Raids:** a banner under the compass names the raid, with the time left as a thin bar.

![A raid banner under the compass](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/raid.webp)

- **Riding:** you get a portrait frame for your mount (Fed or Hungry, its health and stamina) next to your own bars.

![Riding: the mount frame next to Sigrid's bars](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/mount.webp)

- **Damage numbers:**
    - In Norse lettering.
    - Amber for weak spots, blue when resisted, red for hits you take.

![A sword hit on a training dummy: the damage number, its nameplate and a skill-up banner](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/damage.webp)

- **The compass** shows map pins near you with their distance.
- **Cheat flags:** while god mode, ghost, flying, no-cost or devcommands is on, a tab in the top left says so.

![The cheat flags strip in the top left, with god mode on](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/flags.webp)

- **Messages:**
    - Valheim's messages are restyled, and saving shows a small "Saving world… / World saved" line under the compass.
    - Picked-up items float up from your character as "+1".
    - Skill-ups arrive as a banner in the middle of the screen.
    - New recipes and materials arrive as cards; a burst of them folds into one card after the first two.
    - Achievements you earn get a banner under the compass.

![Picked-up items floating up as +1 with their icons](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/pickup.webp)

![Achievement banners under the compass](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/banner.webp)

- **Low health** pulses a soft red at the screen edges, and running out of eitr flashes once.

![Low health: the bar nearly empty and the red edge](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/lowhealth.webp)

- **Hover cards** say how long is left on plants, fermenters, beehives, smelters, cooking stations and ovens.

![A beehive's hover card: time to the next honey](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/hover.webp)

- **Aim** at a tree or rock to see its health (off by default).
- **Ping** the spot under your crosshair for everyone, without opening the map.

> Settings: `HUD`, `Compass` (`ShowPins`, `ShowNames`, `PinRange`). Keys: `PingAtCrosshair`.

### 3. Your pack

- **More room:** up to four extra inventory rows (two by default).
    - When the game saves, their items are stored inside Valheim's own rows, so a game without the mod still has them,
      as long as those rows have room. Jatify warns you when they don't.
- **Reserved rows** for food, tools and meads:
    - Each slot has its own key (see *Keys*).
    - The food and meads rows take only food and meads; the tools row takes anything you want on a key (a knife, a
      circlet, a weapon to swap to).
    - Pickups never land there by accident.
- **Where pickups land:** the bag rows first, the hotbar last, never a locked slot.
- **Worn gear** leaves the grid for an equipment column around a live view of your character, with durability on each
  slot; the PvP switch sits in the top panel.
    - The **Wishbone** and **Wisplight** have slots of their own, and keys you pick up go into a key pouch; doors still
      take them from there.
    - A **Stats** tab lists your stats and resistances, counting meads and set bonuses.
    - A **Skills** tab lists every skill with its level and progress, sorted as you choose.

![The skills tab](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/skills.webp)

- **Item tooltips** are full cards:
    - picture, quality, lore, and a two-column stat table;
    - what changes compared with what you're holding or wearing;
    - set pieces and their bonus;
    - the keys you can use on that item.

![A tooltip comparing an axe with the sword in hand](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/compare.webp)

- **Inventory tools:**
    - **Tidying:** sort, merge split stacks, and lock slots (Alt + click).
    - **Nearby chests:** *To chests* puts things away into nearby chests that already hold them; *Restock* tops your
      stacks back up from them.
    - **Trash:** a slot that asks before it destroys anything, and the Delete key does the same.
    - **Armour** goes on and off instantly, without Valheim's equip delay (a setting, on by default).
    - **Coins** weigh a tenth of Valheim's by default: a switch and an amount per coin, down to nothing (only your own
      carry weight changes).
    - **Your grave:**
        - Picking it up puts your gear back on as it was when you died: everything, armour only, or armour and weapons.
        - It shows on the compass with its distance, however far away.
        - It can be taken just by walking into it (off by default).

> Settings: `Grave` → `ReequipGear`, `ReequipWhat`, `CompassMarker`, `PickupOnTouch`.
> `Inventory` → `ExtraRows`, `PickupOrder`, `InstantEquip`, `LighterCoins`, `CoinWeight`, `ConfirmDelete`, `CharacterView`,
> `CharacterIdle`, `TooltipKeys`. Keys: `QuickStack`, `Restock`, `Merge`, `Sort`.

### 4. Chests

![A chest window next to the inventory, its search ringing the wood stacks](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/chest.webp)

- **The window** is sized to the chest, with icon buttons that explain themselves when you hover them:
    - take everything;
    - fill up the stacks you carry;
    - put everything in;
    - put in only what the chest already holds;
    - sort;
    - rename.
- **Search** dims everything that doesn't match.
- **Locked slots** in a chest are saved with it, so everyone's *take* and *sort* leave them alone.
- **The foot of the window** shows the chest's weight and a *Used for crafting* switch.
- **A look at a chest** shows a small card with its name, how full it is and what's inside, without opening it.
- **Item chests:** a chest can be kept for one item, and its icon then shows on the front of the chest like a label.
  Everyone running Jatify sees and keeps to it.

![A chest kept for wood, its label on the front](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/label.webp)

> Keys: Ctrl + Q puts in what the chest already holds, Ctrl + E takes everything. `PutAll`, `PutSimilar`, `TakeAll`,
> `TakeSimilar`, `ChestSort` can be bound under `Keys` too.

### 5. At the workbench

- **Crafting panel:**
    - **Finding recipes:** search (Ctrl + F), category filters, favourites (a star), and a list or grid view.
    - **The recipe:** a full card with its stats and materials.
    - **Amount:** a stepper for crafting several at once.
- **Queue:** add recipes and they're crafted one after another.

![The craft queue: crafting now, the next ones listed](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/queue.webp)

- **Nearby chests:**
    - Crafting and building can count and take materials from chests within reach.
    - A chest can be left out of this.
- **Build menu:** the hammer's categories as tabs, a search over every piece, *Can build now*, type and region filters,
  and each piece's costs counted from your bag and nearby chests.
    - While you place a piece, a card shows what it is and what it costs.

![The build menu](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/build.webp)

![Placing a piece: its card with what it costs](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/placing.webp)

- **Stations on Auto:** smelters, kilns, furnaces, refineries, fermenters, fires, ovens, shield generators and ballistas
  can be switched to *Auto*.
    - You choose what each may take (all off at first), and they refill themselves from nearby chests while you're
      within 40 m.
    - On a server running Jatify, smelters and fermenters keep going while nobody is near.

![A smelter's Auto card](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/smelter.webp)

- **Area pickup:** hold a key while picking a berry bush, crop, mushroom or beehive to pick everything around it.
- **Traders** (Haldor, Hildir and the Bog Witch) get a proper shop window: their goods as tiles with prices, a
  card for the one you pick with a quantity, and your valuables to sell.

![Haldor's shop](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/trader.webp)

> Settings: `Crafting`, `Automation` (`Smelters`, `AreaPickup`, `AreaRadius`, `AreaSameOnly`), `Inventory` →
> `CraftFromChests`, `BuildFromChests`. Keys: `AreaPickup`, `SmelterWindow`.

### 6. The map

![The world map with pins of every kind, a group of four, and the pin list](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/map.webp)

- **Pins:** more pin kinds (ore, dungeon, cave and others), sizes you choose, and names that don't pile on top of each other.
    - A pin list sorted by distance, a search, filters by kind, and undo for a pin you removed.
- **Live marks:** portals, ships and carts appear on the map by themselves, and a portal shows where it leads.
- **Crowded areas:** groups of nearby pins fold into one; hover it for the list, click it to keep the list open, click a pin in it to zoom there.
- **Zoom:** the map can zoom closer than Valheim allows (`Map` → `ZoomIn`, off by default).
- **Discovery:** ore deposits and dungeon entrances you walk past can pin themselves (both off by default).
    - Ore pins are crossed off once mined out.

> Settings: `Map`, `HUD` → `RealClock`.

### 7. The character panel

![The Compendium: Silver's page](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/compendium.webp)

![Achievements by category, with points and progress](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/achievements.webp)

Seven tabs beside your inventory:

- **Crafting**.
- **Achievements:**
    - Categories, progress, and the date you earned each one.
    - Track any of them in the top-left corner; U folds the tracker to its header (a setting).
    - A *Statistics* page shows your all-time numbers.
- **Trophies**.
- **Texts:** the runestones and lore you've read.
- **New Recipes:** a log of everything you've unlocked and when.
- **Compendium:** a book of what you know of Valheim. It has chapters, an A–Z list, and a page for each entry.
    - Each page tells you how the thing is made, what it's used for, and where else it comes from.
    - Every item named on a page links to its own page.
    - Things you haven't found yet read "Not yet discovered" unless you ask to see them.
    - A developer box can show the internal ids.
    - With VNEI installed, creatures, drops and station conversions are included too.
- **Automation:** one row per kind of station, with how many you have and how many are on Auto. Switch a kind on, then
  pick what it may take. Everything starts off.

![New Recipes: what you unlocked and when](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/recipes.webp)

![Automation: each kind of station and its Auto switch](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/automation.webp)

> Settings: `Compendium` → `ShowUndiscovered`, `DeveloperInfo`; `HUD` → `AchievementTracker`, `AchievementBanners`.

### 8. The pause menu

- **World card:** the day, who's online, the last save, how many mods are loaded and the join code.
- **Players:** who is here, where they are if they share their position, and the invite code to copy. The host and
  admins can kick.

![The pause menu: the world card, with What's new! on it](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/menu.webp)

- **Jatify UI:** one settings window: General, each kind of HUD piece and window, Keys, Colours and Server. Changes
  apply at once. Its orange *Layout mode* button lets you arrange the screen (see *Make it your own*). The few settings
  without a place in it are on a searchable page behind the *Settings* tab above the inventory.
- **Mods:** a searchable page for every other mod's settings.

![The Jatify UI settings window](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/settings.webp)

### 9. Writing

- **Signs, portals and tamed animals:** naming them uses a text box that says what you're writing.
    - Signs get a live preview.
    - Portals tell you whether another portal already uses that name.

![Writing on a sign: the text box with its live preview](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/rename.webp)

---

## Keys

| Does | Key |
|---|---|
| Open the Bag and Crafting (Minimal) | Tab (Valheim's inventory key) |
| Open the Character window (Minimal) | K |
| Food slots 1–3 | Z, X, C (Minimal: Shift + Z, X, C) |
| Mead slots 1–3 | Shift + Z, X, C (Minimal: Z, X, C) |
| Tool slots 1–6 | Alt + Z, X, C, V, B, N (Minimal: four slots, Alt + Z, X, C, V, shown while you hold Alt) |
| Put things into nearby chests | P |
| Top up your stacks from nearby chests | L |
| Open chest: put in what it already holds | Ctrl + Q |
| Open chest: take everything | Ctrl + E |
| Search recipes | Ctrl + F |
| Lock a slot | Alt + click |
| Ping where you look | Alt + middle mouse |
| Area pickup | hold Left Shift while picking |
| Open a station's Auto card | hold Left Shift while using it |
| Fold the achievement tracker | U |

The number of slots and their keys follow the choice each character made on its first load (Classic or Minimal), not the
layout loaded later. Most of these can be changed under *Keys* in the Jatify UI settings window; Ctrl + Q, Ctrl + E, Ctrl + F and Alt + click are fixed. `Merge`, `Sort` and the chest buttons are free to bind.

---

## Make it your own

- **Layout mode:** press Esc, *Jatify UI*, then the orange *Layout mode* button.
    - Every HUD part and window shows as a named box: drag it, and click it for a card to resize, fade, hide or reset
      it (Ctrl + right-click also resets it). Boxes
      snap to a grid, to each other and to the screen's centre lines, and there's undo.
    - Click a piece for its card: bars have length, thickness, direction and numbers; slot rows have slot size,
      spacing, columns and a back panel; the minimap, compass, buffs, food icons and nameplates have their own options.
    - *Compact* or *Roomy* sets the size of the Bag, Character and Crafting windows.
    - Start again from the *Minimal* or *Classic* preset at any time, copy a layout from another character, or copy
      and paste one as text to share it. *Reset all* needs a second click.

![Layout mode: every piece a named box, with the hotbar's options open](https://raw.githubusercontent.com/imdizmo/JatifyUI/main/docs/img/layout.webp)

- **Settings** are saved in `BepInEx/config/jatify.ui.cfg`. Change them in the *Jatify UI* window in the pause menu,
  in a BepInEx configuration manager, or in the file.
- **Typeface and text size** for the whole UI are under *General* in that window.
- **Colours and size:** the accent, panel, text and bar colours can be picked under *Colours* in the *Jatify UI* window:
  a ready colour, a hex code, or any colour from the picker behind the colour wheel. In a world, the picker's *Preview*
  shows the real inventory and HUD in the colour before you apply it. Every colour, the corner radius, the text size and
  the interface scale live in `BepInEx/config/jatify.ui/theme.json`.
    - Save the file and the game restyles itself while you play.
- **Ornaments:** the knotwork can be switched off for plain panels (`Panels` → `Knotwork`).
- **Cursor:** Jatify's cursor comes in four sizes, or you can keep your system's (`HUD` → `JatifyCursor`, `CursorSize`).
- **Your character in the inventory:** it idles and breathes, holds still, or isn't drawn at all (`Inventory` →
  `CharacterView`, `CharacterIdle`).

---

## Servers and multiplayer

- **Only you need it.** Jatify is a client mod; everyone else can play without it.
- **On a dedicated server**, it does two extra things:
    - It keeps smelters and fermenters on Auto working while nobody is near them, drawing from their owner's chests.
      What they make waits on the station until someone running Jatify comes by.
    - It answers each player's Automation tab with all their stations, not just the ones loaded around them.
- **When you host**, your game is the server, so that already works.
- **Server settings:** a server running Jatify hands its gameplay settings to the players who join (Automation, chest
  range, crafting and building from chests, coin weight, ore and dungeon detection). Each player's own come back when
  they leave; looks and keys are always the player's own.
    - **Server > LockConfiguration** (on): only the server's admins (Valheim's `adminlist.txt`) change them in game.
      Off: anyone on the server can. The settings page shows the server's value on those rows.
    - A server without Jatify changes nothing, and nobody is turned away for not having it.
- **Item chests and locked chest slots** are saved on the chest itself, so every player running Jatify sees and keeps
  to them.

---

## Alongside other mods

- **VNEI:** read by the Compendium. VNEI's own button by the crafting tabs is hidden, since the Compendium replaces it.
    - VNEI's favourites and the Compendium's marks are the same list.
- **Valheim Enchantment System:** its enchant button sits with Repair in Jatify's look, and item tooltips and the
  crafting details show the scrolls an item takes, with how many you have.
- **Fate Woven:** its panel opens from a tab on the Bag's edge, with Fate Woven's icon, in place of its
  floating button. Its panel and a chest share crafting's spot: whichever you opened last shows. It works together
  with Path of Valheiman.
- **Path of Valheiman:** its equipment, rings, trinkets, quiver, utility and quick slots sit in Jatify's Character and
  Bag windows; its skill-gem board and character sheet are in the Skills and Stats tabs; Salvage and Enchant are tabs
  in the crafting window; its food, potions, arrows and tools show in Jatify's HUD bars.
    - Jatify's chest crafting, building from chests and Automation step aside for Path of Valheiman's own; a one-time
      notice says so.
- **ExtraSlots and AzuExtendedPlayerInventory:** their quick and food rows sit inside the Bag window (a key above each
  slot), and a *More slots* tab on the Bag's edge opens their equipment slots.
- **Advanced_Backpacks:** its portal-slot dock keeps its own look. Crafting from chests never uses one of its backpacks,
  and the trash won't destroy one that still holds items.
- **Campfire:** built in as the character screen. If the standalone Campfire mod is installed, Jatify leaves the
  character screen, the party at the fire and the loading screen to it.
- **Mods by the same author** (MapTeleport, AdminHammer, BuffMeDaddy) use Jatify's fonts and theme colours when it's
  installed. Without it they keep the same panels and colours, with Valheim's fonts.

---

## For mod authors

Jatify has a small public class, `Jatify.UI.Look`, for mods that want to fit in. Find it at runtime, so your mod never
needs Jatify to load. Please use it rather than hooking into Jatify's panels or reading `theme.json`: both change
between versions, and this class only ever gains methods. Each method has one signature, so a lookup by name works.

```csharp
// BepInEx plugin GUID "jatify.ui"; returns null without Jatify
var look = BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("jatify.ui", out var p) && p.Instance != null
    ? p.Instance.GetType().Assembly.GetType("Jatify.UI.Look") : null;
look?.GetMethod("AddHeaderButton").Invoke(null, new object[] { "MyMod.Runes", runesIcon, "Runes", "Opens your runes", (Action)OpenRunes, 0, null });
```

| Member | What it does |
|---|---|
| `Version` (const int) | 3 here. Check it before using something newer than 1 (`AddBar`, `RemoveBar` and `BarSlot` came with 3). |
| `Color(token)`, `Font(kind)`, `Rounded(r)`, `Ring(r)`, `Icon(name)` | Jatify's theme colours, fonts, panel sprites and icons. |
| `ThemeChanged` (event) | The player changed the theme; read the colours again. |
| `AddHeaderButton(id, icon, title, tooltip, onClick, order, lit)`, `RemoveHeaderButton(id)` | A square button in the inventory header, after Jatify's own. `lit` (optional, `Func<bool>`) shows it lit while your window is open. |
| `WindowRect(name)`, `LayoutChanged` (event) | Where Jatify draws `inventory`, `crafting`, `character`, `chest`, `health` and `hotbar`, in screen pixels (origin bottom left); `Rect.zero` while hidden. |
| `AddStatusBar(id, label, colour, value, max, order)`, `RemoveStatusBar(id)` | A bar in the HUD's health column, in the row under stamina, while `max` is above 0. |
| `AddBar(id, label, slots, item, key, use, order)`, `RemoveBar(id)`, `BarSlot(id, index)` | An action bar of 1 to 16 slots that the player places and shapes in Layout mode like Jatify's own (columns, slot size, spacing, back panel). `item(i)` is what slot `i` holds, `key(i)` its key text, `use(i)` runs when the slot is clicked; each may be null. `BarSlot` is the slot's `RectTransform`, to draw your own content on. |
| `SetReserve(bar, amount)` | A darker reserved part at the end of `health`, `stamina` or `eitr`. `null` clears it. |
| `Keys()` | Jatify's set keys by setting name, to warn about clashes. |

A callback that throws is logged with its id and switched off; it never breaks the UI.

---

## Taking it out

You can remove Jatify at any time. Before you do:

- **Empty the Wishbone and Wisplight slots and the key pouch** into your bag. Those items are kept without the mod, but
  you can't see them until it's back.
- **Make room in Valheim's own rows** for what's in the extra rows. Jatify warns you if they won't fit.
- **With AzuExtendedPlayerInventory:** if Jatify says items are waiting in its hold (only after a first load with a full
  bag), free a few bag slots and let them come back first. Like the slots above, they're kept without the mod but out of
  sight until it's back.

Without the mod:

- Map pins keep their place and name, but lose their Jatify icon.
- Chests stop keeping to their item and their locked slots (both come back if you reinstall).
- Stations on Auto stop refilling themselves.

---

## Not there yet

- English only.
- Without VNEI, the Compendium has no creatures, drops or station conversions, only Valheim's crafting recipes and
  build pieces.
- Stations on Auto have no per-item limits yet.
- Ore detection doesn't check line of sight.
- No gamepad support.
- Extra slots from mods not listed under *Works with* are untested; they may only show on the Mod slots tab, or not at all.

---

## Good to know

- Jatify makes no web requests. Outside the game it only opens your saves folder (from *Manage saves*), and the Discord and Buy me a coffee pages when
  you click them.
- Problems and ideas: [GitHub issues](https://github.com/imdizmo/JatifyUI/issues).

---

## Changes

- **0.5.1:** the Food, Tools and Meads slots are rows in the Bag window again, with a tab to hide them.
- **0.5.0:** Layout mode (move, resize and set up every HUD part and window), Minimal and Classic as presets, one
  settings window, Path of Valheiman support, one arrangement for slot mods.
- **0.4.0:** a colour picker with a live preview, Fate Woven and Advanced_Backpacks support, version 2 of the API for
  mod authors, key hints at the screen's edge.
- **0.3.0:** orange look and new icon, a reworked inventory and HUD, ExtraSlots, backpack and Quick Stack Store support,
  a What's new window.
- **0.2.1:** Valheim Enchantment System support, server settings for everyone on a server, an A to Z skill order.
- **0.2.0:** EpicLoot, AzuExtendedPlayerInventory and AzuCraftyBoxes support, a faster build menu, fixes.
- **0.1.0:** first release.

The full notes are in the changelog (Thunderstore's Changelog tab, or `CHANGELOG.md` in the download).

---

## Credits

- **Fonts:** Space Grotesk and JetBrains Mono, both under the SIL Open Font License; Valheim's own Norse and Averia fonts
  for titles and lore.
- **Icons:** [Phosphor Icons](https://phosphoricons.com) (MIT), redrawn where needed.
- **Server settings:** [ServerSync](https://github.com/blaxxun-boop/ServerSync) by blaxxun (MIT-0), built in.
- **Loading art:** Iron Gate's Valheim press kit.
- **Knotwork:** drawn for Jatify.
- **Code:** written together with Claude (Anthropic's AI), which shows up as a co-author in the commit history.

Jatify UI is an unofficial, fan-made mod. It is not made, endorsed or supported by Iron Gate AB. Valheim is a trademark
of Iron Gate AB.

Source: https://github.com/imdizmo/JatifyUI (MIT; the MIT licence covers Jatify UI's own code only)
