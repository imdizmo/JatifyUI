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
        internal PieceState Copy() => (PieceState)MemberwiseClone();
    }

    // Stored as plain text, not JsonUtility (it dropped the pieces list: Unity's serializer doesn't see the types of a
    // hot-reloaded assembly), and parsed field by field so a damaged or hand-edited string can only fail, never do more:
    // "v1|grid|gridSize|snapPieces" then one "|id,anchor,x,y,scale,alpha,order,off" per piece
    internal class LayoutData
    {
        public int v = 1;
        public List<PieceState> pieces = new List<PieceState>();
        public bool grid = true;
        public int gridSize = 16;
        public bool snapPieces = true;

        private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
        private static string F(float f) => f.ToString("0.##", Inv);

        internal string Write()
        {
            var sb = new System.Text.StringBuilder("v1|").Append(grid ? 1 : 0).Append('|').Append(gridSize).Append('|').Append(snapPieces ? 1 : 0);
            foreach (var s in pieces)
                sb.Append('|').Append(s.id).Append(',').Append(s.anchor).Append(',').Append(F(s.x)).Append(',').Append(F(s.y)).Append(',').Append(F(s.scale))
                  .Append(',').Append(F(s.alpha)).Append(',').Append(s.order).Append(',').Append(s.off ? 1 : 0);
            return sb.ToString();
        }

        // null when the text isn't a layout
        internal static LayoutData Read(string text)
        {
            var parts = text?.Split('|'); if (parts == null || parts.Length < 4 || parts[0] != "v1") return null;
            var d = new LayoutData { grid = parts[1] == "1", gridSize = int.TryParse(parts[2], out var g) ? Mathf.Clamp(g, 4, 128) : 16, snapPieces = parts[3] == "1" };
            for (int i = 4; i < parts.Length; i++)
            {
                var f = parts[i].Split(','); if (f.Length != 8 || f[0].Length == 0 || f[0].Length > 32) return null;
                bool ok = int.TryParse(f[1], out var a) & float.TryParse(f[2], System.Globalization.NumberStyles.Float, Inv, out var x) & float.TryParse(f[3], System.Globalization.NumberStyles.Float, Inv, out var y)
                        & float.TryParse(f[4], System.Globalization.NumberStyles.Float, Inv, out var sc) & float.TryParse(f[5], System.Globalization.NumberStyles.Float, Inv, out var al) & int.TryParse(f[6], out var o);
                if (!ok || a < 0 || a > 8 || float.IsNaN(x) || float.IsNaN(y) || float.IsInfinity(x) || float.IsInfinity(y)) return null;
                d.pieces.Add(new PieceState { id = f[0], anchor = a, x = Mathf.Clamp(x, -10000f, 10000f), y = Mathf.Clamp(y, -10000f, 10000f), scale = Mathf.Clamp(sc, 0.5f, 2f), alpha = Mathf.Clamp(al, 0.1f, 1f), order = o, off = f[7] == "1" });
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
