using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jatify.UI
{
    // The picked piece's card (Layout mode): scale, opacity, front / back, its exact place, reset and hide. Beside the piece,
    // kept on screen. Later projects add their options under the common rows (Extra).
    internal sealed class PieceCard
    {
        internal static PieceCard Current;
        private const float W = 260f;
        private readonly RectTransform _root; private readonly LayoutPiece _p; private readonly ThemeData _t;
        internal Slider ScaleSlider, AlphaSlider; internal TMP_InputField X, Y; internal Button Front, Back;
        internal RectTransform Extra;
        private Vector2 _shownAt = new Vector2(float.NaN, 0f);

        internal PieceCard(Transform overlay, LayoutPiece p, ThemeData t)
        {
            _p = p; _t = t; Current = this;
            var (line, _) = Kit.Box(overlay, "jatify-card", Theme.C(t.glass), Theme.C(t.glassLine), 12); line.raycastTarget = true;
            _root = line.rectTransform;
            var own = line.gameObject.AddComponent<Canvas>(); own.overrideSorting = true; own.sortingOrder = 30615; line.gameObject.AddComponent<GraphicRaycaster>();   // over the movers
            var title = Kit.Text(_root, "Title", p.Label, Fonts.Bold, 15f, Color.white); title.rectTransform.At(14, 10, W - 28, 22); title.overflowMode = TextOverflowModes.Ellipsis;
            float y = 40f;
            var s = State();
            ScaleSlider = Slide("Scale", y, 0.5f, 2f, s?.scale ?? 1f, v => Change(st => st.scale = Mathf.Round(v * 20f) / 20f)); y += 40f;
            AlphaSlider = Slide("Opacity", y, 0.1f, 1f, s?.alpha ?? 1f, v => Change(st => st.alpha = Mathf.Round(v * 20f) / 20f)); y += 40f;
            bool sib = false; foreach (var _ in Layout.Siblings(p)) { sib = true; break; }
            Front = Btn("Front", 14, y, 112, () => Order(true)); Back = Btn("Back", 134, y, 112, () => Order(false));
            Front.interactable = Back.interactable = sib; y += 40f;
            Lbl("X", 14, y); X = Field(34, y); Lbl("Y", 134, y); Y = Field(154, y); y += 40f;
            X.onEndEdit.AddListener(v => Place()); Y.onEndEdit.AddListener(v => Place());
            Btn("Reset", 14, y, 112, Reset); // a piece that is off until switched on (key hints, the held item's name): the button is that switch, so "Hide" never
            // stands on a piece that isn't showing (user: "they are enabled I think but they don't show")
            bool hasShow = Layout.Has(p.Id, "show");
            Btn(hasShow ? (Layout.On(p.Id, "show") ? "Hide" : "Show") : s != null && s.off ? "Show" : "Hide", 134, y, 112, hasShow ? (Action)ShowSwitch : Hide); y += 40f;
            y = OptionRows.Draw(_root, t, p.Id, y, W, null) + (Layout.OptionsOf(p.Id).Count > 0 ? 8f : 0f);
            Extra = Kit.Node(_root, "Extra").At(0, y, W, 0);
            _root.sizeDelta = new Vector2(W, y + 6f);
            Tick();
        }

        private bool _placed;
        private PieceState State() => LayoutStore.Get(_p.Id);

        // a change to the picked piece's state: the piece's current place is kept as its state when it had none
        private void Change(Action<PieceState> edit)
        {
            LayoutMode.Step();
            var s = State() ?? new PieceState { id = _p.Id, anchor = -1 };
            edit(s); LayoutStore.Set(s); Layout.Reapply(_p.Id);
        }

        private void Order(bool front)
        {
            int edge = 0; foreach (var o in LayoutStore.Data.pieces) edge = front ? Math.Max(edge, o.order) : Math.Min(edge, o.order);
            Change(st => st.order = front ? edge + 1 : edge - 1);
            Layout.ReapplyAll();
        }

        private void Place()
        {
            if (!float.TryParse(X.text, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) || !float.TryParse(Y.text, NumberStyles.Float, CultureInfo.InvariantCulture, out var y)) { _shownAt.x = float.NaN; return; }
            var r = Layout.Design(_p.Rt);
            Change(st => { var a = Anchors.From(_p.Id, new Rect(Mathf.Round(x), Mathf.Round(y), r.width, r.height), Layout.Canvas); st.anchor = a.anchor; st.x = a.x; st.y = a.y; });
        }

        private void Reset() { LayoutMode.Step(); LayoutStore.Revert(_p.Id); Layout.Reapply(_p.Id); Layout.Changed(); LayoutMode.Select(_p.Id); }
        private void ShowSwitch() { Layout.SetOpt(_p.Id, "show", Layout.On(_p.Id, "show") ? 0f : 1f); LayoutMode.Select(_p.Id); }
        private void Hide() { Change(st => st.off = !st.off); LayoutMode.Select(_p.Id); }

        // every frame while open: beside the piece (right, or left when there's no room), and its X / Y when not being typed in
        internal void Tick()
        {
            if (_p.Rt == null) return;
            var r = Layout.Design(_p.Rt); var cv = Layout.Canvas; var size = _root.sizeDelta;
            float x = r.xMax + 12f; if (x + size.x > cv.x) x = r.xMin - 12f - size.x;
            x = Mathf.Clamp(x, 0f, cv.x - size.x); float y = Mathf.Clamp(r.y, 0f, cv.y - size.y);
            // not while the mouse is held: the card sits beside the piece, so a size change moved it, and the slider with it, out
            // from under the pointer mid-drag, and the value jumped (user)
            if (!Input.GetMouseButton(0) || !_placed) { _root.At(x, y, size.x, size.y); _placed = true; }
            if (!X.isFocused && !Y.isFocused && r.position != _shownAt) { _shownAt = r.position; X.SetTextWithoutNotify(Mathf.RoundToInt(r.x).ToString()); Y.SetTextWithoutNotify(Mathf.RoundToInt(r.y).ToString()); }
        }

        internal bool IsFor(string id) => _p.Id == id;
        internal bool Typing => X.isFocused || Y.isFocused;

        internal void Close() { if (_root != null) UnityEngine.Object.Destroy(_root.gameObject); if (Current == this) Current = null; }

        // ---- small widgets ----
        private void Lbl(string text, float x, float y) { var l = Kit.Text(_root, text, text, Fonts.Medium, 12.5f, Theme.C(_t.dim)); l.rectTransform.At(x, y, 20, 30); l.alignment = TextAlignmentOptions.MidlineLeft; }

        private Slider Slide(string label, float y, float min, float max, float value, Action<float> on)
        {
            var l = Kit.Text(_root, label, label, Fonts.Medium, 12.5f, Theme.C(_t.dim)); l.rectTransform.At(14, y, 70, 30); l.alignment = TextAlignmentOptions.MidlineLeft;
            var area = Kit.Node(_root, label + "Slider").At(84, y + 9, 160, 12);
            var track = Kit.Panel(area, "Track", new Color(0f, 0f, 0f, 0.45f), 3); track.rectTransform.At(0, 3, 160, 6); track.raycastTarget = true;
            var fillArea = Kit.Node(area, "FillArea").At(0, 3, 160, 6);
            var fill = Kit.Panel(fillArea, "Fill", Theme.C(_t.accent), 3); fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(0f, 1f); fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var handleArea = Kit.Node(area, "HandleArea").At(6, 0, 148, 12);
            var handle = Kit.Img(handleArea, "Handle", Kit.Circle(), Color.white, false); handle.rectTransform.anchorMin = handle.rectTransform.anchorMax = new Vector2(0f, 0.5f); handle.rectTransform.sizeDelta = new Vector2(12, 12);
            var sl = area.gameObject.AddComponent<Slider>();
            sl.fillRect = fill.rectTransform; sl.handleRect = handle.rectTransform; sl.targetGraphic = handle; sl.direction = Slider.Direction.LeftToRight;
            sl.minValue = min; sl.maxValue = max; sl.SetValueWithoutNotify(Mathf.Clamp(value, min, max));
            sl.onValueChanged.AddListener(v => on(v));
            return sl;
        }

        private Button Btn(string label, float x, float y, float w, Action on)
        {
            var (b, f) = Kit.Box(_root, label, Theme.C(_t.raised), Theme.C(_t.line2), 8); b.rectTransform.At(x, y, w, 30); b.raycastTarget = true;
            var tx = Kit.Text(b.rectTransform, "T", label, Fonts.Medium, 12.5f, Theme.C(_t.text)); tx.alignment = TextAlignmentOptions.Center; tx.rectTransform.Fill();
            var btn = b.gameObject.AddComponent<Button>(); btn.targetGraphic = f; btn.onClick.AddListener(() => on());
            return btn;
        }

        private TMP_InputField Field(float x, float y)
        {
            var (b, _) = Kit.Box(_root, "Field", Theme.C(_t.raised), Theme.C(_t.line2), 8); b.rectTransform.At(x, y, 92, 30);
            var area = Kit.Node(b.rectTransform, "Area").Fill(); area.offsetMin = new Vector2(8, 4); area.offsetMax = new Vector2(-8, -4);
            area.gameObject.AddComponent<RectMask2D>();
            var tx = Kit.Text(area, "Text", "", Fonts.Mono, 12.5f, Color.white); tx.rectTransform.Fill(); tx.alignment = TextAlignmentOptions.MidlineLeft;
            var field = b.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = area; field.textComponent = tx; field.fontAsset = Fonts.Mono; field.pointSize = 12.5f;
            field.contentType = TMP_InputField.ContentType.IntegerNumber; Kit.Caret(field);
            return field;
        }
    }
}
