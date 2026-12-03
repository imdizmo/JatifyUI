using System.Collections.Generic;
using UnityEngine;

namespace Jatify.UI
{
    // The loaded character's layout, kept in its save as "jatify.layout" (LayoutData.Write), and its undo steps.
    // A string that doesn't read is left alone (defaults are used) until the player changes something.
    internal static class LayoutStore
    {
        internal const string Key = "jatify.layout";
        private const int UndoMax = 50;
        internal static LayoutData Data = new LayoutData();
        private static Dictionary<string, string> _into;   // the character data the next Save writes to
        private static readonly LinkedList<string> _undo = new LinkedList<string>();

        internal static void Load(Player p) { if (p != null) Load(p.m_customData); }

        internal static void Load(Dictionary<string, string> data)
        {
            _into = data; _undo.Clear(); Data = Fresh();
            if (data == null || !data.TryGetValue(Key, out var json) || string.IsNullOrEmpty(json)) return;
            var d = LayoutData.Read(json);
            if (d != null) Data = d; else Log.Info("layout: unreadable, using defaults");
        }

        internal static bool Into(Dictionary<string, string> data) => ReferenceEquals(_into, data);   // dev: is this the dictionary Save writes to?
        internal static void Backup(string key) { if (_into != null) _into[key] = Data.Write(); }
        internal static void Save() { if (_into != null) { _into[Key] = Data.Write(); Presets.Keep(); } }

        internal static bool Placed(string id) { var s = Get(id); return s != null && s.Placed; }
        internal static PieceState Get(string id) { foreach (var s in Data.pieces) if (s.id == id) return s; return null; }
        internal static void Set(PieceState s) { Remove(s.id); Data.pieces.Add(s); }
        internal static void Remove(string id) => Data.pieces.RemoveAll(s => s.id == id);
        internal static void Clear() => Data.pieces.Clear();
        // the default layout (Presets.Default): a copy each time, its states are changed in place
        private static LayoutData Fresh() => LayoutData.Read(Presets.Default) ?? new LayoutData();
        // a piece back to its default: its state in the default layout, or none (where its owner puts it)
        internal static void Revert(string id) { Remove(id); foreach (var s in Fresh().pieces) if (s.id == id) Data.pieces.Add(s); }
        // everything back to the defaults: places and options. Saved, and the UI built again: options only show after a rebuild (user)
        internal static void Reset() { Push(); Clear(); Data.pieces.AddRange(Fresh().pieces); Save(); Layout.Changed(); }

        // one undo step: the layout as it is now
        internal static void Push()
        {
            _undo.AddLast(Data.Write());
            if (_undo.Count > UndoMax) _undo.RemoveFirst();
        }

        internal static bool Undo()
        {
            if (_undo.Count == 0) return false;
            Data = LayoutData.Read(_undo.Last.Value) ?? new LayoutData(); _undo.RemoveLast();
            Layout.Changed();   // an undone option: what was built from it is built again
            return true;
        }
    }
}
