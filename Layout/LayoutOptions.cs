using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jatify.UI
{
    // Layout mode's options window (user: a settings menu for it, as ElvUI has): kinds of pieces down the left, and for the
    // picked kind every piece of it on the right with its switches and sliders: shown in play or not, size, opacity, reset.
    // The same state the movers and the piece card change (LayoutStore); nothing here is its own setting.
    // ponytail: size, opacity and on / off only, the things every piece already has. Per-kind options (slot size, spacing, fonts,
    // key text) do not exist in the pieces yet: each needs its own setting in the piece before it can be listed here.
    internal sealed class LayoutOptions
    {
        internal static LayoutOptions Current;
        // each kind: its Layout pieces, then Jatify UI's own settings that belong with it ("Section.Key"), so this window is also
        // the settings sorted by what they are about (user)
        private static readonly (string name, string[] ids, string[] cfg)[] Kinds =
        {
            ("General", new string[0], new[] { "Panels.Knotwork", "HUD.JatifyCursor", "HUD.CursorSize", "HUD.KeyHints", "HUD.TitleScreen", "Start Screen.TitleMenu", "Start Screen.CharacterScreen", "Start Screen.TitleParty", "Start Screen.LoadingScreen" }),
            ("Action bars", new[] { "hotbar", "tools", "food", "meads", "power", "abilities", "held" }, new[] { "HUD.ActionBarPanels", "HUD.PowerPanel", "Inventory.BarsCollapsed" }),
            ("Health and food", new[] { "vitals", "stamina", "eitr", "gauges", "food-pips", "stagger" }, new[] { "HUD.AlertFlash" }),
            ("Buffs and debuffs", new[] { "buffs", "debuffs" }, new[] { "HUD.BuffFrames" }),
            ("Maps", new[] { "minimap", "compass", "pov-level" }, new[] { "HUD.MinimapPanel", "HUD.CompassMinimal", "HUD.RealClock", "Compass.ShowPins", "Compass.ShowNames", "Compass.PinRange", "Map.PinScale", "Map.NameScale", "Map.ZoomIn", "Map.HideOverlapNames", "Map.OreDetect", "Map.DungeonDetect", "Map.OreRadius" }),
            ("Nameplates", new[] { "nameplates", "boss", "mount" }, new[] { "HUD.Nameplates", "HUD.NameplateScale", "HUD.NameplateOrnaments", "HUD.NameplateNumbers", "HUD.BossIcon", "HUD.TargetHealth", "HUD.DamageNumbers", "HUD.PlayerPvpColors" }),
            ("Bags and windows", new[] { "inventory", "character", "crafting", "tabs", "pages", "chest", "build" }, new[] { "Inventory.CharacterWindow", "Inventory.CharacterView", "Inventory.CharacterIdle", "Inventory.ExtraRows", "Inventory.GearCollapsed", "Inventory.PickupOrder", "Inventory.InstantEquip", "Inventory.UtilityTogether", "Inventory.ConfirmDelete", "Inventory.TooltipKeys", "Inventory.ChestRange", "Inventory.CraftFromChests", "Inventory.BuildFromChests", "Inventory.LighterCoins", "Inventory.CoinWeight", "Crafting.CraftQueue", "Compendium.ShowUndiscovered" }),
            ("Messages", new[] { "notices", "banners", "tracker", "raid", "save", "hover" }, new[] { "HUD.Messages", "HUD.SkillBanner", "HUD.AchievementBanners", "HUD.AchievementTracker", "HUD.TrackerCollapsed", "HUD.PickupFloat", "HUD.UnlockNotices", "HUD.Timers" }),
            ("Other", new[] { "flags", "piece-health", "action", "ship", "hints-left", "hints-right", "key-bar" }, new[] { "Automation.Smelters", "Automation.AreaPickup", "Automation.AreaRadius", "Automation.AreaSameOnly", "Grave.ReequipGear", "Grave.ReequipWhat", "Grave.CompassMarker", "Grave.PickupOnTouch", "Compendium.DeveloperInfo" }),
            // "the rest": what has no piece to sit with. Drawn in this window too (user: the old page over this one was a mix of two looks)
            ("Keys", new string[0], new string[0]),
            ("Colours", new string[0], new string[0]),
            ("Server", new string[0], new[] { "Server.LockConfiguration" }),
        };
        // settings the piece HUD replaced with a piece's own options (or that only the old Classic HUD reads): not listed with it
        // settings of the single inventory panel, which is gone: not listed, and not counted as "became an option"
        private static readonly string[] Gone = { "Inventory.GearCollapsed", "Inventory.BarsCollapsed", "HUD.FoodTimersAsBuffs" };
        private static readonly string[] ClassicOnly = { "HUD.PowerPanel", "HUD.CompassMinimal", "HUD.BuffFrames", "HUD.ActionBarPanels", "HUD.MinimapPanel", "HUD.NameplateScale", "HUD.NameplateOrnaments", "HUD.NameplateNumbers" };
        private static readonly (string token, string label)[] General = { ("accent", "Accent"), ("glass", "Panels"), ("text", "Text") },
            Vitals = { ("health", "Health"), ("stamina", "Stamina"), ("eitr", "Eitr") },
            All = { ("accent", "Accent"), ("glass", "Panels"), ("text", "Text"), ("health", "Health"), ("stamina", "Stamina"), ("eitr", "Eitr") };
        // the pieces of a kind; the action bars also those that exist only with another mod, and the bars other mods added
        internal static List<string> IdsOf(string kind)
        {
            var l = new List<string>(); foreach (var k in Kinds) if (k.name == kind) l.AddRange(k.ids);
            if (kind == "Action bars") { l.Insert(4, "quiver"); l.Insert(5, "pov-arrows"); foreach (var m in Look.ActionBars) l.Add(m.Id); }
            return l;
        }
        private const float W = 840f, H = 560f, Left = 190f;
        private static float NavY(int i) => 58f + i * 33f + (i >= Kinds.Length - 3 ? 22f : 0f);   // the last three under their own caption
        private readonly RectTransform _root, _content; private ThemeData _t;
        private readonly List<(Image fill, TextMeshProUGUI text)> _kindBtns = new List<(Image, TextMeshProUGUI)>();
        private int _kind = 1;
        private static Vector2? _at;

        // One settings window (user: the Jatify UI page and this one showed the same settings twice). Esc > Jatify UI opens this one,
        // in Layout mode; closing it then leaves Layout mode too, "Arrange on screen" stays in it. A setting with a place in a kind
        // here is no longer listed on the old page, which keeps the rest: the keys, the colours, what the server holds.
        internal static bool FromMenu;
        private static HashSet<string> _homes;
        internal static bool HasHome(BepInEx.Configuration.ConfigEntryBase e)
        {
            if (_homes == null) { _homes = new HashSet<string>(); foreach (var k in Kinds) foreach (var c in k.cfg) _homes.Add(c); _homes.Add("Panels.WhatsNewSeen"); _homes.Add("Notices.TakenOverSeen"); }   // the last two: what the mod remembers, not settings
            return e.Definition.Section.StartsWith("Keys") || _homes.Contains(e.Definition.Section + "." + e.Definition.Key);
        }
        internal static bool Unified => Cfg.Minimal && Player.m_localPlayer != null && Root.Canvas != null;
        internal static void OpenFromMenu()
        {
            if (!Unified) { ConfigPage.Show(Root.Canvas.transform, Plugin.Instance.ThemeData, false); return; }
            // the window alone, over the game (user: not straight into Layout mode); its orange button goes there
            if (Menu.IsVisible() && Menu.instance != null) Menu.instance.Hide();
            if (Current == null) new LayoutOptions(LayoutMode.On ? Root.Canvas.transform.Find("jatify-layout") ?? Root.Canvas.transform : Root.Canvas.transform, Plugin.Instance.ThemeData);
            FromMenu = true; Current._kind = 0; Current.Fill();
        }
        // open without Layout mode: Esc closes it (in Layout mode, that mode's own Esc does)
        internal static void TickAlone()
        {
            if (Current == null || LayoutMode.On) return;
            if (Player.m_localPlayer == null) { Current.Close(); return; }
            if (!Binding && LayoutMode.ExitFrame != Time.frameCount && ZInput.GetKeyDown(KeyCode.Escape)) { LayoutMode.ExitFrame = Time.frameCount; Current.Close(); }
        }
        // a kind's pieces fold: the first is open, the others a line each until clicked (user: too much at once)
        private static readonly HashSet<string> _opened = new HashSet<string>();

        internal static void Toggle(Transform overlay) { if (Current != null) Current.Close(); else new LayoutOptions(overlay, Plugin.Instance.ThemeData); }

        private LayoutOptions(Transform overlay, ThemeData t)
        {
            _t = t; Current = this;
            var glass = Color.Lerp(Theme.C(t.glass), Color.black, 0.25f); glass.a = 1f;   // solid: it sits over everything, and the movers showed through it (user)
            var (line, _) = Kit.Box(overlay, "jatify-layout-options", glass, Theme.C(t.glassLine), 14); line.raycastTarget = true; _root = line.rectTransform;
            // over the movers (they are made after it, in the same overlay)
            var own = line.gameObject.AddComponent<Canvas>(); own.overrideSorting = true; own.sortingOrder = 30620; line.gameObject.AddComponent<GraphicRaycaster>();
            var cv = Layout.Canvas; _root.At((cv.x - W) / 2f, (cv.y - H) / 2f, W, H); if (_at.HasValue) _root.anchoredPosition = _at.Value;
            line.gameObject.AddComponent<LayoutPanel.PanelDrag>().Moved = at => _at = at;
            var title = Kit.Text(_root, "Title", "Jatify UI", Fonts.Norse, 22f, Color.white); title.rectTransform.At(18, 10, 300, 30);
            Button(_root, "×", W - 44, 10, 30, 28, Close);
            Kit.Img(_root, "Line", null, Theme.C(t.glassLine)).rectTransform.At(0, 48, W, 1);
            Kit.Img(_root, "Split", null, Theme.C(t.glassLine)).rectTransform.At(Left + 6, 48, 1, H - 48 - 52);
            for (int i = 0; i < Kinds.Length; i++)
            {
                int k = i;
                var (b, f) = Kit.Box(_root, "Kind", Theme.C(t.raised), Theme.C(t.glassLine), 8); b.rectTransform.At(12, NavY(i), Left - 18, 28); b.raycastTarget = true;
                var tx = Kit.Text(b.rectTransform, "T", Kinds[i].name, Fonts.Medium, 13f, Theme.C(t.dim)); tx.alignment = TextAlignmentOptions.Center; tx.rectTransform.Fill();
                var btn = b.gameObject.AddComponent<Button>(); btn.targetGraphic = f; btn.onClick.AddListener(() => { _kind = k; Fill(); });
                _kindBtns.Add((f, tx));
            }
            { var cap = Kit.Text(_root, "Cap", "THE REST", Fonts.Mono, 9.5f, Theme.C(t.mute)); cap.characterSpacing = 8f; cap.rectTransform.At(16, NavY(Kinds.Length - 3) - 16, Left - 18, 14); }
            var view = Kit.Node(_root, "View").At(Left + 14, 56, W - Left - 26, H - 56 - 58); view.gameObject.AddComponent<RectMask2D>(); view.gameObject.AddComponent<Image>().color = Color.clear;
            _content = Kit.Node(view, "Content"); _content.anchorMin = new Vector2(0f, 1f); _content.anchorMax = Vector2.one; _content.pivot = new Vector2(0.5f, 1f); _content.anchoredPosition = Vector2.zero;
            var sr = view.gameObject.AddComponent<ScrollRect>(); sr.content = _content; sr.horizontal = false; sr.scrollSensitivity = Kit.ScrollSpeed; sr.movementType = ScrollRect.MovementType.Clamped;
            var bar = Kit.Node(view, "Bar"); bar.anchorMin = new Vector2(1f, 0f); bar.anchorMax = Vector2.one; bar.pivot = new Vector2(1f, 0.5f); bar.sizeDelta = new Vector2(4f, -8f); bar.anchoredPosition = Vector2.zero;
            var thumb = Kit.Panel(bar, "Handle", Theme.C(t.line2), 2); thumb.rectTransform.Fill();
            var sb = bar.gameObject.AddComponent<Scrollbar>(); sb.direction = Scrollbar.Direction.BottomToTop; sb.handleRect = thumb.rectTransform; sb.targetGraphic = thumb;
            sr.verticalScrollbar = sb; sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            // the bottom row, as ElvUI's: what applies to the whole layout
            Kit.Img(_root, "Foot", null, Theme.C(t.glassLine)).rectTransform.At(0, H - 52, W, 1);
            float x = 12f;
            x = Button(_root, "Reset all pieces", x, H - 42, 150, 30, () => { if (!Sure("Reset all pieces")) { _said = "This puts every piece back to the default. Click Reset all pieces again to go ahead."; _kind = 0; Fill(); return; } if (LayoutPanel.Current != null) LayoutPanel.Current.ResetAll(); else { LayoutStore.Reset(); Layout.ReapplyAll(); } Fill(); }) + 8f;
            x = Button(_root, "Undo", x, H - 42, 80, 30, () => { if (LayoutStore.Undo()) { LayoutStore.Save(); Layout.ReapplyAll(); Fill(); } }) + 8f;
            x = Button(_root, "What's new", x, H - 42, 100, 30, () => { LayoutMode.Exit(); Close(); WhatsNew.Show(); }) + 8f;
            {   // Layout mode: the one orange button (user). In that mode already, it just gives the screen back
                var (lb, lf) = Kit.Box(_root, "LayoutMode", Theme.C(t.accent), Theme.C(t.accent), 8); lb.rectTransform.At(W - 12 - 100 - 8 - 130, H - 42, 130, 30); lb.raycastTarget = true;
                var lt = Kit.Text(lb.rectTransform, "T", "Layout mode", Fonts.Bold, 12.5f, new Color(0.1f, 0.07f, 0.02f)); lt.alignment = TextAlignmentOptions.Center; lt.rectTransform.Fill();
                var lbtn = lb.gameObject.AddComponent<Button>(); lbtn.targetGraphic = lf; var lc = lbtn.colors; lc.highlightedColor = new Color(1.15f, 1.15f, 1.15f); lbtn.colors = lc;
                lbtn.onClick.AddListener(() => { bool on = LayoutMode.On; Close(); if (!on) LayoutMode.Enter(); });
            }
            Button(_root, "Close", W - 12 - 100, H - 42, 100, 30, Close);
            Fill();
        }

        // replacing a layout asks first: the same button again within five seconds goes ahead
        private static string _sure; private static float _sureAt;
        internal static bool Sure(string what) { if (_sure == what && Time.unscaledTime - _sureAt < 5f) { _sure = null; return true; } _sure = what; _sureAt = Time.unscaledTime; return false; }
        private bool Ask(string button) { if (Sure(button)) return true; _said = "This replaces your layout. Click " + button + " again to go ahead."; Fill(); return false; }

        private void Fill()
        {
            for (int i = 0; i < _kindBtns.Count; i++) { _kindBtns[i].fill.color = i == _kind ? Theme.C(_t.accentSoft) : Theme.C(_t.raised); _kindBtns[i].text.color = i == _kind ? Color.white : Theme.C(_t.dim); }
            foreach (Transform c in _content) UnityEngine.Object.Destroy(c.gameObject);
            float y = 6f, w = W - Left - 26f - 14f;
            if (_kind == 0)
            {
                var d = LayoutStore.Data;
                y = Head("Presets and sharing", y);
                Button(_content, "Load Minimal", 14, y, 130, 28, () => { if (!Ask("Load Minimal")) return; Presets.Load("Minimal"); _said = "Minimal loaded. Undo brings your layout back."; Fill(); });
                Button(_content, "Load Classic", 152, y, 130, 28, () => { if (!Ask("Load Classic")) return; Presets.Load("Classic"); _said = "Classic loaded. Undo brings your layout back."; Fill(); });
                Button(_content, "Copy my layout", 290, y, 140, 28, () => { GUIUtility.systemCopyBuffer = Presets.Export(); _said = "Copied. Paste it to whoever should have your layout."; Fill(); });
                Button(_content, "Paste a layout", 438, y, 140, 28, () => { if (!Ask("Paste a layout")) return; _said = Presets.Import(GUIUtility.systemCopyBuffer, out var why) ? "Layout pasted. Undo brings yours back." : why; Fill(); }); y += 36f;
                y = Note(_said ?? "A preset or a pasted layout replaces this character's layout. It never moves an item, and Undo brings yours back.", y, w);
                var others = Presets.Characters();
                if (others.Count > 0)
                {
                    y = Note("Copy the layout of another character:", y, w); float ox = 14f;
                    foreach (var (name, file) in others)
                    {
                        if (ox + 150f > w) { ox = 14f; y += 34f; }
                        Button(_content, name, ox, y, 142, 28, () => { if (!Ask(name)) return; _said = Presets.CopyFrom(file, out var why) ? name + "'s layout copied. Undo brings yours back." : why; Fill(); }); ox += 150f;
                    }
                    y += 36f;
                }
                y = Head("Text", y + 4f);
                Kit.Text(_content, "Label", "Typeface", Fonts.Medium, 13f, Theme.C(_t.dim)).rectTransform.At(14, y, 200, 30);
                string face = _t.font == "Norse" || _t.font == "Serif" ? _t.font : "Jatify";
                Button(_content, face, 220, y + 1, 200, 28, () => { Plugin.Instance.SetText(face == "Jatify" ? "Norse" : face == "Norse" ? "Serif" : "Jatify", _t.textScale); _t = Plugin.Instance.ThemeData; Layout.Changed(); Fill(); }); y += 34f;
                y = Slide("Text size", y, 0.8f, 1.4f, Mathf.Clamp(_t.textScale, 0.8f, 1.4f), v => { Plugin.Instance.SetText(_t.font, v); _t = Plugin.Instance.ThemeData; Layout.Changed(); }, v => Mathf.RoundToInt(Mathf.Round(v * 20f) / 20f * 100f) + "%");
                y = Note("For the whole UI, on this computer (not per character). Numbers keep their own even-width face and window titles their Norse one.", y, w);
                y = Head("Windows", y + 4f);
                Kit.Text(_content, "Label", "Window style", Fonts.Medium, 13f, Theme.C(_t.dim)).rectTransform.At(14, y, 200, 30);
                Button(_content, Cfg.Compact ? "Compact" : "Roomy", 220, y + 1, 200, 28, () => SetStyle(Cfg.Compact ? 1 : 0)); y += 34f;
                y = Note("Both have separate Bag, Character and Crafting windows that you place yourself. Compact: bag-sized slots and the small crafting window. Roomy: bigger slots and the wide crafting window with its filters.", y, w);
                y = Head("Grid and snapping", y + 4f);
                y = Check("Show the grid", y, d.grid, v => LayoutPanel.Current?.SetGrid(v, LayoutStore.Data.gridSize));
                y = Slide("Grid size", y, 8f, 64f, d.gridSize, v => LayoutPanel.Current?.SetGrid(LayoutStore.Data.grid, Mathf.RoundToInt(v / 8f) * 8), v => (Mathf.RoundToInt(v / 8f) * 8).ToString());
                y = Check("Snap to other pieces and the screen's centre", y, d.snapPieces, v => { LayoutStore.Data.snapPieces = v; LayoutPanel.Current?.Tick(); });
                y = Head("Where things are kept", y + 8f);
                y = Note("The layout is saved with this character. Every piece can also be moved by dragging its box, and nudged with the arrow keys once it is picked.", y, w);
            }
            else
            {
                int shown = 0; bool anyOpen = false;
                foreach (var id in IdsOf(Kinds[_kind].name)) if (_opened.Contains(id)) anyOpen = true;
                foreach (var id in IdsOf(Kinds[_kind].name))
                {
                    LayoutPiece p = null; foreach (var q in Layout.Pieces) if (q.Id == id) { p = q; break; }
                    if (p == null || p.Rt == null) continue;
                    shown++; var s = LayoutStore.Get(id); string pid = id; var piece = p;
                    if (!anyOpen) { _opened.Add(id); anyOpen = true; }
                    bool open = _opened.Contains(id);
                    y = Head((open ? "▾  " : "▸  ") + p.Label, y);
                    {   // the whole heading line folds or unfolds its piece
                        var hit = Kit.Img(_content, "Fold", null, new Color(0f, 0f, 0f, 0f)); hit.rectTransform.At(8, y - 32f, W - Left - 60f, 28); hit.raycastTarget = true;
                        hit.gameObject.AddComponent<Button>().onClick.AddListener(() => { if (!_opened.Remove(pid)) _opened.Add(pid); Fill(); });
                    }
                    if (!open) { y += 2f; continue; }
                    y = Check("Shown in play", y, !(s?.off ?? false), v => Change(piece, st => st.off = !v));
                    y = Slide("Size", y, 0.5f, 2f, s?.scale ?? 1f, v => Change(piece, st => st.scale = Mathf.Round(v * 20f) / 20f), v => Mathf.RoundToInt(Mathf.Round(v * 20f) / 20f * 100f) + "%");
                    y = Slide("Opacity", y, 0.1f, 1f, s?.alpha ?? 1f, v => Change(piece, st => st.alpha = Mathf.Round(v * 20f) / 20f), v => Mathf.RoundToInt(Mathf.Round(v * 20f) / 20f * 100f) + "%");
                    y = OptionRows.Draw(_content, _t, pid, y, 560f, null) + (Layout.OptionsOf(pid).Count > 0 ? 6f : 0f);
                    if (pid == "tabs" && InventoryStyle.TabNames.Count > 0)
                    {   // the entries' order: up and down
                        for (int i = 0; i < InventoryStyle.TabNames.Count; i++)
                        {
                            int at = i; var l = Kit.Text(_content, "Entry", (i + 1) + ".  " + InventoryStyle.TabNames[i].label, Fonts.Medium, 13f, Theme.C(_t.text)); l.rectTransform.At(14, y, 300, 28); l.alignment = TextAlignmentOptions.MidlineLeft;
                            if (i > 0) Button(_content, "Up", 320, y + 1, 60, 26, () => MoveTab(at, -1));
                            if (i < InventoryStyle.TabNames.Count - 1) Button(_content, "Down", 386, y + 1, 60, 26, () => MoveTab(at, 1));
                            y += 30f;
                        }
                        y += 6f;
                    }
                    Button(_content, "Reset this piece", 14, y, 150, 28, () => { LayoutMode.Step(); LayoutStore.Revert(pid); LayoutStore.Save(); Layout.Reapply(pid); Layout.Changed(); Fill(); });
                    Button(_content, "Pick on screen", 172, y, 140, 28, () => { if (!LayoutMode.On) { Close(); LayoutMode.Enter(); } LayoutMode.Select(pid); }); y += 44f;
                }
            }
            // Jatify UI's own settings for this kind, as its settings page has them: a tick box, a slider or a choice, by what each is
            bool any = false; int classicOnly = 0;
            foreach (var path in Kinds[_kind].cfg)
            {
                var e = Entry(path); if (e == null) continue;
                // a setting that only does something in the Classic look is left out while its part is Minimal (user: ticking it changed nothing)
                if (Array.IndexOf(Gone, path) >= 0) continue;
                if (Array.IndexOf(ClassicOnly, path) >= 0) { classicOnly++; continue; }
                var type = e.SettingType; string label = Words(e.Definition.Key); float y0 = y;
                if (type == typeof(bool)) { if (!any) { y = Head("Settings", y + (y > 10f ? 8f : 0f)); any = true; } y = Check(label, y, (bool)e.BoxedValue, v => { e.BoxedValue = v; Layout.Changed(); }); }
                else if (type.IsEnum)
                {
                    if (!any) { y = Head("Settings", y + (y > 10f ? 8f : 0f)); any = true; }
                    var l = Kit.Text(_content, "Label", label, Fonts.Medium, 13f, Theme.C(_t.dim)); l.rectTransform.At(14, y, 200, 30); l.alignment = TextAlignmentOptions.MidlineLeft;
                    var names = Enum.GetNames(type); var cur = e.BoxedValue.ToString(); var entry = e;
                    Button(_content, Words(cur), 220, y + 1, 200, 28, () => { int i = Array.IndexOf(names, entry.BoxedValue.ToString()); entry.BoxedValue = Enum.Parse(entry.SettingType, names[(i + 1) % names.Length]); Layout.Changed(); Fill(); }); y += 34f;
                }
                else if (type == typeof(int) || type == typeof(float))
                {
                    var range = e.Description?.AcceptableValues; if (range == null) continue;
                    var rt = range.GetType(); object lo = rt.GetProperty("MinValue")?.GetValue(range), hi = rt.GetProperty("MaxValue")?.GetValue(range); if (lo == null || hi == null) continue;
                    if (!any) { y = Head("Settings", y + (y > 10f ? 8f : 0f)); any = true; }
                    bool whole = type == typeof(int); var entry = e;
                    y = Slide(label, y, Convert.ToSingle(lo), Convert.ToSingle(hi), Convert.ToSingle(e.BoxedValue), v => { if (whole) entry.BoxedValue = Mathf.RoundToInt(v); else entry.BoxedValue = Mathf.Round(v * 100f) / 100f; Layout.Changed(); },
                        v => whole ? Mathf.RoundToInt(v).ToString() : (Mathf.Round(v * 100f) / 100f).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
                }
                else continue;
                string about = e.Description?.Description;
                if (!string.IsNullOrEmpty(about)) { var n = Kit.Text(_content, "About", about, Fonts.Medium, 11.5f, Theme.C(_t.mute)); n.textWrappingMode = TextWrappingModes.Normal; float h = n.GetPreferredValues(about, w - 60f, 0f).y; n.rectTransform.At(42, y - 4f, w - 60f, h); y += h + 6f; }
            }
            if (classicOnly > 0) y = Note(classicOnly == 1 ? "One more setting here became an option of the pieces above." : classicOnly + " more settings here became options of the pieces above.", y + 4f, w);
            // the colours that belong with this kind (user), as the settings page's Colours has them: a swatch that opens the picker
            if (Kinds[_kind].name == "Keys") y = Keys(y, w);
            if (Kinds[_kind].name == "Server") y = Note("What the server holds wins over your own settings while you are on it. Locking is for admins.", y + 4f, w);
            var cols = _kind == 0 ? General : Kinds[_kind].name == "Health and food" ? Vitals : Kinds[_kind].name == "Colours" ? All : null;
            if (cols != null)
            {
                y = Head("Colours", y + (y > 10f ? 8f : 0f));
                foreach (var (token, label) in cols)
                {
                    var f = typeof(ThemeData).GetField(token); string hex = f != null ? f.GetValue(_t) as string : null; if (hex == null) continue;
                    var l = Kit.Text(_content, "Label", label, Fonts.Medium, 13f, Theme.C(_t.dim)); l.rectTransform.At(14, y, 200, 30); l.alignment = TextAlignmentOptions.MidlineLeft;
                    var (sw, swf) = Kit.Box(_content, "Swatch", Theme.C(hex), Theme.C(_t.line2), 7); sw.rectTransform.At(220, y + 2, 70, 26); sw.raycastTarget = true;
                    var hx = Kit.Text(_content, "Hex", hex, Fonts.Mono, 12f, Theme.C(_t.mute)); hx.rectTransform.At(300, y, 120, 30); hx.alignment = TextAlignmentOptions.MidlineLeft;
                    string tk = token, lb = label;
                    var btn = sw.gameObject.AddComponent<Button>(); btn.targetGraphic = swf;
                    btn.onClick.AddListener(() => ColourPicker.Show(_root, _t, tk, lb, tk == "glass", v => { Plugin.Instance.SetColour(tk, v); _t = Plugin.Instance.ThemeData; Fill(); }));
                    {   // the ready-made ones, as the settings page had them: a click sets it
                        float sx = 400f;
                        foreach (var row in ConfigPage.ColourRows) if (row.token == token) foreach (var ready in row.swatches)
                        {
                            string rv = ready; var (rs, rf) = Kit.Box(_content, "Ready", Theme.C(ready), Theme.C(_t.line2), 6); rs.rectTransform.At(sx, y + 5, 20, 20); rs.raycastTarget = true; sx += 26f;
                            rs.gameObject.AddComponent<Button>().onClick.AddListener(() => { Plugin.Instance.SetColour(tk, rv); _t = Plugin.Instance.ThemeData; Fill(); });
                        }
                    }
                    y += 34f;
                }
                y = Note("The whole UI uses these: there is one accent, one panel fill and one text colour, not one per kind of piece.", y, w);
            }
            if (_content.childCount == 0) y = Note("Nothing to set here yet: none of these pieces has been on screen in this session.", y, w);
            _content.sizeDelta = new Vector2(0f, y + 8f);
        }

        // The keys: each a row with its shortcut on a button. Click it, then press the new key (with Ctrl, Shift or Alt held if
        // wanted); Esc leaves it as it was, Backspace clears it. The slot keys listed are the set this character's rows use.
        private static BepInEx.Configuration.ConfigEntryBase _binding;
        internal static bool Binding => _binding != null;
        private float Keys(float y, float w)
        {
            string slots = Cfg.MinimalSlots ? "Keys (Minimal)" : "Keys";
            foreach (var sec in new[] { "Keys", "Keys (Minimal)" })
            {
                bool head = false;
                foreach (var e in Plugin.Instance.Config.Entries())
                {
                    if (e.Definition.Section != sec || e.SettingType != typeof(BepInEx.Configuration.KeyboardShortcut)) continue;
                    var k = e.Definition.Key; bool slot = k.StartsWith("FoodSlot") || k.StartsWith("ToolSlot") || k.StartsWith("MeadSlot");
                    if (slot ? sec != slots : sec != "Keys") continue;
                    if (!head) { y = Head(sec == "Keys" ? "Keys" : "Slot keys", y + (y > 10f ? 8f : 0f)); head = true; }
                    var l = Kit.Text(_content, "Label", Words(k), Fonts.Medium, 13f, Theme.C(_t.dim)); l.rectTransform.At(14, y, 260, 30); l.alignment = TextAlignmentOptions.MidlineLeft;
                    var entry = e; var sc = (BepInEx.Configuration.KeyboardShortcut)e.BoxedValue;
                    string shown = _binding == e ? "Press a key…" : sc.MainKey == KeyCode.None ? "none" : HudView.Short(sc).Replace(" ", " + ");
                    Button(_content, shown, 280, y + 1, 200, 28, () => { _binding = _binding == entry ? null : entry; Fill(); }); y += 32f;
                }
            }
            return Note("Click a key, then press the new one. Esc keeps the old key, Backspace clears it.", y + 4f, w);
        }
        private static readonly KeyCode[] Mods = { KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftShift, KeyCode.RightShift, KeyCode.LeftAlt, KeyCode.RightAlt };
        private static KeyCode[] _allKeys;
        // every frame while a key is being picked: the first key that goes down, with the modifiers held
        internal static void TickKeys()
        {
            if (_binding == null) return;
            if (Current == null) { _binding = null; return; }
            if (Input.GetKeyDown(KeyCode.Escape)) { _binding = null; LayoutMode.ExitFrame = Time.frameCount; Current.Fill(); return; }
            if (Input.GetKeyDown(KeyCode.Backspace)) { _binding.BoxedValue = new BepInEx.Configuration.KeyboardShortcut(KeyCode.None); _binding = null; Current.Fill(); return; }
            if (_allKeys == null) _allKeys = (KeyCode[])Enum.GetValues(typeof(KeyCode));
            foreach (var k in _allKeys)
            {
                if (k == KeyCode.None || k == KeyCode.Mouse0 || Array.IndexOf(Mods, k) >= 0 || !Input.GetKeyDown(k)) continue;
                var held = new List<KeyCode>(); foreach (var m in new[] { KeyCode.LeftControl, KeyCode.LeftShift, KeyCode.LeftAlt }) if (Input.GetKey(m) || Input.GetKey(m - 1)) held.Add(m);   // the right-hand key is the code before the left one
                _binding.BoxedValue = new BepInEx.Configuration.KeyboardShortcut(k, held.ToArray()); _binding = null; Current.Fill(); return;
            }
        }

        private static BepInEx.Configuration.ConfigEntryBase Entry(string path)
        {
            int dot = path.IndexOf('.'); var cfg = Plugin.Instance.Config; string sec = path.Substring(0, dot), key = path.Substring(dot + 1);
            foreach (var d in cfg.Keys) if (d.Section == sec && d.Key == key) return cfg[d];
            return null;
        }
        // "CharacterWindow" -> "Character window"
        private static string Words(string key)
        {
            var b = new System.Text.StringBuilder();
            for (int i = 0; i < key.Length; i++) { if (i > 0 && char.IsUpper(key[i]) && !char.IsUpper(key[i - 1])) b.Append(' ').Append(char.ToLowerInvariant(key[i])); else b.Append(key[i]); }
            return b.ToString();
        }
        // the top row's entry at `at` one place up (-1) or down (1): the whole order is saved, then the row is built again
        private string _said;   // what the last preset or sharing button did
        internal static void SetStyle(int style)
        {
            LayoutMode.Step(); LayoutStore.Data.style = style; LayoutStore.Save(); Layout.Changed(); Current?.Fill();
        }
        internal static void MoveTab(int at, int by)
        {
            var names = new List<string>(); foreach (var e in InventoryStyle.TabNames) names.Add(e.name);
            int to = at + by; if (at < 0 || at >= names.Count || to < 0 || to >= names.Count) return;
            foreach (var n in names) if (!LayoutData.NameOk(n)) return;   // a name the layout cannot hold: leave the order alone
            LayoutMode.Step(); (names[at], names[to]) = (names[to], names[at]);
            LayoutStore.Data.tabOrder = names; LayoutStore.Save();
            var moved = InventoryStyle.TabNames[at]; InventoryStyle.TabNames[at] = InventoryStyle.TabNames[to]; InventoryStyle.TabNames[to] = moved;
            Layout.Changed(); Current?.Fill();
        }
        private static void Change(LayoutPiece p, Action<PieceState> edit)
        {
            LayoutMode.Step();
            var s = LayoutStore.Get(p.Id) ?? new PieceState { id = p.Id, anchor = -1 };
            edit(s); LayoutStore.Set(s); Layout.Reapply(p.Id);
            LayoutStore.Save();   // the window also opens outside Layout mode, whose exit was the only save
        }

        // ---- widgets ----
        private float Head(string text, float y)
        {
            var l = Kit.Text(_content, "Head", text, Fonts.Bold, 14f, Color.white); l.rectTransform.At(14, y, 400, 22);
            Kit.Img(_content, "Rule", null, Theme.C(_t.glassLine)).rectTransform.At(14, y + 24, W - Left - 70f, 1);
            return y + 32f;
        }
        private float Note(string text, float y, float w)
        {
            var l = Kit.Text(_content, "Note", text, Fonts.Medium, 12.5f, Theme.C(_t.dim)); l.textWrappingMode = TextWrappingModes.Normal;
            float h = l.GetPreferredValues(text, w - 28f, 0f).y; l.rectTransform.At(14, y, w - 28f, h); return y + h + 10f;
        }
        private float Check(string label, float y, bool on, Action<bool> set)
        {
            var (box, fill) = Kit.Box(_content, "Check", on ? Theme.C(_t.accent) : Theme.C(_t.raised), Theme.C(_t.line2), 5); box.rectTransform.At(14, y + 5, 18, 18); box.raycastTarget = true;
            var l = Kit.Text(_content, "Label", label, Fonts.Medium, 13f, Theme.C(_t.text)); l.rectTransform.At(42, y, 420, 28); l.alignment = TextAlignmentOptions.MidlineLeft;
            bool state = on; var btn = box.gameObject.AddComponent<Button>(); btn.targetGraphic = fill;
            btn.onClick.AddListener(() => { state = !state; fill.color = state ? Theme.C(_t.accent) : Theme.C(_t.raised); set(state); });
            return y + 32f;
        }
        private float Slide(string label, float y, float min, float max, float value, Action<float> on, Func<float, string> show)
        {
            var l = Kit.Text(_content, label, label, Fonts.Medium, 13f, Theme.C(_t.dim)); l.rectTransform.At(14, y, 200, 30); l.alignment = TextAlignmentOptions.MidlineLeft; l.overflowMode = TextOverflowModes.Ellipsis;
            var area = Kit.Node(_content, label + "Slider").At(220, y + 9, 260, 12);
            var track = Kit.Panel(area, "Track", new Color(0f, 0f, 0f, 0.45f), 3); track.rectTransform.At(0, 3, 260, 6); track.raycastTarget = true;
            var fillArea = Kit.Node(area, "FillArea").At(0, 3, 260, 6);
            var fill = Kit.Panel(fillArea, "Fill", Theme.C(_t.accent), 3); fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(0f, 1f); fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var handleArea = Kit.Node(area, "HandleArea").At(6, 0, 248, 12);
            var handle = Kit.Img(handleArea, "Handle", Kit.Circle(), Color.white, false); handle.rectTransform.anchorMin = handle.rectTransform.anchorMax = new Vector2(0f, 0.5f); handle.rectTransform.sizeDelta = new Vector2(12, 12);
            var val = Kit.Text(_content, "Value", show(value), Fonts.Mono, 12f, Color.white); val.rectTransform.At(492, y, 70, 30); val.alignment = TextAlignmentOptions.MidlineLeft;
            var sl = area.gameObject.AddComponent<Slider>();
            sl.fillRect = fill.rectTransform; sl.handleRect = handle.rectTransform; sl.targetGraphic = handle; sl.direction = Slider.Direction.LeftToRight;
            sl.minValue = min; sl.maxValue = max; sl.SetValueWithoutNotify(Mathf.Clamp(value, min, max));
            sl.onValueChanged.AddListener(v => { val.text = show(v); on(v); });
            return y + 34f;
        }
        private float Button(Transform parent, string label, float x, float y, float w, float h, Action on)
        {
            var (b, f) = Kit.Box(parent, label, Theme.C(_t.raised), Theme.C(_t.line2), 8); b.rectTransform.At(x, y, w, h); b.raycastTarget = true;
            var tx = Kit.Text(b.rectTransform, "T", label, Fonts.Medium, 12.5f, Theme.C(_t.text)); tx.alignment = TextAlignmentOptions.Center; tx.rectTransform.Fill();
            var btn = b.gameObject.AddComponent<Button>(); btn.targetGraphic = f; var cb = btn.colors; cb.highlightedColor = new Color(1.3f, 1.3f, 1.35f); btn.colors = cb; btn.onClick.AddListener(() => on());
            return x + w;
        }

        internal void Close() { if (_root != null) UnityEngine.Object.Destroy(_root.gameObject); if (Current == this) { Current = null; FromMenu = false; _binding = null; } }
    }
}
