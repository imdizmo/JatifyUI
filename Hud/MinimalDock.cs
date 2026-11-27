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
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e)
        {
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
        private readonly RectTransform _vitals, _hotbar, _tools, _food, _meads, _power, _pipsRoot;
        internal readonly RectTransform Abilities;   // EpicLoot's ability circles, after the power (EpicAbilities builds into it)
        private readonly Image _hp, _st, _ei, _powerIcon, _powerCd;
        private readonly Image[] _gauge = new Image[3];   // adrenaline (trinkets) and mod gauges: the row under stamina, shared with Eitr
        private readonly TextMeshProUGUI _hpNum;
        private readonly Pip[] _pips = new Pip[3];
        private readonly Cell[] _hot = new Cell[8], _tool = new Cell[4];
        private readonly Mini[] _foods = new Mini[3], _meadSlots = new Mini[8];   // meads: 3, or AzuEPI's quick slots (up to 8)
        private readonly List<Image> _panels = new List<Image>(); private int _panelsOn = -1;
        private int _hotMask = -1, _shownHp = -1, _shownMax = -1, _meadCount = -1;
        // the hotbar is centred on the screen whatever it holds (user); what sits beside it follows its two ends
        private float _hx = HotX, _hw;
        // Path of Valheiman: its quick cells as the bars beside the hotbar, in this look's small slots (user). Left: its arrows,
        // then its tools. Right: its food, then its potions. As with the hotbar, empty ones only while the inventory is open.
        private readonly RectTransform _povL, _povR;
        private readonly Mini[] _povArrows = new Mini[3], _povTools = new Mini[8], _povFood = new Mini[3], _povPots = new Mini[3];
        private string _povKey;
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

            _hotbar = Kit.Node(Root, "Hotbar").At(HotX, HotY, 8 * Hot + 7 * HotGap, Hot);
            for (int i = 0; i < 8; i++) _hot[i] = new Cell(_hotbar, (i + 1).ToString(), Hot, t);
            _tools = Kit.Node(Root, "Tools").At(HotX, 1080f - 92f - 46f - Top, 4 * 46f + 3 * 6f, 46f);
            for (int i = 0; i < 4; i++) { _tool[i] = new Cell(_tools, "", 46f, t); _tool[i].Rt.At(i * 52f, 0f, 46f, 46f); }
            _tools.gameObject.SetActive(false);

            _food = Kit.Node(Root, "Food").At(HotX - 16f - (3 * MiniW + 2 * MiniGap), MiniY, 3 * MiniW + 2 * MiniGap, 50f);
            for (int i = 0; i < 3; i++) { _foods[i] = new Mini(_food); _foods[i].Rt.At(i * (MiniW + MiniGap), 0f, MiniW, 50f); }
            _meads = Kit.Node(Root, "Meads");
            for (int i = 0; i < _meadSlots.Length; i++) _meadSlots[i] = new Mini(_meads);
            _power = Kit.Node(Root, "Power");
            var div = Kit.Img(_power, "Divider", null, new Color(1f, 1f, 1f, 0.18f)); div.rectTransform.At(0f, 8f, 1f, 30f);
            _powerIcon = Kit.Img(_power, "Icon", null, Color.white, false); _powerIcon.rectTransform.At(19f, 0f, 34f, 34f); _powerIcon.preserveAspect = true;
            _powerCd = Kit.Img(_power, "Cooldown", Kit.Circle(), new Color(0f, 0f, 0f, 0.6f), false); _powerCd.rectTransform.At(19f, 0f, 34f, 34f);
            _powerCd.type = Image.Type.Filled; _powerCd.fillMethod = Image.FillMethod.Radial360; _powerCd.fillOrigin = (int)Image.Origin360.Top; _powerCd.fillClockwise = false;
            var pk = Kit.Text(_power, "Key", "F", Fonts.Mono, 10f, new Color(1f, 1f, 1f, 0.72f)); pk.alignment = TextAlignmentOptions.Center; pk.rectTransform.At(19f, 38f, 34f, 12f);
            Abilities = Kit.Node(Root, "Abilities");
            _povL = Kit.Node(Root, "PovLeft"); _povR = Kit.Node(Root, "PovRight");
            for (int i = 0; i < 3; i++) { _povArrows[i] = new Mini(_povL); _povFood[i] = new Mini(_povR); _povPots[i] = new Mini(_povR); }
            for (int i = 0; i < 8; i++) _povTools[i] = new Mini(_povL);
            _povL.gameObject.SetActive(false); _povR.gameObject.SetActive(false);
            // ActionBarPanels in this look too (user: an option, not a look): a glass panel behind each bar, off by default
            foreach (var bar in new[] { _hotbar, _food, _meads, _povL, _povR })
            {
                var (pl, pf) = Kit.Box(bar, "Panel", Theme.C(t.glass), Theme.C(t.glassLine), 10); var pr = pl.rectTransform; pr.Fill(); pr.offsetMin = new Vector2(-8f, -8f); pr.offsetMax = new Vector2(8f, 8f);
                pr.SetAsFirstSibling(); pl.raycastTarget = false; pf.raycastTarget = false; _panels.Add(pl); _panels.Add(pf);
            }
            Layout.SampleFor("food-pips", on => _sampleFood = on);
            Layout.Apply("vitals", _vitals); Layout.Apply("food-pips", _pipsRoot); Layout.Apply("hotbar", _hotbar); if (!Pov.Drives) { Layout.Apply("tools", _tools); Layout.Apply("food", _food); }   // PoV: its bars are those two pieces (PovBars)   // meads, power, abilities: after the hotbar's end (Tick)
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
            int panels = Cfg.SlotBackdrops != null && Cfg.SlotBackdrops.Value ? 1 : 0;
            if (panels != _panelsOn) { _panelsOn = panels; foreach (var im in _panels) im.enabled = panels == 1; }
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

            // hotbar: filled slots only, packed from the left; the meads and the power follow its end
            int mask = 0;
            for (int i = 0; i < 8; i++) { var it = inv.GetItemAt(i, 0) ?? Sample(HotSamples, i); _hot[i].Set(it); _hot[i].Proxy.X = i; _hot[i].Proxy.Y = 0; if (it != null || invOpen) mask |= 1 << i; }   // inventory open: every slot, to drop onto
            int shown = 0;
            if (mask != _hotMask)
            {
                _hotMask = mask;
                for (int i = 0; i < 8; i++) { bool on = (mask & (1 << i)) != 0; _hot[i].Rt.gameObject.SetActive(on); if (on) _hot[i].Rt.At(shown++ * (Hot + HotGap), 0f, Hot, Hot); }
                _hw = shown > 0 ? shown * (Hot + HotGap) - HotGap : 0f; _hx = 960f - _hw / 2f;
                _hotbar.At(_hx, HotY, Mathf.Max(_hw, Hot), Hot); Layout.Apply("hotbar", _hotbar);
                _food.At(_hx - 16f - (3 * MiniW + 2 * MiniGap), MiniY, 3 * MiniW + 2 * MiniGap, 50f); if (!Pov.Drives) Layout.Apply("food", _food);
                _meadCount = -1;   // re-place the meads after the hotbar's new end
            }

            // food / meads / tools: the look's open cells of the reserved rows; AzuEPI (no rows of ours): its quick slots as the meads
            bool rows = SpecialRows.On && inv.GetHeight() >= SpecialRows.Start + SpecialRows.Count;
            int s0 = SpecialRows.Start;
            if (_food.gameObject.activeSelf != rows) _food.gameObject.SetActive(rows);
            for (int i = 0; i < 3; i++) { _foods[i].Set(rows ? inv.GetItemAt(i, s0) ?? Sample(FoodSamples, i) : null, Key(0, i), invOpen); _foods[i].Proxy.X = i; _foods[i].Proxy.Y = rows ? s0 : -1; }
            int meads = rows ? 3 : Azu.Drives ? AzuQuickCount(inv) : 0;
            for (int i = 0; i < _meadSlots.Length; i++)
                if (i < meads)
                {
                    _meadSlots[i].Set((rows ? inv.GetItemAt(i, s0 + 2) : inv.GetItemAt(_azu[i].x, _azu[i].y)) ?? Sample(MeadSamples, i), rows ? Key(2, i) : _azuKeys[i], invOpen);
                    _meadSlots[i].Proxy.X = rows ? i : _azu[i].x; _meadSlots[i].Proxy.Y = rows ? s0 + 2 : _azu[i].y;
                }
            if (meads != _meadCount)
            {
                _meadCount = meads; int n = 0; for (int i = 0; i < 8; i++) if ((_hotMask & (1 << i)) != 0) n++;
                float x = _hx + _hw + 16f;
                _meads.At(x, MiniY, meads * MiniW + Mathf.Max(0, meads - 1) * MiniGap, 50f);
                for (int i = 0; i < _meadSlots.Length; i++) { _meadSlots[i].Rt.gameObject.SetActive(i < meads); _meadSlots[i].Rt.At(i * (MiniW + MiniGap), 0f, MiniW, 50f); }
                _power.At(x + meads * (MiniW + MiniGap) + 6f, MiniY, 60f, 50f);
                Abilities.At(x + meads * (MiniW + MiniGap) + 6f + 66f, MiniY, 3 * 46f, 50f);
                Layout.Apply("meads", _meads); Layout.Apply("power", _power); if (Epic.On) Layout.Apply("abilities", Abilities);
            }

            if (Pov.Drives) PovBars(p, invOpen);

            bool alt = AltHeld || ZInput.GetKey(KeyCode.LeftAlt, false) || ZInput.GetKey(KeyCode.RightAlt, false);
            bool tools = (alt || invOpen) && rows;   // inventory open: shown, to drop onto
            if (_tools.gameObject.activeSelf != tools) _tools.gameObject.SetActive(tools);
            if (tools) for (int i = 0; i < 4; i++) { var it = inv.GetItemAt(i, s0 + 1) ?? Sample(ToolSamples, i); _tool[i].Set(it); _tool[i].Key(Key(1, i)); _tool[i].Proxy.X = i; _tool[i].Proxy.Y = s0 + 1; }
            if (tools != _up) { _up = tools; _vitals.At(HotX, tools ? VitUp : VitDown, VitW, VitH); Layout.Apply("vitals", _vitals); _pipsRoot.At(HotX, tools ? VitUp : VitDown, 96f, 30f); Layout.Apply("food-pips", _pipsRoot); }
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
        private readonly List<Mini> _pl = new List<Mini>(), _pr = new List<Mini>(); private readonly System.Text.StringBuilder _pk = new System.Text.StringBuilder();
        private void PovBars(Player p, bool invOpen)
        {
            Pov.HideOwnHud();   // its own floating cells: ours show them now
            _pl.Clear(); _pr.Clear(); _pk.Clear(); int arrows = 0, foods = 0;
            foreach (var m in _povArrows) m.Rt.gameObject.SetActive(false); foreach (var m in _povTools) m.Rt.gameObject.SetActive(false);
            foreach (var m in _povFood) m.Rt.gameObject.SetActive(false); foreach (var m in _povPots) m.Rt.gameObject.SetActive(false);
            foreach (var c in Pov.HudCells(p))
            {
                if (!c.Open && !LayoutMode.On || c.Item == null && !invOpen && !LayoutMode.On) continue;   // Layout mode: every cell, locked ones too
                Mini m = c.Kind == "Arrow" && c.Index < 3 ? _povArrows[c.Index] : c.Kind == "Tool" && c.Index < 8 ? _povTools[c.Index]
                    : c.Kind == "Food" && c.Index < 3 ? _povFood[c.Index] : c.Kind == "Potion" && c.Index < 3 ? _povPots[c.Index] : null;
                if (m == null) continue;
                m.Set(c.Item ?? Sample(c.Kind == "Arrow" ? ArrowSamples : c.Kind == "Tool" ? ToolSamples : c.Kind == "Food" ? FoodSamples : MeadSamples, c.Index), c.Key, invOpen); m.Proxy.X = c.Pos.x; m.Proxy.Y = c.Pos.y; m.Rt.gameObject.SetActive(true);
                if (c.Kind == "Arrow") arrows++; else if (c.Kind == "Food") foods++;
                (c.Kind == "Arrow" || c.Kind == "Tool" ? _pl : _pr).Add(m); _pk.Append(c.Kind[0]).Append(c.Index);
            }
            // API order is not ours: arrows before tools, food before potions, each by its number
            _pl.Sort((a, b) => Order(a).CompareTo(Order(b))); _pr.Sort((a, b) => Order(a).CompareTo(Order(b)));
            string key = _pk.Append('|').Append(_hx).Append('|').Append(_hw).ToString();
            if (key == _povKey) return;
            _povKey = key;
            float step = MiniW + MiniGap, lw = 0f, rw = 0f;
            for (int i = 0; i < _pl.Count; i++) { if (i == arrows && arrows > 0) lw += 10f; _pl[i].Rt.At(lw, 0f, MiniW, 50f); lw += step; }
            for (int i = 0; i < _pr.Count; i++) { if (i == foods && foods > 0) rw += 10f; _pr[i].Rt.At(rw, 0f, MiniW, 50f); rw += step; }
            lw = Mathf.Max(0f, lw - MiniGap); rw = Mathf.Max(0f, rw - MiniGap);
            _povL.gameObject.SetActive(_pl.Count > 0); _povR.gameObject.SetActive(_pr.Count > 0);
            _povL.At(_hx - 16f - lw, MiniY, lw, 50f); _povR.At(_hx + _hw + 16f, MiniY, rw, 50f);
            Layout.Apply("tools", _povL); Layout.Apply("food", _povR);
            float after = _hx + _hw + 16f + (rw > 0f ? rw + 6f : 0f);
            _power.At(after, MiniY, 60f, 50f); Abilities.At(after + 66f, MiniY, 3 * 46f, 50f);
            Layout.Apply("power", _power); if (Epic.On) Layout.Apply("abilities", Abilities);
        }
        private int Order(Mini m)
        {
            int i = System.Array.IndexOf(_povArrows, m); if (i >= 0) return i;
            i = System.Array.IndexOf(_povTools, m); if (i >= 0) return 10 + i;
            i = System.Array.IndexOf(_povFood, m); if (i >= 0) return i;
            return 10 + System.Array.IndexOf(_povPots, m);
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

        internal void Destroy() { if (Root != null) Object.Destroy(Root.gameObject); }

        // ---- parts ----------------------------------------------------------------------------------------
        // a hotbar or tools slot: a faint tile, the key top left, the icon; an accent ring while equipped; durability as a
        // 2 px line only when below 30 %
        private sealed class Cell
        {
            internal readonly RectTransform Rt; internal readonly GridProxy Proxy;
            private readonly Image _ring, _icon, _dur; private readonly RectTransform _durBar;
            private readonly TextMeshProUGUI _key, _count;
            private ItemDrop.ItemData _item; private int _stack = -1, _durPct = -2; private bool _on;
            internal Cell(Transform parent, string key, float s, ThemeData t)
            {
                var tile = Kit.Panel(parent, "Slot" + key, new Color(0.047f, 0.051f, 0.055f, 0.42f), s > 50f ? 9f : 8f); tile.raycastTarget = true;
                Rt = tile.rectTransform; Proxy = Rt.gameObject.AddComponent<GridProxy>();
                _ring = Kit.Img(Rt, "Ring", Kit.Ring(s > 50f ? 9 : 8), Theme.C(t.accent)); _ring.rectTransform.Fill(); _ring.enabled = false;
                float ic = s > 50f ? 38f : 32f;
                _icon = Kit.Img(Rt, "Icon", null, Color.white, false); _icon.rectTransform.At((s - ic) / 2f, (s - ic) / 2f, ic, ic); _icon.preserveAspect = true; _icon.enabled = false;
                _key = Kit.Text(Rt, "Key", key, Fonts.Mono, s > 50f ? 10f : 9f, new Color(1f, 1f, 1f, 0.62f)); _key.rectTransform.At(5f, 2f, s - 8f, 14f);
                _count = Kit.Text(Rt, "Count", "", Fonts.Mono, 10.5f, Color.white); _count.alignment = TextAlignmentOptions.BottomRight; _count.rectTransform.At(s - 44f, s - 17f, 40f, 14f);
                _durBar = Kit.Panel(Rt, "Durability", new Color(1f, 1f, 1f, 0.12f), 1f).rectTransform; _durBar.At(8f, s - 6f, s - 16f, 2f);
                _dur = Kit.Panel(_durBar, "Value", new Color(0.949f, 0.631f, 0.361f), 1f); var r = _dur.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(1f, 1f); r.offsetMin = r.offsetMax = Vector2.zero;
                _durBar.gameObject.SetActive(false);
            }
            internal void Key(string k) { if (_key.text != k) _key.text = k; }
            internal void Set(ItemDrop.ItemData it)
            {
                if (it != _item) { _item = it; _icon.sprite = it?.GetIcon(); _icon.enabled = it != null; _stack = -1; _durPct = -2; }
                bool on = it != null && it.m_equipped; if (on != _on) { _on = on; _ring.enabled = on; }
                int stack = it != null && it.m_shared.m_maxStackSize > 1 ? it.m_stack : 0;
                if (stack != _stack) { _stack = stack; _count.text = stack > 0 ? stack.ToString() : ""; }
                int d = it != null && it.m_shared.m_useDurability ? Mathf.RoundToInt(100f * Mathf.Clamp01(it.m_durability / Mathf.Max(1f, it.GetMaxDurability()))) : -1;
                if (d != _durPct) { _durPct = d; bool low = d >= 0 && d < 30; _durBar.gameObject.SetActive(low); if (low) _dur.rectTransform.anchorMax = new Vector2(d / 100f, 1f); }
            }
        }

        // food, meads: the icon, its count at the right, the key under it; no tile
        private sealed class Mini
        {
            internal readonly RectTransform Rt; internal readonly GridProxy Proxy;
            private readonly Image _icon, _tile; private readonly TextMeshProUGUI _count, _key;
            private ItemDrop.ItemData _item; private int _stack = -1;
            internal Mini(Transform parent)
            {
                Rt = Kit.Node(parent, "Slot");
                _tile = Kit.Panel(Rt, "Tile", new Color(0.047f, 0.051f, 0.055f, 0.42f), 8f); _tile.rectTransform.At(2f, -4f, 42f, 42f); _tile.raycastTarget = true; _tile.color = Color.clear;   // hit area; seen while the inventory is open
                Proxy = Rt.gameObject.AddComponent<GridProxy>();
                _icon = Kit.Img(Rt, "Icon", null, Color.white, false); _icon.rectTransform.At(6f, 0f, 34f, 34f); _icon.preserveAspect = true; _icon.enabled = false;
                _count = Kit.Text(Rt, "Count", "", Fonts.Mono, 10.5f, Color.white); _count.rectTransform.At(36f, 16f, 30f, 14f);
                _key = Kit.Text(Rt, "Key", "", Fonts.Mono, 10f, new Color(1f, 1f, 1f, 0.72f)); _key.alignment = TextAlignmentOptions.Center; _key.rectTransform.At(-12f, 38f, 70f, 12f);
            }
            private bool _open;
            internal void Set(ItemDrop.ItemData it, string key, bool open)
            {
                if (_key.text != key) _key.text = key;
                if (open != _open) { _open = open; _tile.color = open ? new Color(0.047f, 0.051f, 0.055f, 0.42f) : new Color(0f, 0f, 0f, 0f); }
                if (it != _item) { _item = it; _icon.sprite = it?.GetIcon(); _icon.enabled = it != null; _stack = -1; _key.alpha = it != null ? 0.72f : 0.35f; }
                int stack = it != null ? it.m_stack : 0;
                if (stack != _stack) { _stack = stack; _count.text = stack > 1 ? stack.ToString() : ""; }
            }
        }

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
