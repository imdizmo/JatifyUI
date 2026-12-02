using System.Linq;
using HarmonyLib;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jatify.UI
{
    // The HUD from the design: vitals and hotbar docked bottom centre (held item name above, guardian
    // power to the right), buffs and food timers left of the minimap, the compass at the top.
    // Positions are the design's, in 1080p pixels. Nothing allocates per frame: every text is
    // rewritten only when its number changes.
    internal sealed class HudView
    {
        private readonly RectTransform _root;
        private readonly ThemeData _t;
        private readonly TextMeshProUGUI _held, _heldQ;
        private readonly Image _heldStar;
        private readonly Bar _hp, _st, _ei;
        private readonly Bar[] _gauges = new Bar[6];   // adrenaline, mod gauges and Look.AddStatusBar bars, sharing eitr's row
        private readonly Slot[] _slots = new Slot[8];
        private readonly Slot[] _tools = new Slot[8], _food = new Slot[SpecialRows.ShortWidth], _meads = new Slot[SpecialRows.ShortWidth], _ammo = new Slot[3];   // ammo: ExtraSlots' three, in a bar of their own bottom left   // tools: 6, or AzuEPI's quick slots (up to 8)
        private readonly RectTransform _power;
        private readonly Image _powerIcon, _powerCd;
        private EpicAbilities _abilities;
        private readonly RectTransform _buffs, _debuffs;   // debuffs: a block of their own (Layout mode moves the two apart; user)
        private readonly List<Buff> _debuffPool = new List<Buff>();
        private readonly List<Buff> _buffPool = new List<Buff>(), _foodPool = new List<Buff>();
        private readonly RectTransform _foodRow;
        private readonly List<StatusEffect> _effects = new List<StatusEffect>();
        private Compass _compass;
        private readonly RaidBanner _raid;
        private readonly CheatFlags _flags;
        private readonly MountFrame _mount;
        internal bool RaidShown => _raid != null && _raid.Shown;
        private readonly MinimapFrame _minimap;
        private readonly MinimalDock _min;   // the Minimal look: its own bottom of the screen instead of the dock and side bars
        private readonly RectTransform _invKeys, _dock;
        private RectTransform _hintsL, _hintsR, _hintsPlace, _side, _chestKeys, _setHints;
        private string _setKey = ""; private float _setNext;
        internal readonly Deeds.AchHud Ach;
        // for Look.WindowRect: the bars of the health column, and the 1-8 bar with the bars beside it
        internal List<RectTransform> HealthParts { get { _parts.Clear(); _parts.Add(_hp.Root); _parts.Add(_st.Root); _parts.Add(_ei.Root); foreach (var g in _gauges) _parts.Add(g.Root); return _parts; } }
        internal List<RectTransform> HotbarParts { get { _parts.Clear(); foreach (var (line, _) in _barPanels) if (line != null) _parts.Add(line.rectTransform); return _parts; } }
        private readonly List<RectTransform> _parts = new List<RectTransform>();
        internal RectTransform MapHole => _root.gameObject.activeSelf ? _minimap.Hole : null;
        private string _heldName;

        internal HudView(Transform canvas, ThemeData t)
        {
            _t = t; _emberC = C(t.ember);
            _root = Kit.Node(canvas, "Hud").Fill();

            // dock: 534 wide (8 slots of 60, gaps of 6, padding 6), bottom 26
            var dock = _dock = Kit.Node(_root, "Dock");
            dock.anchorMin = dock.anchorMax = dock.pivot = new Vector2(0.5f, 0f);
            dock.anchoredPosition = new Vector2(0f, 26f); dock.sizeDelta = new Vector2(534f, 168f);
            _held = Kit.Text(dock, "Held", "", Fonts.Bold, 13f, C(t.text));
            _held.alignment = TextAlignmentOptions.Center; _held.richText = true;
            _held.rectTransform.At(0, 0, 534, 18);
            _heldStar = Kit.Img(dock, "HeldStar", Kit.Star(), C(t.stamina), false); _heldStar.rectTransform.At(0, 4, 10, 10);
            _heldQ = Kit.Text(dock, "HeldQuality", "", Fonts.Mono, 11f, C(t.stamina)); _heldQ.rectTransform.At(0, 0, 20, 18); _heldQ.alignment = TextAlignmentOptions.MidlineLeft;
            _hp = new Bar(dock, "HP", 47, 28, 440, 18, C(t.health), t);
            _st = new Bar(dock, "ST", 47, 52, 440, 14, C(t.stamina), t);
            _ei = new Bar(dock, "EITR", 47, 72, 440, 14, C(t.eitr), t);
            for (int i = 0; i < _gauges.Length; i++) { _gauges[i] = new Bar(dock, "", 47, 72, 440, 14, C(t.ember), t); _gauges[i].Root.gameObject.SetActive(false); }   // adrenaline (trinkets) and mod gauges copied from it
            var (bar, barFill) = Kit.Box(dock, "Hotbar", C(t.glass), C(t.glassLine), 12); _barPanels[0] = (bar, barFill);
            bar.rectTransform.At(0, 96, 534, 72);
            for (int i = 0; i < 8; i++) { _slots[i] = new Slot(bar.transform, i, 7 + i * 66, 7, t); _slots[i].Bar = true; }


            // tools bar: 6 small slots in a glass group, 14 px left of the hotbar, bottoms aligned
            var (tb, tbFill) = Kit.Box(dock, "ToolsBar", C(t.glass), C(t.glassLine), 12); _barPanels[1] = (tb, tbFill);
            tb.rectTransform.At(-14 - 318, 96 + 14, 318, 58);
            for (int i = 0; i < _tools.Length; i++) { _tools[i] = new Slot(tb.transform, "", 6 + i * 52, 6, 46f, t).Cap(1); _tools[i].Bar = true; _tools[i].Shown(i < 6); }
            // FoodTimersAsBuffs off (#31): eaten food's timers in a centred row above the health bar (user), over the held item's name
            _foodRow = Kit.Node(dock, "FoodTimers").At(0, -(Size + 19f) + 24f, 534, Size + 19f);   // icons just over the bar (user: less gap); the held item's name moves above them
            // food and meads (user): one bar like the tools bar, 3 food then 3 meads, 14 px right of the hotbar, bottoms aligned;
            // key labels: KeyLabels
            var side = _side = Kit.Node(dock, "Sidebars").At(534 + 14, 96 + 14, RightBars - 14, 58);
            _barPanels[2] = Kit.Box(side, "FoodMeadsBar", C(t.glass), C(t.glassLine), 12); _barPanels[2].line.rectTransform.At(0, 0, RightBars - 14, 58);
            for (int i = 0; i < 6; i++) { var s = new Slot(_barPanels[2].line.transform, "", 6 + i * 52, 6, 46f, t).Cap(1); s.Bar = true; if (i < 3) _food[i] = s; else _meads[i - 3] = s; }
            // ExtraSlots' ammo slots (user): bottom left, above the key hints, as long as it has slots
            _barPanels[3] = Kit.Box(_root, "AmmoBar", C(t.glass), C(t.glassLine), 12); _ammoBar = _barPanels[3].line.rectTransform;
            _ammoBar.anchorMin = _ammoBar.anchorMax = _ammoBar.pivot = Vector2.zero; _ammoBar.anchoredPosition = new Vector2(28f, 36f + 20f + 12f); _ammoBar.sizeDelta = new Vector2(6 + 3 * 52, 58);
            for (int i = 0; i < 3; i++) { _ammo[i] = new Slot(_ammoBar, "", 6 + i * 52, 6, 46f, t).Cap(1); _ammo[i].Bar = true; }
            _ammoBar.gameObject.SetActive(false);
            // guardian power: 52 px circle, 18 px right of the hotbar, 8 px up from its bottom
            _power = Kit.Node(dock, "Power").At(487 + 12, 24, 64, 64);   // 64: bigger (user)   // right of the health and stamina bars, over the food and meads bar (user)
            _powerLine = Kit.Img(_power, "Line", Kit.Circle(), C(t.glassLine), false); _powerLine.rectTransform.Fill();
            _powerFill = Kit.Img(_power, "Fill", Kit.Circle(), C(t.glass), false); _powerFill.rectTransform.Fill(1f);
            _powerIcon = Kit.Img(_power, "Icon", null, Color.white, false); _powerIcon.rectTransform.Fill(6f); _powerIcon.preserveAspect = true;
            _powerCd = Kit.Img(_power, "Cooldown", Kit.Circle(), new Color(0f, 0f, 0f, 0.65f), false);
            _powerCd.rectTransform.Fill(1f); _powerCd.type = Image.Type.Filled; _powerCd.fillMethod = Image.FillMethod.Radial360;
            _powerCd.fillOrigin = (int)Image.Origin360.Top; _powerCd.fillClockwise = false;
            // the key as a keycap, like the corner hints, hanging 8 px below the circle (design: .power .key bottom -8px)
            var (cap, _) = Kit.Box(_power, "Key", C(t.raised), C(t.line2), 5);
            cap.rectTransform.At(22, 54, 20, 18);   // centred under the 64 px circle
            var key = Kit.Text(cap.rectTransform, "K", "F", Fonts.Mono, 10.5f, C(t.text)); key.alignment = TextAlignmentOptions.Center; key.rectTransform.Fill();

            _abilities = Epic.On ? new EpicAbilities(dock, t) : null;   // EpicLoot's abilities beside it

            // buffs: right 230, top 24, laid out right to left, wrapping at 420 px
            _buffs = Kit.Node(_root, "Buffs");
            _buffs.anchorMin = _buffs.anchorMax = _buffs.pivot = new Vector2(1f, 1f);
            _buffs.anchoredPosition = new Vector2(-230f, -24f); _buffs.sizeDelta = new Vector2(420f, 260f);
            _debuffs = Kit.Node(_root, "Debuffs");
            _debuffs.anchorMin = _debuffs.anchorMax = _debuffs.pivot = new Vector2(1f, 1f);
            _debuffs.anchoredPosition = _buffs.anchoredPosition + new Vector2(0f, -(260f - 24f - Size)); _debuffs.sizeDelta = new Vector2(420f, Size + 19f);

            _compass = new Compass(_root, t);
            _raid = new RaidBanner(_root, t);   // under the compass
            _flags = new CheatFlags(_root, t);   // left of the compass
            _minimap = new MinimapFrame(_root, t);
            Ach = new Deeds.AchHud(_root, t);
            _hintsL = Hints(_root, false, t, ("Tab", "Inventory"), ("M", "Map"), (Short(HotKeys.Tracker?.Value ?? new BepInEx.Configuration.KeyboardShortcut(KeyCode.U)), "Tracker"));
            _hintsR = Hints(_root, true, t, ("LMB", "Attack"), ("RMB", "Block"), ("MMB", "Secondary"), ("RMB+Space", "Dodge"));   // a dodge roll is jump while blocking (user: "Space" alone is a jump)
            _hintsPlace = Hints(_root, true, t, ("LMB", "Place"), ("MMB", "Remove"), ("RMB", "Menu"), ("Wheel", "Rotate"), ("Q / E", "Snap"));
            _invKeys = KeyBar(_root, t, ("LMB", "Move"), ("RMB", "Use / equip"), ("Shift+LMB", "Split stack"), ("Alt+LMB", Azu.Favouriting ? "Favourite" : "Lock slot"), ("Del", "Delete"), ("Shift", "Craft ×5"), ("Ctrl F", "Search"), ("Esc", "Close"));
            if (Cfg.Minimal)
            {
                _min = new MinimalDock(_root, t); _dock.gameObject.SetActive(false); _side.gameObject.SetActive(false);
                _mount = new MountFrame(_min.Root, t, MinimalDock.MountAt);   // the dock is hidden: it never showed in Minimal before
                _buffs.anchoredPosition = new Vector2(-216f, -27f);   // right 222, top 28: the icons end left of the 168 px minimap
                _buffs.sizeDelta = new Vector2(420f, 260f - 24f - Size - 6f);   // the buffs' own rows: the debuffs' row under them is its own piece
                _debuffs.anchoredPosition = _buffs.anchoredPosition + new Vector2(0f, -(260f - 24f - Size));
                Layout.Options("buffs", StripOptions(7)); Layout.Options("debuffs", StripOptions(24));
                Layout.Apply("buffs", _buffs); Layout.Apply("debuffs", _debuffs); Layout.SampleFor("buffs", on => _sampleOn = on);
                Layout.Apply("flags", _flags.Strip, always: true);
                // Valheim's own HUD parts that Jatify leaves where they are: pieces too, each a named box in Layout mode whether it
                // is showing or not (user: every element movable). Placed once; Valheim does not move them again.
                var vh = Hud.instance;
                if (vh != null)
                {
                    void Own(string id, Transform tr) { if (tr is RectTransform r) Layout.Apply(id, r, 1f, holder: false, always: true); }
                    Own("stagger", vh.m_staggerProgress != null ? vh.m_staggerProgress.transform : null);
                    Own("piece-health", vh.m_pieceHealthRoot);
                    Own("action", vh.m_actionBarRoot != null ? vh.m_actionBarRoot.transform : null);
                    Own("ship", vh.m_shipControlsRoot != null ? vh.m_shipControlsRoot.transform : null);   // the controls, not their root: that one fills the screen
                    // the chat: its dark box is the piece (the window itself fills the screen), "root" is what moves
                    var cw = Chat.instance != null ? Chat.instance.m_chatWindow : null;
                    if (cw != null && cw.Find("root/bkg") is RectTransform cb && cw.Find("root") is RectTransform cr) Layout.Apply("chat", cb, 1f, holder: false, mover: cr, always: true);
                }
                if (Epic.On) { _abilities?.Restore(); _abilities = new EpicAbilities(_min.Abilities, t, true); }   // after the power, not in the hidden dock
            }
            _chestKeys = KeyBar(_root, t, ("LMB", "Move stack"), ("Shift+LMB", "Split stack"), ("Alt+LMB", "Lock slot"), ("Ctrl Q", "Put similar"), ("Ctrl E", "Take everything"), ("Esc", "Close"));   // design: chest open
            // the corner key hints and the inventory's key bar: pieces, shown by their own switch (the Classic preset turns them on)
            foreach (var id in new[] { "hints-left", "hints-right", "key-bar" }) Layout.Options(id, PieceOption.Switch("show", "Show", false));
            Layout.Apply("hints-left", _hintsL, always: true); Layout.Apply("hints-right", _hintsR, always: true); _hintsPlace.SetParent(_hintsR.parent, false);
            if (_min != null) foreach (var kb in new[] { _invKeys, _chestKeys }) { kb.anchorMin = kb.anchorMax = kb.pivot = new Vector2(0.5f, 1f); kb.anchoredPosition = new Vector2(0f, -24f); }   // Minimal: the bars hold the bottom, the key bar goes to the top
            Layout.Apply("key-bar", _invKeys, always: true); _chestKeys.SetParent(_invKeys.parent, false);
        }

        // ActionBarPanels (user): the glass panel behind each bar on or off, the slots unchanged; read every tick so a change shows at once
        private readonly (Image line, Image fill)[] _barPanels = new (Image, Image)[4];   // 1-8, tools, food and meads, ExtraSlots' ammo
        private RectTransform _ammoBar;
        private bool _panelsShown = true;
        private Image _powerLine, _powerFill;
        private void TickBarPanels()
        {
            bool pp = Cfg.PowerPanel != null && Cfg.PowerPanel.Value;   // PowerPanel (user, off by default): the power's round panel
            if (_powerLine != null && _powerLine.enabled != pp) { _powerLine.enabled = pp; _powerFill.enabled = pp; }
            bool on = Cfg.SlotBackdrops == null || Cfg.SlotBackdrops.Value; if (on == _panelsShown) return; _panelsShown = on;
            foreach (var (line, fill) in _barPanels) { if (line != null) line.enabled = on; if (fill != null) fill.enabled = on; }
        }

        // other mods' HUD pieces live under the game's HUD root (Fate Woven's ability bar): faded out with ours on pause screens
        private bool _paused;
        private void Paused()
        {
            bool paused = Menu.IsVisible() || ConfigPage.Open != null;
            if (paused == _paused || Hud.instance == null) return;
            _paused = paused;
            var root = Hud.instance.m_rootObject;
            var cg = root.GetComponent<CanvasGroup>() ?? root.AddComponent<CanvasGroup>();
            cg.alpha = paused ? 0f : 1f;
        }

        internal void Tick()
        {
            TickBarPanels();
            Paused();
            var p = Player.m_localPlayer;
            bool show = p != null && Hud.instance != null && !Hud.IsUserHidden() && !Minimap.IsOpen() && Hud.instance.m_rootObject.activeInHierarchy
                        && !Menu.IsVisible() && ConfigPage.Open == null;               // pause screens show the dimmed game, not the HUD
            if (_root.gameObject.activeSelf != show) _root.gameObject.SetActive(show);
            if (!show) return;

            var inv = p.GetInventory();
            if (_min != null) { _min.Tick(p, inv, InventoryGui.IsVisible()); Gauges(); if (Pov.Drives) Pov.LevelUnder(_minimap?.Root); }   // PoV: its level pair under the map, its shield in the gauges, its effects strip off (the Classic dock does the same)   // after Tick: it sets Eitr, which shares the gauges' row
            else ClassicDock(p, inv);
            _abilities?.Tick();
            TickBuffs(p);
            if (_compass.MinimalBuilt != Compass.WantMinimal)
            {   // CompassMinimal switched: built again in the other look, where it was
                int at = _compass.Root.GetSiblingIndex(); Object.Destroy(_compass.Root.gameObject); _compass = new Compass(_root, _t); _compass.Root.SetSiblingIndex(at);
            }
            _compass.Tick(); _raid.Tick(); _flags.Tick(); _mount.Tick(p); KeyLabels();
            _minimap.Tick(p);
            Ach.Tick();
            bool invOpen = InventoryGui.IsVisible();
            bool chestOpen = invOpen && ChestPanel.Open != null;
            HintRows.Tick(); bool hintsL = Layout.On("hints-left", "show"), hints = Layout.On("hints-right", "show"), keyBar = Layout.On("key-bar", "show");
            if (_invKeys.gameObject.activeSelf != (keyBar && invOpen && !chestOpen)) _invKeys.gameObject.SetActive(keyBar && invOpen && !chestOpen);
            if (_chestKeys.gameObject.activeSelf != (keyBar && chestOpen)) _chestKeys.gameObject.SetActive(keyBar && chestOpen);
            bool screen = invOpen || StoreGui.IsVisible();   // a full window open: the inventory, or the trader's shop (user: the HUD drew over it)
            if (_hintsL.gameObject.activeSelf != (hintsL && !screen)) _hintsL.gameObject.SetActive(hintsL && !screen);
            bool hudOff = screen && !LayoutMode.On;   // Layout mode: every piece shows, to be placed, whatever is open (user: the bars and buffs were missing)
            foreach (var r in new[] { _buffs, _debuffs, _compass.Root, _flags.Box }) if (r.gameObject.activeSelf == hudOff) r.gameObject.SetActive(!hudOff); // the inventory screen has no dock
            var bottom = _min != null ? _min.Root : _dock; bool bottomOn = _min != null ? !StoreGui.IsVisible() : !screen;   // Minimal: the bars stay up with the inventory open (drop items onto them)
            if (bottom.gameObject.activeSelf != bottomOn) bottom.gameObject.SetActive(bottomOn);
            bool side = _min == null && !screen && (SpecialRows.On || Es.Drives || Pov.Drives); if (_side.gameObject.activeSelf != side) _side.gameObject.SetActive(side);   // Minimal: none
            if (Time.unscaledTime >= _hintsAt) { _hintsAt = Time.unscaledTime + 2f; ClearHints(_hintsR); ClearHints(_hintsPlace); }   // every 2 s: a resolution change re-checks
            bool ammo = !screen && (Es.Drives || Pov.Drives) && _ammoShown > 0; if (_ammoBar != null && _ammoBar.gameObject.activeSelf != ammo) _ammoBar.gameObject.SetActive(ammo);   // AzuEPI: no Food / Meads rows to show
            bool placing = !invOpen && p.InPlaceMode();   // hammer, hoe, cultivator: the corner shows placing keys instead of combat
            if (_hintsR.gameObject.activeSelf != (hints && !screen && !placing)) _hintsR.gameObject.SetActive(hints && !screen && !placing);
            SetHints(hints && !screen && !placing);
            if (_hintsPlace.gameObject.activeSelf != (hints && placing)) _hintsPlace.gameObject.SetActive(hints && placing);
        }

        // the Classic dock and side bars: vitals, hotbar, tools, food and meads, the held item's name, the power
        private void ClassicDock(Player p, Inventory inv)
        {
            float maxH = p.GetMaxHealth(), maxS = p.GetMaxStamina(), maxE = p.GetMaxEitr();
            _hp.Set(p.GetHealth(), maxH); _hp.Reserve(maxH > 0f ? Look.Reserve("health") / maxH : 0f);   // other mods' reserved part (Look.SetReserve)
            _st.Set(p.GetStamina(), maxS); _st.Reserve(maxS > 0f ? Look.Reserve("stamina") / maxS : 0f);
            if (_ei.Root.gameObject.activeSelf != maxE > 0f) _ei.Root.gameObject.SetActive(maxE > 0f);
            if (maxE > 0f) { _ei.Set(p.GetEitr(), maxE); _ei.Reserve(Look.Reserve("eitr") / maxE); }
            Gauges();

            for (int i = 0; i < 8; i++) { var it = inv.GetItemAt(i, 0); _slots[i].Set(it, Ammo(inv, it)); }
            int sr = SpecialRows.Start; bool have = SpecialRows.On && inv.GetHeight() >= sr + SpecialRows.Count;   // AzuEPI: no Food / Tools / Meads rows
            for (int i = 0; i < 6; i++)
            {
                if (i < _food.Length) _food[i].Set(have ? inv.GetItemAt(i, sr) : null);
                if (SpecialRows.On) { var it = have ? inv.GetItemAt(i, sr + 1) : null; _tools[i].Set(it, Ammo(inv, it)); }
                if (i < _meads.Length) _meads[i].Set(have ? inv.GetItemAt(i, sr + 2) : null);
            }

            if (Azu.Drives) AzuQuick(p, inv);
            if (Es.Drives) EsBars(inv);
            if (Pov.Drives) PovBars(p, inv);
            if (Pov.Drives) Pov.LevelUnder(_minimap?.Root);

            var held = p.GetCurrentWeapon();
            if (held != null && held.m_dropPrefab == null) held = null; // bare hands are a weapon too, without a prefab
            var name = held == null ? "" : held.m_shared.m_name + "|" + held.m_quality;
            if (name != _heldName)
            {
                _heldName = name;
                _held.text = held == null ? "" : Localization.instance.Localize(held.m_shared.m_name);
                bool q = held != null && held.m_quality > 1;
                _heldStar.enabled = q; _heldQ.text = q ? held.m_quality.ToString() : "";
                float half = (Kit.W(_held) + (q ? 22f : 0f)) / 2f;             // centre name + star together
                _held.rectTransform.At(267f - half, 0, 534, 18); _held.alignment = TextAlignmentOptions.MidlineLeft;
                _heldStar.rectTransform.At(267f - half + Kit.W(_held) + 6f, 4, 10, 10);
                _heldQ.rectTransform.At(267f - half + Kit.W(_held) + 17f, 0, 20, 18);
            }

            p.GetGuardianPowerHUD(out var se, out var cd);
            if (_power.gameObject.activeSelf != (se != null)) _power.gameObject.SetActive(se != null);
            if (se != null)
            {
                if (_powerIcon.sprite != se.m_icon) _powerIcon.sprite = se.m_icon;
                float max = se.m_cooldown > 0f ? se.m_cooldown : 1f;
                _powerCd.fillAmount = cd > 0f ? Mathf.Clamp01(cd / max) : 0f;
            }
        }

        private void TickBuffs(Player p)
        {
            _effects.Clear();
            p.GetSEMan().GetHUDStatusEffects(_effects);
            var foods = p.GetFoods();
            // debuffs first in the pool (red frames), then buffs and food
            int n = 0, bad = 0;
            foreach (var se in _effects) { if (se.m_icon == null || !IsDebuff(se)) continue; DebuffPool(bad++).Set(se.m_icon, se.m_ttl > 0f ? se.GetRemaningTime() : -1f, false, true, -1f, se.m_ttl > 0f ? null : se.GetIconText()); }
            foreach (var se in _effects) { if (se.m_icon == null || IsDebuff(se)) continue; Pool(n++).Set(se.m_icon, se.m_ttl > 0f ? se.GetRemaningTime() : -1f, false, false, -1f, se.m_ttl > 0f ? null : se.GetIconText()); }
            bool asBuffs = Cfg.FoodAsBuffs == null || Cfg.FoodAsBuffs.Value; int nf = 0;
            if (_min == null) foreach (var f in foods)   // Minimal: food has its own place above the health bar
            {
                var burn = f.m_item.m_shared.m_foodBurnTime;
                (asBuffs ? Pool(n++) : FoodPool(nf++)).Set(f.m_item.GetIcon(), f.m_time, burn > 0f && f.m_time / burn < 0.3f, false, burn > 0f ? f.m_time / burn : -1f);
            }
            float up = !asBuffs && nf > 0 ? Size + 21f : 0f;   // the held item's name (y 0 in the dock) over the food row while it shows
            foreach (var (rt, y) in new[] { (_held.rectTransform, 0f), (_heldStar.rectTransform, 4f), (_heldQ.rectTransform, 0f) }) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, up - y);
            for (int i = 0; i < _foodPool.Count; i++) { bool on = i < nf; if (_foodPool[i].Root.gameObject.activeSelf != on) _foodPool[i].Root.gameObject.SetActive(on); if (on) _foodPool[i].Root.At((534f - (nf * Pitch - (Pitch - Size))) / 2f + i * Pitch, 0, Size, Size + 19f); }
            for (int i = 0; i < _buffPool.Count; i++) { bool on = i < n; if (_buffPool[i].Root.gameObject.activeSelf != on) _buffPool[i].Root.gameObject.SetActive(on); }
            // WoW style (user): buffs from the top, right to left, 46 px apart, a new row 64 px lower once 420 px is used;
            // debuffs on their own row, frames level with the bottom edge of the minimap (y 260 on screen, this block starts at 24)
            int row = 0;
            for (int i = 0; i < n; i++) row = Mathf.Max(row, StripPlace(_buffPool[i].Root, "buffs", i));
            // debuffs on their own row level with the minimap's foot, or under the last buff row when the buffs run that far (user: they overlapped)
            float bs = _min != null ? Layout.Opt("buffs", "size") : Size;
            float dy = Mathf.Max(260 - 24 - Size, n > 0 ? (row + 1) * (bs + 24f * bs / Size) : 0f);
            var dat = _buffs.anchoredPosition + new Vector2(0f, -dy); if ((_debuffs.anchoredPosition - dat).sqrMagnitude > 0.01f) _debuffs.anchoredPosition = dat;
            for (int i = 0; i < _debuffPool.Count; i++) { bool on = i < bad; if (_debuffPool[i].Root.gameObject.activeSelf != on) _debuffPool[i].Root.gameObject.SetActive(on); if (on) StripPlace(_debuffPool[i].Root, "debuffs", i); }
            BuffSample(_sampleOn && n == 0); DebuffSample(_sampleOn && bad == 0);
        }

        // Layout mode, no buffs on you: three stand-ins (Rested, Wet, Shelter) so the buffs can be placed
        private RectTransform _sampleDebuffs;
        private void DebuffSample(bool on)
        {
            if (!on) { if (_sampleDebuffs != null && _sampleDebuffs.gameObject.activeSelf) _sampleDebuffs.gameObject.SetActive(false); return; }
            if (_sampleDebuffs == null)
            {
                _sampleDebuffs = Kit.Node(_debuffs, "jatify-sample-debuffs").Fill(); int i = 0;
                foreach (var (name, time) in new[] { ("Wet", 75f), ("Cold", -1f) })
                {
                    var se = ObjectDB.instance != null ? ObjectDB.instance.GetStatusEffect(name.GetStableHashCode()) : null; if (se == null || se.m_icon == null) continue;
                    var b = new Buff(_sampleDebuffs, _t, false, "debuffs"); b.Set(se.m_icon, time, false, true); StripPlace(b.Root, "debuffs", i++);
                }
            }
            if (!_sampleDebuffs.gameObject.activeSelf) _sampleDebuffs.gameObject.SetActive(true);
        }
        private bool _sampleOn; private RectTransform _sampleBuffs;
        private void BuffSample(bool on)
        {
            if (!on) { if (_sampleBuffs != null && _sampleBuffs.gameObject.activeSelf) _sampleBuffs.gameObject.SetActive(false); return; }
            if (_sampleBuffs == null)
            {
                _sampleBuffs = Kit.Node(_buffs, "jatify-sample-buffs").Fill();
                int i = 0;
                foreach (var (name, time) in new[] { ("Rested", 420f), ("Shelter", -1f) })
                {
                    var se = ObjectDB.instance != null ? ObjectDB.instance.GetStatusEffect(name.GetStableHashCode()) : null; if (se == null || se.m_icon == null) continue;
                    var b = new Buff(_sampleBuffs, _t); b.Set(se.m_icon, time, false, false); StripPlace(b.Root, "buffs", i++);
                }
            }
            if (!_sampleBuffs.gameObject.activeSelf) _sampleBuffs.gameObject.SetActive(true);
        }

        // Ailments, as BuffMeDaddy (and the admin hammer) sort them: wet, cold, freezing, burning, poison, smoked...
        private static readonly string[] DebuffWords = { "wet", "burning", "poison", "frost", "lightning", "smoked", "tared", "encumbered", "cold", "freezing", "slimed", "spirit", "staggered", "puke", "fall" };
        internal static bool IsDebuff(StatusEffect se)
        {
            var n = se.name.ToLowerInvariant();
            if (n.StartsWith("potion_") || n.StartsWith("gp_") || n.StartsWith("seteffect_")) return false;   // "frost resistance" meads and the like
            foreach (var w in DebuffWords) if (n.Contains(w)) return true;
            return false;
        }

        // A row of "key + action" hints in a bottom corner. ponytail: fixed labels; read the player's
        // bindings from ZInput when rebinding lands in the settings page.
        private static RectTransform Hints(Transform parent, bool right, ThemeData t, params (string key, string what)[] items)
        {
            var row = Kit.Node(parent, right ? "HintsRight" : "HintsLeft");
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(right ? 1f : 0f, 0f);
            row.anchoredPosition = new Vector2(right ? -28f : 28f, 36f);
            // the right one is a column at the screen's edge, one key a line, right-aligned, so it stays beside the Food / Meads
            // slots instead of above them (user); the left one the same, left-aligned
            float x = 0f; var lines = new List<(RectTransform cap, RectTransform what, float kw, float w)>();
            foreach (var (key, what) in items)
            {
                var (cap, _) = Kit.Box(row, "Key", C(t.raised), C(t.line2), 5);
                var kt = Kit.Text(cap.rectTransform, "K", key, Fonts.Mono, 10.5f, C(t.text)); kt.alignment = TextAlignmentOptions.Center;
                float kw = Mathf.Max(20f, Kit.W(kt) + 10f); kt.rectTransform.Fill();
                var wt = Kit.Text(row, "What", what, Fonts.Medium, 12f, C(t.dim)); wt.alignment = TextAlignmentOptions.MidlineLeft;
                lines.Add((cap.rectTransform, wt.rectTransform, kw, Kit.W(wt) + 2f));
            }
            if (right)
            {
                float wide = 0f; foreach (var l in lines) wide = Mathf.Max(wide, l.kw + 6f + l.w);
                for (int i = 0; i < lines.Count; i++)
                {
                    var l = lines[i]; float lx = wide - (l.kw + 6f + l.w);
                    l.cap.At(lx, i * 24f, l.kw, 20); l.what.At(lx + l.kw + 6f, i * 24f, l.w, 20);
                }
                row.sizeDelta = new Vector2(wide, lines.Count * 24f - 4f);
            }
            else
            {
                // a column at the screen's left edge as well, one key a line (user): a row along the bottom ran under the left bar
                float wide = 0f; foreach (var l in lines) wide = Mathf.Max(wide, l.kw + 6f + l.w);
                for (int i = 0; i < lines.Count; i++) { var l = lines[i]; l.cap.At(0, i * 24f, l.kw, 20); l.what.At(l.kw + 6f, i * 24f, l.w, 20); }
                row.sizeDelta = new Vector2(wide, lines.Count * 24f - 4f);
            }
            var cg = row.gameObject.AddComponent<CanvasGroup>(); cg.alpha = 0.85f; cg.blocksRaycasts = false;
            return row;
        }

        // Valheim's adrenaline bar (worn trinkets) and the gauges mods copy from it (EpicLoot: Shield Throw, Kinetic Quake):
        // they sit where our HP and stamina bars are, in Valheim's look. Drawn here in the row under stamina instead, from
        // each one's fill and text; theirs hidden (a copy made later inherits the hiding, and shows here too)
        private readonly List<(GuiBar bar, TMP_Text text, string label)> _gaugeSrc = new List<(GuiBar, TMP_Text, string)>();
        private float _gaugeScan;
        private readonly List<(Look.ModBar bar, float v, float max)> _modUp = new List<(Look.ModBar, float, float)>();
        private readonly Color _emberC;
        private static readonly AccessTools.FieldRef<Humanoid, ItemDrop.ItemData> TrinketOf = AccessTools.FieldRefAccess<Humanoid, ItemDrop.ItemData>("m_trinketItem");
        private void Gauges()
        {
            var h = Hud.instance; if (h == null) return;
            if (Time.unscaledTime >= _gaugeScan)
            {   // ponytail: rescan every 2 s for panels mods add (a copy keeps the "Stamina/adrenaline_fast" path)
                _gaugeScan = Time.unscaledTime + 2f; _gaugeSrc.Clear();
                var root = h.m_adrenalineBarFast != null ? h.m_adrenalineBarFast.transform.parent?.parent?.parent : null;   // hudroot
                if (root != null)
                    foreach (Transform panel in root)
                    {
                        var fast = panel.Find("Stamina/adrenaline_fast")?.GetComponent<GuiBar>(); if (fast == null) continue;
                        var cg = panel.GetComponent<CanvasGroup>() ?? panel.gameObject.AddComponent<CanvasGroup>(); cg.alpha = 0f; cg.blocksRaycasts = false;
                        var label = panel.name == "adrenalinepanel" ? "ADRENALINE" : System.Text.RegularExpressions.Regex.Replace(panel.name.Replace("EL_", "").Replace("Gauge", "").Replace("Bar", ""), "([a-z])([A-Z])", "$1 $2").ToUpperInvariant();
                        _gaugeSrc.Add((fast, panel.Find("Stamina/adrenalineText")?.GetComponent<TMP_Text>(), label));
                    }
            }
            var pl = Player.m_localPlayer; bool trinket = pl != null && TrinketOf(pl) != null;
            // shown: a mod gauge while its own bar is up; adrenaline whenever a trinket is worn, even at 0 (as HP and
            // stamina: Valheim hides it when it drains, and the row would jump each time)
            System.Func<(GuiBar bar, TMP_Text text, string label), bool> up = g => g.bar != null && (g.label == "ADRENALINE" ? trinket : g.bar.transform.parent.gameObject.activeInHierarchy);
            int n = 0;
            foreach (var g in _gaugeSrc) if (up(g) && n < _gauges.Length) n++;
            _modUp.Clear();
            for (int j = 0; j < Look.Bars.Count; j++)
            {   // other mods' bars (Look.AddStatusBar), after the game's gauges, while their max is above 0
                var mb = Look.Bars[j];
                float mx = Look.Read(mb.Id, mb.Max, out var bad1), v = bad1 ? 0f : Look.Read(mb.Id, mb.Value, out bad1);
                if (bad1) { Look.Bars.RemoveAt(j--); continue; }
                if (mx > 0f && n + _modUp.Count < _gauges.Length) _modUp.Add((mb, v, mx));
            }
            n += _modUp.Count;
            bool eitr = _ei.Root.gameObject.activeSelf; int cells = n + (eitr ? 1 : 0);   // they share Eitr's row (the action bar is right under it)
            float gap = 8f, w = cells > 0 ? (440f - gap * (cells - 1)) / cells : 440f; int i = 0;
            _ei.Width(47f, eitr && n > 0 ? w : 440f);
            float x0 = eitr ? 47f + w + gap : 47f;
            var ks = _min != null ? _minKs : null; ks?.Clear();
            foreach (var g in _gaugeSrc)
            {
                if (!up(g) || i >= _gauges.Length) continue;
                float k; string txt;
                if (g.label == "ADRENALINE") { float max = pl.GetMaxAdrenaline(); k = max > 0f ? pl.GetAdrenaline() / max : 0f; txt = Mathf.FloorToInt(pl.GetAdrenaline()).ToString(); }   // from the player: Valheim's bar is off at 0
                else { var bar = g.bar.transform.Find("bar") as RectTransform; var area = (RectTransform)g.bar.transform; k = bar != null && area.rect.width > 0f ? bar.rect.width / area.rect.width : 0f; txt = g.text != null ? g.text.text : ""; }
                if (ks != null) { ks.Add(k); i++; continue; }   // Minimal: slim bars in its vitals, no labels
                var gb = _gauges[i++]; if (!gb.Root.gameObject.activeSelf) gb.Root.gameObject.SetActive(true);
                gb.Width(x0 + (i - 1) * (w + gap), w); gb.Tint(_emberC); gb.SetRaw(k, txt, g.label);
            }
            foreach (var (mb, v, mx) in _modUp)
            {
                var gb = _gauges[i++]; if (!gb.Root.gameObject.activeSelf) gb.Root.gameObject.SetActive(true);
                gb.Width(x0 + (i - 1) * (w + gap), w); gb.Tint(mb.Colour); gb.SetRaw(v / mx, Mathf.CeilToInt(v).ToString(), mb.Label);
            }
            if (ks != null) { _min.Gauges(ks); return; }
            for (; i < _gauges.Length; i++) if (_gauges[i].Root.gameObject.activeSelf) _gauges[i].Root.gameObject.SetActive(false);
        }
        private readonly List<float> _minKs = new List<float>();

        // EpicLoot's set-ability keys (Shield Throw T, ...): it adds them to Valheim's combat hints, which we hide, only
        // while the ability can be used; shown here as keycaps above the right-hand hints, read every half second
        private static readonly List<(string key, string what)> _setItems = new List<(string, string)>();
        private void SetHints(bool show)
        {
            if (Time.unscaledTime >= _setNext)
            {
                _setNext = Time.unscaledTime + 0.5f; _setItems.Clear();
                var kh = KeyHints.instance;
                if (kh != null && kh.m_combatHints != null)
                    foreach (var tr in kh.m_combatHints.GetComponentsInChildren<Transform>(false))
                    {
                        if (!tr.name.StartsWith("EL_")) continue;
                        string key = "", what = "";
                        foreach (var x in tr.GetComponentsInChildren<TMP_Text>(true)) { if (x.name == "Key") key = x.text; else if (what.Length == 0) what = x.text; }
                        if (key.Length > 0) _setItems.Add((key, System.Text.RegularExpressions.Regex.Replace(what, "<[^>]+>", "").Trim()));
                    }
                var sig = string.Join("|", _setItems);
                if (sig != _setKey)
                {
                    _setKey = sig; if (_setHints != null) Object.Destroy(_setHints.gameObject); _setHints = null;
                    if (_setItems.Count > 0) { _setHints = Hints(_hintsR.parent, true, _t, _setItems.ToArray()); _setHints.anchoredPosition = new Vector2(_setHints.anchoredPosition.x, _hintsR.anchoredPosition.y + _hintsR.sizeDelta.y + 12f); }   // above the combat column
                }
            }
            if (_setHints != null && _setHints.gameObject.activeSelf != show) _setHints.gameObject.SetActive(show);
        }

        // The inventory's key bar (design: centred glass bar at the bottom while the inventory is open).
        private static RectTransform KeyBar(Transform parent, ThemeData t, params (string key, string what)[] items)
        {
            var (bar, _) = Kit.Box(parent, "InventoryKeys", Theme.C(t.glass), Theme.C(t.glassLine), 10);
            var rt = bar.rectTransform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f); rt.anchoredPosition = new Vector2(0f, 14f);
            // design .keybar: 12.5 px dim labels, 18 px between entries; .key caps: 11 px mono, faint fill, " + " between keys
            float x = 16f;
            foreach (var (key, what) in items)
            {
                var wt = Kit.Text(rt, "What", what, Fonts.Medium, 12.5f, Theme.C(t.dim)); wt.alignment = TextAlignmentOptions.MidlineLeft;
                wt.rectTransform.At(x, 0, Kit.W(wt) + 2f, 38); x += Kit.W(wt) + 6f;
                var parts = key.Split('+');
                for (int i = 0; i < parts.Length; i++)
                {
                    if (i > 0) { var plus = Kit.Text(rt, "Plus", "+", Fonts.Medium, 12.5f, Theme.C(t.dim)); plus.alignment = TextAlignmentOptions.Center; plus.rectTransform.At(x, 0, 10, 38); x += 16f; }
                    var (cap, _) = Kit.Box(rt, "Key", new Color(1f, 1f, 1f, 0.08f), Theme.C(t.line2), 5);
                    var kt = Kit.Text(cap.rectTransform, "K", parts[i], Fonts.Mono, 11f, Theme.C(t.dim)); kt.alignment = TextAlignmentOptions.Center;
                    float kw = Kit.W(kt) + 12f;
                    cap.rectTransform.At(x, 9.5f, kw, 19); kt.rectTransform.Fill(); x += kw + 6f;
                }
                x += 12f;
            }
            rt.sizeDelta = new Vector2(x - 18f + 16f, 38f);
            rt.gameObject.SetActive(false);
            return rt;
        }

        internal const float RightBars = 14f + 318f;   // what the food and meads bar takes right of the hotbar

        // the slot keys as set (SpecialRows.Keys: food, tools, meads), once a second so a rebind shows without a reload
        private float _nextKeys;
        // AzuEPI: its quick slots (Alt + Z ...) in the tools bar, its keys on the caps; the bar as wide as it has slots.
        // Its own HUD bar is hidden by InventoryStyle.AzuQuickBar. Looked up every 2 s (its slots can change with its config).
        private readonly List<Vector2i> _quick = new List<Vector2i>(); private readonly List<string> _quickKeys = new List<string>(); private float _quickAt; private int _quickShown = -1;
        // ExtraSlots: its quick slots on the tools bar, its food slots then our meads (ModSlots' mead row) then its ammo slots on the
        // right bar, with its own keys and ours for the meads; its three hotbars unseen (put back on unload)
        private readonly List<CanvasGroup> _esBars = new List<CanvasGroup>(); private float _esBarsAt; private int _ammoShown;
        // Path of Valheiman: its food cells, then its potions, on the right bar; its eight tools on the left bar (as wide as it has
        // open cells, user); its arrows on the ammo bar. Its keys on the caps. Shown only: PoV's own keys use them. Its floating HUD
        // cells are unseen meanwhile.
        private void PovBars(Player p, Inventory inv)
        {
            Pov.HideOwnHud();
            for (int i = 0; i < _tools.Length; i++) _tools[i].Set(null);
            for (int i = 0; i < _food.Length; i++) _food[i].Set(null);
            for (int i = 0; i < _meads.Length; i++) _meads[i].Set(null);
            for (int i = 0; i < _ammo.Length; i++) _ammo[i].Set(null);
            int nq = 0, na = 0;
            foreach (var c in Pov.HudCells(p))
            {
                if (!c.Open) continue;
                Slot s = c.Kind == "Tool" && c.Index < _tools.Length ? _tools[c.Index] : c.Kind == "Food" && c.Index < _food.Length ? _food[c.Index]
                    : c.Kind == "Potion" && c.Index < _meads.Length ? _meads[c.Index] : c.Kind == "Arrow" && c.Index < _ammo.Length ? _ammo[c.Index] : null;
                if (s == null) continue;
                if (c.Kind == "Tool") s.Set(c.Item, Ammo(inv, c.Item)); else s.Set(c.Item); s.Key(c.Key);
                if (c.Kind == "Tool") nq = Mathf.Max(nq, c.Index + 1); else if (c.Kind == "Arrow") na = Mathf.Max(na, c.Index + 1);
            }
            if (na != _ammoShown)
            {
                _ammoShown = na; _ammoBar.sizeDelta = new Vector2(6 + Mathf.Max(1, na) * 52, 58);
                for (int i = 0; i < _ammo.Length; i++) _ammo[i].Shown(i < na);
            }
            if (nq != _quickShown)
            {
                _quickShown = nq; float w = 6 + nq * 52;
                _barPanels[1].line.rectTransform.At(-14 - w, 96 + 14, w, 58);
                _barPanels[1].line.gameObject.SetActive(nq > 0);
                for (int i = 0; i < _tools.Length; i++) _tools[i].Shown(i < nq);
            }
            // its quiver next to the bars, left of the tools (user), not out in the corner
            var tb = _barPanels[1].line.rectTransform;
            if (tb.gameObject.activeInHierarchy && _ammoBar.gameObject.activeSelf)
            {
                if (_ammoBar.pivot.x != 1f) _ammoBar.pivot = new Vector2(1f, 0f);
                tb.GetWorldCorners(_c); var at = _c[0] - new Vector3(8f * tb.lossyScale.x, 0f, 0f);
                if ((_ammoBar.position - at).sqrMagnitude > 0.0001f) _ammoBar.position = at;
            }
        }
        private void EsBars(Inventory inv)
        {
            if (Time.unscaledTime >= _esBarsAt && Hud.instance != null)
            {
                _esBarsAt = Time.unscaledTime + 2f;
                if (SpecialRows.Keys != null) for (int i = 0; i < _meads.Length; i++) _meads[i].Key(Short(SpecialRows.Keys[2, i].Value));   // our meads' keys (a rebind shows within 2 s)
                foreach (var n in new[] { "ExtraSlotsQuickSlotsHotBar", "ExtraSlotsAmmoHotBar", "ExtraSlotsFoodHotBar" })
                {
                    var b = Hud.instance.m_rootObject.transform.Find(n); if (b == null) continue;
                    var cg = b.GetComponent<CanvasGroup>(); if (cg == null) { cg = b.gameObject.AddComponent<CanvasGroup>(); _esBars.Add(cg); }
                    cg.alpha = 0f; cg.blocksRaycasts = false;
                }
            }
            int nq = 0;
            for (int i = 0; i < _tools.Length; i++) _tools[i].Set(null);
            for (int i = 0; i < _food.Length; i++) _food[i].Set(null);
            var store = ModSlots.For(Player.m_localPlayer); int na = 0;
            for (int i = 0; i < _meads.Length; i++) _meads[i].Set(store?.GetItemAt(i, ModSlots.MeadRow));
            for (int i = 0; i < _ammo.Length; i++) _ammo[i].Set(null);
            foreach (var sl in Es.Slots)
            {
                if (!sl.Active) continue; var it = inv.GetItemAt(sl.Cell.x, sl.Cell.y); var key = sl.Key.Replace(" + ", " ").Replace("+", " ");
                int q = Es.Quick(sl.Id), f = Es.Food(sl.Id), a = Es.Ammo(sl.Id);
                if (q >= 0 && q < 6) { _tools[q].Set(it, Ammo(inv, it)); _tools[q].Key(key); nq = Mathf.Max(nq, q + 1); }
                else if (f >= 0 && f < _food.Length) { _food[f].Set(it); _food[f].Key(key); }
                else if (a >= 0 && a < _ammo.Length) { _ammo[a].Set(it); _ammo[a].Key(key); na = Mathf.Max(na, a + 1); }
            }
            if (na != _ammoShown)
            {   // the ammo bar as long as it has slots
                _ammoShown = na; _ammoBar.sizeDelta = new Vector2(6 + Mathf.Max(1, na) * 52, 58);
                for (int i = 0; i < _ammo.Length; i++) _ammo[i].Shown(i < na);
            }
            if (nq != _quickShown)
            {
                _quickShown = nq; float w = 6 + nq * 52;
                _barPanels[1].line.rectTransform.At(-14 - w, 96 + 14, w, 58);
                _barPanels[1].line.gameObject.SetActive(nq > 0);
                for (int i = 0; i < _tools.Length; i++) _tools[i].Shown(i < nq);
            }
        }
        // the food and meads bar can reach the corner's key hints (1920 wide it does): then they sit above the bar
        private static readonly Vector3[] _c = new Vector3[4];
        private void ClearHints(RectTransform h)
        {
            if (h == null || _barPanels[2].line == null) return;
            _barPanels[2].line.rectTransform.GetWorldCorners(_c); float barRight = _c[2].x, barTop = _c[1].y;
            h.GetWorldCorners(_c); float left = _c[0].x, bottom = _c[0].y, k = Mathf.Max(0.0001f, h.lossyScale.y);
            float y = left < barRight + 8f * k ? h.anchoredPosition.y + (barTop + 10f * k - bottom) / k : 36f;
            if (Mathf.Abs(h.anchoredPosition.y - y) > 0.5f) h.anchoredPosition = new Vector2(h.anchoredPosition.x, y);
        }
        private float _hintsAt;

        internal void EsRestore() { foreach (var cg in _esBars) if (cg != null) Object.Destroy(cg); _esBars.Clear(); }

        private void AzuQuick(Player p, Inventory inv)
        {
            if (Time.unscaledTime >= _quickAt)
            {
                _quickAt = Time.unscaledTime + 2f; _quick.Clear(); _quickKeys.Clear();
                for (int y = Azu.NormalRows; y < inv.GetHeight() && _quick.Count < _tools.Length; y++)
                    for (int x = 0; x < inv.GetWidth() && _quick.Count < _tools.Length; x++)
                    { var sl = Azu.SlotAt(inv, x, y); if (sl.Known && sl.Quick) { _quick.Add(new Vector2i(x, y)); _quickKeys.Add(sl.Name.Replace(" + ", " ").Replace("+", " ")); } }
            }
            int n = Azu.QuickOnHud ? _quick.Count : 0;
            if (n != _quickShown)
            {
                _quickShown = n; float w = 6 + n * 52;
                _barPanels[1].line.rectTransform.At(-14 - w, 96 + 14, w, 58);
                _barPanels[1].line.gameObject.SetActive(n > 0);
                for (int i = 0; i < _tools.Length; i++) _tools[i].Shown(i < n);
            }
            for (int i = 0; i < n; i++) { var it = inv.GetItemAt(_quick[i].x, _quick[i].y); _tools[i].Set(it, Ammo(inv, it)); _tools[i].Key(_quickKeys[i]); }
        }

        // a weapon that shoots (bow, crossbow, a mod's): how much of its ammo you carry, worn ammo included; -1 for anything else
        private static int Ammo(Inventory inv, ItemDrop.ItemData w)
        {
            var t = w?.m_shared.m_ammoType; if (string.IsNullOrEmpty(t)) return -1;
            var k = w.m_shared.m_itemType;   // weapons only: meads and food can carry an ammo type too (Rayla's showed 0 instead of their stack)
            if (k != ItemDrop.ItemData.ItemType.Bow && k != ItemDrop.ItemData.ItemType.OneHandedWeapon && k != ItemDrop.ItemData.ItemType.TwoHandedWeapon && k != ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft) return -1;
            int n = 0;
            foreach (var i in inv.GetAllItems()) { var ik = i.m_shared.m_itemType; if (i.m_shared.m_ammoType == t && (ik == ItemDrop.ItemData.ItemType.Ammo || ik == ItemDrop.ItemData.ItemType.AmmoNonEquipable)) n += i.m_stack; }
            return n;
        }

        private void KeyLabels()
        {
            if (!SpecialRows.On) return;   // the tools bar carries AzuEPI's keys
            if (SpecialRows.Keys == null || Time.unscaledTime < _nextKeys) return;
            _nextKeys = Time.unscaledTime + 1f;
            var rows = new[] { _food, _tools.Take(6).ToArray(), _meads };
            for (int r = 0; r < rows.Length; r++)
                for (int i = 0; i < rows[r].Length && i < SpecialRows.Width; i++) rows[r][i]?.Key(Short(SpecialRows.Keys[r, i].Value));
        }

        internal static string Short(BepInEx.Configuration.KeyboardShortcut k)
        {
            if (k.MainKey == KeyCode.None) return "";
            var m = k.MainKey.ToString(); if (m.StartsWith("Alpha")) m = m.Substring(5);
            foreach (var mod in k.Modifiers) m = (mod == KeyCode.LeftAlt || mod == KeyCode.RightAlt ? "Alt " : mod == KeyCode.LeftShift || mod == KeyCode.RightShift ? "Shift " : mod == KeyCode.LeftControl || mod == KeyCode.RightControl ? "Ctrl " : "") + m;
            return m;
        }

        // a keycap's text: the modifier small and dim, the key white ("Alt Z")
        internal static string CapText(string k, ThemeData t)
        {
            int sp = k.LastIndexOf(' ');
            return sp > 0 ? $"<size=9><color=#{ColorUtility.ToHtmlStringRGB(C(t.dim))}>{k.Substring(0, sp)}</color></size> {k.Substring(sp + 1)}" : k;
        }

        // the same keycap on a cell's top edge (the inventory's Food / Tools / Meads cells, user)
        internal static void CapOn(RectTransform cell, string k, ThemeData t)
        {
            var cap = cell.Find("jatify-kc") as RectTransform; TextMeshProUGUI tx;
            if (cap == null)
            {
                var (b, _) = Kit.Box(cell, "jatify-kc", new Color(0.047f, 0.047f, 0.055f, 0.94f), C(t.line2), 5); cap = b.rectTransform;
                foreach (var g in cap.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
                tx = Kit.Text(cap, "T", "", Fonts.Mono, 10.5f, Color.white); tx.alignment = TextAlignmentOptions.Center; tx.rectTransform.Fill(); tx.raycastTarget = false; tx.richText = true;
                cap.anchorMin = cap.anchorMax = cap.pivot = new Vector2(0.5f, 1f);
            }
            else tx = cap.Find("T").GetComponent<TextMeshProUGUI>();
            var text = CapText(k, t); cap.gameObject.SetActive(k.Length > 0); if (tx.text == text) return;
            tx.text = text; cap.sizeDelta = new Vector2(Kit.W(tx) + 10f, 16f); cap.anchoredPosition = new Vector2(0f, 8f);   // straddles the top edge
        }

        // the i-th icon of the buffs or debuffs strip, from the piece's options: icon size, icons per row, spacing and the side
        // it grows from. Without the new HUD (Classic) the old fixed strip: 48 px icons, 54 apart, from the right, 7 a row.
        internal static PieceOption[] StripOptions(int cols) => new[]
        {
            PieceOption.Slide("size", "Icon size", Size, 24f, 80f), PieceOption.Whole("cols", "Icons per row", cols, 1, 24), PieceOption.Slide("gap", "Spacing", Pitch - Size, 0f, 24f),
            PieceOption.Choice("grow", "Grows", 0, "To the left", "To the right"), PieceOption.Switch("frame", "Frames", false), PieceOption.Slide("text", "Timer text size", 10.5f, 8f, 20f),
        };
        private int StripPlace(RectTransform icon, string id, int i)
        {
            bool own = _min != null; float size = own ? Layout.Opt(id, "size") : Size, gap = own ? Layout.Opt(id, "gap") : Pitch - Size, k = size / Size;
            int cols = own ? Mathf.Max(1, Mathf.RoundToInt(Layout.Opt(id, "cols"))) : id == "buffs" ? 7 : 24, c = i % cols, r = i / cols;
            bool right = own && Layout.Opt(id, "grow") >= 1f;
            icon.At(right ? c * (size + gap) : 420f - size - c * (size + gap), r * (size + 24f * k), Size, Size + 19f);
            var sc = new Vector3(k, k, 1f); if (icon.localScale != sc) icon.localScale = sc;
            return r;
        }

        private Buff FoodPool(int i)
        {
            while (_foodPool.Count <= i) _foodPool.Add(new Buff(_foodRow, _t, true));
            return _foodPool[i];
        }

        private Buff DebuffPool(int i)
        {
            while (_debuffPool.Count <= i) _debuffPool.Add(new Buff(_debuffs, _t, false, "debuffs"));
            return _debuffPool[i];
        }

        private Buff Pool(int i)
        {
            while (_buffPool.Count <= i) _buffPool.Add(new Buff(_buffs, _t));
            return _buffPool[i];
        }

        internal void Destroy() { EsRestore(); foreach (var g in _gaugeSrc) { var cg = g.bar != null ? g.bar.transform.parent.parent.GetComponent<CanvasGroup>() : null; if (cg != null) cg.alpha = 1f; } _abilities?.Restore(); if (_root != null) Object.Destroy(_root.gameObject); }

        internal static Color C(string hex) => Theme.C(hex);

        // ---- parts -------------------------------------------------------------------------------
        private sealed class Bar
        {
            internal readonly RectTransform Root;
            private readonly RectTransform _fill;
            private readonly TextMeshProUGUI _val, _label;
            private float _w; private readonly float _h;
            private int _shownCur = -1, _shownMax = -1;

            internal Bar(Transform parent, string label, float x, float y, float w, float h, Color color, ThemeData t)
            {
                _w = w; _h = h;
                var (o, _) = Kit.Box(parent, label, new Color(0f, 0f, 0f, 0.45f), C(t.glassLine), h / 2f);
                Root = o.rectTransform.At(x, y, w, h);
                var f = Kit.Panel(Root, "Value", color, h / 2f);
                _fill = f.rectTransform; _fill.anchorMin = new Vector2(0f, 0f); _fill.anchorMax = new Vector2(0f, 1f); _fill.pivot = new Vector2(0f, 0.5f);
                _fill.anchoredPosition = Vector2.zero; _fill.sizeDelta = new Vector2(w, 0f);
                var b = _label = Kit.Text(Root, "Label", label, Fonts.Mono, 10f, new Color(1f, 1f, 1f, 0.75f)); b.characterSpacing = 6f;
                b.rectTransform.At(9, 0, 80, h); b.alignment = TextAlignmentOptions.MidlineLeft;
                _val = Kit.Text(Root, "Number", "", Fonts.Mono, 11f, Color.white);
                _val.rectTransform.At(w - 8 - 120, 0, 120, h); _val.alignment = TextAlignmentOptions.MidlineRight;
            }

            // a gauge drawn from another bar: its fill (0..1), its own text, a label
            internal void SetRaw(float k, string text, string label)
            {
                k = Mathf.Clamp01(k);
                _fill.sizeDelta = new Vector2(k <= 0f ? 0f : Mathf.Max(_h, _w * k), 0f); _fill.gameObject.SetActive(k > 0f);
                if (_val.text != text) _val.text = text; if (_label.text != label) _label.text = label;
            }
            internal void Tint(Color c) { var im = _fill.GetComponent<Image>(); if (im != null && im.color != c) im.color = c; }

            // the reserved part (0..1 of the bar) at its right end, darker; made on first use
            private Image _res;
            internal void Reserve(float k)
            {
                k = Mathf.Clamp01(k);
                if (_res == null) { if (k <= 0f) return; _res = Kit.Panel(Root, "Reserve", new Color(0f, 0f, 0f, 0.55f), _h / 2f); var r = _res.rectTransform; r.anchorMin = new Vector2(1f, 0f); r.anchorMax = Vector2.one; r.pivot = new Vector2(1f, 0.5f); r.anchoredPosition = Vector2.zero; r.SetSiblingIndex(_fill.GetSiblingIndex() + 1); _res.raycastTarget = false; }   // over the fill, under the texts
                bool on = k > 0f; if (_res.gameObject.activeSelf != on) _res.gameObject.SetActive(on);
                if (on) _res.rectTransform.sizeDelta = new Vector2(Mathf.Max(_h, _w * k), 0f);
            }
            internal void Width(float x, float w)
            {
                if (Mathf.Approximately(_w, w) && Mathf.Approximately(Root.anchoredPosition.x, x)) return;
                _w = w; Root.anchoredPosition = new Vector2(x, Root.anchoredPosition.y); Root.sizeDelta = new Vector2(w, Root.sizeDelta.y);
                _val.rectTransform.anchoredPosition = new Vector2(w - 8 - 120, _val.rectTransform.anchoredPosition.y);
            }

            internal void Set(float cur, float max)
            {
                float k = max > 0f ? Mathf.Clamp01(cur / max) : 0f;
                _fill.sizeDelta = new Vector2(k <= 0f ? 0f : Mathf.Max(_h, _w * k), 0f); // never narrower than its rounded ends
                _fill.gameObject.SetActive(k > 0f);
                int c = Mathf.CeilToInt(cur), m = Mathf.CeilToInt(max);
                if (c != _shownCur || m != _shownMax) { _shownCur = c; _shownMax = m; _val.text = _h > 15f ? $"{c} / {m}" : c.ToString(); }
            }
        }

        private sealed class Slot
        {
            private readonly Image _line, _tile, _glow, _icon, _star, _durFill;
            private readonly RectTransform _rt, _dur;
            internal bool Bar;   // a 1-8 or tools slot: its tile follows ActionBarSlotBackdrops
            private int _look = -1;
            private readonly TextMeshProUGUI _count, _quality, _key;
            private readonly float _y;
            private readonly ThemeData _t;
            private ItemDrop.ItemData _item;
            private int _stack = -1, _q = -1, _durPct = -1; private bool _on;

            internal Slot(Transform parent, int i, float x, float y, ThemeData t) : this(parent, (i + 1).ToString(), x, y, 60f, t) { }

            // size 60 (hotbar) or 46 (tools, food, meads); key may be "" for none
            private readonly RarityBg _rar;
            internal Slot(Transform parent, string key, float x, float y, float size, ThemeData t)
            {
                _t = t; _y = y;
                float s = size, inset = s > 50f ? 12f : 8f, pad = s > 50f ? 7f : 5f;
                _glow = Kit.Panel(parent, "Glow" + key, C(t.accentSoft), 13); _glow.rectTransform.At(x - 3, y - 3, s + 6, s + 6); _glow.enabled = false;
                (_line, _tile) = Kit.Box(parent, "Slot" + key, C(t.raised), C(t.glassLine), s > 50f ? 10 : 9);
                _rt = _line.rectTransform.At(x, y, s, s);
                _icon = Kit.Img(_rt, "Icon", null, Color.white, false); _icon.rectTransform.At(inset, inset, s - 2 * inset, s - 2 * inset); _icon.preserveAspect = true; _icon.enabled = false; // an Image without a sprite draws a white square
                _rar = new RarityBg(_rt, _icon, null, s > 50f ? 9 : 8);   // its border marks what you hold: rarity shows as the background only
                var k = _key = Kit.Text(_rt, "Key", key, Fonts.Mono, s > 50f ? 10f : 9.5f, C(t.dim)); k.fontStyle = TMPro.FontStyles.Bold; k.rectTransform.At(pad, pad - 2, s - 2 * pad, 14); k.overflowMode = TextOverflowModes.Overflow;   // bold and brighter: readable on the small slots (user)
                _star = Kit.Img(_rt, "Star", Kit.Star(), C(t.stamina), false); _star.rectTransform.At(s - pad - 19, pad, 9, 9);
                _quality = Kit.Text(_rt, "Quality", "", Fonts.Mono, 10f, C(t.stamina)); _quality.rectTransform.At(s - pad - 8, pad - 2, 8, 14);
                _count = Kit.Text(_rt, "Count", "", Fonts.Mono, s > 50f ? 11f : 10f, C(t.text)); _count.alignment = TextAlignmentOptions.BottomRight; _count.rectTransform.At(s - pad - 50, s - pad - 1 - 16, 50, 16);
                var (dl, df) = Kit.Box(_rt, "Durability", new Color(1f, 1f, 1f, 0.1f), new Color(1f, 1f, 1f, 0.1f), 2);
                _dur = dl.rectTransform.At(6, s - 4 - 3, s - 12, 3);
                _durFill = Kit.Panel(_dur, "Value", C(t.accent), 2); var r = _durFill.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(1f, 1f); r.offsetMin = r.offsetMax = Vector2.zero;
                df.enabled = false;
                Set(null);
            }

            // the key as a solid keycap outside the slot (design, user: "Shift Z" overflowed, "Alt N" was hard to read):
            // 1 on its top edge (tools), 2 to its left (food, meads); the modifier small and dim, the key white
            private RectTransform _cap; private int _capAt; private string _keyRaw;
            internal void Shown(bool on) { if (_rt.gameObject.activeSelf != on) _rt.gameObject.SetActive(on); }

            internal Slot Cap(int at)
            {
                _capAt = at; var (b, _) = Kit.Box(_rt, "KeyCap", new Color(0.047f, 0.047f, 0.055f, 0.94f), C(_t.line2), 5); _cap = b.rectTransform;
                _key.transform.SetParent(_cap, false); _key.rectTransform.Fill(); _key.alignment = TextAlignmentOptions.Center;
                _key.font = Fonts.Mono; _key.fontSize = 10.5f; _key.color = Color.white; _key.richText = true;
                var k = _keyRaw ?? _key.text; _keyRaw = null; Key(k); return this;
            }

            internal void Key(string k)
            {
                if (_keyRaw == k) return; _keyRaw = k;
                if (_cap == null) { _key.text = k; return; }
                _key.text = CapText(k, _t);
                _cap.gameObject.SetActive(k.Length > 0); _look = -1; if (k.Length == 0) return;
                float w = Kit.W(_key) + 10f, s = _rt.rect.width;
                if (_capAt == 1) _cap.At((s - w) / 2f, -15f, w, 17f); else _cap.At(-8f - w, (s - 17f) / 2f, w, 17f);
            }

            // ammo: for a bow or crossbow, how much of its ammo you carry (shown where a stack count goes, even 0)
            internal void Set(ItemDrop.ItemData it, int ammo = -1)
            {
                bool on = it != null && it.m_equipped;
                if (it != _item) { _item = it; _icon.sprite = it?.GetIcon(); _icon.enabled = it != null; _stack = _q = _durPct = -1; _rar.Set(it); }
                int stack = ammo >= 0 ? ammo : it != null && it.m_shared.m_maxStackSize > 1 ? it.m_stack : 0;
                if (stack != _stack) { _stack = stack; _count.text = stack > 0 || ammo >= 0 ? stack.ToString() : ""; }
                int q = it?.m_quality ?? 0;
                if (q != _q) { _q = q; bool show = q > 1; _star.enabled = show; _quality.text = show ? q.ToString() : ""; }
                int d = it != null && it.m_shared.m_useDurability ? Mathf.RoundToInt(100f * Mathf.Clamp01(it.m_durability / Mathf.Max(1f, it.GetMaxDurability()))) : -2;
                if (d != _durPct)
                {
                    _durPct = d; _dur.gameObject.SetActive(d >= 0);
                    if (d >= 0) { _durFill.rectTransform.anchorMax = new Vector2(d / 100f, 1f); _durFill.color = C(d < 25 ? _t.ember : _t.accent); }
                }
                if (on != _on || _item == null)
                {
                    _on = on;
                    _line.color = C(on ? _t.accent : _t.glassLine);
                    _glow.enabled = on;
                    _rt.anchoredPosition = new Vector2(_rt.anchoredPosition.x, -(_y - (on ? 4f : 0f)));       // selected slot lifts 4 px
                    _glow.rectTransform.anchoredPosition = new Vector2(_glow.rectTransform.anchoredPosition.x, -(_y - 3f - (on ? 4f : 0f)));
                }
                Look();
            }

            // ActionBarSlotBackdrops off (user): no tile, the icon, key, count and durability float on their own; the selected slot
            // keeps its green outline; an empty slot shows nothing. Read every tick: a change in the settings page shows at once.
            private void Look()
            {
                bool tiles = true;   // ponytail: the slot tiles always show; ActionBarPanels switches the bars' glass panels (Tick)
                int look = (tiles ? 1 : 0) | (_item != null ? 2 : 0) | (_on ? 4 : 0);
                if (look == _look) return;
                _look = look; bool shown = tiles || _item != null;
                _tile.enabled = tiles; _line.enabled = tiles || _on;
                _key.enabled = shown; if (_cap != null) _cap.gameObject.SetActive(shown && !string.IsNullOrEmpty(_keyRaw));
            }
        }

        // An effect or food: its icon in a frame, the time left on a small dark pill under it (detail pass: readable over a bright
        // sky; ember in the last two minutes). Food fills from the bottom with what's left of it (ember tint), its frame ember.
        internal const float Size = 48f, Pitch = 54f;   // buff icons: 48 px, 54 apart
        private sealed class Buff
        {
            internal readonly RectTransform Root;
            private readonly Image _line, _icon, _pill, _fill; private readonly Mask _mask; private int _framed = -1;
            private readonly RectTransform _left;
            private readonly TextMeshProUGUI _time;
            private readonly ThemeData _t;
            private int _shown = int.MinValue, _leftPct = -2, _frame = -1; private bool _warn; private string _text;

            // top: the timer over the icon instead of under it (the food row over the health bar, user)
            private readonly float _py;
            private readonly bool _bare;   // Minimal: the icon and its time only, never a frame or pill
            internal Buff(Transform parent, ThemeData t, bool top = false, string piece = "buffs")
            {
                _t = t; _py = top ? 0f : Size + 3f; _bare = Cfg.Minimal && !Layout.On(piece, "frame");   // Minimal: bare unless the player switches the frames on (user: options are not tied to a look)
                Root = Kit.Node(parent, "Buff");
                // Valheim's look (user): the icon alone and a bit bigger, no frame or panel behind it
                Image fill; (_line, fill) = Kit.Box(Root, "Frame", Color.clear, Color.clear, 8); _fill = fill;
                _line.rectTransform.At(0, top ? 19 : 0, Size, Size);
                _mask = fill.gameObject.AddComponent<Mask>(); _mask.showMaskGraphic = false;   // BuffFrames on: the panel shows and the food fill keeps to its corners
                _left = Kit.Img(fill.rectTransform, "Left", null, new Color(0.949f, 0.439f, 0.227f, 0.22f)).rectTransform;   // design: rgba(242,112,58,.22)
                _left.anchorMin = Vector2.zero; _left.anchorMax = new Vector2(1f, 0f); _left.offsetMin = _left.offsetMax = Vector2.zero; _left.gameObject.SetActive(false);
                _icon = Kit.Img(_line.rectTransform, "Icon", null, Color.white, false); _icon.rectTransform.At(0, 0, Size, Size); _icon.preserveAspect = true;
                _pill = Kit.Panel(Root, "Pill", new Color(0.078f, 0.078f, 0.086f, 0.86f), 8f); _pill.rectTransform.At(0, _py, Size, 16); _pill.enabled = false;   // design .timer: 16 tall, rgba(20,20,22,.86)
                _time = Kit.Text(_pill.rectTransform, "Time", "", Fonts.Mono, Cfg.Minimal ? Layout.Opt(piece, "text") : 10.5f, Color.white); _time.alignment = TextAlignmentOptions.Center; _time.rectTransform.Fill();
                if (_bare) { _pill.color = Color.clear; Mat(_time); }   // the time on the bare scene, edged
            }
            private static void Mat(TextMeshProUGUI x) { var m = Fonts.Edged(Fonts.Mono); if (m != null) x.fontSharedMaterial = m; }   // readable over the sky without a pill

            // left: the share of a food still to go (0..1), -1 for an effect
            // text: an effect with no timer of its own may still have something to say, as on Valheim's HUD (Seasonality: the
            // season's time left, #25)
            internal void Set(Sprite icon, float secondsLeft, bool low, bool bad, float left = -1f, string text = null)
            {
                if (_icon.sprite != icon) _icon.sprite = icon;
                int s = secondsLeft < 0f ? -1 : Mathf.CeilToInt(secondsLeft);
                int shownKey = s < 0 ? -1 : s >= 60 ? 100000 + Mathf.CeilToInt(s / 60f) : s; // minutes above a minute, seconds below
                if (s < 0 && !string.IsNullOrEmpty(text))
                {
                    if (_shown != -2 || _text != text) { _shown = -2; _text = text; _time.text = text; _pill.enabled = true; float w = Mathf.Ceil(Kit.W(_time)) + 12f; _pill.rectTransform.At(Size / 2f - w / 2f, _py, w, 16f); }
                }
                else if (shownKey != _shown)
                {
                    _shown = shownKey; _time.text = s < 0 ? "" : s >= 60 ? Mathf.CeilToInt(s / 60f) + "m" : s + "s";
                    _pill.enabled = s >= 0;
                    if (s >= 0) { float w = Mathf.Ceil(Kit.W(_time)) + 12f; _pill.rectTransform.At(Size / 2f - w / 2f, _py, w, 16f); }   // centred under the 40 px icon
                }
                bool warn = s >= 0 && s <= 120;
                if (warn != _warn) { _warn = warn; _time.color = warn ? C(_t.ember) : Color.white; }
                int pct = left < 0f ? -1 : Mathf.RoundToInt(Mathf.Clamp01(left) * 100f);
                if (pct != _leftPct)
                {
                    _leftPct = pct; _left.gameObject.SetActive(pct > 0 && _framed == 1);   // the share left fills the panel, when there is one
                    if (pct > 0) _left.anchorMax = new Vector2(1f, pct / 100f);
                    if (pct > 0) _left.anchorMax = new Vector2(1f, pct / 100f);
                }
                int framed = !_bare && (Cfg.Minimal || Cfg.BuffFrames != null && Cfg.BuffFrames.Value) ? 1 : 0;
                if (framed != _framed)
                {   // BuffFrames: the framed panel (as before) or Valheim's bare icon, switched live
                    _framed = framed; _frame = -1; _leftPct = -2; bool f = framed == 1;
                    _fill.color = f ? C(_t.glass) : Color.clear; _mask.showMaskGraphic = f;
                    float pad = f ? 6f : 0f; _icon.rectTransform.At(pad, pad, Size - 2f * pad, Size - 2f * pad);
                }
                int frame = bad ? 0 : low ? 1 : left >= 0f ? 2 : 3;
                if (!_bare && frame != _frame)
                {
                    _frame = frame; var e = C(_t.ember);
                    _line.color = _framed != 1 ? Color.clear   // no frame (user); a debuff still reads from its own icon, as in Valheim
                        : frame == 0 ? C(_t.health) : frame == 1 ? e : frame == 2 ? new Color(e.r, e.g, e.b, 0.55f) : C(_t.line2);   // design .eicon.food: ember .55
                }
            }
        }
    }
}
