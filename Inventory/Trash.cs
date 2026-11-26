using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jatify.UI
{
    // Trash slot (design: under the grid, beside the item detail):
    // clicking it while dragging an item asks to confirm, then unequips the item if needed and removes
    // exactly the dragged amount. Nothing is removed without the confirm click.
    internal sealed class Trash
    {
        private static readonly AccessTools.FieldRef<InventoryGui, ItemDrop.ItemData> DragItem = AccessTools.FieldRefAccess<InventoryGui, ItemDrop.ItemData>("m_dragItem");
        private static readonly AccessTools.FieldRef<InventoryGui, Inventory> DragInv = AccessTools.FieldRefAccess<InventoryGui, Inventory>("m_dragInventory");
        private static readonly AccessTools.FieldRef<InventoryGui, int> DragAmount = AccessTools.FieldRefAccess<InventoryGui, int>("m_dragAmount");
        private static readonly System.Reflection.MethodInfo SetupDrag = AccessTools.Method(typeof(InventoryGui), "SetupDragItem");
        private readonly RectTransform _tile, _dialog; private readonly Image _icon; private readonly UITooltip _tip;
        private readonly TextMeshProUGUI _ask;
        private readonly ThemeData _t;
        private Inventory _inv; private ItemDrop.ItemData _item; private int _amount;
        private readonly Image _tick;
        private readonly RectTransform _box, _body; private readonly TextMeshProUGUI _sub;

        // Knotwork on: the box grows by the knot's row and its content moves down under it
        private void Layout()
        {
            if (_box == null) { Knots.Changed -= Layout; return; }
            float k = Knots.On ? 26f : 0f;
            _box.sizeDelta = new Vector2(420f, 180f + k); _body.At(0, k, 420, 180);
            var al = k > 0f ? TextAlignmentOptions.Top : TextAlignmentOptions.TopLeft;   // the title and its line centred under the knot (design .dlg)
            if (_ask != null) _ask.alignment = al;
            if (_sub != null) _sub.alignment = al;
        }

        // ask, or (Don't ask again) destroy at once
        private void Ask()
        {
            if (!Cfg.ConfirmDelete.Value) { Confirm(); return; }
            _tick.enabled = false;
            _dialog.gameObject.SetActive(true);
        }

        internal Trash(RectTransform panel, ThemeData t)
        {
            _t = t;
            // design .trash: 60 px tile beside the item detail, Valheim's trash can, ember on hover
            // a tab off the panel's right edge (user): its box runs 12 px back under a clip, so the side against the panel is square and
            // has no line, the outside rounded; the panel's own border shows where they meet
            _tile = Kit.Node(panel, "jatify-trash").At(754, 820, 52, 60);
            var clip = Kit.Node(_tile, "Clip").Fill(); clip.gameObject.AddComponent<RectMask2D>();   // the clip one down from the tab's canvas: a tooltip opened on the canvas isn't cut by it
            var (line, fill) = Kit.Box(clip, "Tab", Theme.C(t.glass), Theme.C(t.line2), 10); line.rectTransform.At(-12, 0, 64, 60);
            var ic = _icon = Kit.Img(line.rectTransform, "Icon", Kit.Icon("trash_icon"), new Color(1f, 1f, 1f, 0.7f), false); ic.rectTransform.At(17, 17, 26, 26); ic.preserveAspect = true;
            line.raycastTarget = true;
            // its own canvas one above the inventory's: the bag grid's root reaches under the tile and took every click and drop
            // (#15, still broken after the drag-release fix; seen with a pointer probe). Sibling order alone doesn't beat it.
            var tc = _tile.gameObject.AddComponent<Canvas>(); tc.overrideSorting = true; tc.sortingOrder = (panel.GetComponentInParent<Canvas>()?.rootCanvas.sortingOrder ?? 600) + 1; _tile.gameObject.AddComponent<GraphicRaycaster>();
            var b = line.gameObject.AddComponent<Button>(); b.targetGraphic = line; b.onClick.AddListener(OnClick);
            _hover = line.gameObject.AddComponent<Hover>();
            var cb = b.colors; cb.normalColor = Color.white; cb.highlightedColor = Theme.C(t.ember) * 3f; b.colors = cb;   // the outline turns ember on hover
            var tip = _tip = line.gameObject.AddComponent<UITooltip>(); var vt = InventoryGui.instance?.m_playerGrid.m_elementPrefab.GetComponent<UITooltip>();
            if (vt != null) { tip.m_tooltipPrefab = vt.m_tooltipPrefab; tip.Set("Trash", "Drag an item here to destroy it."); }

            // confirm dialog, centred on the screen, on our own top canvas
            _dialog = Kit.Node(Root.Canvas.transform, "jatify-trash-confirm").Fill();
            var cv = _dialog.gameObject.AddComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 32001; _dialog.gameObject.AddComponent<GraphicRaycaster>();
            var dim = _dialog.gameObject.AddComponent<Image>(); dim.color = new Color(0, 0, 0, 0.45f);
            var (box, _) = Kit.Box(_dialog, "Box", Theme.C(t.glass), Theme.C(t.line2), 14);
            box.rectTransform.anchorMin = box.rectTransform.anchorMax = box.rectTransform.pivot = new Vector2(0.5f, 0.5f); box.rectTransform.sizeDelta = new Vector2(420f, 180f);
            _box = box.rectTransform; _body = Kit.Node(_box, "Body").At(0, 0, 420, 180);
            Knots.DialogTop(_box, 16f, Theme.C(t.accent));   // design .dlg .knot: one knot above the title
            _ask = Kit.Text(_body, "Ask", "", Fonts.Bold, 17f, Color.white); _ask.rectTransform.At(22, 20, 376, 26);
            var sub = _sub = Kit.Text(_body, "Sub", "This cannot be undone.", Fonts.Medium, 13f, Theme.C(t.dim)); sub.rectTransform.At(22, 50, 376, 18);
            // "Don't ask again": saved only when you press Destroy
            var (chk, _) = Kit.Box(_body, "DontAsk", Theme.C(t.raised), Theme.C(t.line2), 5); chk.rectTransform.At(22, 82, 18, 18);
            _tick = Kit.IconImg(chk.rectTransform, "check", Theme.C(t.accent), 14f); _tick.rectTransform.At(2, 2, 14, 14); _tick.enabled = false;
            var cl = Kit.Text(_body, "DontAskLabel", "Don't ask again", Fonts.Medium, 13f, Theme.C(t.dim)); cl.rectTransform.At(48, 80, 300, 22); cl.alignment = TextAlignmentOptions.MidlineLeft;
            var hit = Kit.Img(_body, "DontAskHit", null, new Color(0, 0, 0, 0)); hit.rectTransform.At(18, 78, 180, 26); hit.raycastTarget = true;
            hit.gameObject.AddComponent<Button>().onClick.AddListener(() => _tick.enabled = !_tick.enabled);
            Btn(_body, "Cancel", 22, Theme.C(t.raised), Color.white, () => Close());
            Btn(_body, "Destroy", 218, Theme.C(t.health), Color.white, Confirm);
            Knots.Changed += Layout; Layout();
            _dialog.gameObject.SetActive(false);
        }

        private static void Btn(RectTransform p, string label, float x, Color bg, Color fg, System.Action on)
        {
            var img = Kit.Panel(p, label, bg, 9); img.rectTransform.At(x, 120, 180, 40); img.raycastTarget = true;
            var tx = Kit.Text(img.rectTransform, "T", label, Fonts.Bold, 14f, fg); tx.alignment = TextAlignmentOptions.Center; tx.rectTransform.Fill();
            img.gameObject.AddComponent<Button>().onClick.AddListener(() => on());
        }

        internal void OnClick()
        {
            var g = InventoryGui.instance; if (g == null) return;
            if (Pov.Trash()) return;   // Path of Valheiman: our button, its delete (user)
            var item = DragItem(g); var inv = DragInv(g); int amount = DragAmount(g);
            if (item == null && _heldItem != null && _heldInv != null && _heldInv.ContainsItem(_heldItem)) { item = _heldItem; inv = _heldInv; amount = _heldAmount; }   // let go over the tile: Valheim may have dropped it from the cursor first
            if (item != null && Qss.FavouritingMode && Qss.Flag()) return;   // Quick Stack Store, Alt held: the held item is marked as trash (it does it next frame)
            if (item == null) { if (CanUndo || !Qss.QuickTrash()) Undo(); return; }   // nothing in hand: the last destroyed item back while it can; else Quick Stack Store's quick trash
            if (Holds(item)) return;   // stays in hand
            _inv = inv; _item = item; _amount = Mathf.Clamp(amount, 1, item.m_stack);
            SetupDrag.Invoke(g, new object[] { null, null, 1 });                   // drop it from the cursor first
            _ask.text = $"Destroy {Localization.instance.Localize(item.m_shared.m_name)}{(_amount > 1 ? " ×" + _amount : "")}?";
            Ask();
        }

        private static readonly System.Reflection.MethodInfo Hovered = AccessTools.Method(typeof(InventoryGrid), "GetHoveredElement");

        // Del over an item: the same confirm as dropping it on the trash.
        // a backpack that still holds items is never destroyed: what's inside lives in the item and would go with it
        private static bool Holds(ItemDrop.ItemData item)
        {
            int n = AdvPacks.Held(item); if (n == 0) return false;
            Player.m_localPlayer?.Message(MessageHud.MessageType.Center, $"Empty the backpack first ({n} item{(n == 1 ? "" : "s")} inside)");
            return true;
        }

        internal void TickDelete()
        {
            var g = InventoryGui.instance;
            if (g == null || !InventoryGui.IsVisible() || Typing.Active || (_dialog && _dialog.gameObject.activeSelf) || !ZInput.GetKeyDown(KeyCode.Delete, true)) return;
            if (Qss.On && DragItem(g) != null) return;   // Delete with an item held is Quick Stack Store's trash key
            var el = Hovered.Invoke(g.m_playerGrid, null) as InventoryElement; if (el == null) return;
            var inv = g.m_playerGrid.GetInventory(); var item = inv.GetItemAt(el.Position.x, el.Position.y); if (item == null || Holds(item)) return;
            _inv = inv; _item = item; _amount = item.m_stack;
            _ask.text = $"Destroy {Localization.instance.Localize(item.m_shared.m_name)}{(_amount > 1 ? " ×" + _amount : "")}?";
            Ask();
        }

        internal RectTransform Tile => _tile;
        internal void DevShow(bool on) { _inv = null; _item = null; _ask.text = "Destroy Wood ×10?"; _tick.enabled = false; _dialog.gameObject.SetActive(on); }   // dev: look only, nothing to destroy

        internal void Confirm()
        {
            if (_tick != null && _tick.enabled && _dialog.gameObject.activeSelf) Cfg.ConfirmDelete.Value = false;   // "Don't ask again" ticked
            var p = Player.m_localPlayer;
            if (p != null && _inv != null && _item != null && _inv.ContainsItem(_item) && !Holds(_item))
            {
                if (_inv == p.GetInventory() && p.IsItemEquiped(_item)) p.UnequipItem(_item, false);
                int n = Mathf.Min(_amount, _item.m_stack);
                Log.Info($"trash: destroyed {_item.m_shared.m_name} x{n}" + (Cfg.ConfirmDelete.Value ? "" : " (no confirm)"));   // so a lost item can always be traced
                _undo = _item.Clone(); _undo.m_stack = n; _undo.m_equipped = false; _undoInv = _inv; _undoUntil = Time.unscaledTime + UndoSeconds;   // kept for Undo (user)
                _inv.RemoveItem(_item, n);
            }
            Close();
        }

        // Undo (user): the last destroyed stack comes back for 15 s, a click on the tab with nothing in hand; the tab shows an undo
        // arrow meanwhile. Into the inventory it came from, or at your feet if it's full now. One step: a newer destroy replaces it.
        private const float UndoSeconds = 15f;
        private ItemDrop.ItemData _undo; private Inventory _undoInv; private float _undoUntil;
        private bool CanUndo => _undo != null && Time.unscaledTime < _undoUntil;
        internal void Undo()
        {
            var p = Player.m_localPlayer; if (!CanUndo || p == null) return;
            var it = _undo; var inv = _undoInv ?? p.GetInventory(); _undo = null;
            if (inv.AddItem(it)) Log.Info($"trash: undo, {it.m_shared.m_name} x{it.m_stack} back in the inventory");
            else { ItemDrop.DropItem(it, it.m_stack, p.transform.position + p.transform.forward + Vector3.up, p.transform.rotation); Log.Info($"trash: undo, {it.m_shared.m_name} x{it.m_stack} at your feet (inventory full)"); }
            Paint();
        }
        private bool _undoShown;
        private void Paint()
        {
            bool u = CanUndo; if (u == _undoShown || _icon == null) return; _undoShown = u;
            _icon.sprite = Kit.Icon(u ? "undo" : "trash_icon");
            if (_tip != null) _tip.Set(u ? "Undo" : "Trash", u ? $"Click to bring back {Localization.instance.Localize(_undo.m_shared.m_name)}{(_undo.m_stack > 1 ? " ×" + _undo.m_stack : "")}." : "Drag an item here to destroy it.");
        }

        private void Close() { _inv = null; _item = null; if (_dialog) _dialog.gameObject.SetActive(false); }

        internal void MoveTo(float x, float y) { if (_tile != null) { _tile.At(x, y, 52, 60); _tile.SetAsLastSibling(); if (_icon != null) _icon.rectTransform.At(12 + 13, 17, 26, 26); } }   // frame (design) pixels; on top, so no row built after it covers it

        internal void Place(InventoryGrid grid)
        {
            if (!InventoryGui.IsVisible() && _dialog && _dialog.gameObject.activeSelf) Close();
            Paint();
            TickRelease();
        }

        // Valheim also moves items by holding the button and letting go over the target: letting go over the trash counts as
        // dropping on it (#15: only a full click on the tile did). A press on the tile itself is its Button's click.
        private bool _downOnTile; private ItemDrop.ItemData _heldItem; private Inventory _heldInv; private int _heldAmount;
        private void TickRelease()
        {
            if (_tile == null || !InventoryGui.IsVisible() || (_dialog && _dialog.gameObject.activeSelf)) return;
            var g = InventoryGui.instance;
            if (ZInput.GetMouseButtonDown(0)) _downOnTile = Over();
            if (g != null && DragItem(g) != null) { _heldItem = DragItem(g); _heldInv = DragInv(g); _heldAmount = DragAmount(g); }   // what was on the cursor last, for a release
            else if (!ZInput.GetMouseButton(0) && !ZInput.GetMouseButtonUp(0)) _heldItem = null;
            if (!ZInput.GetMouseButtonUp(0) || _downOnTile || !Over()) return;
            if (g != null && (DragItem(g) != null || _heldItem != null)) OnClick();
            _heldItem = null;
        }
        // the pointer is on the tile itself, not on something drawn over it (the event system's enter / exit, as for any button)
        private bool Over() => _tile.gameObject.activeInHierarchy && _hover != null && _hover.On;
        private Hover _hover;
        private sealed class Hover : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
        {
            internal bool On;
            public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) => On = true;
            public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) => On = false;
            private void OnDisable() => On = false;
        }

        internal void Destroy() { if (_tile) Object.Destroy(_tile.gameObject); if (_dialog) Object.Destroy(_dialog.gameObject); }
    }
}
