using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jatify.UI
{
    // Health, stamina and eitr (and the gauges that share eitr's row): one block, or with "Keep the bars together" off a
    // piece each. Length, thickness, direction, numbers and text size are the pieces' Layout options.
    internal sealed class Vitals
    {
        internal RectTransform Root { get; }
        private readonly Transform _parent; private readonly ThemeData _t;
        private readonly bool _together;
        private readonly Meter _hp, _st, _ei; private readonly Meter[] _gauge = new Meter[3];
        private readonly RectTransform _stRoot, _eiRoot, _gaugeRoot;   // their own pieces when split
        private Rect _lastRow; private Shape _rowShape;
        private int _shownHp = -1, _shownMax = -1, _shownSt = -1, _shownEi = -1;

        private struct Shape
        {
            internal float Len, Thick, Text; internal bool Vertical, Flip, Numbers, Labels, Inside;
            internal bool Pill => Inside && !Vertical;   // thick, the name and the number inside: the old Classic HUD's bars
            internal static Shape Of(string id) => new Shape { Len = Layout.Opt(id, "len"), Thick = Layout.Opt(id, "thick"), Text = Layout.Opt(id, "text"), Vertical = Layout.On(id, "vertical"), Flip = Layout.On(id, "flip"), Numbers = Layout.On(id, "numbers"), Labels = Layout.On(id, "labels"), Inside = Layout.On(id, "inside") };
        }
        private static PieceOption[] ShapeOptions(bool block)
        {
            var l = new List<PieceOption>
            {
                PieceOption.Slide("len", "Length", 400f, 160f, 800f), PieceOption.Slide("thick", "Thickness", 1f, 0.5f, 4f), PieceOption.Switch("vertical", "Vertical", false),
                PieceOption.Switch("flip", "Fill from the other end", false), PieceOption.Switch("numbers", "Numbers", true), PieceOption.Slide("text", "Text size", 11.5f, 8f, 20f),
                PieceOption.Switch("labels", "Names beside the bars (HP, ST)", false),
                PieceOption.Switch("inside", "Thick bars, name and number inside", true),
            };
            if (block) { l.Add(PieceOption.Switch("together", "Keep the bars together", true)); l.Add(PieceOption.Switch("hideinv", "Hide with the inventory open", true)); }
            return l.ToArray();
        }

        // each meter's rect inside the block (health first, 6 px thick; the others 4), and the block's size.
        // Horizontal: stacked, under a 34 px strip for the number and the food icons. Vertical: side by side, the number on top.
        internal static Rect[] Rects(int meters, float len, float thick, bool vertical, bool numbers, out Vector2 size, bool pill = false)
        {
            var r = new Rect[Mathf.Max(0, meters)]; float at = 0f, gap = 6f, first = pill ? 18f : 6f, rest = pill ? 14f : 4f;
            if (!vertical)
            {
                at = numbers && !pill ? 34f : 0f;   // thick bars carry their numbers: no strip above them
                for (int i = 0; i < r.Length; i++) { float h = (i == 0 ? first : rest) * thick; r[i] = new Rect(0f, at, len, h); at += h + gap; }
                size = new Vector2(len, r.Length == 0 ? 0f : at - gap + 2f);
            }
            else
            {
                float top = numbers ? 20f : 0f;
                for (int i = 0; i < r.Length; i++) { float w = (i == 0 ? first : rest) * thick; r[i] = new Rect(at, top, w, len); at += w + gap; }
                size = new Vector2(Mathf.Max(numbers ? 60f : 0f, r.Length == 0 ? 0f : at - gap), len + top);
            }
            return r;
        }

        internal Vitals(Transform parent, ThemeData t, float x, float y)
        {
            _parent = parent; _t = t;
            Layout.Options("vitals", ShapeOptions(true));
            _together = Layout.On("vitals", "together");
            var hpC = new Color(0.898f, 0.282f, 0.302f); var stC = new Color(0.961f, 0.725f, 0.259f);
            var s = Shape.Of("vitals");
            Root = Kit.Node(parent, "Vitals");
            if (_together)
            {
                Layout.Forget("stamina"); Layout.Forget("eitr"); Layout.Forget("gauges");   // joined: those pieces are gone
                var r = Rects(3, s.Len, s.Thick, s.Vertical, s.Numbers, out var size, s.Pill); Root.sizeDelta = size;
                _hp = new Meter(Root, "Health", r[0], hpC, s, true); _st = new Meter(Root, "Stamina", r[1], stC, s, s.Pill); _ei = new Meter(Root, "Eitr", r[2], Theme.C(t.eitr), s, s.Pill);
                for (int i = 0; i < _gauge.Length; i++) _gauge[i] = new Meter(Root, "Gauge", r[2], Theme.C(t.ember), s, false);
                _lastRow = r[2]; _rowShape = s;
            }
            else
            {
                Layout.Options("stamina", ShapeOptions(false)); Layout.Options("eitr", ShapeOptions(false)); Layout.Options("gauges", ShapeOptions(false));
                Layout.Name("stamina", "Stamina"); Layout.Name("eitr", "Eitr"); Layout.Name("gauges", "Gauges"); Layout.Name("vitals", "Health");
                _hp = Single(Root, "Health", hpC, s, 6f, true);
                _stRoot = Kit.Node(parent, "Vitals-stamina"); _st = Single(_stRoot, "Stamina", stC, Shape.Of("stamina"), 4f, true);
                _eiRoot = Kit.Node(parent, "Vitals-eitr"); _ei = Single(_eiRoot, "Eitr", Theme.C(t.eitr), Shape.Of("eitr"), 4f, true);
                _gaugeRoot = Kit.Node(parent, "Vitals-gauges"); var gs = Shape.Of("gauges"); gs.Numbers = false;
                var gr = Rects(1, gs.Len, gs.Thick * 4f / 6f, gs.Vertical, false, out var gsize, gs.Pill); _gaugeRoot.sizeDelta = gsize; _lastRow = gr[0]; _rowShape = gs;
                for (int i = 0; i < _gauge.Length; i++) _gauge[i] = new Meter(_gaugeRoot, "Gauge", gr[0], Theme.C(t.ember), gs, false);
            }
            if (_together) Layout.Name("vitals", "Health and stamina");
            foreach (var g in _gauge) g.Show(false);
            Home(x, y);
        }

        // a piece that is one meter: its root sized for it
        private static Meter Single(RectTransform root, string name, Color c, Shape s, float px, bool number)
        {
            var r = Rects(1, s.Len, s.Thick * px / 6f, s.Vertical, s.Numbers, out var size, s.Pill); root.sizeDelta = size;
            return new Meter(root, name, r[0], c, s, number);
        }

        // the default place: the block's top-left; split, the others under (or beside) the health bar
        internal void Home(float x, float y)
        {
            Root.At(x, y, Root.sizeDelta.x, Root.sizeDelta.y); Layout.Apply("vitals", Root);
            if (_together) return;
            bool v = Layout.On("vitals", "vertical"); float at = (v ? Root.sizeDelta.x : Root.sizeDelta.y) + 6f;
            foreach (var (id, rt) in new[] { ("stamina", _stRoot), ("eitr", _eiRoot), ("gauges", _gaugeRoot) })
            {
                rt.At(v ? x + at : x, v ? y : y + at, rt.sizeDelta.x, rt.sizeDelta.y); Layout.Apply(id, rt);
                at += (v ? rt.sizeDelta.x : rt.sizeDelta.y) + 6f;
            }
        }

        internal void Tick(Player p, bool invOpen)
        {
            float maxE = p.GetMaxEitr();
            float maxH = Mathf.Max(1f, p.GetMaxHealth()), maxS = Mathf.Max(1f, p.GetMaxStamina());
            _hp.Set(p.GetHealth() / maxH); _st.Set(p.GetStamina() / maxS);
            _ei.Show(maxE > 0f || LayoutMode.On); if (maxE > 0f) _ei.Set(p.GetEitr() / maxE);
            // the part other mods have reserved (Look.SetReserve): dark, at the bar's far end
            _hp.Reserve(Look.Reserve("health") / maxH); _st.Reserve(Look.Reserve("stamina") / maxS); _ei.Reserve(maxE > 0f ? Look.Reserve("eitr") / maxE : 0f);
            int hp = Mathf.CeilToInt(p.GetHealth()), hpMax = Mathf.CeilToInt(p.GetMaxHealth());
            if (hp != _shownHp || hpMax != _shownMax) { _shownHp = hp; _shownMax = hpMax; _hp.Number($"{hp} <color=#FFFFFFB3>/ {hpMax}</color>"); }
            {   // shown where those bars carry a number: each its own piece, or thick bars
                int st = Mathf.CeilToInt(p.GetStamina()), ei = Mathf.CeilToInt(p.GetEitr());
                if (st != _shownSt) { _shownSt = st; _st.Number(st.ToString()); }
                if (ei != _shownEi) { _shownEi = ei; _ei.Number(ei.ToString()); }
            }
            // inventory open: the bars are for dropping onto and the windows sit over this (unless the player keeps it up)
            bool off = invOpen && !LayoutMode.On && Layout.On("vitals", "hideinv");
            Active(Root, !off); Active(_stRoot, !off); Active(_eiRoot, !off); Active(_gaugeRoot, !off);
        }
        private static void Active(RectTransform rt, bool on) { if (rt != null && rt.gameObject.activeSelf != on) rt.gameObject.SetActive(on); }

        // the fill of each gauge that is up, in order: they share eitr's row (together), or their own piece's
        internal void Gauges(List<float> ks, List<Color> tints, List<string> names, List<int> vals)
        {
            bool eitr = _together && _ei.Shown; int cells = ks.Count + (eitr ? 1 : 0);
            float gap = 6f, total = _rowShape.Vertical ? _lastRow.height : _lastRow.width, each = cells > 0 ? (total - gap * (cells - 1)) / cells : total; int c = 0;
            if (_together) { _ei.Place(Cell(0, eitr ? each : total)); if (eitr) c = 1; }
            for (int i = 0; i < _gauge.Length; i++)
            {
                bool on = i < ks.Count; _gauge[i].Show(on);
                if (on) { _gauge[i].Place(Cell(c++ * (each + gap), each)); _gauge[i].Set(ks[i]); _gauge[i].Tint(tints[i]); _gauge[i].Gauge(names[i], vals[i]); }
            }
        }
        private Rect Cell(float at, float len) => _rowShape.Vertical ? new Rect(_lastRow.x, _lastRow.y + at, _lastRow.width, len) : new Rect(_lastRow.x + at, _lastRow.y, len, _lastRow.height);

        // health, stamina, eitr: the bars themselves (HudView's stand-ins for mods that look the old dock's bars up by path)
        internal RectTransform Bar(int i) => (i == 0 ? _hp : i == 1 ? _st : _ei).Rt;
        internal void Destroy()
        {
            foreach (var rt in new[] { Root, _stRoot, _eiRoot, _gaugeRoot }) if (rt != null) Object.Destroy(rt.gameObject);
        }

        // a slim bar: a dark track and its fill, and (the first of a piece) its number
        private sealed class Meter
        {
            private readonly RectTransform _track; private readonly Image _fill; private readonly TextMeshProUGUI _num, _label;
            private readonly bool _vertical, _flip; private float _k = -1f;
            internal bool Shown => _track.gameObject.activeSelf; internal RectTransform Rt => _track;
            internal Meter(RectTransform parent, string name, Rect r, Color color, Shape s, bool number)
            {
                _vertical = s.Vertical; _flip = s.Flip;
                var track = Kit.Panel(parent, name, new Color(0f, 0f, 0f, 0.42f), Mathf.Min(r.width, r.height) / 2f); _track = track.rectTransform; _track.At(r.x, r.y, r.width, r.height);
                _fill = Kit.Panel(_track, "Value", color, Mathf.Min(r.width, r.height) / 2f); var f = _fill.rectTransform; f.anchorMin = Vector2.zero; f.anchorMax = Vector2.one; f.offsetMin = f.offsetMax = Vector2.zero;
                if (s.Pill)
                {   // the old Classic HUD's bar (user): an outline, the name at the left and the number at the right, inside it
                    var ring = Kit.Img(_track, "Line", Kit.Ring(Mathf.RoundToInt(r.height / 2f)), Theme.C(Plugin.Instance.ThemeData.glassLine), false); ring.type = Image.Type.Sliced; ring.rectTransform.Fill();
                    float fs = Mathf.Min(s.Text, Mathf.Max(7f, r.height - 4f));
                    {   // a gauge's name comes with its value (Gauge)
                        _label = Kit.Text(_track, "Label", name == "Health" ? "HP" : name == "Stamina" ? "ST" : name == "Eitr" ? "EITR" : "", Fonts.Mono, fs - 1f, new Color(1f, 1f, 1f, 0.75f)); _label.characterSpacing = 6f;
                        _label.alignment = TextAlignmentOptions.MidlineLeft; _label.textWrappingMode = TextWrappingModes.NoWrap; _label.overflowMode = TextOverflowModes.Ellipsis; Inside(_label.rectTransform, 0f, 9f, name == "Gauge" ? 110f : 80f);
                    }
                    if ((number || name == "Gauge") && s.Numbers)
                    {
                        _num = Kit.Text(_track, "Number", "", Fonts.Mono, fs, Color.white); _num.richText = true; _num.textWrappingMode = TextWrappingModes.NoWrap;
                        _num.alignment = TextAlignmentOptions.MidlineRight; Inside(_num.rectTransform, 1f, -8f, 120f);
                    }
                    _inside = true; return;
                }
                if (s.Labels && !s.Vertical && name != "Gauge")
                {   // the Classic HUD's bar names, left of each bar
                    _label = Kit.Text(parent, name + "Label", name == "Health" ? "HP" : name == "Stamina" ? "ST" : "EITR", Fonts.Mono, Mathf.Min(s.Text, 11f), new Color(1f, 1f, 1f, 0.8f));
                    _label.alignment = TextAlignmentOptions.MidlineRight; _label.rectTransform.At(r.x - 48f, r.y + r.height / 2f - 9f, 42f, 18f);
                }
                if (!number || !s.Numbers) return;
                _num = Kit.Text(parent, name + "Number", "", Fonts.Mono, s.Text, Color.white); _num.richText = true; _num.textWrappingMode = TextWrappingModes.NoWrap;
                if (s.Vertical) { float pw = Mathf.Max(parent.sizeDelta.x, r.xMax); _num.alignment = TextAlignmentOptions.Center; _num.rectTransform.At(0f, 0f, pw, 18f); _num.enableAutoSizing = true; _num.fontSizeMin = 6f; _num.fontSizeMax = s.Text; }   // inside the piece, shrinking to fit
                else { _num.alignment = TextAlignmentOptions.MidlineRight; _num.rectTransform.At(r.xMax - 160f, r.y - 26f, 160f, 18f); }
            }
            private readonly bool _inside;
            // a text inside the bar, held to one end of it (the bar's length changes: gauges share a row)
            private static void Inside(RectTransform rt, float end, float x, float w) { rt.anchorMin = new Vector2(end, 0f); rt.anchorMax = new Vector2(end, 1f); rt.pivot = new Vector2(end, 0.5f); rt.anchoredPosition = new Vector2(x, 0f); rt.sizeDelta = new Vector2(w, 0f); }
            // a gauge's name and what it holds, inside the bar (thick bars): adrenaline, a mod's shield
            private string _gName; private int _gVal = int.MinValue;
            internal void Gauge(string name, int val)
            {
                if (!_inside) return;
                if (_label != null && !ReferenceEquals(name, _gName)) { _gName = name; _label.text = name ?? ""; }
                if (_num != null && val != _gVal) { _gVal = val; _num.text = val < 0 ? "" : val.ToString(); }
            }
            internal void Tint(Color c) { if (_fill.color != c) _fill.color = c; }
            private Image _res; private float _resK;
            internal void Reserve(float k)
            {
                k = Mathf.Clamp01(k); if (_res == null && k <= 0f || Mathf.Approximately(k, _resK)) return; _resK = k;
                if (_res == null) { _res = Kit.Panel(_track, "Reserve", new Color(0f, 0f, 0f, 0.55f), 1f); _res.raycastTarget = false; }
                var r = _res.rectTransform; r.offsetMin = r.offsetMax = Vector2.zero; bool far = !_flip;   // the end the fill reaches last
                if (_vertical) { r.anchorMin = new Vector2(0f, far ? 1f - k : 0f); r.anchorMax = new Vector2(1f, far ? 1f : k); }
                else { r.anchorMin = new Vector2(far ? 1f - k : 0f, 0f); r.anchorMax = new Vector2(far ? 1f : k, 1f); }
                if (_res.gameObject.activeSelf != k > 0f) _res.gameObject.SetActive(k > 0f);
            }
            internal void Place(Rect r) { _track.At(r.x, r.y, r.width, r.height); if (_label != null && !_inside) _label.rectTransform.At(r.x - 48f, r.y + r.height / 2f - 9f, 42f, 18f); }
            internal void Show(bool on) { if (_track.gameObject.activeSelf != on) _track.gameObject.SetActive(on); if (_num != null && _num.gameObject.activeSelf != on) _num.gameObject.SetActive(on); if (_label != null && _label.gameObject.activeSelf != on) _label.gameObject.SetActive(on); }
            internal void Number(string text) { if (_num != null) _num.text = text; }
            internal void Set(float k)
            {
                k = Mathf.Clamp01(k); if (Mathf.Approximately(k, _k)) return; _k = k;
                var f = _fill.rectTransform;
                // vertical fills upwards; "from the other end" reverses either direction
                if (_vertical) { f.anchorMin = new Vector2(0f, _flip ? 1f - k : 0f); f.anchorMax = new Vector2(1f, _flip ? 1f : k); }
                else { f.anchorMin = new Vector2(_flip ? 1f - k : 0f, 0f); f.anchorMax = new Vector2(_flip ? 1f : k, 1f); }
                if (_fill.enabled != k > 0f) _fill.enabled = k > 0f;
            }
        }
    }
}
