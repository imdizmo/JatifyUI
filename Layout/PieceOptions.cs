using System;
using System.Collections.Generic;
using UnityEngine;

namespace Jatify.UI
{
    internal enum OptKind { Switch, Whole, Slide, Choice }

    // One option a Layout piece offers (Layout.Options). Every value is a float: a switch is 0 or 1, a choice its index.
    internal sealed class PieceOption
    {
        internal string Key, Label; internal OptKind Kind; internal float Def, Min, Max; internal string[] Choices;
        internal static PieceOption Switch(string key, string label, bool def) => new PieceOption { Key = key, Label = label, Kind = OptKind.Switch, Def = def ? 1f : 0f, Min = 0f, Max = 1f };
        internal static PieceOption Whole(string key, string label, int def, int min, int max) => new PieceOption { Key = key, Label = label, Kind = OptKind.Whole, Def = def, Min = min, Max = max };
        internal static PieceOption Slide(string key, string label, float def, float min, float max) => new PieceOption { Key = key, Label = label, Kind = OptKind.Slide, Def = def, Min = min, Max = max };
        internal static PieceOption Choice(string key, string label, int def, params string[] choices) => new PieceOption { Key = key, Label = label, Kind = OptKind.Choice, Def = def, Min = 0f, Max = Mathf.Max(0, choices.Length - 1), Choices = choices };
        // a value as this option keeps it: inside its limits, whole where the kind is; anything unreadable is the default
        internal float Fit(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return Def;
            v = Mathf.Clamp(v, Min, Max);
            return Kind == OptKind.Slide ? v : Mathf.Round(v);
        }
    }

    // A piece's own options: declared by the piece, kept per character in its PieceState (only what differs from the default).
    internal static partial class Layout
    {
        private static readonly Dictionary<string, PieceOption[]> _options = new Dictionary<string, PieceOption[]>();
        private static readonly PieceOption[] NoOptions = new PieceOption[0];

        // a piece's name on its mover and in the lists, for pieces that are not in Labels (bars, other mods' bars)
        internal static void Name(string id, string label) { if (string.IsNullOrEmpty(label)) return; Labels[id] = label; if (_byId.TryGetValue(id, out var p)) p.Label = label; }
        internal static bool Known(string id) => Labels.ContainsKey(id) || _byId.ContainsKey(id);
        // a piece that is gone for good (another mod took its bar back): its name, options and registration
        internal static void Forget(string id) { LayoutMode.Forget(id); Labels.Remove(id); _options.Remove(id); if (_byId.TryGetValue(id, out var p)) { _byId.Remove(id); _list.Remove(p); } }
        internal static void Options(string id, params PieceOption[] options) { if (options == null || options.Length == 0) _options.Remove(id); else _options[id] = options; }
        internal static IReadOnlyList<PieceOption> OptionsOf(string id) => _options.TryGetValue(id, out var o) ? o : NoOptions;
        private static PieceOption Find(string id, string key) { var l = OptionsOf(id); for (int i = 0; i < l.Count; i++) if (l[i].Key == key) return l[i]; return null; }   // read every frame: no enumerator

        internal static float Opt(string id, string key)
        {
            var o = Find(id, key); if (o == null) return 0f;
            var s = LayoutStore.Get(id);
            return s != null && s.opts.TryGetValue(key, out var v) ? o.Fit(v) : o.Def;
        }
        internal static bool On(string id, string key) => Opt(id, key) != 0f;
        internal static bool Has(string id, string key) { var o = OptionsOf(id); for (int i = 0; i < o.Count; i++) if (o[i].Key == key) return true; return false; }

        internal static void SetOpt(string id, string key, float value)
        {
            var o = Find(id, key); if (o == null) return;
            value = o.Fit(value);
            var s = LayoutStore.Get(id);
            if (s == null)
            {   // nothing saved for it yet
                if (value == o.Def) return;
                s = new PieceState { id = id, anchor = -1 };   // its options only: the piece stays where its owner puts it
                LayoutMode.Step(); LayoutStore.Set(s);
            }
            else LayoutMode.Step();
            if (value == o.Def) s.opts.Remove(key); else s.opts[key] = value;
            LayoutStore.Save(); Changed();
        }

        internal static void ResetOpts(string id)
        {
            var s = LayoutStore.Get(id); if (s == null || s.opts.Count == 0) return;
            LayoutMode.Step(); s.opts.Clear(); LayoutStore.Save(); Changed();
        }

        // a changed option or setting shows at once: the UI is built again a moment after the last change (a slider drag is many)
        private static float _rebuildAt = -1f;
        // dev: was a rebuild waiting? (and it no longer is)
        internal static bool TakeRebuild() { bool was = _rebuildAt > 0f; _rebuildAt = -1f; return was; }
        internal static void Changed() => _rebuildAt = Time.unscaledTime + 0.25f;
        internal static void TickRebuild() { if (_rebuildAt > 0f && Time.unscaledTime >= _rebuildAt && !Input.GetMouseButton(0)) { _rebuildAt = -1f; Plugin.Instance.Rebuild(); } }
    }
}
