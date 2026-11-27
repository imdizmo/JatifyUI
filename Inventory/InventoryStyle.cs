using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jatify.UI
{
    // Inventory, first slice: Valheim keeps all item handling (drag, split, use, tooltips); Jatify UI
    // restyles what it draws. Slots become the design's (rounded raised box, 60 px, 6 px gaps, 36 px
    // icon, labels 7 px from the corners), the wooden panel becomes a glass panel with a header.
    // Undo: slots are rebuilt by Valheim from its untouched prefab; panel changes are recorded and put back.
    internal static class InventoryStyle
    {
        private const float Header = 52f;
        private static float Slot => Cfg.Minimal ? 50f : 60f;   // design: 60 px slots, 7 px apart; Minimal: 50, 6 apart (user: smaller)
        private static float Gap => Cfg.Minimal ? 6f : 7f;
        private static readonly AccessTools.FieldRef<InventoryGrid, int> GridW = AccessTools.FieldRefAccess<InventoryGrid, int>("m_width");
        private static readonly AccessTools.FieldRef<InventoryGui, InventoryGrid> ContainerGrid = AccessTools.FieldRefAccess<InventoryGui, InventoryGrid>("m_containerGrid");
        private static float _chestSpaceWas;
        private static CanvasGroup _craftFade, _fade;   // _fade: the whole inventory fades in and out where it stands (not Valheim's slide)
        private static readonly AccessTools.FieldRef<GuiBar, Color> BarColor = AccessTools.FieldRefAccess<GuiBar, Color>("m_originalColor");
        private static ThemeData _t;
        private static InventoryGui _for;
        private static float _spaceWas;
        private static Vector2 _posWas, _craftWas, _infoWas;
        private static readonly Ledger _l = new Ledger();
        private static readonly List<Graphic> _off = new List<Graphic>();
        private static readonly List<GameObject> _ours = new List<GameObject>();
        private static TextMeshProUGUI _armor, _weight;
        private static Equipment _eq;
        private static Trash _trash;
        internal static Trash TrashSlot => _trash;
        internal static RectTransform Frame => _frame;
        internal static RectTransform InfoPanel => _for != null && _for.m_info != null ? _for.m_info.Find("jatify-panel") as RectTransform : null;
        private static int _rowsShown = -1;
        private static Image _weightFill;
        private static int _armorShown = -1, _wShown = -1, _wMaxShown = -1;

        internal static void Apply(ThemeData t)
        {
            _t = t;
            var g = InventoryGui.instance;
            if (g == null) return;
            Log.Info($"inventory restyle: player {(g.m_player != null)}, grid {(g.m_playerGrid != null)}, crafting {(g.m_crafting != null)}, info {(g.m_info != null)}, container {(g.m_container != null)}");
            if (_for == g) { Restore(); }                  // theme change: rebuild with the new colours
            _for = g;
            var grid = g.m_playerGrid;
            _spaceWas = grid.m_elementSpace;
            grid.m_elementSpace = Slot + Gap;
            GridW(grid) = 0;                                // Valheim recreates the slots on its next update

            var panel = g.m_player;
            _posWas = panel.anchoredPosition;
            if (g.m_crafting != null) _craftWas = g.m_crafting.anchoredPosition;
            if (g.m_info != null) _infoWas = g.m_info.anchoredPosition;
            foreach (var name in new[] { "Bkg", "Darken", "Armor/bkg", "Armor/armor_icon", "Armor/ac_text", "Weight/bkg", "Weight/weight_icon", "Weight/weight_text" })
            {
                var tr = panel.Find(name);
                var gr = tr != null ? tr.GetComponent<Graphic>() : null;
                if (gr != null && gr.enabled) { gr.enabled = false; _off.Add(gr); }
            }

            // Everything of ours sits in one frame laid out in design pixels (the live design's 850 x 930 panel
            // at 160, 32); Layout() keeps it there. The vanilla grid is moved so its first cell is at 445, 123.
            _frame = Kit.Node(panel, "jatify-frame"); _frame.SetAsFirstSibling(); _ours.Add(_frame.gameObject);
            var (line, pfill) = Kit.Box(_frame, "jatify-panel", Theme.C(t.glass), Theme.C(t.line2), 14);
            line.rectTransform.Fill(); line.raycastTarget = true;           // the panel swallows clicks like the wood did
            _panel = line.rectTransform; _acts.Clear();
            Knots.Corners(line, pfill, 14, Theme.C(t.accent));
            bool min = Cfg.Minimal;
            if (min)
            {   // Minimal: two windows, Character (figure, equipment, stats) and Bag (the grid, its actions and weight); sized in PlaceFrame
                line.gameObject.SetActive(false);
                RectTransform Win(string n) { var (wl, wf) = Kit.Box(_frame, n, Theme.C(t.glass), Theme.C(t.line2), 14); wl.raycastTarget = true; Knots.Corners(wl, wf, 14, Theme.C(t.accent)); wl.rectTransform.SetAsFirstSibling(); return wl.rectTransform; }
                _bagPanel = Win("jatify-bag"); _charPanel = Win("jatify-character-window");
                _bounds = Kit.Node(_frame, "jatify-bounds");   // nothing drawn: what Layout mode measures (PlaceFrame)
                // the Character window's parts in a node of their own, so Layout mode can move that window apart from the Bag
                // (user: detached, but it still opens and closes with the inventory). It fills the frame, so the parts keep their places.
                _charGroup = Kit.Node(_frame, "jatify-char-group").Fill(); _l.Own(_charGroup);
                _charBounds = Kit.Node(_charGroup, "jatify-char-bounds");
                var ct = _charTitle = Kit.Text(_frame, "CharTitle", "", Fonts.Norse, 22f, Theme.C(t.text)); ct.alignment = TextAlignmentOptions.Center; ct.rectTransform.At(70, 0, CharW - 140, 52); ct.overflowMode = TextOverflowModes.Ellipsis;   // the player's name, centred (user), clear of the PvP switch (PlaceFrame)
                _charLine = Kit.Img(_frame, "CharHeadLine", null, Theme.C(t.glassLine)).gameObject; ((RectTransform)_charLine.transform).At(3, 52, CharW - 6, 1);   // inside the border (2 px sprite margin + the 1 px line)
            }
            var head = _head = Kit.Node(_frame, "jatify-header").At(min ? BagX : 0, 0, min ? BagW : 850, 52);
            var hl = Kit.Img(_frame, "HeadLine", null, Theme.C(t.glassLine)); hl.rectTransform.At(min ? BagX + 3 : 0, 52, min ? BagW - 6 : 850, 1); _headLine = hl.rectTransform;   // Minimal: inside the border
            var title = Kit.Text(head, "Title", min ? "Bag" : "Inventory", Fonts.Norse, 22f, Theme.C(t.text)); title.alignment = TextAlignmentOptions.MidlineLeft; title.rectTransform.At(18, 0, 90, 52);
            // weight chip (with its mini bar) and armour chip, right-aligned (design: 668 / 791, 30 tall)
            // Weight stays in the header (user: clearer than Carry in the card); Armour lives in the stats card
            var wChip = Chip(head, 13f, 202f, "Weight", t, out _weight);
            var bar = Kit.Panel(wChip, "Bar", new Color(1f, 1f, 1f, 0.1f), 2); bar.rectTransform.anchorMin = bar.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            bar.rectTransform.pivot = new Vector2(0f, 0.5f); bar.rectTransform.anchoredPosition = new Vector2(82f, 0f); bar.rectTransform.sizeDelta = new Vector2(46f, 4f);
            _weightFill = Kit.Panel(bar.rectTransform, "Value", Theme.C(t.stamina), 2); var fr = _weightFill.rectTransform; fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(0.5f, 1f); fr.offsetMin = fr.offsetMax = Vector2.zero;
            _wShown = _wMaxShown = -1;
            // actions (design: To chests / Restock / Merge / Sort from x 105, 4 apart)
            float bx = min ? 62f : 105f; string L(string s) => min ? "" : s;   // Minimal: icon-only (the Bag window is narrower)
            // Minimal: the Character window has its own key; a button for it too, first in the row (user)
            if (min) { bx = Action(head, bx, "", "host_helmet_icon", t, "Character\nShows the Character window with the inventory, or not. Your choice is kept.", ToggleCharacter); _charBtn = _acts[_acts.Count - 1].rt.GetComponent<Image>(); }
            bx = Action(head, bx, L("To chests"), "to-chest", t, "To chests\nPuts what nearby chests already hold into them.", () => { var p = Player.m_localPlayer; if (p && !Pov.QuickStack(p) && !Qss.QuickStack(p)) InvActions.Say($"Put {InvActions.ToChests(p)} stack(s) into nearby chests"); });
            bx = Action(head, bx, L("Restock"), "from-chest", t, "Restock\nTops up your stacks from nearby chests.", () => { var p = Player.m_localPlayer; if (p && !Qss.Restock(p)) InvActions.Say($"Took {InvActions.Restock(p)} stack(s) from nearby chests"); });
            bx = Action(head, bx, L("Merge"), "merge", t, "Merge\nJoins split stacks of the same item.", () => { var p = Player.m_localPlayer; if (p) InvActions.Say(InvActions.Merge(p) ? "Merged stacks" : "Nothing to merge"); });
            _sortText = null; _sortTip = null;
            bx = Action(head, bx, L("Sort · " + InvActions.SortModes[InvActions.SortMode]), "sort", t, SortTip(), () =>
            {   // click sorts; click again within 2 s switches the order and sorts again
                var p = Player.m_localPlayer; if (!p) return;
                if (Qss.Sort(p)) return;   // Quick Stack Store: its sort, by its own settings
                if (Pov.Sort(p)) return;   // Path of Valheiman, once its tree gives the player a bag sort
                if (Time.unscaledTime - _lastSort < 2f) InvActions.SortMode = (InvActions.SortMode + 1) % InvActions.SortModes.Length;
                _lastSort = Time.unscaledTime;
                InvActions.Sort(p);
                if (_sortText != null) _sortText.text = "Sort · " + InvActions.SortModes[InvActions.SortMode];
                if (_sortTip != null) { var st = SortTip().Split('\n'); _sortTip.Set(st[0], st[1]); }
            });
            if (Azu.Drives)
            {   // AzuEPI's own screens, opened by its (hidden) toggle buttons; icon buttons after Sort
                var tipPrefab = grid.m_elementPrefab.GetComponent<UITooltip>()?.m_tooltipPrefab; float ax = min ? bx + 8f : 505f;
                ax = IconAction(head, ax, "tab-eye", "Vanity", "Change how your gear looks without changing its stats (AzuEPI)", "AzuEPI_VanityToggleButton", tipPrefab, t);
                ax = IconAction(head, ax, "shield-knot", "Loadouts", "Save sets of gear and put one on at once (AzuEPI)", "AzuEPI_LoadoutsToggleButton", tipPrefab, t);
                IconAction(head, ax, "tab-book", "Stats", "Your full character sheet (AzuEPI)", "AzuEPI_StatsToggleButton", tipPrefab, t);
            }
            _tipPrefab = grid.m_elementPrefab.GetComponent<UITooltip>()?.m_tooltipPrefab;
            BuildModButtons();
            _armorShown = _wShown = _wMaxShown = -1;
            _eq = new Equipment(_frame, t, grid.m_elementPrefab.GetComponent<UITooltip>()?.m_tooltipPrefab);
            var mask = grid.GetComponent<RectMask2D>();                    // our rows sit outside vanilla's grid rect: do not clip them
            if (mask != null && mask.enabled) _l.Do(() => mask.enabled = false, () => { if (mask != null) mask.enabled = true; });
            if (!Cfg.Minimal) SectionLabel(_frame, "ACTION BAR", "KEYS 1–8", 285, 67, 529, t);   // Minimal: the action bar is on the HUD, under the window
            _invLabel = SectionLabel(_frame, "INVENTORY", "", Cfg.Minimal ? 285f + MinGridDx : 285f, Cfg.Minimal ? 67f : 184f - BagLift, Cfg.Minimal ? 8f * Pitch - Gap : 529f, t); _countsShown = null;
            // Food / Tools / Meads: three columns of six under the equipment (design .belts)
            var beltLine = Kit.Img(_frame, "BeltLine", null, Theme.C(t.glassLine)); _beltLine = beltLine.rectTransform;
            Knots.Divider(beltLine, true, Theme.C(t.accent));   // design .kdiv.shield: the shield knot above Food / Tools / Meads
            _beltLabels.Clear();
            for (int i = 0; i < SpecialRows.Count; i++)
            {
                var bl = Kit.Text(_frame, "jatify-beltlabel", SpecialRows.Names[i], Fonts.Mono, 11f, Theme.C(t.mute)); bl.characterSpacing = 8f;
                _beltLabels.Add(bl.rectTransform);
            }
            _beltsLaid = -1;
            // the folds as tabs like the trash (user): the bars' under the trash on the right edge, the gear's off the left edge level
            // with the action bar
            if (!Cfg.Minimal) _fold = EdgeTab("jatify-bars-tab", false, "Icon_Radial_WeaponsTools", "Tools, food and meads", "Shows or hides the Tools, Food and Meads rows. They keep working from the HUD.", () => { if (Cfg.BarsCollapsed != null) Cfg.BarsCollapsed.Value = !Cfg.BarsCollapsed.Value; }, t, g, down: true);
            // the column's two tabs work as a switch (user): the open one's tab closes the column, the other's switches to it.
            // Mod slots (other mods' slots on a page of their own) shows only when a mod adds any
            if (!Cfg.Minimal) _modsTab = EdgeTab("jatify-mods-tab", true, "box", "Mod slots", "Shows other mods' slots: backpacks, jewellery, tomes, lanterns...", () => Column(true), t, g);
            if (!Cfg.Minimal) _gearTab = EdgeTab("jatify-gear-tab", true, "host_helmet_icon", "Character", "Shows or hides the character, gear, skills and stats column.", () => Column(false), t, g);
            // Fate Woven's panel: a tab under the column's (FateWoven.cs); its icon is Fate Woven's own, taken once it shows
            if (FateWoven.On && !Cfg.Minimal)
            {
                _fwTab = EdgeTab("jatify-fatewoven-tab", true, "box", "Fate Woven", "Opens or closes Fate Woven: abilities, runes, mastery and blessings.", FateWoven.Toggle, t, g);
                var fic = _fwTab.Find("Clip/Tab/Icon")?.GetComponent<Image>(); if (fic != null) fic.enabled = false;
            }
            // the trash sits under the grid (design position); the item detail box beside it was removed (user)
            StyleInfo(g.m_info, t);
            _trash = new Trash(_frame, t);
            // the key pouch: a tab like the trash's, just above it (user)
            if (!Cfg.Minimal || Pov.Drives)
            {   // Minimal: the pouch is in the Bag window (PlacePouch); with Path of Valheiman's tabs on the Bag's edge, a tab there as well (user)
                _keyTab = Kit.Node(_frame, "jatify-keys-tab").At(849, 0, 52, 60);
                var kclip = Kit.Node(_keyTab, "Clip").Fill(); kclip.gameObject.AddComponent<RectMask2D>();   // under the canvas, so the tooltip isn't clipped
                var kc = _keyTab.gameObject.AddComponent<Canvas>(); kc.overrideSorting = true; kc.sortingOrder = (_frame.GetComponentInParent<Canvas>()?.rootCanvas.sortingOrder ?? 600) + 1; _keyTab.gameObject.AddComponent<GraphicRaycaster>();
                var (kb, _) = Kit.Box(kclip, "Tab", Theme.C(t.glass), Theme.C(t.line2), 10); kb.rectTransform.At(-12, 0, 64, 60);
                _eq?.MovePouch(_keyTab, _frame, (Cfg.Minimal ? BagX + BagW : 850f) - 208f - 10f, 0f);
            }
            if (Pov.Drives)
            {   // its purse: a tab of ours for PoV's own plate (coin total; click or drop coins on it) to sit on, above its other two
                _povPurse = Kit.Node(_frame, "jatify-pov-purse-tab").At(849, 0, 52, 60);
                var pclip = Kit.Node(_povPurse, "Clip").Fill(); pclip.gameObject.AddComponent<RectMask2D>();
                var pc = _povPurse.gameObject.AddComponent<Canvas>(); pc.overrideSorting = true; pc.sortingOrder = (_frame.GetComponentInParent<Canvas>()?.rootCanvas.sortingOrder ?? 600) + 1;
                var (pb, _) = Kit.Box(pclip, "Tab", Theme.C(t.glass), Theme.C(t.line2), 10); pb.rectTransform.At(-12, 0, 64, 60);
                _povPurseSpot = Kit.Node(_povPurse, "Spot").At(2, 8, 48, 44);
            }
            if (Pov.Drives)
            {   // Path of Valheiman's quiver and utility rows: a tab each above the key pouch's, opening a small pouch of its cells (user)
                for (int i = 0; i < 2; i++)
                {
                    int k = i;
                    _povTabs[i] = EdgeTab(i == 0 ? "jatify-pov-ammo-tab" : "jatify-pov-utility-tab", false, "key", i == 0 ? "Quiver" : "Utility",
                        i == 0 ? "Path of Valheiman's quiver and arrows." : "Path of Valheiman's wisp, wishbone and utility seats.", () => PovPopToggle(k), t, g);
                    var icon = _povTabs[i].Find("Clip/Tab/Icon")?.GetComponent<Image>();
                    var item = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(i == 0 ? "ArrowWood" : "Wishbone")?.GetComponent<ItemDrop>() : null;
                    if (icon != null && item != null) { icon.sprite = item.m_itemData.GetIcon(); icon.color = Color.white; icon.rectTransform.At(22, 14, 32, 32); }
                    var (pl, _) = Kit.Box(_frame, "PovPop" + i, new Color(Theme.C(t.glass).r, Theme.C(t.glass).g, Theme.C(t.glass).b, 0.96f), Theme.C(t.line2), 12);
                    var pop = _povPops[i] = pl.rectTransform.At(850f + 52f + 6f, 0, 208, 60); pl.raycastTarget = true;
                    var cv = pop.gameObject.AddComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = (_frame.GetComponentInParent<Canvas>()?.rootCanvas.sortingOrder ?? 600) + 50; pop.gameObject.AddComponent<GraphicRaycaster>();
                    _povPopCells[i] = new RectTransform[4];
                    for (int c = 0; c < 4; c++) _povPopCells[i][c] = Kit.Node(pop, "Cell").At(12 + c * 47, 9, 42, 42);   // places only: PoV decides how many cells its row has, and draws them
                    pop.gameObject.SetActive(false);
                }
            }
            _stats = new StatsCard(_frame, t);
            if (_charGroup != null)
            {
                _charGroup.SetSiblingIndex(_charPanel.GetSiblingIndex());
                foreach (var part in new Transform[] { _charPanel, _charTitle != null ? _charTitle.transform : null, _charLine != null ? _charLine.transform : null, _eq?.Root, _stats.Root })
                    if (part != null) part.SetParent(_charGroup, false);
                _charBounds.SetAsFirstSibling();
            }
            LayBelts();
            var cg = ContainerGrid(g);
            if (cg != null) { _chestSpaceWas = cg.m_elementSpace; cg.m_elementSpace = Slot + Gap; GridW(cg) = 0; }
            ChestPanel.Build(g, t, _l);
            if (g.m_crafting != null && g.m_crafting.GetComponent<CanvasGroup>() == null) _craftFade = _l.Added(g.m_crafting.gameObject.AddComponent<CanvasGroup>());
            var inv = g.m_inventoryRoot; if (inv != null) _fade = inv.GetComponent<CanvasGroup>() ?? _l.Added(inv.gameObject.AddComponent<CanvasGroup>());
            if (_fade != null) { var f0 = _fade; _l.Do(() => { }, () => { if (f0 != null) f0.alpha = 1f; }); }   // never the alpha it had when built: a restyle mid-fade left the inventory faded for good after an unload
        }

        // Vanilla's character panel: the name and the Texts / Skills / Trophies / Achievements buttons and
        // the PvP toggle keep their logic and tooltips; they get a glass panel and rounded tiles.
        private static void StyleInfo(RectTransform info, ThemeData t)
        {
            if (info == null) return;
            foreach (var n in new[] { "Bkg", "Darken", "TitlePanel/BraidLineHorisontalMedium (1)", "TitlePanel/BraidLineHorisontalMedium (2)" }) _l.Off(info.Find(n)?.GetComponent<Graphic>());
            var (line, _) = Kit.Box(info, "jatify-panel", Theme.C(t.glass), Theme.C(t.glassLine), 12);
            _l.Own(line); line.rectTransform.SetAsFirstSibling(); line.raycastTarget = true;
            line.rectTransform.anchorMin = line.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            line.rectTransform.sizeDelta = new Vector2(670f, 140f); line.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            var name = info.Find("TitlePanel/charactername")?.GetComponent<TMP_Text>();
            _l.Txt(name, Fonts.Norse, 24f, Theme.C(t.text));
            if (name != null) _l.Rect(name.rectTransform, r => r.sizeDelta = new Vector2(480f, r.sizeDelta.y)); // the name is wider than vanilla's box
            if (name != null) _l.Rect(name.rectTransform, r => r.anchoredPosition = new Vector2(0f, -12f));   // lower in the header, centred (user)
            _l.Align(name, TextAlignmentOptions.Center);
            // design tab set: Crafting (our panel), Achievements, Trophies, Texts; icon over label, 62 tall.
            // Skills lives in the equipment area's Skills tab and PvP beside it, so vanilla's are hidden.
            _l.Hide(info.Find("Skills")?.gameObject); _l.Hide(info.Find("PVP")?.gameObject);
            // our three tabs: greyscale painted icons (user's, in Valheim's tab style), lit gold like the vanilla tabs.
            // Ours are copies of the vanilla icon (lithud material) with the vanilla button's gold tint.
            var vIcon = info.Find("Trophies/Image") as RectTransform;
            var vBtn = info.Find("Trophies")?.GetComponent<Button>();
            var gold = vBtn != null ? vBtn.colors.normalColor : new Color(1f, 0.718f, 0.36f);
            Image LitIcon(Transform parent, string sprite)
            {
                if (vIcon == null) { var f = Kit.IconImg(parent, sprite, Color.white, 26f); f.name = "Icon"; return f; }
                var go = Object.Instantiate(vIcon.gameObject, parent, false); go.name = "Icon";
                var im = go.GetComponent<Image>(); im.sprite = Kit.Icon(sprite); im.preserveAspect = true; im.raycastTarget = false;
                im.color = gold;   // the vanilla tab button tints its icon with this (ColorTint); lithud adds the painted light
                return im;
            }
            var crafting = Kit.Node(info, "Crafting-tab"); _l.Own(crafting);
            var cic = LitIcon(crafting, "tab-hammer"); cic.rectTransform.sizeDelta = new Vector2(26f, 26f);
            var cbt = crafting.gameObject.AddComponent<Button>();
            cbt.onClick.AddListener(() => { CloseWindows(); Pages.Show(null); });
            foreach (var (n, icon, page) in new[] { ("Recipes-tab", "tab-book", "recipes"), ("Index-tab", "tab-eye", "index"), ("Auto-tab", "tab-hammer", "auto") })
            {
                // another mod works with chests: no Automation, so no tile for it (user)
                if (n == "Auto-tab" && Stock.Other) continue;
                var node = Kit.Node(info, n); _l.Own(node);
                var ic = LitIcon(node, icon); ic.rectTransform.sizeDelta = new Vector2(26f, 26f);
                if (page == "auto") { var sm = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab("smelter")?.GetComponent<Piece>()?.m_icon : null; if (sm != null) ic.sprite = sm; }   // the smelter's own picture
                node.gameObject.AddComponent<Button>().onClick.AddListener(() => { CloseWindows(); Pages.Show(page); });
            }
            if (Pov.Drives)
            {   // Path of Valheiman's appearance page: a tile like the others, opening in the same slot (user)
                var look = Kit.Node(info, "Look-tab"); _l.Own(look);
                var lic = LitIcon(look, "tab-eye"); lic.rectTransform.sizeDelta = new Vector2(26f, 26f);
                var cape = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab("CapeDeerHide")?.GetComponent<ItemDrop>() : null; if (cape != null) lic.sprite = cape.m_itemData.GetIcon();
                look.gameObject.AddComponent<Button>().onClick.AddListener(() => { CloseWindows(); Pages.Show(null); Pov.WantAppearance = true; });
            }
            foreach (var (n, page) in new[] { ("Achievements", "ach"), ("Trophies", "trophies"), ("Texts", "texts") })
            {   // our pages (live design) instead of Valheim's windows; the vanilla clicks come back on unload
                var vb = info.Find(n)?.GetComponent<Button>(); if (vb == null) continue;
                var was = vb.onClick; var pg = page;
                _l.Do(() => { vb.onClick = new Button.ButtonClickedEvent(); vb.onClick.AddListener(() => { CloseWindows(); Pages.Show(pg); }); }, () => { if (vb != null) vb.onClick = was; });
            }
            var tabs = new[] { ("Crafting-tab", "Crafting"), ("Look-tab", "Appearance"), ("Achievements", "Achievements"), ("Trophies", "Trophies"), ("Texts", "Texts"), ("Recipes-tab", "New Recipes"), ("Index-tab", "Compendium"), ("Auto-tab", "Automation") };
            bool eight = info.Find("Look-tab") != null && info.Find("Auto-tab") != null;   // one more tile with PoV: a little less air round each label so all eight fit the row
            _tabs.Clear();
            // each tile as wide as its label needs, the room left shared out evenly (user: Achievements and New Recipes were
            // squashed into 81 px while Texts and Index had room to spare); one label size for all
            var laid = new List<(RectTransform b, TextMeshProUGUI lt, float w)>();
            for (int i = 0; i < tabs.Length; i++)
            {
                var (n, label) = tabs[i];
                var b = info.Find(n) as RectTransform; if (b == null) continue;
                var (tl, tf) = Kit.Box(b, "jatify-tile", Theme.C(t.raised), Theme.C(t.glassLine), 10);
                _l.Own(tl); tl.rectTransform.SetAsFirstSibling(); tl.rectTransform.Fill(); tl.raycastTarget = true;
                // ours get Valheim's own hover (its tabs grey a little when hovered; user: keep that look for all seven)
                var btn = b.GetComponent<Button>();
                if (btn != null && btn.targetGraphic == null)
                {   // like Valheim's: the icon carries the tint (gold, lighter on hover), the tile stays as it is
                    var icon = b.Find("Icon")?.GetComponent<Graphic>();
                    if (icon != null && vBtn != null) { btn.targetGraphic = icon; btn.transition = vBtn.transition; btn.colors = vBtn.colors; icon.color = Color.white; } else btn.targetGraphic = tf;   // white: the block's gold tints it once
                }
                var vtip = b.GetComponent<UITooltip>();   // Valheim's own hover tooltip on its tabs repeats the label we show (a ghost name over the icon)
                if (vtip != null && vtip.enabled) _l.Do(() => vtip.enabled = false, () => { if (vtip != null) vtip.enabled = true; });
                _tabs.Add((n, tl, tf));
                _l.Off(b.Find("Background")?.GetComponent<Graphic>());
                foreach (var icn in new[] { "Icon", "Checked", "Image" })
                {
                    var ir = b.Find(icn) as RectTransform;
                    _l.Rect(ir, r => { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f); r.anchoredPosition = new Vector2(0f, -7f); r.sizeDelta = new Vector2(30f, 30f); });
                }
                var lt = Kit.Text(b, "jatify-label", label, Fonts.Medium, 12f, Theme.C(t.dim)); _l.Own(lt); lt.alignment = TextAlignmentOptions.Center;
                laid.Add((b, lt, eight ? Mathf.Max(46f, Kit.W(lt) + 10f) : Mathf.Max(64f, Kit.W(lt) + 20f)));
                if (n == "Recipes-tab")
                {   // unseen unlocks (design .badge), top right of the tile
                    var (bb, _) = Kit.Box(b, "jatify-badge", Theme.C(t.accent), Theme.C(t.accent), 5); _l.Own(bb);
                    var br = bb.rectTransform; br.anchorMin = br.anchorMax = br.pivot = Vector2.one; br.anchoredPosition = new Vector2(-5f, -5f); br.sizeDelta = new Vector2(24f, 16f);
                    _badge = Kit.Text(br, "T", "", Fonts.Mono, 10f, new Color(0.02f, 0.08f, 0.05f)); _badge.alignment = TextAlignmentOptions.Center; _badge.rectTransform.Fill();
                }
            }
            if (Cfg.Minimal) MinimalTabs(info, line.rectTransform, laid, t);
            else
            {
            const float Row = 626f; float TabGap = eight ? 6f : 8f;   // the header's inner width
            float need = TabGap * (laid.Count - 1); foreach (var e in laid) need += e.w;
            float extra = laid.Count > 0 ? Mathf.Max(0f, Row - need) / laid.Count : 0f, x0 = -Mathf.Min(Row, need + extra * laid.Count) / 2f;
            foreach (var (b, lt, w0) in laid)
            {
                float w = w0 + extra, cx = x0 + w / 2f; x0 += w + TabGap;
                _l.Rect(b, r => { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(cx, -22f); r.sizeDelta = new Vector2(w, 62f); });
                lt.rectTransform.At(0, 40, w, 16);
            }
            }
            // settings gear, top right (design): opens the Jatify UI settings page
            var (gb, gf) = Kit.Box(info, "jatify-gear", Theme.C(t.raised), Theme.C(t.glassLine), 8); _l.Own(gb);
            gb.rectTransform.anchorMin = gb.rectTransform.anchorMax = gb.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            gb.rectTransform.anchoredPosition = new Vector2(303f, 37f); gb.rectTransform.sizeDelta = new Vector2(32f, 32f);   // level with the name (user)
            var gi = Kit.IconImg(gb.rectTransform, "repair32", Theme.C(t.dim), 18f); gi.rectTransform.At(7, 7, 18, 18);
            gb.raycastTarget = true; var gbtn = gb.gameObject.AddComponent<Button>(); gbtn.targetGraphic = gf;
            gbtn.onClick.AddListener(() => { InventoryGui.instance?.Hide(); ConfigPage.Show(Root.Canvas.transform, t, false); });
            if (Cfg.Minimal)
            {   // Minimal: the word "Settings" as the last of the text tabs (user), not a wrench button
                gb.enabled = false; gf.enabled = false; gi.enabled = false;
                var st = Kit.Text(gb.rectTransform, "T", "Settings", Fonts.Medium, 13f, Color.white); st.alignment = TextAlignmentOptions.Center;
                float sw = Kit.W(st) + 2f; gb.rectTransform.anchoredPosition = new Vector2(_minTabsEnd + sw / 2f, 2f); gb.rectTransform.sizeDelta = new Vector2(sw, 56f); st.rectTransform.Fill();
                var hit = Kit.Img(gb.rectTransform, "jatify-hit", null, Color.clear); hit.rectTransform.Fill(); hit.raycastTarget = true;
                gbtn.targetGraphic = st; var dim = Theme.C(t.dim); var cb = gbtn.colors; cb.normalColor = dim; cb.highlightedColor = Color.white; cb.pressedColor = dim; cb.selectedColor = dim; cb.colorMultiplier = 1f; gbtn.colors = cb;
            }
            else if (_eq != null) _l.Own(_eq.MovePvp(info, new Vector2(303f - 16f - 8f - 27f, 37f)));   // PvP left of the settings button (user)
        }

        // Minimal: one slim row of text tabs (no tiles or icons), 670 x 56; the open one in the accent with a 2 px underline (PaintTabs);
        // the character name hidden, the settings gear at the row's right end
        internal static readonly List<(string name, string label)> TabNames = new List<(string, string)>();   // the top row's entries as laid out: Layout options orders them
        private static float _minTabsEnd;   // where the next text tab would start: "Settings" goes there
        private static void MinimalTabs(RectTransform info, RectTransform panel, List<(RectTransform b, TextMeshProUGUI lt, float w)> laid, ThemeData t)
        {
            panel.sizeDelta = new Vector2(670f, 56f);
            panel.GetComponent<Image>().enabled = false; foreach (Transform c in panel) c.gameObject.SetActive(false);   // no panel: text on the scene, like the compass it replaces
            // a soft dark backdrop behind it (user: "a little shadow and backdrop gradient"): a stretched glow, darkest at the middle
            // full width, darkest at the top edge and fading out downwards (user: towards the bottom, not the sides)
            var back = Kit.Img(info, "jatify-tabs-backdrop", Kit.VGradient(new Color(0f, 0f, 0f, 0.7f), new Color(0f, 0f, 0f, 0.35f), new Color(0f, 0f, 0f, 0f)), Color.white, false); _l.Own(back);
            var br = back.rectTransform; br.anchorMin = br.anchorMax = br.pivot = new Vector2(0.5f, 0.5f);
            br.anchoredPosition = panel.anchoredPosition + new Vector2(0f, -14f); br.sizeDelta = new Vector2(3840f, 128f);   // the row sits 8..64 from the top: this runs from above the screen to ~100
            back.transform.SetSiblingIndex(panel.GetSiblingIndex() + 1);
            _l.Hide(info.Find("TitlePanel")?.gameObject);
            // the row's own options (Layout): text, icons or both, their sizes, the space between entries; and the player's order
            Jatify.UI.Layout.Options("tabs", PieceOption.Choice("show", "Shows", 0, "Text", "Icons", "Text and icons"), PieceOption.Slide("text", "Text size", 13f, 10f, 20f),
                PieceOption.Slide("icon", "Icon size", 18f, 12f, 32f), PieceOption.Slide("gap", "Space between", 14f, 4f, 40f));
            int show = Mathf.RoundToInt(Jatify.UI.Layout.Opt("tabs", "show")); float ts = Jatify.UI.Layout.Opt("tabs", "text"), isz = Jatify.UI.Layout.Opt("tabs", "icon"), tgap = Jatify.UI.Layout.Opt("tabs", "gap");
            var order = LayoutStore.Data.tabOrder; var sorted = new List<(RectTransform b, TextMeshProUGUI lt, float w)>(laid);
            int Rank((RectTransform b, TextMeshProUGUI lt, float w) e) { int at = order.IndexOf(e.b.name); return at >= 0 ? at : 1000 + laid.IndexOf(e); }
            sorted.Sort((p, q) => Rank(p).CompareTo(Rank(q)));
            TabNames.Clear(); foreach (var e in sorted) TabNames.Add((e.b.name, e.lt.text));
            float x = -335f + 32f;
            foreach (var (b, lt, _) in sorted)
            {
                var icon = b.Find("Icon")?.GetComponent<Graphic>(); bool withIcon = show != 0 && icon != null, withText = show != 1 || icon == null;
                foreach (var icn in new[] { "Icon", "Checked", "Image" }) if (!(withIcon && icn == "Icon")) _l.Off(b.Find(icn)?.GetComponent<Graphic>());
                lt.fontSize = ts; float tw = withText ? Kit.W(lt) + 2f : 0f, iw = withIcon ? isz + (withText ? 6f : 0f) : 0f, w = tw + iw, cx = x + w / 2f; x += w + tgap; _minTabsEnd = x;   // 14 apart by default: seven tabs and the gear fit in 670
                if (withIcon) _l.Rect((RectTransform)icon.transform, r => { r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f); r.pivot = new Vector2(0f, 0.5f); r.anchoredPosition = new Vector2(0f, 0f); r.sizeDelta = new Vector2(isz, isz); });
                if (!withText) _l.Off(lt);
                _l.Rect(b, r => { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(cx, 2f); r.sizeDelta = new Vector2(w, 56f); });
                lt.rectTransform.At(iw, 0, Mathf.Max(tw, 1f), 56); lt.alignment = TextAlignmentOptions.Center;
                var hit = Kit.Img(b, "jatify-hit", null, Color.clear); _l.Own(hit); hit.rectTransform.Fill(); hit.raycastTarget = true;   // the icons are off and the tile is a 2 px line: without this nothing took the click
                var tb = b.GetComponent<Button>();
                if (tb != null)
                {   // hover: the label brightens (the icons that carried Valheim's hover tint are off)
                    var (tg0, tr0, tc0) = (tb.targetGraphic, tb.transition, tb.colors); var bt = tb; var lbl = lt;
                    var cb = ColorBlock.defaultColorBlock; cb.normalColor = Color.white; cb.highlightedColor = cb.selectedColor = new Color(1.6f, 1.6f, 1.6f, 1f); cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f); cb.colorMultiplier = 1f;
                    _l.Do(() => { bt.targetGraphic = lbl; bt.transition = Selectable.Transition.ColorTint; bt.colors = cb; }, () => { if (bt != null) { bt.targetGraphic = tg0; bt.transition = tr0; bt.colors = tc0; } });
                }
                var sh = Fonts.Shadowed(Fonts.Medium); if (sh != null) lt.fontSharedMaterial = sh;   // readable on the bare scene
                var tile = b.Find("jatify-tile") as RectTransform;
                if (tile != null)
                {   // the tile becomes the underline: 2 px, 10 px above the row's bottom; its fill unseen
                    var img = tile.GetComponent<Image>(); img.sprite = null; img.type = Image.Type.Simple;
                    tile.anchorMin = new Vector2(0f, 0f); tile.anchorMax = new Vector2(1f, 0f); tile.pivot = new Vector2(0.5f, 0f); tile.anchoredPosition = new Vector2(0f, 10f); tile.sizeDelta = new Vector2(0f, 2f);
                    var f = tile.Find("Fill")?.GetComponent<Image>(); if (f != null) f.enabled = false;
                }
            }
            _tabOn = null;
        }

        private static TextMeshProUGUI _badge; private static int _badgeShown = -1;
        private static void CloseWindows() { Pov.WantAppearance = false; var g = InventoryGui.instance; if (g == null) return; g.OnCloseTrophies(); g.OnCloseAchievements(); if (g.m_textsDialog) g.m_textsDialog.gameObject.SetActive(false); }
        private static readonly List<(string name, Image line, Image fill)> _tabs = new List<(string, Image, Image)>();
        private static string _tabOn;
        // the open window's tab is green (design); Crafting when none is open
        private static void PaintTabs(InventoryGui g, ThemeData t)
        {
            string on = Pov.WantAppearance ? "Look-tab" : (g.m_achievementsPanel && g.m_achievementsPanel.gameObject.activeSelf) || Pages.Open == "ach" ? "Achievements"
                : (g.m_trophiesPanel && g.m_trophiesPanel.activeSelf) || Pages.Open == "trophies" ? "Trophies"
                : (g.m_textsDialog && g.m_textsDialog.gameObject.activeInHierarchy) || Pages.Open == "texts" ? "Texts"
                : Pages.Open == "recipes" ? "Recipes-tab" : Pages.Open == "index" ? "Index-tab" : Pages.Open == "auto" ? "Auto-tab" : "Crafting-tab";
            Unlocks.Ensure();
            if (_badge != null && Unlocks.Unseen != _badgeShown) { _badgeShown = Unlocks.Unseen; _badge.text = _badgeShown > 99 ? "99+" : _badgeShown.ToString(); _badge.transform.parent.gameObject.SetActive(_badgeShown > 0); }
            if (on == _tabOn) return;
            _tabOn = on;
            foreach (var (n, line, fill) in _tabs)
            {
                if (!line) continue;
                bool a = n == on;
                if (Cfg.Minimal) { line.color = a ? Theme.C(t.accent) : Color.clear; }   // the underline
                else { line.color = Theme.C(a ? t.accent : t.glassLine); fill.color = Theme.C(a ? t.accentSoft : t.raised); }
                var lt = line.transform.parent.Find("jatify-label")?.GetComponent<TMP_Text>(); if (lt) lt.color = a ? (Cfg.Minimal ? Theme.C(t.accent) : Color.white) : Theme.C(t.dim);
            }
        }

        // Extra space above row y for section labels: Action bar, Inventory, then one per special row.
        // Where a player-grid cell goes, in design pixels from the first action-bar cell (445, 123 on screen):
        // action bar on row 0, inventory rows from y 240, Food / Tools / Meads as columns under the equipment.
        internal static Vector2 CellDesign(int x, int y)
        {
            if (y == 0) return new Vector2(x * Pitch, 0f);
            if (y < SpecialRows.Start) return new Vector2(x * Pitch, (Cfg.Minimal ? 0f : 117f - BagLift) + (y - 1) * Pitch);   // Minimal: the bag in the action bar's place
            int band = y - SpecialRows.Start;
            if (!SpecialRows.On && !Es.Drives) return new Vector2(x * Pitch, BeltTop - 123f + band * Pitch);   // AzuEPI's equipment / quick cells: rows under the grid, lined up with it
            if (BeltRows && Strip) return new Vector2(19f - 285f + StripX(band, x), BeltTop - 123f + BeltLabel);   // one strip across the panel: Tools, Food, Meads (user)
            if (BeltRows) return band == 1 ? new Vector2(x * RowPitch, BeltTop - 123f + RowLabel)             // narrow: Tools first, a row under the grid, its label over its first slot (user)
                : new Vector2((band == 2 ? MeadsX : 0f) + x * RowPitch, BeltTop - 123f + 2f * RowLabel + RowPitch);   // then Food and Meads side by side
            if (BeltBlocks) return new Vector2(band * BlockStep + (x % 2) * Pitch, BlockTop - 123f + (x / 2) * Pitch);   // 2 x 3 blocks under the grid
            return new Vector2(179f - 445f + band * 90f, 548f - 123f + x * Pitch);                   // a column under the equipment
        }

        // Food / Tools / Meads (live design): three rows under the inventory grid while they fit above the trash,
        // three columns under the equipment once more rows would make them overlap it.
        private static int InvRows => SpecialRows.Start - 1;                                             // rows under the action bar
        private const float BagLift = 30f;   // the bag closer under the action bar (user: the gap was too wide)
        private static float BagTop => Cfg.Minimal ? 123f : 240f - BagLift;   // Minimal: no action bar row in the window, the bag starts where it was
        private static float BeltTop => Mathf.Max(240f - BagLift + InvRows * Pitch - 7f, Strip ? CharBottom : 0f) + (UnderBag ? 14f : 30f);
        // the strip (user: the bottom was mostly empty): all twelve under both columns, 64 apart, a 15 px gap between the groups; only
        // with the gear column shown (narrow, it is too wide: the two rows under the grid instead)
        // the strip across both columns, unless Tools / Food / Meads fit under the bag beside a tall left column (ExtraSlots' rows
        // under the doll, a short bag): then two rows under the bag and no divider (user: save the bottom space)
        private static bool Strip => !Narrow && !UnderBag;
        // under the bag the cells are smaller (user), so the two rows end above where the strip would; else the strip
        private static bool UnderBag => !Narrow && GridBottom + 14f + 2f * (UbLabel + UbPitch) - (UbPitch - UbSlot) < CharBottom + 30f + BeltLabel + Pitch - 7f;
        private const float UbSlot = 60f, UbPitch = 67f, UbLabel = 30f;   // full size again (user)
        private static float RowPitch => UnderBag ? UbPitch : Pitch;
        private static float RowLabel => UnderBag ? UbLabel : BeltLabel;
        internal static float BeltSlot => UnderBag ? UbSlot : Slot;   // not via BeltRows: that asks BeltH, which asks this
        private const float StripPitch = 64f, StripGap = 15f;
        private static float StripX(int band, int x) => (band == 1 ? 0f : band == 0 ? 6f * StripPitch + StripGap : 9f * StripPitch + 2f * StripGap) + x * StripPitch;
        private static float CharBottom => 67f + 420f + 32f - Equipment.Lift + Equipment.ExtraRowsBelow(ExtraCount) + EsBelow;   // the Character page's end (the Stats tab's card fits above it)                              // screen y of the first belt row
        internal static bool BeltRows => BeltTop + BeltH - 7f <= 852f - 10f;         // short inventories: Tools, then Food and Meads
        private const float BeltLabel = 30f;                                          // each row's label sits over it, above the key caps
        private static float BeltH => Strip ? BeltLabel + Pitch : 2f * (RowLabel + RowPitch) - (RowPitch - BeltSlot) + 7f;   // callers take the 7 px gap off again
        private static float MeadsX => SpecialRows.ShortWidth * RowPitch;                  // Meads' cells right after Food's 3: one bar (user)
        // more rows (user): Food / Tools / Meads as 2 x 3 blocks side by side under the grid, labels above; the
        // panel grows. Columns under the equipment only when even that would leave the screen.
        private const float BlockStep = 157f;                                                           // 2 slots (127) + 30 between blocks
        private static float BlockTop => GridBottom + 30f + 22f;
        private static float BlocksBottom => BlockTop + 3f * Pitch - 7f;
        internal static bool BeltBlocks => !BeltRows && BlocksBottom + 18f <= 1062f;
        private static RectTransform _beltLine; private static readonly List<RectTransform> _beltLabels = new List<RectTransform>(); private static int _beltsLaid = -1;
        // the Tools / Food / Meads rows fold away with a button on their line (user); the items stay and work from the HUD
        private static bool Folded => !Cfg.Minimal && (SpecialRows.On || Es.Drives) && Cfg.BarsCollapsed != null && Cfg.BarsCollapsed.Value;
        // the left column folded (GearCollapsed, user): everything shifts left by its width and the panel narrows; the header's
        // actions show their icons only so the weight still fits
        private static bool Narrow => !Cfg.Minimal && Cfg.GearCollapsed != null && Cfg.GearCollapsed.Value;
        private static float Lx => Narrow ? 266f : 0f;
        private static RectTransform _panel, _head, _headLine; private static int _narrowLaid = -1;
        private static readonly List<(RectTransform rt, TMPro.TextMeshProUGUI tx, float w)> _acts = new List<(RectTransform, TMPro.TextMeshProUGUI, float)>();
        private static void LayNarrow()
        {
            if (Cfg.Minimal) return;   // Minimal lays its own header out (the Bag window)
            int key = (Narrow ? 1 : 0) + _icons.Count * 2; if (_frame == null || key == _narrowLaid) return; _narrowLaid = key;
            bool n = Narrow;
            foreach (var name in new[] { "jatify-equipment", "jatify-stats" }) { var c = _frame.Find(name); if (c != null) c.gameObject.SetActive(!n); }
            if (_panel != null) { _panel.offsetMin = new Vector2(Lx, 0f); _panel.offsetMax = Vector2.zero; }
            _head?.At(Lx, 0, 850 - Lx, 52); _headLine?.At(Lx, 52, 850 - Lx, 1);
            // the actions with their labels, then the icon buttons (AzuEPI's, other mods'), left of the weight chip; when that
            // doesn't fit, the actions show their icons only (as narrow); icons that still don't fit are hidden
            float limit = 850f - Lx - 17f - 202f - 6f, full = 105f;
            foreach (var (_, _, w) in _acts) full += w + 6f;
            bool icon = n || full + 15f + _icons.Count * 36f - 6f > limit;
            float x = 105f;
            foreach (var (rt, tx, w) in _acts)
            {
                if (rt == null) continue; float ww = icon ? 32f : w;
                rt.anchoredPosition = new Vector2(x, 0f); rt.sizeDelta = new Vector2(ww, 30f); if (tx != null) tx.gameObject.SetActive(!icon); x += ww + 6f;
            }
            x += 15f;   // a gap between the actions and the icon buttons
            int hidden = 0;
            foreach (var rt in _icons)
            {
                if (rt == null) continue; bool fits = x + 30f <= limit;
                if (rt.gameObject.activeSelf != fits) rt.gameObject.SetActive(fits); if (!fits) { hidden++; continue; }
                rt.anchoredPosition = new Vector2(x, 0f); x += 36f;
            }
            if (hidden > 0) Log.Warn($"inventory header: {hidden} mod button(s) don't fit and are hidden");
            _beltsLaid = -1;
        }
        private static RectTransform _fold, _keyTab, _gearTab, _modsTab, _fwTab; private static int _colLit = -1; private static bool _fwLit;

        // worn bags (Backpacks, AdventureBackpacks, RustyBags): a tab each above the key pouch's, the bag's own icon, lit while open; a
        // click opens it as its own key does, or switches to it (user: their keys work, this shows them cleanly); on a lit tab it closes
        // it and crafting comes back (Backpacks' pack no longer opens with the inventory, Bags.NoAutoOpen)
        private static readonly List<RectTransform> _bagTabs = new List<RectTransform>(); private static readonly List<ItemDrop.ItemData> _bagFor = new List<ItemDrop.ItemData>(), _worn = new List<ItemDrop.ItemData>();
        private static float _bagsAt; private static readonly List<int> _bagLit = new List<int>();
        private static void TickBagTabs()
        {
            if (_frame == null || !Bags.Any || Time.unscaledTime < _bagsAt) return;
            _bagsAt = Time.unscaledTime + 0.25f;
            Bags.Worn(Player.m_localPlayer, _worn);
            float lastRow = 240f - BagLift - 32f + (InvRows - 1) * Pitch;
            for (int i = 0; i < Mathf.Max(_worn.Count, _bagTabs.Count); i++)
            {
                if (i >= _bagTabs.Count)
                {
                    int n = i; var t = Plugin.Instance.ThemeData;
                    _bagTabs.Add(EdgeTab("jatify-bag-tab", false, "box", "Bag", "", () => { FateWoven.Close(); if (n < _bagFor.Count && _bagFor[n] != null) { if (Bags.IsOpen(_bagFor[n])) Bags.CloseAll(InventoryGui.instance); else Bags.Open(_bagFor[n]); } }, t, InventoryGui.instance));
                    _bagFor.Add(null); _bagLit.Add(-1);
                }
                var tab = _bagTabs[i]; bool on = i < _worn.Count;
                if (tab.gameObject.activeSelf != on) tab.gameObject.SetActive(on);
                if (!on) { _bagFor[i] = null; continue; }
                var cv = tab.GetComponent<Canvas>(); if (cv != null && !cv.overrideSorting) { cv.overrideSorting = true; cv.sortingOrder = (_frame.GetComponentInParent<Canvas>()?.rootCanvas.sortingOrder ?? 600) + 1; }   // dropped while hidden
                tab.At(850f - 1f, lastRow - 66f * (i + 2 + (Pov.Drives ? 2 : 0)), 52, 60);   // up from the key pouch's tab (and PoV's two)
                var it = _worn[i];
                if (_bagFor[i] != it)
                {
                    _bagFor[i] = it; _bagLit[i] = -1;
                    var ic = tab.GetComponentsInChildren<Image>(true).FirstOrDefault(x => x.name == "Icon"); if (ic != null) ic.sprite = it.GetIcon();
                    var tip = tab.GetComponentInChildren<UITooltip>(true); if (tip != null) tip.Set(Localization.instance.Localize(it.m_shared.m_name), "Opens or closes it.");
                }
                int lit = Bags.IsOpen(it) ? 1 : 0; if (lit != _bagLit[i]) { _bagLit[i] = lit; Tint(tab, lit == 1); }
            }
        }
        // a line from the lit bag tab to the bag's panel, a small diamond where it meets it (user: which tab is that panel's)
        private static RectTransform _link, _linkLine, _linkDot; private static readonly Vector3[] _lc = new Vector3[4];
        private static void BagLink()
        {
            RectTransform from = null;
            for (int i = 0; i < _bagTabs.Count && i < _bagLit.Count; i++) if (_bagLit[i] == 1 && _bagTabs[i] != null && _bagTabs[i].gameObject.activeInHierarchy) { from = _bagTabs[i]; break; }
            var to = ChestPanel.Frame;
            if (from == null || to == null || !to.gameObject.activeInHierarchy || FateWoven.Covers)
            {
                if (_link != null && _link.gameObject.activeSelf) _link.gameObject.SetActive(false);
                return;
            }
            if (_link == null || _link.parent != from)
            {   // on the tab, whose canvas draws over the inventory and the bag's panel
                if (_link != null) UnityEngine.Object.Destroy(_link.gameObject);
                _link = Kit.Node(from, "jatify-bag-link"); _link.anchorMin = _link.anchorMax = _link.pivot = new Vector2(0.5f, 0.5f); _link.sizeDelta = Vector2.zero;
                var c = Theme.C(_t.accent);
                var line = Kit.Img(_link, "Line", null, c, false); line.raycastTarget = false; _linkLine = line.rectTransform; _linkLine.anchorMin = _linkLine.anchorMax = new Vector2(0.5f, 0.5f); _linkLine.pivot = new Vector2(0f, 0.5f);
                var dot = Kit.Img(_link, "Dot", null, c, false); dot.raycastTarget = false; _linkDot = dot.rectTransform; _linkDot.anchorMin = _linkDot.anchorMax = new Vector2(0.5f, 0.5f); _linkDot.sizeDelta = new Vector2(8f, 8f); _linkDot.localEulerAngles = new Vector3(0f, 0f, 45f);
            }
            if (!_link.gameObject.activeSelf) _link.gameObject.SetActive(true);
            _link.localPosition = Vector3.zero;   // at the tab's own origin: the points below are in its local space
            from.GetWorldCorners(_lc); var a = (_lc[2] + _lc[3]) / 2f;   // the tab's right edge, halfway up
            to.GetWorldCorners(_lc); float edge = 24f * Root.Canvas.transform.lossyScale.y;
            var b = new Vector3(_lc[0].x, Mathf.Clamp(a.y, _lc[0].y + edge, _lc[1].y - edge), a.z);   // the panel's left edge, level with the tab where it can be
            Vector2 la = from.InverseTransformPoint(a), lb = from.InverseTransformPoint(b), d = lb - la;
            _linkLine.localPosition = la; _linkLine.sizeDelta = new Vector2(d.magnitude, 2f); _linkLine.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            _linkDot.localPosition = lb;
        }

        private static void Column(bool mods)
        {
            if (_eq == null || Cfg.GearCollapsed == null) return;
            if (!Narrow && _eq.OnMods == mods) { Cfg.GearCollapsed.Value = true; return; }   // its page is open: close the column
            _eq.OnMods = mods; Cfg.GearCollapsed.Value = false;
        } private static TMPro.TextMeshProUGUI _foldText;
        // a tab off the panel's edge: square where it meets the panel (its box runs 12 px back under a clip), rounded outside, one icon;
        // on its own layer so the bag grid and Valheim's drop area under it don't take the click
        private static RectTransform EdgeTab(string name, bool left, string icon, string topic, string text, System.Action click, ThemeData t, InventoryGui g, bool down = false)
        {
            var tab = Kit.Node(_frame, name).At(0, 0, down ? 60 : 52, down ? 52 : 60);
            var cv = tab.gameObject.AddComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = (_frame.GetComponentInParent<Canvas>()?.rootCanvas.sortingOrder ?? 600) + 1; tab.gameObject.AddComponent<GraphicRaycaster>();
            var clip = Kit.Node(tab, "Clip").Fill(); clip.gameObject.AddComponent<RectMask2D>();   // under the canvas: tooltips opened on it aren't clipped
            var (b, f) = Kit.Box(clip, "Tab", Theme.C(t.glass), Theme.C(t.line2), 10); b.raycastTarget = true;
            if (down) b.rectTransform.At(0, -12, 60, 64); else b.rectTransform.At(left ? 0 : -12, 0, 64, 60);   // down: hangs from the panel's bottom edge
            // Valheim's own sprites in their colours (user's pick: the horned helmet, the crossed axe and sword)
            var ic = Kit.Img(b.rectTransform, "Icon", Kit.Icon(icon), new Color(1f, 1f, 1f, 0.75f), false); ic.preserveAspect = true;
            if (down) ic.rectTransform.At(18, 26, 24, 24); else ic.rectTransform.At(left ? 14 : 26, 18, 24, 24);
            var btn = b.gameObject.AddComponent<Button>(); btn.targetGraphic = f; var cb = btn.colors; cb.highlightedColor = new Color(1.3f, 1.3f, 1.35f); btn.colors = cb;
            btn.onClick.AddListener(() => click());
            var tip = b.gameObject.AddComponent<UITooltip>(); var vt = g.m_playerGrid.m_elementPrefab.GetComponent<UITooltip>(); if (vt != null) { tip.m_tooltipPrefab = vt.m_tooltipPrefab; tip.Set(topic, text); }
            return tab;
        }
        private static void Tint(RectTransform tab, bool folded)
        {   // lit: the bars folded away, or the column page this tab opens is showing
            var ic = tab != null ? tab.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == "Icon") : null; if (ic == null) return;
            ic.color = folded ? Color.white : new Color(1f, 1f, 1f, 0.75f);   // the sprites keep their colours: folded is full strength
            var line = tab.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == "Tab"); if (line != null) line.color = folded ? Theme.C(Plugin.Instance.ThemeData.accent) : Theme.C(Plugin.Instance.ThemeData.line2);   // and the tab's outline in the accent
        }

        // the panel ends under its lowest part; the trash sits in the 8th column under the last inventory row
        private static float GridBottom => BagTop + InvRows * Pitch - 7f;
        private static int ExtraCount => Pov.Drives ? Pov.SmallCount : _azuExtras.Count;   // small slots under the doll: AzuEPI's list, or PoV's rings and unlocked slots
        // Path of Valheiman's quick slots under the bag, where our own rows sit without it: food and potions on one line, its
        // eight tools on the next, each under PoV's own key label
        private const float PovLabel = 24f;
        private static float PovButtonsTop => GridBottom + 12f + 2f * (PovLabel + Slot) + 14f;
        private static float PovBottom => PovButtonsTop + 4f;   // no line of PoV's buttons under its tools any more (user)
        private static readonly Dictionary<string, RectTransform> _povSpots = new Dictionary<string, RectTransform>();
        private static RectTransform _povPurse, _povPurseSpot;
        // where PoV's purse plate goes: our tab's inside, while the purse is open to this character
        private static RectTransform PovPurseSpot(bool open) { if (_povPurse == null) return null; if (_povPurse.gameObject.activeSelf != open) _povPurse.gameObject.SetActive(open); return open ? _povPurseSpot : null; }
        private static readonly RectTransform[] _povTabs = new RectTransform[2], _povPops = new RectTransform[2]; private static readonly RectTransform[][] _povPopCells = new RectTransform[2][];
        internal static void PovPopToggle(int i)
        {
            var pop = _povPops[i]; if (pop == null) return;
            bool on = !pop.gameObject.activeSelf; pop.gameObject.SetActive(on); if (on) pop.SetAsLastSibling();
            var cv = pop.GetComponent<Canvas>(); if (on && cv != null && !cv.overrideSorting) { cv.overrideSorting = true; cv.sortingOrder = cv.rootCanvas.sortingOrder + 50; }   // Unity drops it while hidden
        }
        // a cell of an open PoV pouch (0 quiver, 1 utility), or null while it is closed
        private static RectTransform PovPopCell(int group, int i) => _povPops[group] != null && _povPops[group].gameObject.activeInHierarchy && i < 4 ? _povPopCells[group][i] : null;
        // PoV's buttons: its Crafting / Character tabs and its settings and HUD-edit buttons on a line under its tools; the three that
        // switch its extra row (ammo, utility, keys) under the doll's small slots
        private static RectTransform PovSpot(string name)
        {
            if (_frame == null || Cfg.Minimal) return null;
            if (!_povSpots.TryGetValue(name, out var rt) || rt == null) _povSpots[name] = rt = Kit.Node(_frame, "pov-spot");
            float right = 285f + 8f * Pitch - Gap;
            switch (name)
            {
                case "settings": return null;
                default:
                    if (_eq?.DollCell("Head") == null) return null;
                    int i = name == "ammo" ? 0 : name == "utility" ? 1 : 2;
                    var doll = _eq.ExtraCell(0).parent; if (rt.parent != doll) rt.SetParent(doll, false);   // in the doll's own space, under its small slots
                    return rt.At(i * 32f, 289f - Equipment.Lift + 44f + 12f + Equipment.ExtraRowsBelow(ExtraCount), 26f, 24f);
            }
        }
        private static readonly Dictionary<int, RectTransform> _povCells = new Dictionary<int, RectTransform>();
        private static RectTransform PovCell(int row, int col)
        {
            if (_frame == null) return null;
            if (Cfg.Minimal && !_bagShown) return null;   // the Bag is hidden (Tab) while the Character window is up: its cells go with it (user: they stayed, floating)
            int key = row * 8 + col;
            if (!_povCells.TryGetValue(key, out var rt) || rt == null) _povCells[key] = rt = Kit.Node(_frame, "pov-cell");
            return rt.At(285f + (Cfg.Minimal ? MinGridDx : 0f) + col * Pitch, GridBottom + 12f + PovLabel + row * (PovLabel + Slot), Slot, Slot);   // Minimal: in the Bag window, between the grid and its bottom row
        }
        // Minimal with Path of Valheiman: its food, potion and tool cells take two labelled rows under the grid, so the Bag
        // window's bottom row (key pouch, trash) and its end move down by that much
        // ... and the trash and the key pouch are tabs on the Bag's edge with PoV's own (user), so that bottom row is gone
        internal static bool MinTabs => Cfg.Minimal && Pov.Drives;
        private static float MinPov => MinTabs ? 2f * (PovLabel + Slot) + 10f - 44f : 0f;
        private static float TrashTop => GridBottom + 30f + MinPov;                                              // just under the separator line
        // the stats card sits under the hands row (y 505) whenever Food / Tools / Meads are under the grid
        private const float StatsTop = 505f;
        private static bool BeltColumns => !BeltRows && !BeltBlocks;
        private static float StatsH => _stats != null ? _stats.Height : StatsCard.Needed;
        // the left column's end: the Stats tab's card, or the character / skills page (with other mods' slots under it); nothing folded
        private const float StatsTabTop = 67f + 44f + 32f;
        private static float LeftBottom => Narrow ? 0f : _eq != null && _eq.OnStats ? StatsTabTop + StatsH : _eq != null && _eq.OnSkills && Pov.Drives ? (Pov.SkillsFrozen ? 67f + 44f + Equipment.PovGemsH - Equipment.PovGemsUp + 6f + 70f + 32f : 67f + 420f + 32f + Equipment.PovGemsH - Equipment.PovGemsUp + 34f) : 67f + 420f + 32f - Equipment.Lift + Equipment.ExtraRowsBelow(ExtraCount) + EsBelow;
        private static float PanelBottom => !Cfg.Minimal && Pov.Drives ? Mathf.Max(PanelBottomOwn, PovBottom) : PanelBottomOwn;
        private static float PanelBottomOwn => Cfg.Minimal ? Mathf.Max(TrashTop + 60f, StatsTop + StatsH) : Folded ? Mathf.Max(GridBottom, LeftBottom)   // folded: the panel ends under the bag (the trash is an edge tab now)
            : BeltRows ? Mathf.Max(BeltTop + BeltH - 7f, LeftBottom)
            : BeltBlocks ? Mathf.Max(BlocksBottom, LeftBottom) : Mathf.Max(943f, TrashTop + 60f);
        private static StatsCard _stats;
        internal static float FrameH => PanelBottom + 18f - 32f;

        // one of AzuEPI's cells: its armour slots hide while they hold what the equipment panel already shows (or nothing);
        // every other one shows, with the slot's name while empty. A cell holding an item it doesn't wear always shows.
        private static void AzuCell(Transform c, InventoryElement el, Inventory inv, Vector2 origin)
        {
            var d = CellDesign(el.Position.x, el.Position.y); var rt = (RectTransform)c; var at = origin + new Vector2(d.x, -d.y);
            if (rt.anchoredPosition != at) rt.anchoredPosition = at;   // AzuEPI places them in its own panel each update: ours, every frame
            var slot = Azu.SlotAt(inv, el.Position.x, el.Position.y); var it = inv.GetItemAt(el.Position.x, el.Position.y);
            bool show = !slot.Known && it != null;   // its slots are drawn by its own cells (AzuSlotCell); a grid cell only for an item no slot of its holds
            if (c.gameObject.activeSelf != show) c.gameObject.SetActive(show);
            var nm = c.Find("jatify-azuname") as RectTransform;
            if (nm == null)
            {
                var tx = Kit.Text(c, "jatify-azuname", "", Fonts.Mono, 8.5f, new Color(1f, 1f, 1f, 0.35f)); tx.alignment = TMPro.TextAlignmentOptions.Center; tx.textWrappingMode = TMPro.TextWrappingModes.Normal;
                tx.rectTransform.Fill(4f); tx.raycastTarget = false; nm = tx.rectTransform;
            }
            var t = nm.GetComponent<TMPro.TextMeshProUGUI>(); var want = it == null && slot.Known ? slot.Name : "";
            if (t.text != want) t.text = want;
            AzuBind(c);
        }

        // ---- ExtraSlots: its slot cells (vanilla cells of our grid, which it places in its floating panel each update) go where
        // our own slots sit (user): armour and its first two extra utilities on the doll, quick slots under Tools, food under Food,
        // the rest under the doll: rings first, then ammo on a row of its own (with no rings it takes the hands' row), then the rest.
        // It keeps storing and equipping them; we only move and show its cells, and hide its panel.
        private static readonly Dictionary<string, (int row, int col)> _esPlace = new Dictionary<string, (int, int)>();
        private static readonly Dictionary<string, int> _esMods = new Dictionary<string, int>();   // other mods' slots: the Mod slots tab
        private static float EsBelow;   // how much further down the doll's column goes for its rows
        private static void EsPanels(InventoryGui g)
        {
            var panel = g.m_player != null ? g.m_player.Find("ExtraSlotsEquipmentPanel") : null;
            if (panel != null) { var cg = panel.GetComponent<CanvasGroup>(); if (cg == null) { cg = panel.gameObject.AddComponent<CanvasGroup>(); _azuHidden.Add(cg); } if (cg.alpha != 0f) { cg.alpha = 0f; cg.blocksRaycasts = false; cg.interactable = false; } }
            // our bottom row's shape: its extra utilities 3 and 4 where our rings sit (the ends), ammo 1 and 2 between them where our
            // ammo and keys sit, ammo 3 centred above those two; then a row for other mods' slots (rings, necklace, lantern...) and a Misc slot that holds
            // something (keys go in our pouch, user: empty Misc slots stay out of sight)
            _esPlace.Clear(); _esMods.Clear(); int row = 1, col = 0; var inv = Player.m_localPlayer?.GetInventory();
            void Put(string id) { if (col == Equipment.EsPerRow) { row++; col = 0; } _esPlace[id] = (row, col++); }
            var all = Es.Slots;
            foreach (var s in all)
            {
                if (!s.Active) continue;
                if (s.Id == "ExtraUtility3") _esPlace[s.Id] = (0, 0); else if (s.Id == "ExtraUtility4") _esPlace[s.Id] = (0, 3);
                else if (s.Id == "Ammo1") _esPlace[s.Id] = (0, 1); else if (s.Id == "Ammo2") _esPlace[s.Id] = (0, 2);
            }
            foreach (var s in all) if (s.Active && s.Id == "Ammo3") _esPlace[s.Id] = (-1, 0);   // centred above ammo 1 and 2
            // everything else (other mods' slots, a Misc slot holding something) on the Mod slots tab (user)
            foreach (var s in all)
                if (s.Active && !_esPlace.ContainsKey(s.Id) && Es.DollCell(s.Id) == null && Es.Quick(s.Id) < 0 && Es.Food(s.Id) < 0 && Es.Ammo(s.Id) < 0
                    && (!s.Id.StartsWith("Misc") || inv != null && inv.GetItemAt(s.Cell.x, s.Cell.y) != null)) _esMods[s.Id] = _esMods.Count;
            Equipment.ModsCount = _esMods.Count;
            int rows = col > 0 ? row : row - 1;
            EsBelow = rows >= 1 ? rows * Equipment.EsPitch + 12f : 0f;   // each extra row pushes the strip down (the doll's 420 ends at our bottom row)
        }

        private static void EsCell(Transform c, InventoryElement el, Inventory inv, Vector2 origin)
        {
            var rt = (RectTransform)c;
            if (!Es.At(el.Position.x, el.Position.y, out var sl) || !sl.Active) { if (c.gameObject.activeSelf) c.gameObject.SetActive(false); return; }
            var doll = Es.DollCell(sl.Id); int q = Es.Quick(sl.Id), f = Es.Food(sl.Id);
            RectTransform over = null; bool strip = false;
            if (doll != null) over = _eq?.DollCell(doll);
            else if (q >= 0 || f >= 0) strip = !Folded && (q >= 0 ? q < SpecialRows.Width : f < SpecialRows.ShortWidth);
            else if (_esPlace.TryGetValue(sl.Id, out var at)) over = _eq?.EsCell(at.row, at.col);
            else if (_esMods.TryGetValue(sl.Id, out var mi)) over = _eq?.ModCell(mi);
            bool show = over != null || strip;
            if (c.gameObject.activeSelf != show) c.gameObject.SetActive(show);
            if (!show) return;
            if (strip)
            {   // in the strip, in our grid's own space
                var d = CellDesign(q >= 0 ? q : f, SpecialRows.Start + (q >= 0 ? 1 : 0)); var pos = origin + new Vector2(d.x, -d.y);
                if (rt.localScale != Vector3.one) rt.localScale = Vector3.one;
                if (rt.anchoredPosition != pos) rt.anchoredPosition = pos;
                if (rt.sizeDelta != new Vector2(BeltSlot, BeltSlot)) rt.sizeDelta = new Vector2(BeltSlot, BeltSlot);
            }
            else
            {   // over our doll cell or placeholder, in screen space (they live in another panel)
                float k = over.lossyScale.x / Mathf.Max(0.0001f, rt.parent.lossyScale.x);
                if (Mathf.Abs(rt.localScale.x - k) > 0.0001f) rt.localScale = new Vector3(k, k, 1f);
                if (rt.pivot != new Vector2(0.5f, 0.5f)) rt.pivot = new Vector2(0.5f, 0.5f);
                if (rt.sizeDelta != over.rect.size) rt.sizeDelta = over.rect.size;
                var wp = over.TransformPoint(over.rect.center); if ((rt.position - wp).sqrMagnitude > 0.01f) rt.position = wp;
            }
            EsBind(c, sl);
        }

        // ExtraSlots resets its labels (size, wrapping) on its own updates, not always with auto-sizing back on: checked every frame,
        // put back to our small top line whenever it moved (user: the names stood one letter per line)
        // our own small top line with the slot's name (its key on quick, food and ammo slots), from ExtraSlots' slot: its own
        // label it rewrites on its updates (sometimes off, sometimes one letter a line), so it stays off (user)
        private static void EsBind(Transform cell, Es.Slot sl)
        {
            var b = cell.Find("binding")?.GetComponent<TMP_Text>(); if (b != null && b.gameObject.activeSelf) b.gameObject.SetActive(false);
            var nm = cell.Find("jatify-esname")?.GetComponent<TMP_Text>();
            if (nm == null)
            {
                nm = Kit.Text(cell, "jatify-esname", "", Fonts.Mono, 8.5f, new Color(1f, 1f, 1f, 0.5f)); nm.raycastTarget = false;
                Label(nm, Fonts.Mono, 8.5f, new Color(1f, 1f, 1f, 0.5f), TextAlignmentOptions.Top, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(Slot - 8f, 12f));
                nm.textWrappingMode = TextWrappingModes.NoWrap; nm.overflowMode = TextOverflowModes.Ellipsis;
            }
            bool keyed = Es.Quick(sl.Id) >= 0 || Es.Food(sl.Id) >= 0 || Es.Ammo(sl.Id) >= 0;
            var want = keyed ? sl.Key : sl.Name; if (nm.text != want) nm.text = want;
            nm.transform.SetAsLastSibling();
        }

        // its slot name / key label (it sets it big, wrapped and auto-sized over the whole cell): our small top line
        private static void AzuBind(Transform cell)
        {
            var b = cell.Find("binding")?.GetComponent<TMP_Text>(); if (b == null || !b.enableAutoSizing) return;
            Label(b, Fonts.Mono, 8.5f, new Color(1f, 1f, 1f, 0.45f), TextAlignmentOptions.Top, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(Slot - 8f, 12f));
            b.textWrappingMode = TextWrappingModes.NoWrap; b.overflowMode = TextOverflowModes.Ellipsis;
        }

        // its HUD quick-slot bar: unseen (our tools bar shows its quick slots; put back on unload)
        private static CanvasGroup _azuBar;
        private static void AzuQuickBar()
        {
            if (_azuBar == null)
            {
                var bar = Hud.instance != null ? Hud.instance.m_rootObject.transform.Find("AzuEPI_QuickAccessBar") : null; if (bar == null) return;
                _azuBar = bar.GetComponent<CanvasGroup>(); if (_azuBar == null) { _azuBar = bar.gameObject.AddComponent<CanvasGroup>(); _azuHidden.Add(_azuBar); }
            }
            if (_azuBar.alpha != 0f) { _azuBar.alpha = 0f; _azuBar.blocksRaycasts = false; }
        }

        private static void AzuSlotCell(InventoryElement e, Inventory inv, RectTransform cell00, RectTransform root)
        {
            var rt = (RectTransform)e.transform; var slot = Azu.SlotAt(inv, e.Position.x, e.Position.y); var it = inv.GetItemAt(e.Position.x, e.Position.y);
            var doll = Azu.DollSlot(slot);
            bool show = slot.Known ? doll != null || !(slot.Armour && (it == null || it.m_equipped)) : it != null;   // the equipment panel shows worn armour; its doll cells always show; a cell left from a removed slot only if it holds something
            if (e.gameObject.activeSelf != show) e.gameObject.SetActive(show);
            if (!show) return;
            int extraAt = doll == null && !slot.Quick ? _azuExtras.IndexOf(e) : -1;   // other mods' slots (Jewelcrafting's rings, its config's custom slots, ...)
            RectTransform over = doll != null ? _eq?.DollCell(doll) : extraAt >= 0 ? _eq?.ExtraCell(extraAt) : null;   // its equipment on the doll, where ours is; other mods' slots beside the ammo and key pouch
            if ((doll != null || extraAt >= 0) && over == null) { e.gameObject.SetActive(false); return; }   // the Skills tab is showing
            int quick = slot.Quick ? _azuQuick.IndexOf(e) : -1;   // quick slots: the first row under the grid, by order (it packs its cells one after another)
            if (slot.Quick && quick < 0) _azuScan = 0f;   // a quick slot just added: look again next frame
            var d = quick >= 0 ? CellDesign(quick % 8, Azu.NormalRows + quick / 8) : CellDesign(e.Position.x, e.Position.y);
            var size = over != null ? over.rect.size : cell00.sizeDelta; var scaleFrom = over != null ? over : root;
            float k = scaleFrom.lossyScale.x / Mathf.Max(0.0001f, rt.parent.lossyScale.x);
            if (Mathf.Abs(rt.localScale.x - k) > 0.0001f) rt.localScale = new Vector3(k, k, 1f);
            var pivot = over != null ? new Vector2(0.5f, 0.5f) : cell00.pivot;
            if (rt.pivot != pivot) rt.pivot = pivot;
            if (rt.sizeDelta != size) rt.sizeDelta = size;
            var at = over != null ? over.TransformPoint(over.rect.center) : cell00.position + root.TransformVector(new Vector3(d.x, -d.y, 0f));
            if ((rt.position - at).sqrMagnitude > 0.01f) rt.position = at;
            AzuBind(rt);
        }

        // AzuEPI's own inventory screen (its wood panel, character page and preview, tab buttons, side panels): ours draws
        // the inventory, so they go unseen (a group, put back on unload); they keep working underneath
        // (its slot cells live on its character page: that page stays, its preview and name go)
        private static readonly string[] AzuPanelNames = { "AzuEPI_PlayerBkg", "AzuEPI_PlayerPreview", "AzuEPI_CharacterName", "AzuEPI_CharacterPageBkg", "AzuEPI_ToggleButtonsGlg", "AzuEPI_DropAllButton" };
        private static readonly string[] AzuScreens = { "AzuEPI_VanityPanel", "AzuEPI_StatsPanel", "AzuEPI_LoadoutPanel", "AzuEPI_LoadoutsRootPanel" };   // opened from our header: restyled while open
        private static readonly List<InventoryElement> _azuSlots = new List<InventoryElement>();   // its slot cells, moved out of our grid
        private static readonly List<InventoryElement> _azuExtras = new List<InventoryElement>(), _azuQuick = new List<InventoryElement>();   // of those, other mods' slots (not on the doll, not quick), and its quick slots
        private static readonly List<CanvasGroup> _azuHidden = new List<CanvasGroup>(); private static float _azuScan;
        private static bool _azuScreenShown; private static readonly List<(CanvasGroup cg, bool ours, float alpha, bool blocks)> _underScreen = new List<(CanvasGroup, bool, float, bool)>();
        private static void AzuPanels(InventoryGui g)
        {
            // its character page (where its slot cells live) sits in the crafting panel, which Valheim hides while a chest is
            // open: the slots went with it. Moved up beside it, in place (the cells are placed in screen space anyway)
            var page = g.m_crafting.Find("AzuEPI_CharacterPage");
            if (page != null) { var from = g.m_crafting; int at = from.GetSiblingIndex(); _l.Do(() => page.SetParent(from.parent, true), () => { if (page != null && from != null) page.SetParent(from, true); }); page.SetSiblingIndex(at + 1); }
            bool screen = false;   // one of its screens open: our crafting panel steps away (it covers it, as it hides Valheim's)
            foreach (var n in AzuScreens) { var s = g.m_crafting.transform.Find(n); if (s != null && s.gameObject.activeSelf) { screen = true; break; } }
            if (screen != _azuScreenShown)
            {   // everything on the crafting side that is not its own (our recipes, search, filters, tabs, title) goes unseen
                _azuScreenShown = screen;
                if (screen)
                    foreach (Transform c in g.m_crafting.transform)
                    {
                        if (c.name.StartsWith("AzuEPI_") || c.name == "jatify-panel") continue;   // our panel and its border stay: its screens stand on it
                        var cg = c.GetComponent<CanvasGroup>(); bool ours = cg == null; if (ours) cg = c.gameObject.AddComponent<CanvasGroup>();
                        _underScreen.Add((cg, ours, cg.alpha, cg.blocksRaycasts)); cg.alpha = 0f; cg.blocksRaycasts = false;
                    }
                else
                {   // back exactly as they were (Valheim's own list stays hidden by ours)
                    foreach (var (cg, ours, a, b) in _underScreen) { if (cg == null) continue; if (ours) UnityEngine.Object.Destroy(cg); else { cg.alpha = a; cg.blocksRaycasts = b; } }
                    _underScreen.Clear();
                }
            }
            if (Time.unscaledTime < _azuScan) return; _azuScan = Time.unscaledTime + 1f;
            _azuSlots.Clear();
            foreach (var e in g.GetComponentsInChildren<InventoryElement>(true)) if (e.name.StartsWith("AzuEPI_Slot")) _azuSlots.Add(e);
            var inv = Player.m_localPlayer?.GetInventory(); _azuExtras.Clear();
            _azuQuick.Clear();
            if (inv != null) foreach (var e in _azuSlots) { var sl = Azu.SlotAt(inv, e.Position.x, e.Position.y); if (sl.Known && sl.Quick) _azuQuick.Add(e); else if (sl.Known && Azu.DollSlot(sl) == null) _azuExtras.Add(e); }
            System.Comparison<InventoryElement> order = (a, b) => a.Position.y != b.Position.y ? a.Position.y.CompareTo(b.Position.y) : a.Position.x.CompareTo(b.Position.x);
            _azuExtras.Sort(order); _azuQuick.Sort(order);
            foreach (var t in g.GetComponentsInChildren<Transform>(true))
            {
                if (System.Array.IndexOf(AzuScreens, t.name) >= 0 && t.gameObject.activeInHierarchy) { if (t.parent == g.m_crafting.transform && t.GetSiblingIndex() != t.parent.childCount - 1) t.SetAsLastSibling(); EpicSkin.Skin(t); var bg = t.parent == g.m_crafting.transform ? t.GetComponent<Image>() : null; if (bg != null && bg.color.a > 0f) bg.color = Color.clear; continue; }   // its own backdrop off: ours shows   // over our crafting panel, which it replaces while open
                if (System.Array.IndexOf(AzuPanelNames, t.name) < 0) continue;
                var cg = t.GetComponent<CanvasGroup>(); if (cg == null) { cg = t.gameObject.AddComponent<CanvasGroup>(); _azuHidden.Add(cg); }
                if (cg.alpha != 0f) { cg.alpha = 0f; cg.blocksRaycasts = false; cg.interactable = false; }
            }
        }
        internal static void AzuRestore() { if (_azuScreenShown) { _azuScreenShown = false; foreach (var (cg, ours, a, b) in _underScreen) { if (cg == null) continue; if (ours) UnityEngine.Object.Destroy(cg); else { cg.alpha = a; cg.blocksRaycasts = b; } } _underScreen.Clear(); } foreach (var cg in _azuHidden) if (cg != null) UnityEngine.Object.Destroy(cg); _azuHidden.Clear(); }

        // the grey labels and values over a see-through panel (a light, thin glass theme over snow: user, unreadable): a dark edge on
        // every grey text in the frame, and the darkest greys lifted to the dim tone. Ours are rebuilt with the frame; Valheim's go
        // back through the ledger.
        private static int _legibleCount = -1; private static float _legibleNext;
        private static void Legible()
        {
            if (_frame == null || Time.unscaledTime < _legibleNext) return;
            _legibleNext = Time.unscaledTime + 0.5f;   // texts made later (tabs, tooltips' rows) are caught within half a second
            var texts = _for != null ? _for.GetComponentsInChildren<TMP_Text>(true) : _frame.parent.GetComponentsInChildren<TMP_Text>(true);   // the whole screen: the crafting side too (user)
            if (texts.Length == _legibleCount) return; _legibleCount = texts.Length;
            var dim = Theme.C(Plugin.Instance.ThemeData.dim);
            foreach (var x in texts)
            {
                if (x == null || x.font == null) continue;
                var c = x.color; float lum = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
                if (lum > 0.8f || c.a < 0.2f) continue;   // white and coloured text reads already
                var edged = Fonts.Edged(x.font); if (edged == null || x.fontSharedMaterial == edged) continue;
                var tx = x; var m0 = tx.fontSharedMaterial; var c0 = tx.color;
                _l.Do(() => { tx.fontSharedMaterial = edged; if (lum < 0.6f) tx.color = new Color(dim.r, dim.g, dim.b, c0.a); }, () => { if (tx != null) { tx.fontSharedMaterial = m0; tx.color = c0; } });
            }
        }

        // the belt cells again, where CellDesign now puts them (strip or two rows), from the first cell's place
        private static void ReplaceBelt()
        {
            if (_for == null || !SpecialRows.On) return;
            RectTransform c00 = null; var cells = new List<InventoryElement>();
            foreach (Transform c in _for.m_playerGrid.m_gridRoot) { var e = c.GetComponent<InventoryElement>(); if (e == null) continue; if (e.Position.x == 0 && e.Position.y == 0) c00 = (RectTransform)c; else if (e.Position.y >= SpecialRows.Start && e.Position.y < SpecialRows.EqRow) cells.Add(e); }
            if (c00 == null) return;
            foreach (var e in cells) { var d = CellDesign(e.Position.x, e.Position.y); var rt = (RectTransform)e.transform; rt.anchoredPosition = c00.anchoredPosition + new Vector2(d.x, -d.y); rt.sizeDelta = new Vector2(BeltSlot, BeltSlot); }
        }

        // the Tools, Food and Meads cells: shown only while the rows are unfolded (and only as wide as each row). Every tick, not just
        // when the layout changes: the game re-enables its cells when it redraws the grid, and a hidden cell left active took the
        // clicks meant for the fold tab hanging over it (user: the folded rows wouldn't open)
        private static void HideRowCells()
        {
            if (_for == null || !SpecialRows.On || Cfg.Minimal) return;   // Minimal: the rows are the HUD's bars, their cells stay hidden
            foreach (Transform c in _for.m_playerGrid.m_gridRoot)
            {
                var e = c.GetComponent<InventoryElement>(); if (e == null || e.Position.y < SpecialRows.Start || e.Position.y >= SpecialRows.EqRow) continue;
                bool on = !Folded && e.Position.x < SpecialRows.RowWidth(e.Position.y - SpecialRows.Start);
                if (e.gameObject.activeSelf != on) e.gameObject.SetActive(on);
            }
        }

        private static void LayBelts()
        {
            Legible();
            TickBagTabs();
            if (_modsTab != null)
            {
                bool on = Equipment.ModsCount > 0; if (_modsTab.gameObject.activeSelf != on) _modsTab.gameObject.SetActive(on);
                _modsTab.At(Lx - 52f + 1f, 123f - 32f + 66f, 52, 60);
                int lit = Narrow || _eq == null ? 0 : _eq.OnMods ? 2 : 1;   // the tab whose page shows is lit
                if (lit != _colLit) { _colLit = lit; Tint(_gearTab, lit == 1); Tint(_modsTab, lit == 2); }
            }
            if (_fwTab != null)
            {
                _fwTab.At(Lx - 52f + 1f, 123f - 32f + 66f * (_modsTab != null && _modsTab.gameObject.activeSelf ? 2 : 1), 52, 60);
                FateWoven.Park(_fwTab);
                FateWoven.Share(InventoryGui.instance);
                bool open = FateWoven.Open; if (open != _fwLit) { _fwLit = open; Tint(_fwTab, open); }
            }
            int key = SpecialRows.Start * 4 + (Folded ? 1 : 0) + (Narrow ? 2 : 0) + Mathf.RoundToInt(EsBelow) * 1000 + (UnderBag ? 1 << 24 : 0);   // ExtraSlots adding a row under the doll moves the strip
            HideRowCells();
            if (_beltLine == null || _beltsLaid == key) return;
            _beltsLaid = key;
            for (int i = 0; i < _beltLabels.Count; i++) { var l = _beltLabels[i]; bool on = (SpecialRows.On || Es.Drives) && !Folded && !Cfg.Minimal; if (l != null && l.gameObject.activeSelf != on) l.gameObject.SetActive(on); }   // ExtraSlots: its quick and food slots under Tools and Food, our meads beside them   // AzuEPI: its cells carry their own names
            if (_fold != null) { _fold.gameObject.SetActive(SpecialRows.On || Es.Drives); Tint(_fold, Folded); }
            float lastRow = 240f - BagLift - 32f + (InvRows - 1) * Pitch;
            if (MinTabs) { _trash?.MoveTo(BagX + BagW - 1f, 46f + 66f * 4); if (_keyTab != null) _keyTab.At(BagX + BagW - 1f, 46f + 66f * 3, 52, 60); }   // under PoV's three, down the Bag's edge
            else if (Cfg.Minimal) _trash?.MoveTo(285f + MinGridDx + 8f * Pitch - Gap - 60f, Azu.Drives ? PanelBottom - 32f - 8f : TrashTop - 32f);   // Minimal: under the grid, in the Bag window
            else _trash?.MoveTo(850f - 1f, lastRow);
            if (!Cfg.Minimal && _keyTab != null) _keyTab.At(850f - 1f, lastRow - 66f, 52, 60);   // the key pouch's tab right above the trash
            for (int i = 0; i < 2; i++)
            {   // PoV's two tabs above it, each pouch beside its tab
                // "!= null", not "?.": after a respawn the panel is rebuilt, and the old tab is a destroyed object that "?." still calls into
                // (the whole inventory then failed to restyle; found in the grave test)
                // Minimal: down the Bag window's right edge from under its header (its trash and key pouch are inside the window)
                float ty = Cfg.Minimal ? 46f + 66f * (i + 1) : lastRow - 66f * (i + 2);
                float tx = Cfg.Minimal ? BagX + BagW - 1f : 850f - 1f;   // the Bag window is narrower than the frame
                if (_povTabs[i] != null) _povTabs[i].At(tx, ty, 52, 60);
                if (i == 0 && _povPurse != null) _povPurse.At(tx, Cfg.Minimal ? 46f : lastRow - 66f * 4, 52, 60);
                if (_povPops[i] != null) _povPops[i].At(tx + 1f + 52f + 6f, ty, 208, 60);   // to the right of its tab (user), one tab high: all three can be open without covering each other
            }
            _gearTab?.At(Lx - 52f + 1f, 123f - 32f, 52, 60); // the gear's fold off the left edge, level with the action bar
            var pop = _frame.Find("KeyPouch") as RectTransform; if (pop != null) { if (Pov.Drives) pop.At(850f + 52f + 6f, lastRow - 66f, 208, 200); else pop.At(850f - 208f - 10f, Mathf.Max(60f, lastRow - 66f - 140f), 208, 200); }   // a lip on the panel's right edge, beside the bag's last row, however many rows (user)
            bool lineOn = !Cfg.Minimal && !Folded && !(BeltRows && UnderBag); if (_beltLine.gameObject.activeSelf != lineOn) _beltLine.gameObject.SetActive(lineOn);   // folded, or under the bag: no divider
            if (BeltRows)
            {
                if (Strip) _beltLine.At(19, BeltTop - 32f - 15f, 795, 1); else _beltLine.At(285, BeltTop - 32f - 15f, 529, 1);
                ReplaceBelt();

                for (int i = 0; i < _beltLabels.Count; i++) if (_beltLabels[i] != null)
                {   // labels: Food 0, Tools 1, Meads 2, over each group's first slot
                    if (Strip) _beltLabels[i].At(19 + StripX(i, 0), BeltTop - 32f + 2f, 120, 14);
                    else _beltLabels[i].At(285 + (i == 2 ? MeadsX : 0f), BeltTop - 32f + (i == 1 ? 0f : RowLabel + RowPitch) + 2f + (UnderBag ? 4f : 0f), 120, 14);
                }
            }
            else if (BeltBlocks)
            {
                _beltLine.At(285, GridBottom + 16f - 32f, 529, 1);

                for (int i = 0; i < _beltLabels.Count; i++) if (_beltLabels[i] != null) _beltLabels[i].At(285 + i * BlockStep, BlockTop - 20f - 32f, 127, 14);
            }
            else
            {
                _beltLine.At(19, 479, 240, 1);

                for (int i = 0; i < _beltLabels.Count; i++) if (_beltLabels[i] != null) _beltLabels[i].At(19 + i * 90, 494, 60, 14);
            }
        }
        private static float Pitch => Slot + Gap;

        private static RectTransform _frame;
        private static TextMeshProUGUI _invLabel; private static string _countsShown;
        // design .label: mono caps on the left, a quiet note on the right; returns the note (the inventory counts live there)
        private static TextMeshProUGUI SectionLabel(RectTransform frame, string text, string note, float x, float y, float w, ThemeData t)
        {
            var l = Kit.Text(frame, "jatify-label", text, Fonts.Mono, 11f, Theme.C(t.mute)); l.characterSpacing = 8f; l.rectTransform.At(x, y, w, 14);
            var n = Kit.Text(frame, "jatify-label-note", note, Fonts.Mono, 11f, Theme.C(t.mute)); n.characterSpacing = 8f; n.alignment = TextAlignmentOptions.TopRight; n.rectTransform.At(x, y, w, 14);
            return n;
        }

        private static TextMeshProUGUI _sortText; private static float _lastSort = -9f;
        private static UITooltip _sortTip;
        private static string SortTip() => "Sort · " + InvActions.SortModes[InvActions.SortMode] + "\nClick to sort. Click again within 2 seconds for the next order.";

        // tip: "title\ntext", shown on hover when the button has no label (Minimal)
        private static float Action(RectTransform head, float x, string label, string icon, ThemeData t, string tip, System.Action on)
        {
            var (b, f) = Kit.Box(head, "jatify-act", Theme.C(t.raised), Theme.C(t.glassLine), 8);
            var tx = Kit.Text(b.rectTransform, "T", label, Fonts.Medium, 12.5f, Theme.C(t.dim)); tx.alignment = TextAlignmentOptions.MidlineLeft;
            // icon-only (Minimal): a square, the icon in its middle (user: they sat left of centre in a button sized for a label)
            float w = label.Length == 0 ? 30f : Kit.W(tx) + 14f + 21f;
            var rt = b.rectTransform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0.5f); rt.anchoredPosition = new Vector2(x, 0f); rt.sizeDelta = new Vector2(w, 30f);
            var ic = Kit.IconImg(b.rectTransform, icon, Theme.C(t.dim), 16f); ic.rectTransform.At(label.Length == 0 ? 7 : 8, 7, 16, 16); ic.preserveAspect = true;
            if (icon == "host_helmet_icon") ic.rectTransform.At(5, 9, 20, 14);   // Valheim's helmet is wide and drawn high in its box
            tx.rectTransform.At(28, 0, w - 28, 30);
            b.raycastTarget = true; var btn = b.gameObject.AddComponent<Button>(); btn.targetGraphic = f;
            var cb = btn.colors; cb.highlightedColor = new Color(1.3f, 1.3f, 1.35f); btn.colors = cb;
            btn.onClick.AddListener(() => on());
            if (label.StartsWith("Sort")) _sortText = tx;
            var tipPrefab = label.Length == 0 ? InventoryGui.instance?.m_playerGrid?.m_elementPrefab?.GetComponent<UITooltip>()?.m_tooltipPrefab : null;
            if (tipPrefab != null)
            {
                var parts = tip.Split('\n'); var ut = b.gameObject.AddComponent<UITooltip>(); ut.m_tooltipPrefab = tipPrefab; ut.Set(parts[0], parts[1]);
                if (icon == "sort") _sortTip = ut;
            }
            _acts.Add((rt, tx, w));
            return x + w + 6f;
        }

        private static float IconAction(RectTransform head, float x, string icon, string title, string text, string azuButton, GameObject tipPrefab, ThemeData t)
        {
            var (b, f) = Kit.Box(head, "jatify-azu-" + title, Theme.C(t.raised), Theme.C(t.glassLine), 8);
            var rt = b.rectTransform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0.5f); rt.anchoredPosition = new Vector2(x, 0f); rt.sizeDelta = new Vector2(30f, 30f);
            Kit.IconImg(b.rectTransform, icon, Theme.C(t.dim), 16f).rectTransform.At(7, 7, 16, 16);
            b.raycastTarget = true; var btn = b.gameObject.AddComponent<Button>(); btn.targetGraphic = f;
            var cb = btn.colors; cb.highlightedColor = new Color(1.3f, 1.3f, 1.35f); btn.colors = cb;
            btn.onClick.AddListener(() =>
            {
                var g = InventoryGui.instance; if (g == null) return;
                foreach (var tr in g.GetComponentsInChildren<Button>(true)) if (tr.name == azuButton) { tr.onClick.Invoke(); _azuScan = 0f; return; }   // restyled on the next frame, not a second later
                Log.Warn("AzuEPI: no " + azuButton + " (its option may be off)");
            });
            if (tipPrefab != null) { var tip = b.gameObject.AddComponent<UITooltip>(); tip.m_tooltipPrefab = tipPrefab; tip.Set(title, text); }
            _icons.Add(rt);
            return x + 36f;
        }

        // ---- other mods' header buttons (Look.AddHeaderButton): square icon buttons after ours, their sprite in its own colours
        private static readonly List<RectTransform> _icons = new List<RectTransform>();   // AzuEPI's, then the mods'
        private static readonly List<(RectTransform rt, Image line, Image icon, Look.HeadButton b)> _modBtns = new List<(RectTransform, Image, Image, Look.HeadButton)>();
        private static GameObject _tipPrefab; private static float _litAt;
        internal static void ModButtonsChanged() { if (_head != null) { BuildModButtons(); _narrowLaid = -1; } }
        private static void BuildModButtons()
        {
            foreach (var m in _modBtns) { _icons.Remove(m.rt); if (m.rt != null) Object.Destroy(m.rt.gameObject); }
            _modBtns.Clear();
            if (_head == null) return;
            var t = _t ?? Plugin.Instance.ThemeData;
            foreach (var mb in Look.Buttons)
            {
                var b0 = mb;
                var (b, f) = Kit.Box(_head, "jatify-mod-" + b0.Id, Theme.C(t.raised), Theme.C(t.glassLine), 8);
                var rt = b.rectTransform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0.5f); rt.sizeDelta = new Vector2(30f, 30f);
                var ic = Kit.Img(rt, "Icon", b0.Icon, new Color(1f, 1f, 1f, 0.8f), false); ic.preserveAspect = true; ic.raycastTarget = false; ic.rectTransform.At(3, 3, 24, 24);   // bigger than our 16 px line icons: mod art is busier (user)
                if (b0.Icon == null) ic.enabled = false;
                b.raycastTarget = true; var btn = b.gameObject.AddComponent<Button>(); btn.targetGraphic = f;
                var cb = btn.colors; cb.highlightedColor = new Color(1.3f, 1.3f, 1.35f); btn.colors = cb;
                btn.onClick.AddListener(() => Look.Try(b0.Id, b0.Click, () => Look.RemoveHeaderButton(b0.Id)));
                if (_tipPrefab != null) { var tip = b.gameObject.AddComponent<UITooltip>(); tip.m_tooltipPrefab = _tipPrefab; tip.Set(b0.Title, b0.Tip); }
                _modBtns.Add((rt, b, ic, b0)); _icons.Add(rt);
            }
        }
        // lit while the mod says its window is open: the outline in the accent, the icon at full strength
        private static void TickModButtons()
        {
            if (_modBtns.Count == 0 || Time.unscaledTime < _litAt) return;
            _litAt = Time.unscaledTime + 0.2f;
            Look.HeadButton dead = null;
            foreach (var (rt, line, icon, b) in _modBtns)
            {
                if (b.Lit == null || line == null) continue;
                bool on = false; if (!Look.Try(b.Id, () => on = b.Lit(), null)) { dead = b; continue; }
                var lc = Theme.C(on ? _t.accent : _t.glassLine); if (line.color != lc) line.color = lc;
                var icc = new Color(1f, 1f, 1f, on ? 1f : 0.8f); if (icon.color != icc) icon.color = icc;
            }
            if (dead != null) Look.RemoveHeaderButton(dead.Id);
        }

        private static RectTransform Chip(Transform head, float right, float w, string label, ThemeData t, out TextMeshProUGUI value)
        {
            var (o, _) = Kit.Box(head, label, Theme.C(t.raised), Theme.C(t.glassLine), 8);
            var rt = o.rectTransform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-right - 4f, 0f); rt.sizeDelta = new Vector2(w, 30f);
            // design: the Blackmetal shield's own icon for Armour, Valheim's weight icon for Weight
            var shield = label == "Armour" ? ObjectDB.instance?.GetItemPrefab("ShieldBlackmetal")?.GetComponent<ItemDrop>()?.m_itemData.GetIcon() : null;
            var ic = shield != null ? Kit.Img(rt, "Icon", shield, Color.white, false) : Kit.IconImg(rt, "weight_icon_32", Theme.C(t.dim), 18f);
            ic.preserveAspect = true; ic.rectTransform.At(8, 6, 18, 18);
            var l = Kit.Text(rt, "Label", label, Fonts.Medium, 12.5f, Theme.C(t.dim)); l.alignment = TextAlignmentOptions.MidlineLeft;
            l.rectTransform.Fill(); l.rectTransform.offsetMin = new Vector2(31f, 0f);
            value = Kit.Text(rt, "Value", "", Fonts.Mono, 12.5f, Theme.C(t.text)); value.alignment = TextAlignmentOptions.MidlineRight;
            value.rectTransform.Fill(); value.rectTransform.offsetMax = new Vector2(-10f, 0f);
            return rt;
        }

        // Called after Valheim updates a grid: restyle any slot that is still vanilla.
        internal static void StyleGrid(InventoryGrid grid)
        {
            if (_t == null || _for == null || (grid != _for.m_playerGrid && grid != ContainerGrid(_for))) return;
            var root = grid.m_gridRoot;
            for (int i = 0; i < root.childCount; i++)
            {
                var el = root.GetChild(i).GetComponent<InventoryElement>();
                if (el == null || el.transform.Find("jatify-fill") != null) continue;
                StyleSlot(el, grid == _for.m_playerGrid);
            }
        }

        private static void StyleSlot(InventoryElement e, bool player)
        {
            var t = _t;
            var rt = (RectTransform)e.transform;
            {   // lock marks: player cells and chest cells alike
                var dim = Kit.Panel(rt, "jatify-dim", new Color(0f, 0f, 0f, 0.38f), 10); dim.rectTransform.Fill(); dim.enabled = false; dim.raycastTarget = false;
                var lk = Kit.Img(rt, "jatify-lock", Kit.Icon("lock"), Theme.C(t.dim), false); lk.rectTransform.anchorMin = lk.rectTransform.anchorMax = lk.rectTransform.pivot = new Vector2(1f, 1f);
                lk.rectTransform.anchoredPosition = new Vector2(-4f, -4f); lk.rectTransform.sizeDelta = new Vector2(12f, 12f); lk.enabled = false; lk.raycastTarget = false;
            }
            if (player)
            {
                var d = CellDesign(e.Position.x, e.Position.y);   // vanilla put it at (x, -y) * pitch from the first cell
                rt.anchoredPosition += new Vector2(d.x - e.Position.x * Pitch, -(d.y - e.Position.y * Pitch));
                if (SpecialRows.On && (e.Position.y == SpecialRows.EqRow || (e.Position.y >= SpecialRows.Start && e.Position.y < SpecialRows.EqRow && (Folded || e.Position.x >= SpecialRows.RowWidth(e.Position.y - SpecialRows.Start))))) e.gameObject.SetActive(false); // reserved rows are 6 wide; the worn-armour row is hidden (AzuEPI's cells: never hidden here)
            }
            bool belt = player && SpecialRows.On && e.Position.y >= SpecialRows.Start && e.Position.y < SpecialRows.EqRow;
            rt.sizeDelta = belt ? new Vector2(BeltSlot, BeltSlot) : new Vector2(Slot, Slot);
            var bg = e.GetComponent<Image>();
            bg.sprite = Kit.Rounded(10); bg.type = Image.Type.Sliced; bg.color = Theme.C(t.glassLine);   // the outline
            var fill = Kit.Panel(rt, "jatify-fill", Theme.C(t.raised), 9); fill.rectTransform.Fill(1f); fill.transform.SetSiblingIndex(0);
            if (e.m_dropFocus != null) e.m_dropFocus.enabled = false; // vanilla keeps it faintly on every slot, which made our slots lighter than the equipment ones
            Round(e.m_equiped, new Color(0.13f, 0.84f, 0.49f, 0.12f));
            Round(e.m_queued, new Color(0.95f, 0.44f, 0.23f, 0.45f));
            if (e.m_selected != null) { var s = e.m_selected.GetComponent<Image>(); Round(s, Theme.C(t.accent)); ((RectTransform)e.m_selected.transform).Fill(-3f); }
            ((RectTransform)e.m_icon.transform).Fill(12f); e.m_icon.preserveAspect = true;
            Label(e.m_amount, Fonts.Mono, 11f, Theme.C(t.text), TextAlignmentOptions.BottomRight, new Vector2(1f, 0f), new Vector2(-7f, 6f), new Vector2(50f, 16f));
            var bind = rt.Find("binding")?.GetComponent<TMP_Text>();
            if (bind != null) Label(bind, Fonts.Mono, 10f, Theme.C(t.mute), TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(7f, -5f), new Vector2(16f, 14f));
            Label(e.m_quality, Fonts.Mono, 10f, Theme.C(t.stamina), TextAlignmentOptions.TopRight, new Vector2(1f, 1f), new Vector2(-7f, -5f), new Vector2(16f, 14f));
            var star = Kit.Img(rt, "jatify-star", Kit.Star(), Theme.C(t.stamina), false); var sr = star.rectTransform;   // design: star + number
            sr.anchorMin = sr.anchorMax = sr.pivot = new Vector2(1f, 1f); sr.anchoredPosition = new Vector2(-18f, -7f); sr.sizeDelta = new Vector2(9f, 9f); star.enabled = false;
            if (e.m_food != null) e.m_food.rectTransform.localScale = Vector3.zero;    // the design has no food marker
            var dur = (RectTransform)e.m_durability.transform;
            dur.anchorMin = new Vector2(0f, 0f); dur.anchorMax = new Vector2(1f, 0f); dur.pivot = new Vector2(0.5f, 0f);
            dur.offsetMin = new Vector2(6f, 4f); dur.offsetMax = new Vector2(-6f, 7f);
            var track = dur.GetComponent<Image>(); track.sprite = Kit.Rounded(2); track.type = Image.Type.Sliced; track.color = new Color(1f, 1f, 1f, 0.1f);
            var barImg = e.m_durability.m_bar.GetComponent<Image>(); barImg.sprite = Kit.Rounded(2); barImg.type = Image.Type.Sliced; barImg.color = Theme.C(t.accent);
            BarColor(e.m_durability) = Theme.C(t.accent);
            e.m_durability.SetWidth(Slot - 12f);
        }

        private static void Round(Image i, Color c) { if (i == null) return; i.sprite = Kit.Rounded(10); i.type = Image.Type.Sliced; i.color = c; }

        private static void Label(TMP_Text x, TMP_FontAsset font, float size, Color c, TextAlignmentOptions align, Vector2 corner, Vector2 offset, Vector2 box)
        {
            if (x == null) return;
            if (font != null) x.font = font;
            x.fontSize = size; x.color = c; x.alignment = align; x.enableAutoSizing = false;
            var r = x.rectTransform; r.anchorMin = r.anchorMax = r.pivot = corner; r.anchoredPosition = offset; r.sizeDelta = box;
        }

        // Header numbers, refreshed while the inventory is open.
        internal static void Tick()
        {
            if (_for != null && _eq != null && !InventoryGui.IsVisible()) { _eq.Idle(); _trash?.Place(_for.m_playerGrid); }   // the character camera must not run with the inventory closed
            if (!SpecialRows.On) AzuQuickBar();
            if (_for == null || _frame == null || !InventoryGui.IsVisible()) return;
            var p = Player.m_localPlayer; if (p == null) return;
            ChestPanel.Tick();
            _eq?.Tick(p);
            if (_for != null && _t != null) PaintTabs(_for, _t);
            _trash?.Place(_for.m_playerGrid);
            _trash?.TickDelete();
            var inv = p.GetInventory(); int used = 0, locked = 0, slots = 0;
            // PoV: its equipment rows stay hidden in the grid (it draws them on its own sheet), so nothing of ours lays them out
            Vector2 origin = default; bool azu = !SpecialRows.On && !Pov.Drives; RectTransform c00 = null;
            if (azu && Es.Drives) { EsPanels(_for); foreach (Transform c in _for.m_playerGrid.m_gridRoot) { var e0 = c.GetComponent<InventoryElement>(); if (e0 != null && e0.Position.x == 0 && e0.Position.y == 0) { c00 = (RectTransform)c; origin = c00.anchoredPosition; break; } } }
            if (Es.Drives) _eq?.TickMeads(p, c00, origin, BeltSlot, !Folded);   // our meads beside its food slots
            else if (azu) { AzuPanels(_for); foreach (Transform c in _for.m_playerGrid.m_gridRoot) { var e0 = c.GetComponent<InventoryElement>(); if (e0 != null && e0.Position.x == 0 && e0.Position.y == 0) { origin = ((RectTransform)c).anchoredPosition; break; } } }
            foreach (Transform c in _for.m_playerGrid.m_gridRoot)
            {
                var el = c.GetComponent<InventoryElement>(); var lk = c.Find("jatify-lock")?.GetComponent<Image>();
                if (el != null && Cfg.Minimal && (el.Position.y == 0 || !azu && el.Position.y >= SpecialRows.Start && el.Position.y < SpecialRows.Start + SpecialRows.Count))
                {   // Minimal: the action bar and Food / Tools / Meads are the HUD's bars (they take drops while the window is open)
                    if (c.gameObject.activeSelf) c.gameObject.SetActive(false);
                    continue;
                }
                if (el != null && azu && el.Position.y >= SpecialRows.Start && lk == null) { if (Es.Drives) EsCell(c, el, inv, origin); else AzuCell(c, el, inv, origin); continue; }   // cells it added later (more slots), never styled: still ours to hide
                if (el == null || lk == null) continue;
                bool isLocked = InvActions.Locked(el.Position.x, el.Position.y), ownLock = !azu || InvActions.Locks.Contains(el.Position.y * 128 + el.Position.x);   // AzuEPI's favourites: its border shows them, not our padlock
                if (azu) { var fb = el.m_queued != null && el.m_queued.transform.childCount > 0 ? el.m_queued.transform.Find("AzuEPIFavoritingBorder")?.GetComponent<Image>() : null; if (fb != null && fb.sprite != Kit.Ring(10)) { fb.sprite = Kit.Ring(10); fb.type = Image.Type.Sliced; } }   // its square border: our rounded ring, its colours
                isLocked &= ownLock;
                if (lk.enabled != isLocked) { lk.enabled = isLocked; var dm = c.Find("jatify-dim")?.GetComponent<Image>(); if (dm) dm.enabled = isLocked; }
                var st = c.Find("jatify-star")?.GetComponent<Image>();
                if (st) { bool q = el.m_quality != null && el.m_quality.isActiveAndEnabled && el.m_quality.text.Length > 0 && el.m_quality.text != "1"; if (st.enabled != q) st.enabled = q; }
                if (azu && el.Position.y >= SpecialRows.Start) { if (Es.Drives) EsCell(c, el, inv, origin); else AzuCell(c, el, inv, origin); }
                if (el.Position.y >= 1 && el.Position.y < SpecialRows.Start) { slots++; if (isLocked) locked++; if (inv.GetItemAt(el.Position.x, el.Position.y) != null) used++; }
            }
            if (azu)
            {   // its slot cells, wherever it parented them: placed (in screen space) where our layout puts that cell
                RectTransform cell00 = null; foreach (Transform c in _for.m_playerGrid.m_gridRoot) { var e0 = c.GetComponent<InventoryElement>(); if (e0 != null && e0.Position.x == 0 && e0.Position.y == 0) { cell00 = (RectTransform)c; break; } }
                if (cell00 != null) foreach (var e in _azuSlots) if (e != null) AzuSlotCell(e, inv, cell00, (RectTransform)_for.m_playerGrid.m_gridRoot);
            }
            var counts = $"{slots} SLOTS · USED {used} · LOCKED {locked}";
            if (_invLabel != null && counts != _countsShown) { _countsShown = counts; _invLabel.text = counts; }
            LayNarrow(); Pov.OurPage = _eq == null ? 0 : _eq.OnSkills ? 1 : _eq.OnStats ? 2 : 0; Pov.Gems = _eq?.PovGems; Pov.Tidy(_for, n => _eq?.DollCell(n), i => _eq?.DollCell("Head") != null ? _eq.ExtraCell(i) : null, PovCell, PovSpot, i => _eq?.PouchCell(i), PovPopCell, PovPurseSpot); LayBelts(); TickModButtons();   // the row count can change (settings, Valheim's own rows)
            int w = Mathf.RoundToInt(p.GetInventory().GetTotalWeight()), m = Mathf.RoundToInt(p.GetMaxCarryWeight());
            if (_weight != null && (w != _wShown || m != _wMaxShown))
            {
                _wShown = w; _wMaxShown = m; _weight.text = w + "/" + m;
                float k = m > 0 ? Mathf.Clamp01((float)w / m) : 0f;
                _weightFill.rectTransform.anchorMax = new Vector2(k, 1f);
                _weightFill.color = Theme.C(k > 1f - 0.001f ? _t.health : k > 0.85f ? _t.ember : _t.stamina);
            }
            // the Stats tab's page; Minimal: in the Character window, from where its tab row would be
            if (Cfg.Minimal) _stats?.Place(_charShown && _eq != null && _eq.OnStats, 67f - 32f + 6f); else _stats?.Place(!BeltColumns && !Narrow && _eq != null && _eq.OnStats, StatsTabTop - 32f);
            _stats?.Tick(p, _eq != null ? _eq.Block : 0f);
        }

        // Design coordinates (1080p, top-left): inventory grid area at (474, 88) = panel left 160 + 14
        // padding + 300 equipment column, top 32 + 56 header; crafting at (1044, 204).
        private static readonly Vector3[] _c = new Vector3[4];
        internal static bool HideCrafting;   // dev (user: "hide the whole crafting panel for a moment"); off by default
        // Minimal (user): two independent sets. Tab shows / hides the Bag with Crafting, the Character key (K) the Character
        // window; neither touches the other, and the inventory closes when both are hidden (Esc, Use: everything, as before)
        private static bool _charShown, _bagShown = true, _wasOpen, _viaKey; private static Image _charBtn;
        internal static bool TabDown;   // Valheim clears the Tab press before it calls Hide: kept from the start of its Update
        private static readonly List<CanvasGroup> _bagGroups = new List<CanvasGroup>();
        private static bool _bagApplied = true;

        // Hide from Tab with the Character window up: only the Bag set goes (or comes back, if it was hidden)
        internal static bool KeepOpen()
        {
            return false;   // the inventory key opens and closes everything (user); the Character window is a remembered choice, not a set of its own
        }
        private static float BagSlide => Cfg.Minimal && !_charShown ? BagX : 0f;   // Character hidden: the Bag takes its place (user)
        internal static void ToggleCharacter()
        {
            var g = InventoryGui.instance; if (g == null) return;
            // a toggle, kept in the settings (user): the window comes and goes with the inventory from then on. With the
            // inventory closed, the Character key opens it with the window shown.
            if (!InventoryGui.IsVisible()) { Cfg.CharacterWindow.Value = true; g.Show(null); return; }
            Cfg.CharacterWindow.Value = !Cfg.CharacterWindow.Value; _charShown = Cfg.CharacterWindow.Value;
        }
        // the right-hand column's left edge (top panel, crafting, chests: 670 wide in the design): as far from the screen's right edge
        // as the inventory is from its left
        internal static float RightLeft { get { var c = Root.Canvas != null ? (RectTransform)Root.Canvas.transform : null; return c != null ? Mathf.Max(1030f, c.rect.width - 160f - 670f) : 1030f; } }

        internal static void Layout()
        {
            bool open = InventoryGui.IsVisible();
            if (open && !_wasOpen) { _charShown = Cfg.CharacterWindow.Value; _bagShown = true; _viaKey = false; if (_fade != null) _fade.alpha = 0f; }
            _wasOpen = open;
            // closing: the windows stay where they are (Valheim's animation slid the inventory up and Crafting right) and fade
            if (_fade != null) _fade.alpha = Mathf.MoveTowards(_fade.alpha, open ? 1f : 0f, Time.unscaledDeltaTime / 0.12f);
            if (_for == null || !open && (_fade == null || _fade.alpha <= 0f) || Root.Canvas == null) return;
            // Layout mode moves and scales these after we place them: back to their own scale first, so we place them true
            if (Cfg.Minimal) foreach (var m in new[] { _for.m_player, _for.m_crafting, _for.m_info, Pages.Host }) if (m != null && m.localScale.x != 1f) m.localScale = Vector3.one;
            if (Cfg.Minimal)
            {
                bool wantChar = Cfg.CharacterWindow.Value || LayoutMode.On;   // Layout mode: every window is up, to be placed (user)
                if (_charShown != wantChar && open) _charShown = wantChar;   // switched in the settings page too
                ShowCharacter(_charShown); ShowBag(_bagShown);
                if (_charBtn != null) { var lc = Theme.C(_charShown ? Plugin.Instance.ThemeData.accent : Plugin.Instance.ThemeData.glassLine); if (_charBtn.color != lc) _charBtn.color = lc; }   // the toggle's outline says which
            }
            PlaceGrid();
            PlaceFrame();
            Pov.Lay();   // after our frame is in place for this frame (Valheim's animator moves the panel before us)
            bool chest = _for.m_container != null && _for.m_container.gameObject.activeInHierarchy && !ChestPanel.Docked && !FateWoven.Covers;   // Advanced_Backpacks' dock: crafting stays; Fate Woven's panel up: crafting's frame holds it
            float rx = RightLeft - 1030f;   // the design's right-hand column moved so its gap to the right edge matches the inventory's 160 to the left (user)
            if (Cfg.Minimal) Place(_for.m_crafting, 1050f, 102f);   // Minimal: its panel at 1036, 88, level with the inventory (the tabs are at the top of the screen)
            if (Cfg.Minimal)
            {   // Layout mode: Character and bag (the player panel moves, our frame is what shows), Crafting (its panel shows)
                Jatify.UI.Layout.Apply("inventory", _bounds ?? _frame, 1f, holder: false, mover: _for.m_player);
                if (_charGroup != null)
                {   // back in the frame first (it has no owner placing it each frame), then where the player put the Character window
                    if (_charGroup.anchoredPosition != Vector2.zero) _charGroup.anchoredPosition = Vector2.zero;
                    Jatify.UI.Layout.Apply("character", _charBounds, 1f, holder: false, mover: _charGroup);
                }
                Jatify.UI.Layout.Apply("crafting", _for.m_crafting.Find("jatify-panel") as RectTransform, 1f, holder: false, ownFade: true, mover: _for.m_crafting);
                Pov.Lay();   // again, now that Layout mode has put the windows where the player wants them: its cells sit on places in our windows, and stayed behind (user)
            }
            else Place(_for.m_crafting, 1044f + rx, 204f);
            Pov.SeeCrafting(_for);   // where the crafting panel is, now that it is in place for the frame
            ChestPanel.Layout();
            BagLink();
            if (_craftFade != null) { bool off = chest || HideCrafting || Cfg.Minimal && (!_bagShown || Pages.Open != null); _craftFade.alpha = off ? 0f : Jatify.UI.Layout.Alpha("crafting"); _craftFade.blocksRaycasts = !off; _craftFade.interactable = !off; }
            var page = Cfg.Minimal ? Pages.Host : null;
            if (page != null)
            {   // Minimal: a page's own window, in Crafting's place, and with the Bag set (Tab)
                bool on = Pages.Open != null && _bagShown && !chest;
                if (page.gameObject.activeSelf != on) page.gameObject.SetActive(on);
                Place(page, 1036f, 88f); Jatify.UI.Layout.Apply("pages", page, 1f, holder: false, always: true);   // placed open or not: Layout mode shows its mover either way, and it opens where that was left
            }
            if (Cfg.Minimal) { PlaceBy(_for.m_info, _for.m_info.Find("jatify-panel") as RectTransform, (1920f - 670f) / 2f, 8f); Jatify.UI.Layout.Apply("tabs", _for.m_info.Find("jatify-panel") as RectTransform, 1f, holder: false, mover: _for.m_info); }   // the tab row, panel-less, top centre where the compass sits (hidden while the inventory is open)
            else Place(_for.m_info, 1080f + rx, 39f); // inside the design's 670 x 140 character panel at (1030, 32); vanilla's name sits above its box
        }

        // the first action-bar cell's top-left to 445, 123 (design)
        private static void PlaceGrid()
        {
            foreach (Transform c in _for.m_playerGrid.m_gridRoot)
            {
                var el = c.GetComponent<InventoryElement>();
                if (el == null || el.Position.x != 0 || el.Position.y != 0) continue;
                var canvas = (RectTransform)Root.Canvas.transform;
                float gx = Cfg.Minimal ? 445f + MinDx + MinGridDx - BagSlide : 445f - Lx, gy = Cfg.Minimal ? 123f + MinDy : 123f;
                var target = canvas.TransformPoint(new Vector3(gx - canvas.rect.width / 2f, canvas.rect.height / 2f - gy, 0f));
                ((RectTransform)c).GetWorldCorners(_c);
                _for.m_player.position += target - _c[1];
                return;
            }
        }

        // our frame: top-left at 160, 32, sized and scaled in design pixels
        private static void PlaceFrame()
        {
            if (_frame == null) return;
            var canvas = (RectTransform)Root.Canvas.transform;
            _frame.anchorMin = _frame.anchorMax = new Vector2(0.5f, 0.5f); _frame.pivot = new Vector2(0f, 1f);
            _frame.sizeDelta = new Vector2(850f, FrameH);
            _fold?.At(285f + 7f * Pitch, FrameH - 1f, 60, 52);   // the bars' fold hangs off the bottom edge under the last column (user); the height moves with the open tab
            float k = canvas.lossyScale.x / _frame.parent.lossyScale.x;
            if (Mathf.Abs(_frame.localScale.x - k) > 0.0001f) _frame.localScale = new Vector3(k, k, 1f);
            float fx = Cfg.Minimal ? 160f + MinDx - BagSlide : 160f - Lx, fy = Cfg.Minimal ? 32f + MinDy : 32f;
            _frame.position = canvas.TransformPoint(new Vector3(fx - canvas.rect.width / 2f, canvas.rect.height / 2f - fy, 0f));
            if (_charPanel != null)
            {
                _charPanel.At(0f, 0f, CharW, CharH);
                _eq?.PlaceLips(CharH - 1f - 67f);   // from the window's bottom line, as the Bag's tabs hang from its side
                if (!MinTabs) _eq?.PlacePouch(_frame, 285f + MinGridDx, TrashTop - 32f + 7f);   // the key pouch: the Bag window's bottom left, level with the trash   // the tabs hang from its bottom edge, flush (equipment root: frame y 67)
                var p = Player.m_localPlayer; if (_charTitle != null && p != null && _charTitle.text.Length == 0) _charTitle.text = p.GetPlayerName();
            }
            if (_bagPanel != null) _bagPanel.At(BagX, 0f, BagW, TrashTop + 60f - 32f);   // the Bag window ends under the trash
            if (_bounds != null && _bagPanel != null)
            {   // Layout mode measures this: the windows that show (Character with its tabs, and / or the Bag), not the whole frame
                float bh = TrashTop + 60f - 32f, ch = CharH + 37f;
                _bounds.At(BagX, 0f, BagW, bh);   // the Bag alone: the Character window is its own piece
                if (_charBounds != null) { _charBounds.At(0f, 0f, CharW, ch); if (_charBounds.gameObject.activeSelf != _charShown) _charBounds.gameObject.SetActive(_charShown); }
            }
        }
        // Minimal: the inventory window at 144, 88 instead of 160, 32 (everything in it moves along); split in two windows,
        // Character (0..266) and Bag (282..850), the grid 16 px further right for the Bag window's padding
        private const float MinDx = -16f, MinDy = 56f, MinGridDx = 30f, CharW = 280f, BagX = 296f;
        private static float BagW => 2f * 19f + 8f * Pitch - Gap;   // the grid and 19 px each side   // 20 px around the equipment, 18 around the grid
        private static RectTransform _charPanel, _bagPanel, _bounds, _charGroup, _charBounds; private static TextMeshProUGUI _charTitle; private static GameObject _charLine;
        // the Bag set: everything in the player panel and our frame that isn't the Character window, faded out and click-through
        private static void ShowBag(bool on)
        {
            if (on == _bagApplied || _frame == null) return;
            _bagApplied = on;
            var skip = new HashSet<Transform> { _frame, _charGroup, _charPanel, _charTitle?.transform, _charLine?.transform, _eq?.Root, _stats?.Root };
            foreach (var parent in new[] { _frame.parent, _frame })
                foreach (Transform c in parent)
                {
                    if (skip.Contains(c)) continue;
                    var cg = c.GetComponent<CanvasGroup>(); if (cg == null) { cg = c.gameObject.AddComponent<CanvasGroup>(); _bagGroups.Add(cg); }
                    cg.alpha = on ? 1f : 0f; cg.blocksRaycasts = cg.interactable = on;
                }
        }

        private static void ShowCharacter(bool on)
        {
            foreach (var go in new[] { _charPanel?.gameObject, _charTitle?.gameObject, _charLine, _eq?.Root?.gameObject })
                if (go != null && go.activeSelf != on) go.SetActive(on);
        }
        // PoV's Skills page: its gem board, then the note that Valheim's skills are held (or the skills list) under it
        private static float CharH => _eq != null && _eq.OnStats ? 41f + StatsH + 14f : Pov.Drives && _eq != null && _eq.OnSkills
            ? 67f + 44f - Equipment.PovGemsUp + Equipment.PovGemsH + 6f + (Pov.SkillsFrozen ? 70f : 34f + 330f) + 8f
            : StatsTop - 32f + Equipment.ExtraRowsBelow(ExtraCount) + 8f - 49f + (Pov.Drives ? 56f : 0f) - Equipment.Short;   // PoV: the belt is a fifth slot, its rings two rows beside it   // 20 px under the hand slots (the figure starts where the tab row was)

        // moves `mover` so that `by`'s top-left lands on the design point (a panel drawn inside it, not its own rect)
        private static void PlaceBy(RectTransform mover, RectTransform by, float x, float y)
        {
            if (mover == null) return; if (by == null) { Place(mover, x, y); return; }
            var canvas = (RectTransform)Root.Canvas.transform;
            var target = canvas.TransformPoint(new Vector3(x - canvas.rect.width / 2f, canvas.rect.height / 2f - y, 0f));
            by.GetWorldCorners(_c); mover.position += target - _c[1];
        }

        private static void Place(RectTransform rt, float x, float y)
        {
            if (rt == null) return;
            var canvas = (RectTransform)Root.Canvas.transform;
            // target: the design point in our canvas -> screen/world space
            var target = canvas.TransformPoint(new Vector3(x - canvas.rect.width / 2f, canvas.rect.height / 2f - y, 0f));
            rt.GetWorldCorners(_c); // [1] = top-left
            rt.position += target - _c[1];
        }

        internal static void Restore()
        {
            var g = _for;
            if (g != null)
            {
                var grid = g.m_playerGrid;
                if (grid != null) { grid.m_elementSpace = _spaceWas; GridW(grid) = 0; } // Valheim rebuilds vanilla slots from its prefab
                var cg = ContainerGrid(g); if (cg != null && _chestSpaceWas > 0f) { cg.m_elementSpace = _chestSpaceWas; GridW(cg) = 0; }
                if (g.m_player != null) g.m_player.anchoredPosition = _posWas;
                if (g.m_crafting != null) g.m_crafting.anchoredPosition = _craftWas;
                if (g.m_info != null) g.m_info.anchoredPosition = _infoWas;
            }
            foreach (var gr in _off) if (gr != null) gr.enabled = true;
            _l.Undo();
            foreach (var go in _ours) if (go != null) Object.Destroy(go);
            ChestPanel.Restore();
            _eq?.Destroy(); _eq = null; _tabs.Clear(); _tabOn = null; _badge = null; _badgeShown = -1;
            _trash?.Destroy(); _trash = null; _stats?.Destroy(); _stats = null;
            _charPanel = _bagPanel = _bounds = _charGroup = _charBounds = null; _charTitle = null; _charLine = null;
            foreach (var cg in _bagGroups) if (cg != null) Object.Destroy(cg); _bagGroups.Clear(); _bagApplied = true;
            _off.Clear(); _ours.Clear(); _frame = null; _beltLine = null; _fold = null; _keyTab = null; _gearTab = null; _modsTab = null; _fwTab = null; _fwLit = false; FateWoven.Unhide(); _colLit = -1; _bagTabs.Clear(); _bagFor.Clear(); _bagLit.Clear(); _link = _linkLine = _linkDot = null; _bagsAt = 0f; _foldText = null; _legibleCount = -1; _panel = _head = _headLine = null; _narrowLaid = -1; _acts.Clear(); _icons.Clear(); _modBtns.Clear(); _beltLabels.Clear(); _for = null; _armor = _weight = null; _weightFill = null;
        }
    }

    [HarmonyPatch(typeof(InventoryGrid), "UpdateGui")]
    internal static class InventoryGridPatch
    {
        private static readonly AccessTools.FieldRef<InventoryGrid, List<InventoryElement>> Elements = AccessTools.FieldRefAccess<InventoryGrid, List<InventoryElement>>("m_elements");

        private static void Postfix(InventoryGrid __instance)
        {
            InventoryStyle.StyleGrid(__instance);
            // Food / Tools / Meads cells: their keys as keycaps, like the action bars (user)
            var g = InventoryGui.instance; var t = Plugin.Instance?.ThemeData;
            if (g != null && __instance == g.m_playerGrid && SpecialRows.Keys != null && t != null)
                foreach (var e in Elements(__instance))
                {
                    int r = e.Position.y - SpecialRows.Start, x = e.Position.x;
                    if (SpecialRows.On && r >= 0 && r < SpecialRows.Count && x < SpecialRows.Width) HudView.CapOn((RectTransform)e.transform, HudView.Short(SpecialRows.Keys[r, x].Value), t);
                }
            // design: just the count ("50"), not vanilla's "38/50"
            foreach (var e in Elements(__instance))
            {
                var tx = e.m_amount; if (tx == null || !tx.enabled) continue;
                var s = tx.text; int cut = s.IndexOf('/'); if (cut > 0) tx.text = s.Substring(0, cut);
            }
        }
    }

    [HarmonyPatch(typeof(InventoryGui), "Update")]
    internal static class InventoryTabKey { private static void Prefix() => InventoryStyle.TabDown = ZInput.GetButtonDown("Inventory"); }

    [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Hide))]
    internal static class InventoryKeepCharacter { private static bool Prefix() => !InventoryStyle.KeepOpen(); }
}
