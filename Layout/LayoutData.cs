using System.Collections.Generic;
using UnityEngine;

namespace Jatify.UI
{
    // One piece's place in a layout: a screen anchor (0..8, row-major: 0 top-left .. 8 bottom-right) and the offset from the
    // canvas's anchor point to the piece's own one, in design pixels, y down. Kept per character (LayoutStore).
    internal class PieceState
    {
        public string id;
        public int anchor;
        public float x, y;
        public float scale = 1f;
        public float alpha = 1f;
        public int order;
        public bool off;
        // anchor -1: no place saved. The piece stays where its owner puts it; its size, opacity and options still apply.
        internal bool Placed => anchor >= 0;
        // a new place for the same piece: everything else it had comes along
        internal PieceState Keep(PieceState old) { if (old != null) { scale = old.scale; alpha = old.alpha; order = old.order; off = old.off; opts = new Dictionary<string, float>(old.opts); } return this; }
        // the piece's own options (Layout.Options declares them): only what differs from the default, key a-z0-9
        public Dictionary<string, float> opts = new Dictionary<string, float>();
        internal PieceState Copy() { var c = (PieceState)MemberwiseClone(); c.opts = new Dictionary<string, float>(opts); return c; }
    }

    // Stored as plain text, not JsonUtility (it dropped the pieces list: Unity's serializer doesn't see the types of a
    // hot-reloaded assembly), and parsed field by field so a damaged or hand-edited string can only fail, never do more:
    // "v2|grid|gridSize|snapPieces" then one "|id,anchor,x,y,scale,alpha,order,off[,key=value...]" per piece ("v1": no options)
    internal class LayoutData
    {
        public int v = 1;
        public List<PieceState> pieces = new List<PieceState>();
        public bool grid = true;
        public int gridSize = 16;
        public bool snapPieces = true;
        // the top row's entries in the player's order, by name; one not listed goes last. Written as one "tabs:a;b;c" part.
        public List<string> tabOrder = new List<string>();
        public int style = -1;   // the window style: -1 follows the look, 0 Compact, 1 Roomy. Written as a "style:0" part.

        private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
        private static string F(float f) => f.ToString("0.##", Inv);

        internal string Write()
        {
            var sb = new System.Text.StringBuilder("v2|").Append(grid ? 1 : 0).Append('|').Append(gridSize).Append('|').Append(snapPieces ? 1 : 0);
            foreach (var s in pieces)
            {
                sb.Append('|').Append(s.id).Append(',').Append(s.anchor).Append(',').Append(F(s.x)).Append(',').Append(F(s.y)).Append(',').Append(F(s.scale))
                  .Append(',').Append(F(s.alpha)).Append(',').Append(s.order).Append(',').Append(s.off ? 1 : 0);
                foreach (var kv in s.opts) sb.Append(',').Append(kv.Key).Append('=').Append(F(kv.Value));
            }
            if (style >= 0) sb.Append("|style:").Append(style);
            if (tabOrder.Count > 0) sb.Append("|tabs:").Append(string.Join(";", tabOrder));
            return sb.ToString();
        }

        internal const int MaxOpts = 32;
        internal static bool NameOk(string k) { if (k.Length == 0 || k.Length > 40) return false; foreach (var c in k) if (!(char.IsLetterOrDigit(c) || c == ' ' || c == '_' || c == '.' || c == '-')) return false; return true; }
        private static bool KeyOk(string k) { if (k.Length == 0 || k.Length > 24) return false; foreach (var c in k) if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9')) return false; return true; }
        // null when the text isn't a layout
        internal static LayoutData Read(string text)
        {
            var parts = text?.Split('|'); if (parts == null || parts.Length < 4 || parts[0] != "v1" && parts[0] != "v2") return null;
            bool v2 = parts[0] == "v2";
            var d = new LayoutData { grid = parts[1] == "1", gridSize = int.TryParse(parts[2], out var g) ? Mathf.Clamp(g, 4, 128) : 16, snapPieces = parts[3] == "1" };
            for (int i = 4; i < parts.Length; i++)
            {
                if (v2 && parts[i].StartsWith("style:")) { if (parts[i] != "style:0" && parts[i] != "style:1") return null; d.style = parts[i][6] - '0'; continue; }
                if (v2 && parts[i].StartsWith("tabs:"))
                {
                    var names = parts[i].Substring(5).Split(';'); if (names.Length > MaxOpts) return null;
                    foreach (var name in names) { if (!NameOk(name)) return null; d.tabOrder.Add(name); }
                    continue;
                }
                var f = parts[i].Split(','); if (f.Length < 8 || f.Length > 8 + MaxOpts || !v2 && f.Length != 8 || f[0].Length == 0 || f[0].Length > 32) return null;
                bool ok = int.TryParse(f[1], out var a) & float.TryParse(f[2], System.Globalization.NumberStyles.Float, Inv, out var x) & float.TryParse(f[3], System.Globalization.NumberStyles.Float, Inv, out var y)
                        & float.TryParse(f[4], System.Globalization.NumberStyles.Float, Inv, out var sc) & float.TryParse(f[5], System.Globalization.NumberStyles.Float, Inv, out var al) & int.TryParse(f[6], out var o);
                if (!ok || a < (v2 ? -1 : 0) || a > 8 || float.IsNaN(x) || float.IsNaN(y) || float.IsInfinity(x) || float.IsInfinity(y)) return null;
                var st = new PieceState { id = f[0], anchor = a, x = Mathf.Clamp(x, -10000f, 10000f), y = Mathf.Clamp(y, -10000f, 10000f), scale = Mathf.Clamp(sc, 0.5f, 2f), alpha = Mathf.Clamp(al, 0.1f, 1f), order = o, off = f[7] == "1" };
                for (int k = 8; k < f.Length; k++)
                {
                    int eq = f[k].IndexOf('='); if (eq < 1 || !KeyOk(f[k].Substring(0, eq))) return null;
                    if (!float.TryParse(f[k].Substring(eq + 1), System.Globalization.NumberStyles.Float, Inv, out var val) || float.IsNaN(val) || float.IsInfinity(val)) return null;
                    st.opts[f[k].Substring(0, eq)] = val;
                }
                d.pieces.Add(st);
            }
            return d;
        }
    }

    internal static class Anchors
    {
        private static Vector2 Point(int anchor, Vector2 size) => new Vector2(anchor % 3 * 0.5f * size.x, anchor / 3 * 0.5f * size.y);

        // the anchor by the third of the canvas the piece's centre is in, so a piece at the bottom right stays there on any screen
        internal static PieceState From(string id, Rect design, Vector2 canvas)
        {
            var c = design.center;
            int col = Mathf.Clamp((int)(c.x / (canvas.x / 3f)), 0, 2), row = Mathf.Clamp((int)(c.y / (canvas.y / 3f)), 0, 2);
            int a = row * 3 + col;
            var off = design.position + Point(a, design.size) - Point(a, canvas);
            return new PieceState { id = id, anchor = a, x = off.x, y = off.y };
        }

        internal static Vector2 TopLeft(PieceState s, Vector2 size, Vector2 canvas) =>
            Point(s.anchor, canvas) + new Vector2(s.x, s.y) - Point(s.anchor, size);
    }
}
