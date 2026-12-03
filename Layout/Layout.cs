using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jatify.UI
{
    internal sealed class LayoutPiece
    {
        internal string Id, Label;
        internal RectTransform Rt;
        internal RectTransform Mover;     // windows: what Layout moves and scales (Rt is what is measured: the visible panel)
        internal RectTransform Holder;    // HUD pieces: the transparent node Layout moves, scales and fades (the owner keeps its piece)
        internal Rect Default;            // where its owner puts it, in design pixels (top-left, y down), at BaseScale
        internal float BaseScale = 1f;
        internal bool Always;             // Layout mode shows its mover even while the piece itself is not on screen (a named box where it will be)
        internal CanvasGroup Group;       // Layout's own, for opacity and "off" (none when the owner fades it: Layout.Alpha)
        internal bool OwnFade;
    }

    // Layout mode's pieces. Owners place their piece as always (that is the default layout), then call Apply, which moves,
    // scales and fades it only if the loaded character has a saved place for it (LayoutStore).
    //  - HUD pieces (Jatify's canvas) get a holder: a node filling the piece's parent, put between them once. Layout transforms
    //    the holder, so the owner's own moves and fades (slide-ins) still work inside it, and nothing runs per frame.
    //  - Windows Valheim owns (inventory, crafting, boss bar) are placed by their owner every frame: Apply then places them
    //    directly (holder: false), and an owner that fades the window itself multiplies in Alpha(id) (ownFade: true).
    internal static partial class Layout
    {
        private static readonly Dictionary<string, LayoutPiece> _byId = new Dictionary<string, LayoutPiece>();
        private static readonly List<LayoutPiece> _list = new List<LayoutPiece>();
        private static readonly List<CanvasGroup> _added = new List<CanvasGroup>();   // on Valheim's objects: removed on unload
        internal static IReadOnlyList<LayoutPiece> Pieces => _list;
        internal static long CostTicks;   // dev: time spent in Apply

        private static readonly Dictionary<string, string> Labels = new Dictionary<string, string>
        {
            ["vitals"] = "Health and stamina", ["hotbar"] = "Hotbar", ["food"] = "Food slots", ["meads"] = "Meads", ["power"] = "Forsaken power",
            ["abilities"] = "Abilities", ["tools"] = "Tools (Alt)", ["buffs"] = "Buffs", ["compass"] = "Compass", ["minimap"] = "Minimap",
            ["boss"] = "Boss bar", ["mount"] = "Mount", ["raid"] = "Raid banner", ["notices"] = "Messages", ["tracker"] = "Achievement tracker",
            ["banners"] = "Achievement banners", ["inventory"] = "Bag", ["character"] = "Character", ["crafting"] = "Crafting",
            ["pages"] = "Pages", ["tabs"] = "Tab row", ["chest"] = "Chest", ["build"] = "Build menu",
            ["pov-level"] = "Level (Path of Valheiman)", ["debuffs"] = "Debuffs", ["food-pips"] = "Food buffs", ["nameplates"] = "Nameplates",
            ["hints-left"] = "Key hints, left", ["hints-right"] = "Key hints, right", ["key-bar"] = "Inventory keys", ["held"] = "Held item's name",
            ["save"] = "Saving notice", ["hover"] = "Hover text", ["flags"] = "Cheat flags", ["stagger"] = "Stagger bar", ["piece-health"] = "Piece health",
            ["action"] = "Action progress", ["ship"] = "Ship controls", ["chat"] = "Chat",
            ["quiver"] = "Quiver", ["pov-arrows"] = "Arrows (Path of Valheiman)",
        };

        internal static Vector2 Canvas => Root.Canvas != null ? ((RectTransform)Root.Canvas.transform).rect.size : new Vector2(1920f, 1080f);

        private static readonly Vector3[] _c = new Vector3[4];
        // a rect on any screen-space canvas in Jatify's design pixels: top-left origin, y down
        internal static Rect Design(RectTransform rt)
        {
            var cv = (RectTransform)Root.Canvas.transform; var size = Canvas;
            rt.GetWorldCorners(_c);
            Vector3 a = cv.InverseTransformPoint(_c[1]), b = cv.InverseTransformPoint(_c[3]);
            return new Rect(a.x + size.x / 2f, size.y / 2f - a.y, b.x - a.x, a.y - b.y);
        }

        // the owner has just placed rt where it goes by default (built it, or moved it: meads after the hotbar's end, a window)
        // mover (windows only): moved and scaled instead of rt, which is measured; its scale must be back at baseScale before the owner places it
        internal static void Apply(string id, RectTransform rt, float baseScale = 1f, bool holder = true, bool ownFade = false, RectTransform mover = null, bool always = false)
        {
            if (rt == null || Root.Canvas == null || !Cfg.Minimal) return;   // Layout mode arranges the Minimal look
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            if (!_byId.TryGetValue(id, out var p)) { p = new LayoutPiece { Id = id, Label = Labels.TryGetValue(id, out var l) ? l : id }; _byId[id] = p; _list.Add(p); }
            if (p.Rt != rt) { p.Rt = rt; p.Holder = null; p.Group = null; }
            p.BaseScale = baseScale; p.OwnFade = ownFade; p.Always |= always; p.Mover = holder ? null : mover ?? rt;
            if (holder && p.Holder == null) p.Holder = Wrap(rt);
            Place(p, true);
            CostTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
        }

        // the state changed (Layout mode, undo, a reset): put the piece where it now belongs
        internal static void Reapply(string id) { if (_byId.TryGetValue(id, out var p) && p.Rt != null && Root.Canvas != null) Place(p, false); }
        // front / back: pieces sharing a parent keep their saved order (higher draws over lower)
        internal static void ReapplyAll()
        {
            _list.Sort((a, b) => (LayoutStore.Get(a.Id)?.order ?? 0).CompareTo(LayoutStore.Get(b.Id)?.order ?? 0));
            foreach (var p in _list) { Reapply(p.Id); var s = LayoutStore.Get(p.Id); var n = Node(p); if (s != null && n != null && s.order != 0) { if (s.order > 0) n.SetAsLastSibling(); else n.SetAsFirstSibling(); } }
        }

        // what Layout moves for a piece: its holder, the window, or the piece itself
        internal static RectTransform Node(LayoutPiece p) => p.Holder != null ? p.Holder : p.Mover != null ? p.Mover : p.Rt;
        internal static IEnumerable<LayoutPiece> Siblings(LayoutPiece p)
        {
            var n = Node(p); if (n == null) yield break;
            foreach (var o in _list) { if (o == p) continue; var on = Node(o); if (on != null && on.parent == n.parent) yield return o; }
        }

        // Layout mode: a stand-in for a piece that is often absent (boss bar, mount, buffs, food), shown while it is on. Kept by
        // id, so a piece that hasn't shown yet (no boss so far) can still be placed through its sample
        private static readonly Dictionary<string, Action<bool>> _samples = new Dictionary<string, Action<bool>>();
        internal static void SampleFor(string id, Action<bool> sample) => _samples[id] = sample;
        internal static void Samples(bool on) { foreach (var s in _samples.Values) { try { s(on); } catch (Exception e) { Log.Warn("layout sample: " + e.Message); } } }

        // for owners that fade their piece themselves (ownFade): multiply this in
        internal static float Alpha(string id) { if (LayoutMode.On && LayoutMode.Hidden.Contains(id)) return 0f; var s = LayoutStore.Get(id); return Ghost(s == null ? 1f : s.off ? 0f : s.alpha); }

        // Layout mode: every piece shows at least faintly, hidden or not, so it can always be found
        private static float Ghost(float a) => LayoutMode.On ? Mathf.Max(a, 0.35f) : a;

        // a placed piece's root is done with: its holder goes with it (each skill and biome banner left an empty one behind)
        internal static void Drop(RectTransform rt)
        {
            if (rt == null) return;
            var h = rt.parent;
            UnityEngine.Object.Destroy(h != null && h.name == "jatify-place-" + rt.name ? h.gameObject : rt.gameObject);
        }

        private static RectTransform Wrap(RectTransform rt)
        {
            var h = Kit.Node(rt.parent, "jatify-place-" + rt.name);
            h.anchorMin = Vector2.zero; h.anchorMax = Vector2.one; h.offsetMin = h.offsetMax = Vector2.zero; h.pivot = new Vector2(0.5f, 0.5f);
            h.SetSiblingIndex(rt.GetSiblingIndex()); rt.SetParent(h, false);   // fills the same parent: the piece's anchoring is unchanged
            return h;
        }

        // owner: the owner just placed it (Default is measured again; direct pieces carry no override of ours at that point)
        private static void Place(LayoutPiece p, bool owner)
        {
            var s = LayoutStore.Get(p.Id); var rt = p.Rt;
            if (p.Holder != null)
            {
                var h = p.Holder; h.localScale = Vector3.one; h.anchoredPosition = Vector2.zero;
                p.Default = Design(rt);
                if (s == null) { Fade(p, h, null); return; }
                h.localScale = new Vector3(s.scale, s.scale, 1f);
                // scaled but never placed: its top-left stays where its owner put it (the holder scales about its centre)
                if (s.Placed) Move(h, rt, Target(s, Design(rt).size)); else Move(h, rt, p.Default.position);
                Fade(p, h, s);
                return;
            }
            var m = p.Mover ?? rt;
            Scale(m, p.BaseScale);
            if (owner) p.Default = Design(rt);
            if (s == null) { if (!owner) Move(m, rt, p.Default.position); Fade(p, m, null); return; }
            Scale(m, p.BaseScale * s.scale);
            if (s.Placed) Move(m, rt, Target(s, Design(rt).size)); else if (!owner) Move(m, rt, p.Default.position);
            Fade(p, m, s);
        }

        // the saved place, pulled on screen by any overflow (the saved state stays: it comes back when the screen is big enough)
        private static Vector2 Target(PieceState s, Vector2 size)
        {
            var cv = Canvas; var tl = Anchors.TopLeft(s, size, cv);
            tl.x = Mathf.Clamp(tl.x, 0f, Mathf.Max(0f, cv.x - size.x)); tl.y = Mathf.Clamp(tl.y, 0f, Mathf.Max(0f, cv.y - size.y));
            return tl;
        }

        private static void Scale(RectTransform rt, float k) { if (Mathf.Abs(rt.localScale.x - k) > 0.0001f) rt.localScale = new Vector3(k, k, 1f); }

        // moves `mover` so that `piece`'s design top-left lands on topLeft
        private static void Move(RectTransform mover, RectTransform piece, Vector2 topLeft)
        {
            var delta = topLeft - Design(piece).position;
            if (delta.sqrMagnitude < 0.0001f) return;
            mover.position += ((RectTransform)Root.Canvas.transform).TransformVector(new Vector3(delta.x, -delta.y, 0f));
        }

        private static void Fade(LayoutPiece p, RectTransform on, PieceState s)
        {
            bool view = LayoutMode.On && LayoutMode.Hidden.Contains(p.Id);   // out of view while arranging (the list's switch)
            if (p.OwnFade || s == null && p.Group == null && !view) return;
            if (p.Group == null)
            {
                p.Group = on.GetComponent<CanvasGroup>();
                if (p.Group == null) { p.Group = on.gameObject.AddComponent<CanvasGroup>(); if (p.Holder == null) _added.Add(p.Group); }
            }
            float a = view ? 0f : Ghost(s == null ? 1f : s.off ? 0f : s.alpha);
            if (!Mathf.Approximately(p.Group.alpha, a)) p.Group.alpha = a;
            bool hit = !view && (s == null || !s.off || LayoutMode.On); if (p.Group.blocksRaycasts != hit) p.Group.blocksRaycasts = hit;
        }

        // unload: the CanvasGroups we put on Valheim's objects go (our holders go with Jatify's canvas)
        internal static void Unload() { foreach (var g in _added) if (g != null) UnityEngine.Object.Destroy(g); _added.Clear(); _byId.Clear(); _list.Clear(); _samples.Clear(); _options.Clear(); }
    }
}
