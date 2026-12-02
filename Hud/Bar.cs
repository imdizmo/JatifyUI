using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jatify.UI
{
    // One action bar: N slots laid out from its Layout piece's options (columns, slot size, spacing, back panel...). The owner
    // gives each slot its item every tick (Fill) and calls Tick; the bar never touches the inventory, it only draws.
    // The rect is always sized for every slot, so the piece does not jump as items come and go.
    internal sealed class Bar
    {
        internal readonly string Id;
        internal RectTransform Root { get; }
        internal int Count => _slots.Length;
        internal Vector2 Size { get; }
        private readonly SlotView[] _slots; private readonly Vector2[] _home; private readonly bool _held;
        private readonly float _slot, _gap; private readonly int _cols;
        private readonly Image _panelLine, _panelFill;
        private readonly CanvasGroup _fade; private readonly bool _panelOn;
        private int _shownMask = -1; private bool _hidden; private readonly bool[] _avail;
        internal bool Visible => !_hidden;

        internal static PieceOption[] OptionsFor(int slots, bool held, bool tiles, float slot, bool hideEmpty, bool heldOnly)
        {
            var list = new System.Collections.Generic.List<PieceOption>
            {
                PieceOption.Whole("cols", "Columns", slots, 1, slots), PieceOption.Slide("slot", "Slot size", slot, 32f, 80f), PieceOption.Slide("gap", "Spacing", 6f, 0f, 24f),
                PieceOption.Switch("tile", "Slot backgrounds", tiles), PieceOption.Switch("panel", "Back panel", false), PieceOption.Slide("panelalpha", "Panel opacity", 1f, 0.1f, 1f),
                PieceOption.Slide("panelpad", "Panel size", 8f, 0f, 24f), PieceOption.Slide("text", "Text size", 11f, 8f, 20f), PieceOption.Switch("hideempty", "Hide empty slots", hideEmpty),
            };
            if (held) list.Add(PieceOption.Switch("heldonly", "Show only while its key is held", heldOnly));
            return list.ToArray();
        }

        // the layout rule: top-left of each shown cell inside the bar's rect, row-major, and the rect's size
        internal static Vector2[] Cells(int shown, int cols, float slot, float gap, out Vector2 size)
        {
            shown = Mathf.Max(0, shown); cols = Mathf.Clamp(cols, 1, Mathf.Max(1, shown));
            var at = new Vector2[shown]; float pitch = slot + gap;
            for (int i = 0; i < shown; i++) at[i] = new Vector2(i % cols * pitch, i / cols * pitch);
            int rows = shown == 0 ? 0 : (shown + cols - 1) / cols;
            size = shown == 0 ? Vector2.zero : new Vector2(cols * slot + (cols - 1) * gap, rows * slot + (rows - 1) * gap);
            return at;
        }

        // the defaults a bar starts with are its owner's (slot size, whether it hides empty slots...); the player's choices are saved over them
        internal Bar(Transform parent, ThemeData t, string id, string label, int slots, bool held = false, bool tiles = true, float slot = 52f, bool hideEmpty = false, bool heldOnly = false)
        {
            Id = id; _held = held; slots = Mathf.Max(1, slots);
            Layout.Options(id, OptionsFor(slots, held, tiles, slot, hideEmpty, heldOnly)); Layout.Name(id, label);
            _slot = Layout.Opt(id, "slot"); _gap = Layout.Opt(id, "gap"); _cols = Mathf.RoundToInt(Layout.Opt(id, "cols"));
            // a bar of the same id left by an earlier build (a hot reload, a rebuild): one bar, one piece
            for (int i = parent.childCount - 1; i >= 0; i--) if (parent.GetChild(i).name == "Bar-" + id) UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
            Root = Kit.Node(parent, "Bar-" + id); _fade = Root.gameObject.AddComponent<CanvasGroup>();
            _home = Cells(slots, _cols, _slot, _gap, out var size); Size = size; Root.sizeDelta = size;
            float pad = Layout.Opt(id, "panelpad");
            (_panelLine, _panelFill) = Kit.Box(Root, "Panel", Theme.C(t.glass), Theme.C(t.glassLine), 10);
            var pr = _panelLine.rectTransform; pr.Fill(); pr.offsetMin = new Vector2(-pad, -pad); pr.offsetMax = new Vector2(pad, pad);
            _panelLine.raycastTarget = _panelFill.raycastTarget = false;
            var cg = _panelLine.gameObject.AddComponent<CanvasGroup>(); cg.alpha = Layout.Opt(id, "panelalpha"); cg.blocksRaycasts = false;
            _panelOn = Layout.On(id, "panel"); _panelLine.gameObject.SetActive(_panelOn);
            bool tile = Layout.On(id, "tile"); float text = Layout.Opt(id, "text");
            _slots = new SlotView[slots]; _avail = new bool[slots]; for (int i = 0; i < slots; i++) _avail[i] = true;
            for (int i = 0; i < slots; i++) { _slots[i] = new SlotView(Root, i, _slot, text, tile, t); _slots[i].Rt.At(_home[i].x, _home[i].y, _slot, _slot); }
        }

        // the bar's default place (top-left, design pixels in its parent), then wherever the player put the piece
        internal void Home(float x, float y) { Root.At(x, y, Size.x, Size.y); Layout.Apply(Id, Root); }

        internal RectTransform Slot(int i) => i >= 0 && i < _slots.Length ? _slots[i].Rt : null;
        internal GridProxy Proxy(int i) => i >= 0 && i < _slots.Length ? _slots[i].Proxy : null;
        internal bool Filled(int i) => i >= 0 && i < _slots.Length && _slots[i].Item != null;
        internal void Fill(int i, ItemDrop.ItemData item, string key, bool open) { if (i >= 0 && i < _slots.Length) _slots[i].Set(item, key, open); }
        internal void Clear(int i) => Fill(i, null, "", false);
        // a slot the game has not opened yet (a locked cell of another mod): never shown in play, shown in Layout mode
        internal void Avail(int i, bool on) { if (i >= 0 && i < _avail.Length) _avail[i] = on; }

        // once per frame, after the Fills. open: the inventory is open (every slot is a drop target then). keyHeld: this bar's key.
        internal void Tick(bool keyHeld, bool open)
        {
            bool all = open || LayoutMode.On;
            bool hide = !all && _held && Layout.On(Id, "heldonly") && !keyHeld;
            // hidden: unseen and unclickable, but still measured (Layout places it by its rect)
            if (hide != _hidden) { _hidden = hide; _fade.alpha = hide ? 0f : 1f; _fade.blocksRaycasts = !hide; }
            int mask = 0;
            bool empties = all || !Layout.On(Id, "hideempty");
            for (int i = 0; i < _slots.Length; i++) if (LayoutMode.On || _avail[i] && (empties || _slots[i].Item != null)) mask |= 1 << i;
            if (mask == _shownMask) return; _shownMask = mask;
            // a back panel with no slot on it is an empty box: it goes with its slots
            if (_panelOn && _panelLine.gameObject.activeSelf != (mask != 0)) _panelLine.gameObject.SetActive(mask != 0);
            int shown = 0; for (int i = 0; i < _slots.Length; i++) if ((mask & 1 << i) != 0) shown++;
            if (shown == _slots.Length) { for (int i = 0; i < _slots.Length; i++) { _slots[i].Rt.gameObject.SetActive(true); _slots[i].Rt.At(_home[i].x, _home[i].y, _slot, _slot); } return; }
            // only the filled ones, laid out the same way and centred in the bar's rect
            var at = Cells(shown, _cols, _slot, _gap, out var size); var off = (Size - size) / 2f; int n = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                bool on = (mask & 1 << i) != 0; _slots[i].Rt.gameObject.SetActive(on);
                if (on) { _slots[i].Rt.At(off.x + at[n].x, off.y + at[n].y, _slot, _slot); n++; }
            }
        }

        internal void Destroy() { if (Root != null) UnityEngine.Object.Destroy(Root.gameObject); }

        // a slot: tile, the equipped ring, icon, key (top-left), count (bottom-right), the durability line when low
        private sealed class SlotView
        {
            internal readonly RectTransform Rt; internal readonly GridProxy Proxy; internal ItemDrop.ItemData Item;
            private readonly Image _tile, _ring, _icon, _dur; private readonly RectTransform _durBar;
            private readonly TextMeshProUGUI _key, _count; private readonly bool _tiled;
            private int _stack = -2, _durPct = -2; private bool _on, _open, _first = true;
            private static readonly Color Dark = new Color(0.047f, 0.051f, 0.055f, 0.42f);
            internal SlotView(Transform parent, int i, float s, float text, bool tiled, ThemeData t)
            {
                _tiled = tiled; int r = s > 50f ? 9 : 8;
                _tile = Kit.Panel(parent, "Slot" + (i + 1), tiled ? Dark : Color.clear, r); _tile.raycastTarget = true;
                Rt = _tile.rectTransform; Proxy = Rt.gameObject.AddComponent<GridProxy>();
                _ring = Kit.Img(Rt, "Ring", Kit.Ring(r), Theme.C(t.accent)); _ring.rectTransform.Fill(); _ring.enabled = false;
                float ic = Mathf.Round(s * 0.73f);
                _icon = Kit.Img(Rt, "Icon", null, Color.white, false); _icon.rectTransform.At((s - ic) / 2f, (s - ic) / 2f, ic, ic); _icon.preserveAspect = true; _icon.enabled = false;
                _key = Kit.Text(Rt, "Key", "", Fonts.Mono, text - 1f, new Color(1f, 1f, 1f, 0.62f)); _key.rectTransform.At(5f, 2f, s + 30f, text + 4f); _key.textWrappingMode = TextWrappingModes.NoWrap;
                _count = Kit.Text(Rt, "Count", "", Fonts.Mono, text - 0.5f, Color.white); _count.alignment = TextAlignmentOptions.BottomRight; _count.rectTransform.At(s - 44f, s - text - 6f, 40f, text + 4f);
                _durBar = Kit.Panel(Rt, "Durability", new Color(1f, 1f, 1f, 0.12f), 1f).rectTransform; _durBar.At(8f, s - 6f, s - 16f, 2f);
                _dur = Kit.Panel(_durBar, "Value", new Color(0.949f, 0.631f, 0.361f), 1f); var dr = _dur.rectTransform; dr.anchorMin = Vector2.zero; dr.anchorMax = new Vector2(1f, 1f); dr.offsetMin = dr.offsetMax = Vector2.zero;
                _durBar.gameObject.SetActive(false);
            }
            // the ammo in the bag for a weapon that uses any (weapons only: meads and food can carry an ammo type too), else -1
            private static int Ammo(ItemDrop.ItemData w)
            {
                var t = w?.m_shared.m_ammoType; var p = Player.m_localPlayer; if (string.IsNullOrEmpty(t) || p == null) return -1;
                var k = w.m_shared.m_itemType;
                if (k != ItemDrop.ItemData.ItemType.Bow && k != ItemDrop.ItemData.ItemType.OneHandedWeapon && k != ItemDrop.ItemData.ItemType.TwoHandedWeapon && k != ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft) return -1;
                int n = 0; var all = p.GetInventory().GetAllItems();
                for (int i = 0; i < all.Count; i++) { var ik = all[i].m_shared.m_itemType; if (all[i].m_shared.m_ammoType == t && (ik == ItemDrop.ItemData.ItemType.Ammo || ik == ItemDrop.ItemData.ItemType.AmmoNonEquipable)) n += all[i].m_stack; }
                return n;
            }
            internal void Set(ItemDrop.ItemData it, string key, bool open)
            {
                if (_key.text != key) _key.text = key ?? "";
                // without slot backgrounds the tile still shows while the inventory is open: it is where items are dropped
                if (!_tiled && open != _open) { _open = open; _tile.color = open ? Dark : Color.clear; }
                if (it != Item || _first) { _first = false; Item = it; _icon.sprite = it?.GetIcon(); _icon.enabled = it != null; _stack = -2; _durPct = -2; _key.alpha = it != null ? 0.72f : 0.4f; }
                bool on = it != null && it.m_equipped; if (on != _on) { _on = on; _ring.enabled = on; }
                int ammo = Ammo(it), stack = ammo >= 0 ? ammo : it != null && it.m_shared.m_maxStackSize > 1 ? it.m_stack : -1;   // a bow shows its arrows, also at 0
                if (stack != _stack) { _stack = stack; _count.text = stack > 0 || ammo == 0 ? stack.ToString() : ""; }
                int d = it != null && it.m_shared.m_useDurability ? Mathf.RoundToInt(100f * Mathf.Clamp01(it.m_durability / Mathf.Max(1f, it.GetMaxDurability()))) : -1;
                if (d != _durPct) { _durPct = d; bool low = d >= 0 && d < 30; _durBar.gameObject.SetActive(low); if (low) _dur.rectTransform.anchorMax = new Vector2(d / 100f, 1f); }
            }
        }
    }
}
