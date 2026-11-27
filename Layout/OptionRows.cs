using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jatify.UI
{
    // A piece's declared options (Layout.Options) as rows of widgets: the options window and the piece card both draw them here,
    // so an option is written once. Every widget stores through Layout.SetOpt, which rebuilds the UI a moment later.
    internal static class OptionRows
    {
        internal const float Row = 30f;

        // one row per option under parent, from y down; returns the y after the last row
        internal static float Draw(RectTransform parent, ThemeData t, string pieceId, float y, float width, Action onChanged)
        {
            float lw = Mathf.Round(width * 0.36f), sx = 14f + lw + 6f, vw = 46f, sw = Mathf.Max(40f, width - sx - vw - 20f);
            foreach (var o in Layout.OptionsOf(pieceId))
            {
                var opt = o; float value = Layout.Opt(pieceId, o.Key);
                if (o.Kind == OptKind.Switch)
                {
                    var (box, fill) = Kit.Box(parent, "Check", value != 0f ? Theme.C(t.accent) : Theme.C(t.raised), Theme.C(t.line2), 5); box.rectTransform.At(14, y + 6, 18, 18); box.raycastTarget = true;
                    Label(parent, t, o.Label, 42f, y, width - 56f, Theme.C(t.text));
                    bool state = value != 0f; var btn = box.gameObject.AddComponent<Button>(); btn.targetGraphic = fill;
                    btn.onClick.AddListener(() => { state = !state; fill.color = state ? Theme.C(t.accent) : Theme.C(t.raised); Layout.SetOpt(pieceId, opt.Key, state ? 1f : 0f); onChanged?.Invoke(); });
                }
                else if (o.Kind == OptKind.Choice)
                {
                    Label(parent, t, o.Label, 14f, y, lw, Theme.C(t.dim));
                    var (b, f) = Kit.Box(parent, "Choice", Theme.C(t.raised), Theme.C(t.line2), 7); b.rectTransform.At(sx, y + 2, sw + vw + 6f, 26); b.raycastTarget = true;
                    var tx = Kit.Text(b.rectTransform, "T", Name(opt, value), Fonts.Medium, 12.5f, Color.white); tx.alignment = TextAlignmentOptions.Center; tx.rectTransform.Fill();
                    var btn = b.gameObject.AddComponent<Button>(); btn.targetGraphic = f;
                    btn.onClick.AddListener(() => { float next = Layout.Opt(pieceId, opt.Key) + 1f; if (next > opt.Max) next = 0f; Layout.SetOpt(pieceId, opt.Key, next); tx.text = Name(opt, next); onChanged?.Invoke(); });
                }
                else
                {
                    Label(parent, t, o.Label, 14f, y, lw, Theme.C(t.dim));
                    var area = Kit.Node(parent, o.Key + "Slider").At(sx, y + 9, sw, 12);
                    var track = Kit.Panel(area, "Track", new Color(0f, 0f, 0f, 0.45f), 3); track.rectTransform.At(0, 3, sw, 6); track.raycastTarget = true;
                    var fillArea = Kit.Node(area, "FillArea").At(0, 3, sw, 6);
                    var fill = Kit.Panel(fillArea, "Fill", Theme.C(t.accent), 3); fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(0f, 1f); fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
                    var handleArea = Kit.Node(area, "HandleArea").At(6, 0, sw - 12f, 12);
                    var handle = Kit.Img(handleArea, "Handle", Kit.Circle(), Color.white, false); handle.rectTransform.anchorMin = handle.rectTransform.anchorMax = new Vector2(0f, 0.5f); handle.rectTransform.sizeDelta = new Vector2(12, 12);
                    var val = Kit.Text(parent, "Value", Show(opt, value), Fonts.Mono, 12f, Color.white); val.rectTransform.At(sx + sw + 8f, y, vw, Row); val.alignment = TextAlignmentOptions.MidlineLeft;
                    var sl = area.gameObject.AddComponent<Slider>();
                    sl.fillRect = fill.rectTransform; sl.handleRect = handle.rectTransform; sl.targetGraphic = handle; sl.direction = Slider.Direction.LeftToRight;
                    sl.minValue = o.Min; sl.maxValue = o.Max; sl.wholeNumbers = o.Kind == OptKind.Whole; sl.SetValueWithoutNotify(value);
                    sl.onValueChanged.AddListener(v => { v = opt.Fit(v); val.text = Show(opt, v); Layout.SetOpt(pieceId, opt.Key, v); onChanged?.Invoke(); });
                }
                y += Row;
            }
            return y;
        }

        private static void Label(RectTransform parent, ThemeData t, string text, float x, float y, float w, Color c)
        {
            var l = Kit.Text(parent, "Label", text, Fonts.Medium, 13f, c); l.rectTransform.At(x, y, w, Row); l.alignment = TextAlignmentOptions.MidlineLeft; l.overflowMode = TextOverflowModes.Ellipsis;
        }
        private static string Name(PieceOption o, float v) { int i = Mathf.RoundToInt(v); return o.Choices != null && i >= 0 && i < o.Choices.Length ? o.Choices[i] : i.ToString(); }
        private static string Show(PieceOption o, float v) => o.Kind == OptKind.Whole ? Mathf.RoundToInt(v).ToString() : o.Max <= 1f ? Mathf.RoundToInt(v * 100f) + "%" : v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
    }
}
