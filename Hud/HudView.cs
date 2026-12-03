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
        private EpicAbilities _abilities;
        private readonly RectTransform _buffs, _debuffs;   // debuffs: a block of their own (Layout mode moves the two apart; user)
        private readonly List<Buff> _debuffPool = new List<Buff>();
        private readonly List<Buff> _buffPool = new List<Buff>();
        private readonly List<StatusEffect> _effects = new List<StatusEffect>();
        private Compass _compass;
        private readonly RaidBanner _raid;
        private readonly CheatFlags _flags;
        private readonly MountFrame _mount;
        internal bool RaidShown => _raid != null && _raid.Shown;
        private readonly MinimapFrame _minimap;
        private readonly MinimalDock _min;   // the Minimal look: its own bottom of the screen instead of the dock and side bars
        private readonly RectTransform _invKeys;
        private RectTransform _hintsL, _hintsR, _hintsPlace, _chestKeys, _setHints;
        private readonly RectTransform[] _standIn = new RectTransform[3]; private static readonly Vector3[] _c4 = new Vector3[4];
        private void DockStandIns()
        {
            if (_min == null) return;
            for (int i = 0; i < 3; i++)
            {
                var bar = _min.VitalBar(i); var s = _standIn[i]; bool on = bar != null && bar.gameObject.activeInHierarchy;
                if (s.gameObject.activeSelf != on) s.gameObject.SetActive(on);
                if (!on) continue;
                bar.GetWorldCorners(_c4); float k = Mathf.Max(0.0001f, s.lossyScale.x);
                var size = new Vector2((_c4[2].x - _c4[0].x) / k, (_c4[2].y - _c4[0].y) / k);
                if (s.position != _c4[0]) s.position = _c4[0];
                if (s.sizeDelta != size) s.sizeDelta = size;
            }
        }
        private string _setKey = ""; private float _setNext;
        internal readonly Deeds.AchHud Ach;
        // for Look.WindowRect: the bars of the health column, and the 1-8 bar with the bars beside it
        // for Look.WindowRect and Fate Woven: where the health bars and the action bars are now (their Layout pieces)
        private static readonly string[] HealthIds = { "vitals", "stamina", "eitr", "gauges" }, HotbarIds = { "hotbar", "tools", "food", "meads", "quiver", "pov-arrows" };
        internal List<RectTransform> HealthParts => PartsOf(HealthIds);
        internal List<RectTransform> HotbarParts => PartsOf(HotbarIds);
        private List<RectTransform> PartsOf(string[] ids) { _parts.Clear(); foreach (var p in Layout.Pieces) if (p.Rt != null && System.Array.IndexOf(ids, p.Id) >= 0) _parts.Add(p.Rt); return _parts; }
        private readonly List<RectTransform> _parts = new List<RectTransform>();
        internal RectTransform MapHole => _root.gameObject.activeSelf ? _minimap.Hole : null;

        internal HudView(Transform canvas, ThemeData t)
        {
            _t = t; _emberC = C(t.ember);
            _root = Kit.Node(canvas, "Hud").Fill();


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
                _min = new MinimalDock(_root, t);
                _mount = new MountFrame(_min.Root, t, MinimalDock.MountAt);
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
            // Fate Woven (0.2.1957) looks our health, stamina and eitr bars up by the old dock's paths (Hud/Dock/HP, ST, EITR) to
            // draw its shield and reserved health on them and to keep its frames clear of them. The dock is gone: empty
            // stand-ins under those names, kept exactly over the bars (DockStandIns)
            var dockOld = Kit.Node(_root, "Dock"); dockOld.anchorMin = dockOld.anchorMax = dockOld.pivot = Vector2.zero; dockOld.anchoredPosition = Vector2.zero; dockOld.sizeDelta = Vector2.zero;
            for (int i = 0; i < 3; i++) { _standIn[i] = Kit.Node(dockOld, i == 0 ? "HP" : i == 1 ? "ST" : "EITR"); _standIn[i].anchorMin = _standIn[i].anchorMax = _standIn[i].pivot = Vector2.zero; }
            foreach (var id in new[] { "hints-left", "hints-right", "key-bar" }) Layout.Options(id, PieceOption.Switch("show", "Show", false));
            Layout.Apply("hints-left", _hintsL, always: true); Layout.Apply("hints-right", _hintsR, always: true); _hintsPlace.SetParent(_hintsR.parent, false);
            // the key bars: between the windows and the action bars (the bars stay up with the inventory open)
            foreach (var kb in new[] { _invKeys, _chestKeys }) kb.anchoredPosition = new Vector2(0f, 150f);
            Layout.Apply("key-bar", _invKeys, always: true); _chestKeys.SetParent(_invKeys.parent, false);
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
            Paused();
            var p = Player.m_localPlayer;
            bool show = p != null && Hud.instance != null && !Hud.IsUserHidden() && !Minimap.IsOpen() && Hud.instance.m_rootObject.activeInHierarchy
                        && !Menu.IsVisible() && ConfigPage.Open == null;               // pause screens show the dimmed game, not the HUD
            if (_root.gameObject.activeSelf != show) _root.gameObject.SetActive(show);
            if (!show) return;

            Presets.Tick();
            var inv = p.GetInventory();
            _min.Tick(p, inv, InventoryGui.IsVisible()); Gauges(); if (Pov.Drives) Pov.LevelUnder(_minimap?.Root);   // PoV: its level pair under the map, its shield in the gauges, its effects strip off (the Classic dock does the same)   // after Tick: it sets Eitr, which shares the gauges' row
            _abilities?.Tick();
            TickBuffs(p);
            if (_compass.MinimalBuilt != Compass.WantMinimal)
            {   // CompassMinimal switched: built again in the other look, where it was
                int at = _compass.Root.GetSiblingIndex(); Object.Destroy(_compass.Root.gameObject); _compass = new Compass(_root, _t); _compass.Root.SetSiblingIndex(at);
            }
            _compass.Tick(); _raid.Tick(); _flags.Tick(); _mount.Tick(p);
            _minimap.Tick(p);
            Ach.Tick();
            bool invOpen = InventoryGui.IsVisible();
            bool chestOpen = invOpen && ChestPanel.Open != null;
            DockStandIns();
            HintRows.Tick(); bool hintsL = Layout.On("hints-left", "show"), hints = Layout.On("hints-right", "show"), keyBar = Layout.On("key-bar", "show");
            if (_invKeys.gameObject.activeSelf != (keyBar && invOpen && !chestOpen)) _invKeys.gameObject.SetActive(keyBar && invOpen && !chestOpen);
            if (_chestKeys.gameObject.activeSelf != (keyBar && chestOpen)) _chestKeys.gameObject.SetActive(keyBar && chestOpen);
            bool screen = invOpen || StoreGui.IsVisible();   // a full window open: the inventory, or the trader's shop (user: the HUD drew over it)
            if (_hintsL.gameObject.activeSelf != (hintsL && !screen)) _hintsL.gameObject.SetActive(hintsL && !screen);
            bool hudOff = screen && !LayoutMode.On;   // Layout mode: every piece shows, to be placed, whatever is open (user: the bars and buffs were missing)
            foreach (var r in new[] { _buffs, _debuffs, _compass.Root, _flags.Box }) if (r.gameObject.activeSelf == hudOff) r.gameObject.SetActive(!hudOff); // the inventory screen has no dock
            var bottom = _min.Root; bool bottomOn = !StoreGui.IsVisible();   // the bars stay up with the inventory open (drop items onto them)
            if (bottom.gameObject.activeSelf != bottomOn) bottom.gameObject.SetActive(bottomOn);
            bool placing = !invOpen && p.InPlaceMode();   // hammer, hoe, cultivator: the corner shows placing keys instead of combat
            if (_hintsR.gameObject.activeSelf != (hints && !screen && !placing)) _hintsR.gameObject.SetActive(hints && !screen && !placing);
            SetHints(hints && !screen && !placing);
            if (_hintsPlace.gameObject.activeSelf != (hints && placing)) _hintsPlace.gameObject.SetActive(hints && placing);
        }


        private void TickBuffs(Player p)
        {
            _effects.Clear();
            p.GetSEMan().GetHUDStatusEffects(_effects);
            // debuffs first in the pool (red frames), then buffs and food
            int n = 0, bad = 0;
            foreach (var se in _effects) { if (se.m_icon == null || !IsDebuff(se)) continue; DebuffPool(bad++).Set(se.m_icon, se.m_ttl > 0f ? se.GetRemaningTime() : -1f, false, true, -1f, se.m_ttl > 0f ? null : se.GetIconText()); }
            foreach (var se in _effects) { if (se.m_icon == null || IsDebuff(se)) continue; Pool(n++).Set(se.m_icon, se.m_ttl > 0f ? se.GetRemaningTime() : -1f, false, false, -1f, se.m_ttl > 0f ? null : se.GetIconText()); }
            for (int i = 0; i < _buffPool.Count; i++) { bool on = i < n; if (_buffPool[i].Root.gameObject.activeSelf != on) _buffPool[i].Root.gameObject.SetActive(on); }
            // WoW style (user): buffs from the top, right to left, 46 px apart, a new row 64 px lower once 420 px is used;
            // debuffs on their own row, frames level with the bottom edge of the minimap (y 260 on screen, this block starts at 24)
            int row = 0;
            for (int i = 0; i < n; i++) row = Mathf.Max(row, StripPlace(_buffPool[i].Root, "buffs", i));
            // debuffs on their own row level with the minimap's foot, or under the last buff row when the buffs run that far (user: they overlapped)
            float bs = Layout.Opt("buffs", "size");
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
            foreach (var g in _gaugeSrc) if (up(g) && n < MaxGauges) n++;
            _modUp.Clear();
            for (int j = 0; j < Look.Bars.Count; j++)
            {   // other mods' bars (Look.AddStatusBar), after the game's gauges, while their max is above 0
                var mb = Look.Bars[j];
                float mx = Look.Read(mb.Id, mb.Max, out var bad1), v = bad1 ? 0f : Look.Read(mb.Id, mb.Value, out bad1);
                if (bad1) { Look.Bars.RemoveAt(j--); continue; }
                if (mx > 0f && n + _modUp.Count < MaxGauges) _modUp.Add((mb, v, mx));
            }
            n += _modUp.Count;
            // slim bars in the health block (Vitals), the game's gauges first, then other mods' bars
            _minKs.Clear(); _minTints.Clear(); _minNames.Clear(); _minVals.Clear(); int i = 0;
            foreach (var g in _gaugeSrc)
            {
                if (!up(g) || i >= MaxGauges) continue;
                float k; int shown = -1;   // the number in the bar (thick bars): what the gauge holds; a mod's panel gives none
                if (g.label == "ADRENALINE") { float max = pl.GetMaxAdrenaline(); k = max > 0f ? pl.GetAdrenaline() / max : 0f; shown = Mathf.CeilToInt(pl.GetAdrenaline()); }   // from the player: Valheim's bar is off at 0
                else { var bar = g.bar.transform.Find("bar") as RectTransform; var area = (RectTransform)g.bar.transform; k = bar != null && area.rect.width > 0f ? bar.rect.width / area.rect.width : 0f; }
                _minKs.Add(k); _minTints.Add(_emberC); _minNames.Add(g.label); _minVals.Add(shown); i++;
            }
            foreach (var (mb, v, mx) in _modUp) { _minKs.Add(Mathf.Clamp01(v / mx)); _minTints.Add(mb.Colour); _minNames.Add(mb.Label); _minVals.Add(Mathf.CeilToInt(v)); }
            _min.Gauges(_minKs, _minTints, _minNames, _minVals);
        }
        private readonly List<float> _minKs = new List<float>(); private readonly List<Color> _minTints = new List<Color>(); private readonly List<string> _minNames = new List<string>(); private readonly List<int> _minVals = new List<int>(); private const int MaxGauges = 3;   // what the health block has room for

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



        // ExtraSlots' own three hotbars, hidden while our bars show its slots (MinimalDock): seen again when we go
        internal void EsRestore()
        {
            if (Hud.instance == null) return;
            foreach (var name in new[] { "ExtraSlotsQuickSlotsHotBar", "ExtraSlotsAmmoHotBar", "ExtraSlotsFoodHotBar" })
            { var cg = Hud.instance.m_rootObject.transform.Find(name)?.GetComponent<CanvasGroup>(); if (cg != null) { cg.alpha = 1f; cg.blocksRaycasts = true; } }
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
