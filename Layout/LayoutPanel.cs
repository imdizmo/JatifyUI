using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jatify.UI
{
    // Layout mode's toolbar (top centre: grid, grid size, snapping, undo, reset all, done) and its list of every piece with an
    // on / off switch (right side), so a piece switched off can always be switched back on.
    internal sealed class LayoutPanel
    {
        internal static LayoutPanel Current;
        private readonly RectTransform _bar, _list, _content; private readonly ThemeData _t; private readonly RawImage _grid;
        private readonly Dictionary<string, (Image sw, Image knob)> _rows = new Dictionary<string, (Image, Image)>();
        private Image _allSw, _allKnob;
        private TextMeshProUGUI _gridOn, _gridSize, _snap, _reset; private float _resetAsk = -10f;
        private Texture2D _gridTex; private int _gridTexSize;
        internal readonly List<string> Labels = new List<string>();

        internal LayoutPanel(Transform overlay, ThemeData t)
        {
            _t = t; Current = this;
            _grid = new GameObject("jatify-grid", typeof(RectTransform)).AddComponent<RawImage>(); _grid.transform.SetParent(overlay, false);
            _grid.rectTransform.Fill(); _grid.raycastTarget = false; _grid.transform.SetAsFirstSibling();

            var (bar, _) = Kit.Box(overlay, "jatify-layout-bar", Theme.C(t.glass), Theme.C(t.glassLine), 12); bar.raycastTarget = true; _bar = bar.rectTransform;
            float x = 10f;
            _gridOn = Btn("Grid", ref x, 80, () => SetGrid(!LayoutStore.Data.grid, LayoutStore.Data.gridSize));
            _gridSize = Btn("16", ref x, 54, () => SetGrid(LayoutStore.Data.grid, LayoutStore.Data.gridSize == 8 ? 16 : LayoutStore.Data.gridSize == 16 ? 32 : 8));
            _snap = Btn("Snap to pieces", ref x, 130, () => { LayoutStore.Data.snapPieces = !LayoutStore.Data.snapPieces; Paint(); });
            Btn("Undo", ref x, 64, () => { if (LayoutStore.Undo()) { Layout.ReapplyAll(); if (LayoutMode.Selected != null) LayoutMode.Select(LayoutMode.Selected); } });
            _reset = Btn("Reset all", ref x, 132, () => { if (Time.unscaledTime - _resetAsk < 3f) { ResetAll(); _resetAsk = -10f; } else _resetAsk = Time.unscaledTime; });
            Btn("Options", ref x, 84, () => LayoutOptions.Toggle(overlay));
            Btn("Done", ref x, 64, LayoutMode.Exit, true);
            var cv = Layout.Canvas; _bar.At((cv.x - x - 4f) / 2f, 80f, x + 4f, 64f);   // under the compass
            var hint = Kit.Text(_bar, "Hint", "Drag to move · click for size and opacity · Shift + right-click hides for now · Ctrl + right-click resets", Fonts.Medium, 10.5f, Theme.C(t.mute));
            hint.alignment = TextAlignmentOptions.Center; hint.raycastTarget = false; hint.rectTransform.At(0, 42, x + 4f, 16);
            // both panels can be dragged out of the way by their background (user); where they were left holds for the session
            if (_barAt.HasValue) _bar.anchoredPosition = _barAt.Value;
            bar.gameObject.AddComponent<PanelDrag>().Moved = at => _barAt = at;
            // both panels over the movers, which are made later in the same overlay and covered them
            var bc = bar.gameObject.AddComponent<Canvas>(); bc.overrideSorting = true; bc.sortingOrder = 30610; bar.gameObject.AddComponent<GraphicRaycaster>();

            var (list, _) = Kit.Box(overlay, "jatify-layout-list", Theme.C(t.glass), Theme.C(t.glassLine), 12); list.raycastTarget = true; _list = list.rectTransform;
            var title = Kit.Text(_list, "Title", "Show while arranging", Fonts.Bold, 14f, Color.white); title.rectTransform.At(14, 10, 200, 22);
            // one switch for all of them (user): everything out of view, or everything back
            var all = Kit.Panel(_list, "All", Theme.C(t.accent), 8); all.rectTransform.At(210, 13, 32, 16); all.raycastTarget = true; _allSw = all;
            _allKnob = Kit.Img(all.rectTransform, "Knob", Kit.Circle(), Color.white, false); _allKnob.rectTransform.At(18, 2, 12, 12);
            all.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                bool hide = LayoutMode.Hidden.Count < Layout.Pieces.Count;
                LayoutMode.Hidden.Clear(); if (hide) foreach (var p in Layout.Pieces) LayoutMode.Hidden.Add(p.Id);
                if (hide) { LayoutMode.Selected = null; PieceCard.Current?.Close(); }
                Layout.ReapplyAll(); Paint();
            });
            var view = Kit.Node(_list, "View").At(6, 38, 248, 0); view.gameObject.AddComponent<RectMask2D>(); view.gameObject.AddComponent<Image>().color = Color.clear;
            _content = Kit.Node(view, "Content"); _content.anchorMin = new Vector2(0f, 1f); _content.anchorMax = Vector2.one; _content.pivot = new Vector2(0.5f, 1f); _content.anchoredPosition = Vector2.zero;
            var sr = view.gameObject.AddComponent<ScrollRect>(); sr.content = _content; sr.horizontal = false; sr.scrollSensitivity = Kit.ScrollSpeed; sr.movementType = ScrollRect.MovementType.Clamped;
            float h = Mathf.Min(cv.y - 400f, 38f + 30f * Layout.Pieces.Count + 10f);
            _list.At(cv.x - 280f, 280f, 260f, h); view.At(6, 38, 248, h - 46f);   // under the minimap
            if (_listAt.HasValue) _list.anchoredPosition = _listAt.Value;
            list.gameObject.AddComponent<PanelDrag>().Moved = at => _listAt = at;
            var lc = list.gameObject.AddComponent<Canvas>(); lc.overrideSorting = true; lc.sortingOrder = 30610; list.gameObject.AddComponent<GraphicRaycaster>();
            Rows();
            SetGrid(LayoutStore.Data.grid, LayoutStore.Data.gridSize);
        }
        private static Vector2? _barAt, _listAt;
        internal sealed class PanelDrag : MonoBehaviour, UnityEngine.EventSystems.IDragHandler, UnityEngine.EventSystems.IBeginDragHandler
        {
            internal System.Action<Vector2> Moved;
            public void OnBeginDrag(UnityEngine.EventSystems.PointerEventData e) { }
            public void OnDrag(UnityEngine.EventSystems.PointerEventData e)
            {
                var rt = (RectTransform)transform; float k = Root.Canvas != null ? Mathf.Max(0.01f, Root.Canvas.scaleFactor) : 1f;
                rt.anchoredPosition += e.delta / k; Moved?.Invoke(rt.anchoredPosition);
            }
        }

        private void Rows()
        {
            foreach (Transform c in _content) Object.Destroy(c.gameObject);
            _rows.Clear(); Labels.Clear();
            var pieces = new List<LayoutPiece>(Layout.Pieces); pieces.Sort((a, b) => string.CompareOrdinal(a.Label, b.Label));
            float y = 0f;
            foreach (var p in pieces)
            {
                var id = p.Id; Labels.Add(p.Label);
                var name = Kit.Text(_content, "Name", p.Label, Fonts.Medium, 13f, Theme.C(_t.text)); name.rectTransform.At(8, y, 190, 28); name.alignment = TextAlignmentOptions.MidlineLeft;
                name.raycastTarget = true; name.gameObject.AddComponent<Button>().onClick.AddListener(() => LayoutMode.Select(id));
                var sw = Kit.Panel(_content, "Switch", Theme.C(_t.accent), 8); sw.rectTransform.At(204, y + 6, 32, 16); sw.raycastTarget = true;
                var knob = Kit.Img(sw.rectTransform, "Knob", Kit.Circle(), Color.white, false); knob.rectTransform.At(18, 2, 12, 12);
                sw.gameObject.AddComponent<Button>().onClick.AddListener(() => Toggle(id));
                _rows[id] = (sw, knob); y += 30f;
            }
            _content.sizeDelta = new Vector2(0f, y);
            Paint();
        }

        // a piece on or off (its state keeps its place; off draws as a ghost while Layout mode is on)
        internal void Toggle(string id)
        {
            // a view switch (user): the piece and its mover are out of the way while Layout mode is on, to declutter it. Nothing is
            // saved and nothing changes in play; a piece is switched off for good on its own card.
            if (!LayoutMode.Hidden.Remove(id)) LayoutMode.Hidden.Add(id);
            if (LayoutMode.Selected == id && LayoutMode.Hidden.Contains(id)) { LayoutMode.Selected = null; PieceCard.Current?.Close(); }
            Layout.Reapply(id); Paint();
        }

        internal void ResetAll() { LayoutStore.Push(); LayoutStore.Clear(); Layout.ReapplyAll(); Paint(); if (LayoutMode.Selected != null) LayoutMode.Select(LayoutMode.Selected); }

        internal void SetGrid(bool on, int size)
        {
            LayoutStore.Data.grid = on; LayoutStore.Data.gridSize = size;
            _grid.enabled = on;
            if (on && (_gridTex == null || _gridTexSize != size))
            {   // one tile, repeated over the screen: a faint line on its top and left edge
                if (_gridTex != null) Object.Destroy(_gridTex);
                _gridTex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point }; _gridTexSize = size;
                var px = new Color32[size * size]; var line = new Color32(255, 255, 255, 22);
                for (int i = 0; i < size; i++) { px[(size - 1) * size + i] = line; px[i * size] = line; }
                _gridTex.SetPixels32(px); _gridTex.Apply();
                _grid.texture = _gridTex;
            }
            var cv = Layout.Canvas; _grid.uvRect = new Rect(0f, 0f, cv.x / size, cv.y / size);
            Paint();
        }

        private void Paint()
        {
            var d = LayoutStore.Data;
            if (_gridOn != null) _gridOn.text = d.grid ? "Grid: on" : "Grid: off";
            if (_gridSize != null) _gridSize.text = d.gridSize.ToString();
            if (_snap != null) _snap.text = d.snapPieces ? "Snap to pieces" : "No snapping";
            if (_allSw != null) { bool anyOn = LayoutMode.Hidden.Count < Layout.Pieces.Count; _allSw.color = anyOn ? Theme.C(_t.accent) : new Color(1f, 1f, 1f, 0.15f); _allKnob.rectTransform.At(anyOn ? 18 : 2, 2, 12, 12); }
            foreach (var kv in _rows)
            {
                bool on = !LayoutMode.Hidden.Contains(kv.Key);
                kv.Value.sw.color = on ? Theme.C(_t.accent) : new Color(1f, 1f, 1f, 0.15f);
                kv.Value.knob.rectTransform.At(on ? 18 : 2, 2, 12, 12);
            }
        }

        // every frame while on: new pieces (one that showed for the first time), switch states, the reset question
        internal void Tick()
        {
            if (_rows.Count != Layout.Pieces.Count) Rows(); else Paint();
            if (_reset != null) _reset.text = Time.unscaledTime - _resetAsk < 3f ? "Sure? Click again" : "Reset all";
        }

        private static LayoutPiece Find(string id) { foreach (var p in Layout.Pieces) if (p.Id == id) return p; return null; }

        private TextMeshProUGUI Btn(string label, ref float x, float w, System.Action on, bool accent = false)
        {
            var (b, f) = Kit.Box(_bar, label, accent ? Theme.C(_t.accent) : Theme.C(_t.raised), accent ? Theme.C(_t.accent) : Theme.C(_t.line2), 8);
            b.rectTransform.At(x, 7, w, 30); b.raycastTarget = true; x += w + 6f;
            var tx = Kit.Text(b.rectTransform, "T", label, Fonts.Medium, 12.5f, accent ? new Color(0.02f, 0.08f, 0.05f) : Theme.C(_t.text)); tx.alignment = TextAlignmentOptions.Center; tx.rectTransform.Fill();
            var btn = b.gameObject.AddComponent<Button>(); btn.targetGraphic = f; btn.onClick.AddListener(() => on());
            return tx;
        }

        internal void Close()
        {
            if (_gridTex != null) Object.Destroy(_gridTex);
            if (_grid != null) Object.Destroy(_grid.gameObject); if (_bar != null) Object.Destroy(_bar.gameObject); if (_list != null) Object.Destroy(_list.gameObject);
            if (Current == this) Current = null;
        }
    }
}
