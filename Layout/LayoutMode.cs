using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Jatify.UI
{
    // Snapping for a dragged piece: to a grid (its top-left), and to other pieces' edges and the screen's edges and centre
    // lines within 8 px (an edge snap wins over the grid on its axis).
    internal static class Snap
    {
        private const float Reach = 8f;

        internal static Vector2 Move(Rect moving, Vector2 wanted, IEnumerable<Rect> others, bool grid, int gridSize, bool pieces, Vector2 canvas)
        {
            var r = wanted;
            if (grid && gridSize > 0) r = new Vector2(Mathf.Round(wanted.x / gridSize) * gridSize, Mathf.Round(wanted.y / gridSize) * gridSize);
            if (!pieces) return r;
            float w = moving.width, h = moving.height, bx = Reach + 0.01f, by = bx, sx = r.x, sy = r.y;
            void X(float edge, float mine, float shift) { float d = Mathf.Abs(edge - mine); if (d < bx) { bx = d; sx = edge - shift; } }
            void Y(float edge, float mine, float shift) { float d = Mathf.Abs(edge - mine); if (d < by) { by = d; sy = edge - shift; } }
            foreach (var o in Edges(others, canvas))
            {
                X(o.xMin, wanted.x, 0f); X(o.xMax, wanted.x, 0f); X(o.xMin, wanted.x + w, w); X(o.xMax, wanted.x + w, w);
                Y(o.yMin, wanted.y, 0f); Y(o.yMax, wanted.y, 0f); Y(o.yMin, wanted.y + h, h); Y(o.yMax, wanted.y + h, h);
            }
            foreach (var o in others) { X(o.center.x, wanted.x + w / 2f, w / 2f); Y(o.center.y, wanted.y + h / 2f, h / 2f); }   // centre on another piece's centre
            X(canvas.x / 2f, wanted.x + w / 2f, w / 2f); Y(canvas.y / 2f, wanted.y + h / 2f, h / 2f);
            return new Vector2(sx, sy);
        }

        private static IEnumerable<Rect> Edges(IEnumerable<Rect> others, Vector2 canvas)
        {
            foreach (var o in others) yield return o;
            yield return new Rect(0f, 0f, canvas.x, canvas.y);
        }
    }

    // Layout mode: a mover over every piece; drag to move (snapping), click to pick one (its card). Game input is held while
    // it is on (Typing); Esc leaves it. Nothing of this exists or runs while it is off.
    internal static class LayoutMode
    {
        internal static bool On;
        internal static readonly HashSet<string> Hidden = new HashSet<string>();   // pieces put out of view for this visit (the list's switches)
        internal static string Selected;
        internal static int ExitFrame = -1;   // the Esc that closed Layout mode doesn't also reach Valheim that frame
        private static RectTransform _overlay;
        private static readonly Dictionary<string, (Image line, TextMeshProUGUI label)> _movers = new Dictionary<string, (Image, TextMeshProUGUI)>();
        private static Vector2 _grab; private static bool _moved, _openedInv; private static RectTransform _boxes, _names;

        internal static void Enter()
        {
            if (On || !Cfg.Minimal || Root.Canvas == null || Player.m_localPlayer == null) return;   // only with a character in a world: a layout is a character's
            ConfigPage.Open?.Close();
            if (Menu.IsVisible() && Menu.instance != null) Menu.instance.Hide();   // opened from the pause menu: that goes away, the screen being arranged is the game's (user)
            On = true; Selected = null;   // undo steps come from what is done in it (drags, the card, resets), not from opening it
            // every window is shown while it is on, whatever was open (user): the inventory with its Character, Bag and Crafting
            // windows and the tab row; closed again on the way out if it was closed before
            _openedInv = !InventoryGui.IsVisible() && InventoryGui.instance != null && Player.m_localPlayer != null;
            if (_openedInv) InventoryGui.instance.Show(null);
            _overlay = Kit.Node(Root.Canvas.transform, "jatify-layout"); _overlay.Fill();
            var cv = _overlay.gameObject.AddComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 30600;   // over the banners and the build menu (30500)
            _overlay.gameObject.AddComponent<GraphicRaycaster>();
            // the screen's centre lines, always there (user); the lines a dragged piece lines up on are drawn while it moves (Guides)
            var ac = new Color(0.9f, 0.2f, 0.2f, 0.75f);   // red, as in ElvUI's mover grid (user)
            var cvs = Layout.Canvas;
            var vl = Kit.Img(_overlay, "centre-v", null, ac); vl.raycastTarget = false; vl.rectTransform.At(cvs.x / 2f - 0.5f, 0f, 1f, cvs.y);
            var hl = Kit.Img(_overlay, "centre-h", null, ac); hl.raycastTarget = false; hl.rectTransform.At(0f, cvs.y / 2f - 0.5f, cvs.x, 1f);
            Layout.Samples(true); NameplatePreview.Show(true);
            Layout.ReapplyAll();   // hidden and faint pieces show as ghosts
            new LayoutPanel(_overlay, Plugin.Instance.ThemeData);
            Log.Info("layout mode: on");
        }

        internal static void Exit(bool save = true)
        {
            if (!On) return;
            On = false; Selected = null; Hidden.Clear(); ExitFrame = Time.frameCount; PieceCard.Current?.Close(); LayoutOptions.Current?.Close(); LayoutPanel.Current?.Close();
            if (_openedInv && InventoryGui.instance != null && InventoryGui.IsVisible()) InventoryGui.instance.Hide(); _openedInv = false;
            Layout.Samples(false); NameplatePreview.Show(false);
            if (save) LayoutStore.Save();
            Layout.ReapplyAll();   // ghosts back to their real opacity
            if (_overlay != null) Object.Destroy(_overlay.gameObject);
            _overlay = null; _boxes = _names = null; _movers.Clear(); _guides.Clear();
            Log.Info("layout mode: off");
        }

        internal static void Esc() => Exit();
        internal static string Debug() => $"on {On}, pieces {Layout.Pieces.Count}, movers {_movers.Count} ({System.Linq.Enumerable.Count(_movers.Values, m => m.line != null && m.line.gameObject.activeInHierarchy)} shown), rows {LayoutPanel.Current?.Labels.Count}";
        internal static bool HasMover(string id) => _movers.TryGetValue(id, out var m) && m.line != null && m.line.gameObject.activeSelf;

        // pick a piece (its card opens next frame, or now)
        internal static void Select(string id)
        {
            Selected = id; PieceCard.Current?.Close();
            var p = Find(id); if (On && p != null && _overlay != null) new PieceCard(_overlay, p, Plugin.Instance.ThemeData);
        }

        private static float _lastStep = -10f;
        // one undo step per burst of changes (slider drags, nudges): a new step after half a second of quiet
        internal static void Step() { if (Time.unscaledTime - _lastStep > 0.5f) LayoutStore.Push(); _lastStep = Time.unscaledTime; }

        internal static void Nudge(Vector2 by)
        {
            var p = Find(Selected); if (p == null) return;
            Step();
            var r = Layout.Design(p.Rt); var old = LayoutStore.Get(p.Id);
            var s = Anchors.From(p.Id, new Rect(r.position + by, r.size), Layout.Canvas);
            s.Keep(old);
            LayoutStore.Set(s); Layout.Reapply(p.Id);
        }

        internal static void Tick()
        {
            // a changed option rebuilds the UI a moment later, in this mode or from the settings window on its own
            Layout.TickRebuild();
            if (!On) return;
            // the character is gone (death, disconnect, logout): nothing left to arrange, and its layout is no longer loaded
            if (Player.m_localPlayer == null) { Exit(false); return; }
            if (Input.GetKeyDown(KeyCode.Escape) && !LayoutOptions.Binding) { Esc(); return; }   // a key being picked in the settings window: its Esc
            var card = PieceCard.Current;
            if (Selected != null && (card == null || !card.IsFor(Selected))) { card?.Close(); var sp = Find(Selected); if (sp != null) new PieceCard(_overlay, sp, Plugin.Instance.ThemeData); }
            card = PieceCard.Current; card?.Tick(); LayoutPanel.Current?.Tick(); Presets.Tick();
            if (Selected != null && !(card != null && card.Typing))
            {   // arrow keys: 1 px, Shift 10 px, no snapping
                float k = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? 10f : 1f;
                if (Input.GetKeyDown(KeyCode.LeftArrow)) Nudge(new Vector2(-k, 0f)); if (Input.GetKeyDown(KeyCode.RightArrow)) Nudge(new Vector2(k, 0f));
                if (Input.GetKeyDown(KeyCode.UpArrow)) Nudge(new Vector2(0f, -k)); if (Input.GetKeyDown(KeyCode.DownArrow)) Nudge(new Vector2(0f, k));
            }
            var t = Plugin.Instance.ThemeData;
            foreach (var p in Layout.Pieces)
            {
                bool shown = p.Rt != null && (p.Rt.gameObject.activeInHierarchy || p.Always) && !Hidden.Contains(p.Id);
                if (!_movers.TryGetValue(p.Id, out var mv))
                {
                    if (!shown) continue;
                    mv = Mover(p, t); _movers[p.Id] = mv;
                }
                if (mv.line.gameObject.activeSelf != shown) mv.line.gameObject.SetActive(shown);
                if (mv.label.gameObject.activeSelf != shown) mv.label.gameObject.SetActive(shown);
                if (!shown) continue;
                var r = Layout.Design(p.Rt);
                mv.line.rectTransform.At(r.x, r.y, Mathf.Max(12f, r.width), Mathf.Max(12f, r.height));
                // its name: in the box's middle, but drawn over every box (the names layer), so a piece lying under another can
                // still be picked and dragged by its name (user)
                float lw = mv.label.rectTransform.sizeDelta.x; mv.label.rectTransform.At(r.x + (Mathf.Max(12f, r.width) - lw) / 2f, r.y + (Mathf.Max(12f, r.height) - 18f) / 2f, lw, 18f);
                var ac = Theme.C(t.accent); mv.line.color = p.Id == Selected ? ac : new Color(ac.r, ac.g, ac.b, 0.5f);   // readable on bright scenes too
            }
        }

        // a piece that is gone for good: its mover with it
        internal static void Forget(string id)
        {
            if (!_movers.TryGetValue(id, out var mv)) return;
            if (mv.line != null) UnityEngine.Object.Destroy(mv.line.gameObject); if (mv.label != null) UnityEngine.Object.Destroy(mv.label.gameObject);
            _movers.Remove(id); if (Selected == id) Selected = null;
        }
        private static (Image, TextMeshProUGUI) Mover(LayoutPiece p, ThemeData t)
        {
            // a named, darkened box over every piece, there or not (user: as ElvUI's movers): the name is always in its middle
            if (_boxes == null) { _boxes = Kit.Node(_overlay, "boxes").Fill(); _names = Kit.Node(_overlay, "names").Fill(); }   // names after boxes: on top of all of them
            var (line, fill) = Kit.Box(_boxes, "mover-" + p.Id, new Color(0.03f, 0.04f, 0.05f, 0.38f), Theme.C(t.glassLine), 4);
            line.raycastTarget = true;
            var label = Kit.Text(_names, "name-" + p.Id, p.Label, Fonts.Medium, 11.5f, Color.Lerp(Theme.C(t.accent), Color.white, 0.55f)); label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap; label.overflowMode = TextOverflowModes.Overflow; label.raycastTarget = true; label.rectTransform.At(0, 0, Kit.W(label) + 10f, 18f);
            var ld = label.gameObject.AddComponent<MoverDrag>(); ld.Id = p.Id; ld.Label = label;
            var d = line.gameObject.AddComponent<MoverDrag>(); d.Id = p.Id; d.Label = label;
            return (line, label);
        }

        // design pixels under a screen point
        internal static Vector2 ToDesign(Vector2 screen)
        {
            var cv = (RectTransform)Root.Canvas.transform; var size = Layout.Canvas;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(cv, screen, null, out var local);
            return new Vector2(local.x + size.x / 2f, size.y / 2f - local.y);
        }

        // a drag, in design pixels: where it was grabbed, where the pointer is
        internal static void Begin(string id, Vector2 pointer) { LayoutStore.Push(); _moved = false; var p = Find(id); if (p != null) _grab = pointer - Layout.Design(p.Rt).position; }

        internal static void DragTo(string id, Vector2 pointer)
        {
            var p = Find(id); if (p == null) return;
            var r = Layout.Design(p.Rt); var d = LayoutStore.Data;
            var others = new List<Rect>(); foreach (var o in Layout.Pieces) if (o != p && o.Rt != null && o.Rt.gameObject.activeInHierarchy) others.Add(Layout.Design(o.Rt));
            var tl = Snap.Move(r, pointer - _grab, others, d.grid, d.gridSize, d.snapPieces, Layout.Canvas);
            var old = LayoutStore.Get(id); var s = Anchors.From(id, new Rect(tl, r.size), Layout.Canvas);
            s.Keep(old);
            LayoutStore.Set(s); Layout.Reapply(id); _moved = true;
            Guides(new Rect(tl, r.size), others);
        }

        internal static void End(string id) { if (!_moved) LayoutStore.Undo(); Guides(default, null); }   // a click, not a drag: no undo step for it

        // while a piece is dragged: a line wherever one of its edges or its centre sits on another piece's edge or centre, or on
        // the screen's edges and centre (user). Vertical lines for matches in x, horizontal for y; none when nothing lines up.
        private static readonly List<Image> _guides = new List<Image>();
        private static void Guides(Rect moved, List<Rect> others)
        {
            int n = 0;
            if (others != null && _overlay != null)
            {
                var cv = Layout.Canvas; var all = new List<Rect>(others) { new Rect(0f, 0f, cv.x, cv.y) };
                float[] mx = { moved.xMin, moved.center.x, moved.xMax }, my = { moved.yMin, moved.center.y, moved.yMax };
                var xs = new List<float>(); var ys = new List<float>();
                foreach (var o in all)
                {
                    foreach (var v in new[] { o.xMin, o.center.x, o.xMax }) foreach (var m in mx) if (Mathf.Abs(m - v) < 0.6f && !xs.Exists(q => Mathf.Abs(q - v) < 0.6f)) xs.Add(v);
                    foreach (var v in new[] { o.yMin, o.center.y, o.yMax }) foreach (var m in my) if (Mathf.Abs(m - v) < 0.6f && !ys.Exists(q => Mathf.Abs(q - v) < 0.6f)) ys.Add(v);
                }
                foreach (var x in xs) { if (n >= 12) break; Guide(n++).rectTransform.At(x - 0.5f, 0f, 1f, cv.y); }
                foreach (var y in ys) { if (n >= 12) break; Guide(n++).rectTransform.At(0f, y - 0.5f, cv.x, 1f); }
            }
            for (int i = 0; i < _guides.Count; i++) if (_guides[i] != null && _guides[i].gameObject.activeSelf != i < n) _guides[i].gameObject.SetActive(i < n);
        }
        private static Image Guide(int i)
        {
            while (_guides.Count <= i) { var g = Kit.Img(_overlay, "guide", null, new Color(1f, 1f, 1f, 0.85f)); g.raycastTarget = false; _guides.Add(g); }
            return _guides[i];
        }

        private static LayoutPiece Find(string id) { foreach (var p in Layout.Pieces) if (p.Id == id) return p; return null; }

        internal sealed class MoverDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
        {
            internal string Id; internal TextMeshProUGUI Label;
            public void OnBeginDrag(PointerEventData e) => Begin(Id, ToDesign(e.position));
            public void OnDrag(PointerEventData e) => DragTo(Id, ToDesign(e.position));
            public void OnEndDrag(PointerEventData e) => End(Id);
            public void OnPointerClick(PointerEventData e)
            {
                if (e.dragging) return;
                if (e.button == PointerEventData.InputButton.Right)
                {   // as ElvUI: Shift + right-click hides the mover for now, Ctrl + right-click puts the piece back where it starts
                    bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift), ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                    if (shift) LayoutPanel.Current?.Toggle(Id);
                    else if (ctrl) { Step(); LayoutStore.Remove(Id); Layout.Reapply(Id); if (Selected == Id) Select(Id); }
                    return;
                }
                Select(Id);
            }
            public void OnPointerEnter(PointerEventData e) { if (Label != null) Label.color = Color.white; }
            public void OnPointerExit(PointerEventData e) { if (Label != null) Label.color = Color.Lerp(Theme.C(Plugin.Instance.ThemeData.accent), Color.white, 0.55f); }
        }

        internal static void Unload() { if (On) Exit(); NameplatePreview.Destroy(); }
    }
}
