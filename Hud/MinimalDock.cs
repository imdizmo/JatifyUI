using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jatify.UI
{
    // The Minimal look's bottom of the screen (design preview, Look: Minimal): slim vitals with the foods above them, one
    // hotbar with its empty slots hidden, food (Shift + Z X C) left of it, meads (Z X C) and the power right of it, and the
    // tools (Alt + Z X C V) above it only while Alt is held, pushing the vitals up. No panels. Built instead of the Classic
    // dock and side bars. Laid out on a 1920 x 260 strip anchored bottom centre: y below is "1080p screen y - 820".
    // A HUD slot that stands for a player-inventory cell while the inventory is open (Minimal: the window shows no action bar
    // or Food / Tools / Meads rows): clicks go to Valheim's own grid handlers for that cell, so picking up, dropping, Shift
    // split, Ctrl move and right-click use all work as on the grid.
    internal sealed class GridProxy : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler
    {
        internal int X, Y = -1;
        internal System.Action Use;   // another mod's bar slot: its own click, instead of the inventory's
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e)
        {
            if (Use != null) { if (e.button == UnityEngine.EventSystems.PointerEventData.InputButton.Left) Use(); return; }
            var g = InventoryGui.instance; if (g == null || !InventoryGui.IsVisible() || Y < 0) return;
            var grid = g.m_playerGrid; var it = grid.GetInventory().GetItemAt(X, Y); var pos = new Vector2i(X, Y);
            if (e.button == UnityEngine.EventSystems.PointerEventData.InputButton.Right) { grid.m_onRightClick?.Invoke(grid, it, pos); return; }
            if (e.button != UnityEngine.EventSystems.PointerEventData.InputButton.Left) return;
            var mod = ZInput.GetKey(KeyCode.LeftShift) || ZInput.GetKey(KeyCode.RightShift) ? InventoryGrid.Modifier.Split
                    : ZInput.GetKey(KeyCode.LeftControl) || ZInput.GetKey(KeyCode.RightControl) ? InventoryGrid.Modifier.Move : InventoryGrid.Modifier.Select;
            grid.m_onSelected?.Invoke(grid, it, pos, mod);
        }
    }

    internal sealed class MinimalDock
    {
        private const float Top = 820f;                       // the strip's top on a 1080p screen
        private const float HotX = 760f, HotY = 1000f - Top, Hot = 52f, HotGap = 6f;
        private const float VitW = 400f, VitH = 62f, VitDown = 1080f - 96f - VitH - Top, VitUp = 1080f - 152f - VitH - Top;
        private const float MiniW = 46f, MiniGap = 6f, MiniY = 1080f - 30f - 50f - Top;

        internal readonly RectTransform Root;
        private readonly ThemeData _t;
        private readonly RectTransform _vitals, _power, _pipsRoot;
        internal readonly RectTransform Abilities;   // EpicLoot's ability circles, after the power (EpicAbilities builds into it)
        private readonly Image _hp, _st, _ei, _powerIcon, _powerCd;
        private readonly Image[] _gauge = new Image[3];   // adrenaline (trinkets) and mod gauges: the row under stamina, shared with Eitr
        private readonly TextMeshProUGUI _hpNum;
        private readonly Pip[] _pips = new Pip[3];
        // the action bars (hotbar, tools, food, meads, another mod's): each a Bar laid out from its own Layout options
        private readonly Dictionary<string, Bar> _bars = new Dictionary<string, Bar>();
        internal static MinimalDock Current;
        internal static Bar BarOf(string id) => Current != null && Current._bars.TryGetValue(id, out var b) ? b : null;
        private int _shownHp = -1, _shownMax = -1;
        private float _afterBars = float.NaN;
        private bool _up;
        internal static Vector2 MountAt => new Vector2(HotX - 12f - MountFrame.W, VitDown + VitH - MountFrame.H);   // left of the vitals, feet level
        internal static bool AltHeld;   // dev: forces the held state for one test tick
        private bool _sampleFood; private List<Player.Food> _sampleFoods;
        private List<Player.Food> SampleFoods()
        {
            if (_sampleFoods != null) return _sampleFoods;
            _sampleFoods = new List<Player.Food>();
            foreach (var (name, left) in new[] { ("CookedMeat", 0.8f), ("QueensJam", 0.5f), ("CarrotSoup", 0.2f) })
            {
                var it = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(name)?.GetComponent<ItemDrop>()?.m_itemData : null; if (it == null) continue;
                _sampleFoods.Add(new Player.Food { m_name = name, m_item = it, m_time = it.m_shared.m_foodBurnTime * left });
            }
            return _sampleFoods;
        }

        internal MinimalDock(Transform root, ThemeData t)
        {
            _t = t;
            Root = Kit.Node(root, "Bottom");
            Root.anchorMin = Root.anchorMax = Root.pivot = new Vector2(0.5f, 0f); Root.anchoredPosition = Vector2.zero; Root.sizeDelta = new Vector2(1920f, 260f);

            _vitals = Kit.Node(Root, "Vitals").At(HotX, VitDown, VitW, VitH);
            // the food you have eaten: its own block over the bars, so Layout mode can move it and switch it off by itself (user)
            _pipsRoot = Kit.Node(Root, "FoodPips").At(HotX, VitDown, 96f, 30f);
            for (int i = 0; i < 3; i++) _pips[i] = new Pip(_pipsRoot, i * 32f);
            _hpNum = Kit.Text(_vitals, "HpNumber", "", Fonts.Mono, 11.5f, Color.white); _hpNum.alignment = TextAlignmentOptions.MidlineRight; _hpNum.richText = true;
            _hpNum.rectTransform.At(VitW - 160f, 8f, 160f, 18f);
            _hp = Bar(_vitals, "Health", 34f, 6f, new Color(0.898f, 0.282f, 0.302f));
            _st = Bar(_vitals, "Stamina", 46f, 4f, new Color(0.961f, 0.725f, 0.259f));
            _ei = Bar(_vitals, "Eitr", 56f, 4f, Theme.C(t.eitr));
            for (int i = 0; i < _gauge.Length; i++) { _gauge[i] = Bar(_vitals, "Gauge", 56f, 4f, Theme.C(t.ember)); _gauge[i].transform.parent.gameObject.SetActive(false); }

            _power = Kit.Node(Root, "Power");
            var div = Kit.Img(_power, "Divider", null, new Color(1f, 1f, 1f, 0.18f)); div.rectTransform.At(0f, 8f, 1f, 30f);
            _powerIcon = Kit.Img(_power, "Icon", null, Color.white, false); _powerIcon.rectTransform.At(19f, 0f, 34f, 34f); _powerIcon.preserveAspect = true;
            _powerCd = Kit.Img(_power, "Cooldown", Kit.Circle(), new Color(0f, 0f, 0f, 0.6f), false); _powerCd.rectTransform.At(19f, 0f, 34f, 34f);
            _powerCd.type = Image.Type.Filled; _powerCd.fillMethod = Image.FillMethod.Radial360; _powerCd.fillOrigin = (int)Image.Origin360.Top; _powerCd.fillClockwise = false;
            var pk = Kit.Text(_power, "Key", "F", Fonts.Mono, 10f, new Color(1f, 1f, 1f, 0.72f)); pk.alignment = TextAlignmentOptions.Center; pk.rectTransform.At(19f, 38f, 34f, 12f);
            Abilities = Kit.Node(Root, "Abilities");
            Layout.SampleFor("food-pips", on => _sampleFood = on);
            Layout.Apply("vitals", _vitals); Layout.Apply("food-pips", _pipsRoot); Current = this;   // the bars: built on the first Tick, when their slot counts are known
        }

        // a slim bar: a dark track and its fill, no label
        private static Image Bar(RectTransform parent, string name, float y, float h, Color color)
        {
            var track = Kit.Panel(parent, name, new Color(0f, 0f, 0f, 0.42f), h / 2f); track.rectTransform.At(0f, y, VitW, h);
            var fill = Kit.Panel(track.rectTransform, "Value", color, h / 2f); var r = fill.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(1f, 1f); r.offsetMin = r.offsetMax = Vector2.zero;
            return fill;
        }
        private static void Fill(Image f, float k)
        {
            k = Mathf.Clamp01(k); var r = f.rectTransform;
            if (!Mathf.Approximately(r.anchorMax.x, k)) r.anchorMax = new Vector2(k, 1f);
            if (f.enabled != k > 0f) f.enabled = k > 0f;
        }

        // HudView.Gauges: the fill of each gauge that's up, in order
        internal void Gauges(List<float> ks)
        {
            bool eitr = _ei.transform.parent.gameObject.activeSelf; int cells = ks.Count + (eitr ? 1 : 0);
            float gap = 6f, w = cells > 0 ? (VitW - gap * (cells - 1)) / cells : VitW; int c = 0;
            ((RectTransform)_ei.transform.parent).At(0f, 56f, eitr ? w : VitW, 4f); if (eitr) c = 1;
            for (int i = 0; i < _gauge.Length; i++)
            {
                var track = _gauge[i].transform.parent.gameObject; bool on = i < ks.Count;
                if (track.activeSelf != on) track.SetActive(on);
                if (on) { ((RectTransform)track.transform).At(c++ * (w + gap), 56f, w, 4f); Fill(_gauge[i], ks[i]); }
            }
        }

        internal void Tick(Player p, Inventory inv, bool invOpen)
        {
            // vitals
            float maxE = p.GetMaxEitr();
            Fill(_hp, p.GetHealth() / Mathf.Max(1f, p.GetMaxHealth())); Fill(_st, p.GetStamina() / Mathf.Max(1f, p.GetMaxStamina()));
            if (_ei.transform.parent.gameObject.activeSelf != maxE > 0f) _ei.transform.parent.gameObject.SetActive(maxE > 0f);
            if (maxE > 0f) Fill(_ei, p.GetEitr() / maxE);
            int hp = Mathf.CeilToInt(p.GetHealth()), hpMax = Mathf.CeilToInt(p.GetMaxHealth());
            if (hp != _shownHp || hpMax != _shownMax) { _shownHp = hp; _shownMax = hpMax; _hpNum.text = $"{hp} <color=#FFFFFFB3>/ {hpMax}</color>"; }
            var foods = p.GetFoods();
            if (_sampleFood && foods.Count == 0) foods = SampleFoods();   // Layout mode: three stand-ins above the health bar
            for (int i = 0; i < 3; i++) _pips[i].Set(i < foods.Count ? foods[i] : null);

            Bars(p, inv, invOpen);
            bool vitOff = invOpen && !LayoutMode.On;   // Layout mode: shown whatever is open, to be placed
            if (_pipsRoot.gameObject.activeSelf == vitOff) _pipsRoot.gameObject.SetActive(!vitOff);
            if (_vitals.gameObject.activeSelf == vitOff) _vitals.gameObject.SetActive(!vitOff);   // inventory open: the bars are for dropping onto; the vitals would sit under the crafting window

            p.GetGuardianPowerHUD(out var se, out var cd);
            if (_power.gameObject.activeSelf != (se != null)) _power.gameObject.SetActive(se != null);
            if (se != null) { if (_powerIcon.sprite != se.m_icon) _powerIcon.sprite = se.m_icon; _powerCd.fillAmount = cd > 0f ? Mathf.Clamp01(cd / Mathf.Max(1f, se.m_cooldown)) : 0f; }
        }

        // Layout mode (user: everything shown as filled): a stand-in item in every empty slot of the bars, so each bar is seen
        // at its full size while it is placed. Icons only: nothing is added to the bag, and nothing shows outside Layout mode.
        private static readonly string[] HotSamples = { "SwordIron", "ShieldBanded", "Bow", "AxeIron", "PickaxeIron", "Torch", "KnifeFlint", "SpearBronze" },
            ToolSamples = { "Hammer", "Hoe", "Cultivator", "AxeStone", "PickaxeAntler", "FishingRod", "Torch", "PickaxeBronze" },
            FoodSamples = { "CookedMeat", "QueensJam", "CarrotSoup" }, MeadSamples = { "MeadHealthMinor", "MeadStaminaMinor", "MeadPoisonResist" },
            ArrowSamples = { "ArrowWood", "ArrowFlint", "ArrowFire" };
        private static readonly Dictionary<string, ItemDrop.ItemData> _samples = new Dictionary<string, ItemDrop.ItemData>();
        private static ItemDrop.ItemData Sample(string[] set, int i)
        {
            if (!LayoutMode.On || ObjectDB.instance == null) return null;
            string name = set[((i % set.Length) + set.Length) % set.Length];
            if (!_samples.TryGetValue(name, out var it)) _samples[name] = it = ObjectDB.instance.GetItemPrefab(name)?.GetComponent<ItemDrop>()?.m_itemData;
            return it;
        }
        // a bar of n slots, built (again) when its slot count changes; n 0: no bar. home: its default top-left, from its size.
        private Bar Ensure(string id, string label, int n, bool held, bool tiles, float slot, bool hideEmpty, bool heldOnly, System.Func<Bar, Vector2> home)
        {
            _bars.TryGetValue(id, out var b);
            if (b != null && b.Count == n && b.Root != null) return b;
            b?.Destroy(); _bars.Remove(id);
            if (n <= 0) return null;
            b = new Bar(Root, _t, id, label, n, held, tiles, slot, hideEmpty, heldOnly);
            var at = home(b); b.Home(at.x, at.y); _bars[id] = b;
            return b;
        }

        private readonly Pov.HudCell?[][] _pov = { new Pov.HudCell?[3], new Pov.HudCell?[8], new Pov.HudCell?[3], new Pov.HudCell?[3] };   // arrows, tools, food, potions
        private static readonly string[] PovKinds = { "Arrow", "Tool", "Food", "Potion" };
        private void Bars(Player p, Inventory inv, bool invOpen)
        {
            const float Small = 46f;
            var hot = Ensure("hotbar", "Hotbar", 8, false, true, Hot, true, false, b => new Vector2(960f - b.Size.x / 2f, HotY));
            for (int i = 0; i < 8; i++) { hot.Fill(i, inv.GetItemAt(i, 0) ?? Sample(HotSamples, i), (i + 1).ToString(), invOpen); var px = hot.Proxy(i); px.X = i; px.Y = 0; }
            hot.Tick(false, invOpen);
            float left = 960f - hot.Size.x / 2f, right = left + hot.Size.x, after;
            bool alt = AltHeld || ZInput.GetKey(KeyCode.LeftAlt, false) || ZInput.GetKey(KeyCode.RightAlt, false);
            Bar tools;
            if (Pov.Drives)
            {
                // Path of Valheiman: its quick cells are the bars. Its tools left of the hotbar and its arrows left of those; its food
                // right of the hotbar, then its potions. A cell it has not opened yet shows in Layout mode only.
                Pov.HideOwnHud();
                var n = new int[4]; foreach (var row in _pov) System.Array.Clear(row, 0, row.Length);
                foreach (var c in Pov.HudCells(p)) { int k = System.Array.IndexOf(PovKinds, c.Kind); if (k < 0 || c.Index < 0 || c.Index >= _pov[k].Length) continue; _pov[k][c.Index] = c; n[k] = Mathf.Max(n[k], c.Index + 1); }
                tools = Ensure("tools", "Tools", n[1], false, false, Small, true, false, b => new Vector2(left - 16f - b.Size.x, MiniY));
                float tw = tools != null ? tools.Size.x + 10f : 0f;
                var arrows = Ensure("pov-arrows", "Arrows (Path of Valheiman)", n[0], false, false, Small, true, false, b => new Vector2(left - 16f - tw - b.Size.x, MiniY));
                var food = Ensure("food", "Food slots", n[2], false, false, Small, true, false, b => new Vector2(right + 16f, MiniY));
                float fw = food != null ? food.Size.x + 10f : 0f;
                var pots = Ensure("meads", "Meads", n[3], false, false, Small, true, false, b => new Vector2(right + 16f + fw, MiniY));
                PovFill(arrows, 0, ArrowSamples, invOpen); PovFill(tools, 1, ToolSamples, invOpen); PovFill(food, 2, FoodSamples, invOpen); PovFill(pots, 3, MeadSamples, invOpen);
                after = right + 16f + fw + (pots != null ? pots.Size.x + 6f : 0f);
            }
            else if (Es.Drives)
            {
                // ExtraSlots: its quick slots are the tools bar, its food slots the food bar, its ammo slots the quiver; the meads
                // are ours (ModSlots). Its own three hotbars are hidden, as in the Classic HUD.
                if (Time.unscaledTime >= _esAt && Hud.instance != null)
                {
                    _esAt = Time.unscaledTime + 2f;
                    foreach (var name in new[] { "ExtraSlotsQuickSlotsHotBar", "ExtraSlotsAmmoHotBar", "ExtraSlotsFoodHotBar" })
                    {
                        var own = Hud.instance.m_rootObject.transform.Find(name); if (own == null) continue;
                        var cg = own.GetComponent<CanvasGroup>() ?? own.gameObject.AddComponent<CanvasGroup>(); cg.alpha = 0f; cg.blocksRaycasts = false;
                    }
                }
                var n = new int[3]; foreach (var row in _es) System.Array.Clear(row, 0, row.Length);
                foreach (var sl in Es.Slots)
                {
                    if (!sl.Active) continue;
                    int q = Es.Quick(sl.Id), f = Es.Food(sl.Id), a = Es.Ammo(sl.Id); int k = q >= 0 ? 0 : f >= 0 ? 1 : a >= 0 ? 2 : -1, i = k == 0 ? q : k == 1 ? f : a;
                    if (k < 0 || i >= _es[k].Length) continue;
                    _es[k][i] = sl; n[k] = Mathf.Max(n[k], i + 1);
                }
                tools = Ensure("tools", "Tools", n[0], false, true, Small, true, false, b => new Vector2(left - 16f - b.Size.x, MiniY));
                float tw = tools != null ? tools.Size.x + 10f : 0f;
                var quiver = Ensure("quiver", "Quiver", n[2], false, false, Small, true, false, b => new Vector2(left - 16f - tw - b.Size.x, MiniY));
                var food = Ensure("food", "Food slots", n[1], false, false, Small, false, false, b => new Vector2(right + 16f, MiniY));
                float fw = food != null ? food.Size.x + 10f : 0f;
                var store = ModSlots.For(p);
                var meads = Ensure("meads", "Meads", store != null ? ModSlots.Meads : 0, false, false, Small, false, false, b => new Vector2(right + 16f + fw, MiniY));
                EsFill(tools, 0, ToolSamples, inv, invOpen); EsFill(food, 1, FoodSamples, inv, invOpen); EsFill(quiver, 2, ArrowSamples, inv, invOpen);
                if (meads != null)
                {   // kept in our own store, not the bag: shown and used by key, not a drop target
                    for (int i = 0; i < meads.Count; i++) { meads.Fill(i, store.GetItemAt(i, ModSlots.MeadRow) ?? Sample(MeadSamples, i), Key(2, i), invOpen); meads.Proxy(i).Y = -1; }
                    meads.Tick(false, invOpen);
                }
                after = right + 16f + fw + (meads != null ? meads.Size.x + 6f : 0f);
            }
            else
            {
                // our reserved rows (food, tools, meads); with AzuEPI and no rows of ours, its quick slots are the meads
                bool rows = SpecialRows.On && inv.GetHeight() >= SpecialRows.Start + SpecialRows.Count; int s0 = SpecialRows.Start;
                int nm = rows ? SpecialRows.Shown(2) : Azu.Drives ? AzuQuickCount(inv) : 0;
                tools = Ensure("tools", "Tools (Alt)", rows ? SpecialRows.Shown(1) : 0, true, true, Small, false, true, b => new Vector2(HotX, 1080f - 92f - Small - Top));
                var food = Ensure("food", "Food slots", rows ? SpecialRows.Shown(0) : 0, false, false, Small, false, false, b => new Vector2(left - 16f - b.Size.x, MiniY));
                var meads = Ensure("meads", "Meads", nm, false, false, Small, false, false, b => new Vector2(right + 16f, MiniY));
                if (tools != null) { for (int i = 0; i < tools.Count; i++) { tools.Fill(i, inv.GetItemAt(i, s0 + 1) ?? Sample(ToolSamples, i), Key(1, i), invOpen); var px = tools.Proxy(i); px.X = i; px.Y = s0 + 1; } tools.Tick(alt, invOpen); }
                if (food != null) { for (int i = 0; i < food.Count; i++) { food.Fill(i, inv.GetItemAt(i, s0) ?? Sample(FoodSamples, i), Key(0, i), invOpen); var px = food.Proxy(i); px.X = i; px.Y = s0; } food.Tick(false, invOpen); }
                if (meads != null)
                {
                    for (int i = 0; i < meads.Count; i++)
                    {
                        var at = rows ? new Vector2i(i, s0 + 2) : _azu[i];
                        meads.Fill(i, inv.GetItemAt(at.x, at.y) ?? Sample(MeadSamples, i), rows ? Key(2, i) : _azuKeys[i], invOpen); var px = meads.Proxy(i); px.X = at.x; px.Y = at.y;
                    }
                    meads.Tick(false, invOpen);
                }
                after = right + 16f + (meads != null ? meads.Size.x + 6f : 0f);
            }
            ModBars(invOpen);
            // the power and the abilities: after the bars at the hotbar's right, until the player places them
            if (after != _afterBars)
            {
                _afterBars = after; _power.At(after, MiniY, 60f, 50f); Abilities.At(after + 66f, MiniY, 3 * 46f, 50f);
                Layout.Apply("power", _power); if (Epic.On) Layout.Apply("abilities", Abilities);
            }
            // the health bars make room for a tools bar shown above the hotbar, while neither has been placed by the player
            bool up = !Pov.Drives && tools != null && tools.Visible && (alt || invOpen || !Layout.On("tools", "heldonly")) && LayoutStore.Get("tools") == null && LayoutStore.Get("vitals") == null;
            if (up != _up) { _up = up; _vitals.At(HotX, up ? VitUp : VitDown, VitW, VitH); Layout.Apply("vitals", _vitals); _pipsRoot.At(HotX, up ? VitUp : VitDown, 96f, 30f); Layout.Apply("food-pips", _pipsRoot); }
        }

        private readonly Es.Slot?[][] _es = { new Es.Slot?[8], new Es.Slot?[8], new Es.Slot?[8] };   // ExtraSlots: quick, food, ammo
        private float _esAt;
        private void EsFill(Bar bar, int kind, string[] samples, Inventory inv, bool invOpen)
        {
            if (bar == null) return;
            for (int i = 0; i < bar.Count; i++)
            {
                var sl = _es[kind][i]; bar.Avail(i, sl.HasValue);
                bar.Fill(i, (sl.HasValue ? inv.GetItemAt(sl.Value.Cell.x, sl.Value.Cell.y) : null) ?? Sample(samples, i), sl.HasValue ? sl.Value.Key.Replace(" + ", " ").Replace("+", " ") : "", invOpen);
                var px = bar.Proxy(i); px.X = sl.HasValue ? sl.Value.Cell.x : 0; px.Y = sl.HasValue ? sl.Value.Cell.y : -1;
            }
            bar.Tick(false, invOpen);
        }

        // bars other mods added (Look.AddBar): stacked above the hotbar until placed. A callback that throws is an empty slot.
        private readonly List<string> _modIds = new List<string>();
        private readonly Dictionary<string, Look.ModActionBar> _modBuilt = new Dictionary<string, Look.ModActionBar>();
        internal bool HasModBar(string id) => _bars.ContainsKey(id);
        private void ModBars(bool invOpen)
        {
            for (int i = _modIds.Count - 1; i >= 0; i--) if (!Look.ActionBars.Exists(m => m.Id == _modIds[i])) { Ensure(_modIds[i], "", 0, false, true, 46f, false, false, null); _modBuilt.Remove(_modIds[i]); _modIds.RemoveAt(i); }
            float y = VitUp - 16f;   // over the health bars at their higher place, so a new bar never starts on top of them
            foreach (var m in Look.ActionBars)
            {
                var mod = m; float top = y;
                // taken back and added again under the same id: not the old bar with the old callbacks
                if (_modBuilt.TryGetValue(m.Id, out var was) && was != m) Ensure(m.Id, "", 0, false, true, 46f, false, false, null);
                _modBuilt[m.Id] = m;
                var b = Ensure(m.Id, m.Label, m.Slots, false, true, 46f, false, false, bb => new Vector2(960f - bb.Size.x / 2f, top - bb.Size.y));
                if (!_modIds.Contains(m.Id)) _modIds.Add(m.Id);
                for (int i = 0; i < b.Count; i++)
                {
                    ItemDrop.ItemData it = null; string key = "";
                    // the mod's item goes through our drawing inside the try: one that cannot be drawn must not stop the HUD
                    try { it = m.Item?.Invoke(i); key = m.Key?.Invoke(i) ?? ""; b.Fill(i, it, key, invOpen); }
                    catch (System.Exception e)
                    {
                        Log.Warn($"bar \"{m.Id}\": its callback failed ({e.GetType().Name}: {e.Message}); it is switched off and its slots show empty");
                        m.Item = null; m.Key = null; b.Fill(i, null, "", invOpen);
                    }
                    var px = b.Proxy(i); px.Y = -1;
                    if (px.Use == null && m.Use != null) { int slot = i; px.Use = () => { try { mod.Use(slot); } catch (System.Exception e) { Log.Warn($"bar \"{mod.Id}\": use failed ({e.Message})"); } }; }
                }
                b.Tick(false, invOpen); y -= b.Size.y + 10f;
            }
        }

        private void PovFill(Bar bar, int kind, string[] samples, bool invOpen)
        {
            if (bar == null) return;
            for (int i = 0; i < bar.Count; i++)
            {
                var c = _pov[kind][i]; bar.Avail(i, c.HasValue && c.Value.Open);
                bar.Fill(i, (c.HasValue ? c.Value.Item : null) ?? Sample(samples, i), c.HasValue ? c.Value.Key : "", invOpen);
                var px = bar.Proxy(i); px.X = c.HasValue ? c.Value.Pos.x : 0; px.Y = c.HasValue && c.Value.Open ? c.Value.Pos.y : -1;
            }
            bar.Tick(false, invOpen);
        }

        private static string Key(int row, int i) => SpecialRows.Keys != null ? HudView.Short(SpecialRows.Keys[row, i].Value) : "";

        // AzuEPI's quick slots (looked up every 2 s, as the Classic tools bar does)
        private readonly List<Vector2i> _azu = new List<Vector2i>(); private readonly string[] _azuKeys = new string[8]; private float _azuAt;
        private int AzuQuickCount(Inventory inv)
        {
            if (Time.unscaledTime >= _azuAt)
            {
                _azuAt = Time.unscaledTime + 2f; _azu.Clear();
                for (int y = Azu.NormalRows; y < inv.GetHeight() && _azu.Count < 8; y++)
                    for (int x = 0; x < inv.GetWidth() && _azu.Count < 8; x++)
                    { var sl = Azu.SlotAt(inv, x, y); if (sl.Known && sl.Quick) { _azuKeys[_azu.Count] = sl.Name.Replace(" + ", " ").Replace("+", " "); _azu.Add(new Vector2i(x, y)); } }
            }
            return Azu.QuickOnHud ? _azu.Count : 0;
        }

        internal void Destroy() { if (Current == this) Current = null; if (Root != null) Object.Destroy(Root.gameObject); }

        // ---- parts ----------------------------------------------------------------------------------------
        // a food eaten: its icon and a 22 x 2 px line of the time it has left (ember in its last 30 %)
        private sealed class Pip
        {
            private readonly RectTransform _rt; private readonly Image _icon, _left;
            private ItemDrop.ItemData _item; private int _pct = -1;
            internal Pip(Transform parent, float x)
            {
                _rt = Kit.Node(parent, "Food").At(x, 0f, 26f, 30f);
                _icon = Kit.Img(_rt, "Icon", null, Color.white, false); _icon.rectTransform.At(1f, 0f, 24f, 24f); _icon.preserveAspect = true;
                var track = Kit.Panel(_rt, "Track", new Color(0f, 0f, 0f, 0.4f), 1f); track.rectTransform.At(2f, 27f, 22f, 2f);
                _left = Kit.Panel(track.rectTransform, "Left", new Color(0.949f, 0.949f, 0.941f, 0.8f), 1f); var r = _left.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(1f, 1f); r.offsetMin = r.offsetMax = Vector2.zero;
                _rt.gameObject.SetActive(false);
            }
            internal void Set(Player.Food f)
            {
                var it = f?.m_item;
                if (it != _item) { _item = it; _rt.gameObject.SetActive(it != null); if (it != null) _icon.sprite = it.GetIcon(); _pct = -1; }
                if (it == null) return;
                float burn = it.m_shared.m_foodBurnTime; int pct = burn > 0f ? Mathf.RoundToInt(100f * Mathf.Clamp01(f.m_time / burn)) : 100;
                if (pct == _pct) return; _pct = pct;
                _left.rectTransform.anchorMax = new Vector2(pct / 100f, 1f);
                _left.color = pct < 30 ? new Color(0.949f, 0.439f, 0.227f) : new Color(0.949f, 0.949f, 0.941f, 0.8f);
            }
        }
    }
}
