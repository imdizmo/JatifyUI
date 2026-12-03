using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace Jatify.UI
{
    // Ready-made setups, and a setup as text to pass to someone else. A preset holds options only (no places): every piece
    // goes back to where its owner puts it. Loading or importing is one undo step and never touches the bag.
    internal static class Presets
    {
        internal static readonly string[] Names = { "Minimal", "Classic" };
        private const string Prefix = "JUI1:"; private const int MaxLength = 64 * 1024;

        // Classic: the Roomy single panel, framed and panelled HUD parts, every slot shown.
        private const string Classic = "v2|1|16|1|style:1"
            + "|hotbar,-1,0,0,1,1,0,0,hideempty=0|tools,-1,0,0,1,1,0,0,heldonly=0,hideempty=0,tile=1|food,-1,0,0,1,1,0,0,tile=1,hideempty=0|meads,-1,0,0,1,1,0,0,tile=1,hideempty=0"
            + "|quiver,-1,0,0,1,1,0,0,tile=1,hideempty=0|pov-arrows,-1,0,0,1,1,0,0,tile=1,hideempty=0"
            + "|minimap,-1,0,0,1,1,0,0,size=174,coords=1,clock=1,wind=1|nameplates,-1,0,0,1,1,0,0,framed=1"
            + "|vitals,-1,0,0,1,1,0,0,labels=1|food-pips,-1,0,0,1,1,0,0,time=1|held,-1,0,0,1,1,0,0,show=1|hints-left,-1,0,0,1,1,0,0,show=1|hints-right,-1,0,0,1,1,0,0,show=1|key-bar,-1,0,0,1,1,0,0,show=1";
        // The default layout (the user's own arrangement, 2026-12-03): the health block just over the hotbar, the held item's
        // name over it, the food icons at its left. A new character starts with it; Reset all and a piece's Reset go back to it.
        internal const string Default = "v2|1|16|1|style:0"
            + "|hints-left,6,16,-93,1,1,0,0|vitals,7,0,-80,1,1,0,0|held,7,0,-174,1,1,0,0|key-bar,7,0,-232,1,1,0,0|food-pips,7,-273.42,-176,1,1,0,0,size=36.71";
        private const string Minimal = Default;

        // Once per character, when the update that made Classic a preset first loads it (data: its save's custom data, already
        // loaded into LayoutStore). A Classic character gets the Classic preset; a layout it saved while trying the Minimal
        // look is kept under OldKey, not applied. A Minimal character keeps its layout as it is. False: already done.
        internal const string Mark = "jatify.ui2", OldKey = "jatify.layout.old";
        internal static bool Migrate(Dictionary<string, string> data, bool classic)
        {
            if (data == null || data.ContainsKey(Mark)) return false;
            if (classic)
            {
                if (data.TryGetValue(LayoutStore.Key, out var old) && !string.IsNullOrEmpty(old)) data[OldKey] = old;
                LayoutStore.Data = LayoutData.Read(Classic) ?? new LayoutData();
            }
            Seed(classic); LayoutStore.Save();
            data[Mark] = "1";
            return true;
        }

        // What the player had set in the old settings carries into the first layout, so nothing they chose is lost: those
        // settings are now options of the pieces. Panels, the minimap card and the compass band were Classic-only.
        private static void Opt(string id, string key, float v) { var s = LayoutStore.Get(id); if (s == null) { s = new PieceState { id = id, anchor = -1 }; LayoutStore.Set(s); } s.opts[key] = v; }
        private static void Seed(bool classic)
        {
            bool On(BepInEx.Configuration.ConfigEntry<bool> e) => e != null && e.Value;
            if (On(Cfg.BuffFrames)) { Opt("buffs", "frame", 1f); Opt("debuffs", "frame", 1f); }
            if (classic && On(Cfg.MinimapPanel)) Opt("minimap", "card", 1f);
            if (classic && Cfg.CompassMinimal != null && !Cfg.CompassMinimal.Value) { Opt("compass", "band", 1f); Opt("compass", "width", 580f); }
            if (classic && On(Cfg.SlotBackdrops)) foreach (var id in new[] { "hotbar", "tools", "food", "meads", "quiver", "pov-arrows" }) Opt(id, "panel", 1f);
            if (On(Cfg.PowerPanel)) Opt("power", "panel", 1f);
            if (classic && Cfg.Hints != null && !Cfg.Hints.Value) foreach (var id in new[] { "hints-left", "hints-right", "key-bar" }) Opt(id, "show", 0f);
            EnemyBars.Seed(Opt);
        }

        // the layout a preset or a pasted one replaces: kept in the save, should the player quit before undoing
        internal const string BeforeKey = "jatify.layout.before";
        internal static void Load(string name)
        {
            var d = LayoutData.Read(name == "Classic" ? Classic : name == "Minimal" ? Minimal : null); if (d == null) return;
            var now = LayoutStore.Data; d.grid = now.grid; d.gridSize = now.gridSize; d.snapPieces = now.snapPieces;
            Apply(d);
        }

        private static void Apply(LayoutData d)
        {
            LayoutStore.Push(); LayoutStore.Backup(BeforeKey); LayoutStore.Data = d; LayoutStore.Save();
            Layout.ReapplyAll(); Layout.Changed();
        }

        // Each character's layout is also kept as a small file beside theme.json (the character's name, then the layout as
        // Export writes it), so another character on this installation can copy it without reading its save.
        internal static string Folder => Path.Combine(BepInEx.Paths.ConfigPath, "jatify.ui", "layouts");
        internal static string FileOf(Player p)
        {
            string f = p != null && Game.instance != null ? Game.instance.GetPlayerProfile()?.GetFilename() : null; if (string.IsNullOrEmpty(f)) return null;
            foreach (var c in Path.GetInvalidFileNameChars()) f = f.Replace(c, '_');
            return Path.Combine(Folder, f + ".txt");
        }
        private static string _kept; private static bool _dirty; private static float _dirtyAt;
        // a save only marks it; the file is written once the layout has been quiet for a second (a slider drag saves every step)
        internal static void Keep() { _dirty = true; _dirtyAt = Time.unscaledTime; }
        internal static void Tick() { if (_dirty && Time.unscaledTime - _dirtyAt > 1f) Flush(); }
        internal static void Flush()
        {
            _dirty = false;
            var p = Player.m_localPlayer; if (p == null || !LayoutStore.Into(p.m_customData)) return;
            try
            {
                string file = FileOf(p); if (file == null) return;
                string text = p.GetPlayerName() + "\n" + Export(); if (text == _kept) return;
                Directory.CreateDirectory(Folder); File.WriteAllText(file, text); _kept = text;
            }
            catch (Exception e) { Log.Info("layout file not written: " + e.Message); }
        }
        // the other characters with a kept layout, at most eight
        internal static List<(string name, string file)> Characters()
        {
            var list = new List<(string, string)>(); string mine = FileOf(Player.m_localPlayer);
            try
            {
                if (Directory.Exists(Folder))
                    foreach (var f in Directory.GetFiles(Folder, "*.txt"))
                    {
                        if (f == mine || list.Count >= 8) continue;
                        using (var r = new StreamReader(f)) { string n = r.ReadLine(); if (!string.IsNullOrWhiteSpace(n)) list.Add((n.Length > 24 ? n.Substring(0, 24) : n, f)); }
                    }
            }
            catch (Exception) { }
            return list;
        }
        internal static bool CopyFrom(string file, out string why)
        {
            why = null;
            try
            {
                if (new FileInfo(file).Length <= 2 * MaxLength) { var parts = File.ReadAllText(file).Split(new[] { '\n' }, 2); if (parts.Length == 2) return Import(parts[1], out why); }
            }
            catch (Exception) { }
            why = "That character's layout could not be read."; return false;
        }

        internal static string Export()
        {
            // the length of the text goes first: a string cut short in a chat must not import as a shorter, valid-looking layout
            string body = LayoutStore.Data.Write(); var raw = Encoding.UTF8.GetBytes(body.Length + "\n" + body);
            using (var ms = new MemoryStream())
            {
                using (var z = new DeflateStream(ms, CompressionMode.Compress, true)) z.Write(raw, 0, raw.Length);
                return Prefix + Convert.ToBase64String(ms.ToArray());
            }
        }

        // false with the reason in plain words; the layout is untouched then
        internal static bool Import(string text, out string why)
        {
            why = null; text = text?.Trim() ?? "";
            if (text.Length > MaxLength) { why = "That text is too long to be a layout."; return false; }
            if (!text.StartsWith("JUI")) { why = "That is not a Jatify UI layout."; return false; }
            if (!text.StartsWith(Prefix)) { why = "That layout was made by a newer Jatify UI."; return false; }
            LayoutData d = null;
            try
            {
                var packed = Convert.FromBase64String(text.Substring(Prefix.Length));
                using (var z = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress))
                using (var outp = new MemoryStream())
                {
                    var buf = new byte[4096]; int n;
                    // a layout is a few kilobytes: anything unpacking to more is not one
                    while ((n = z.Read(buf, 0, buf.Length)) > 0) { outp.Write(buf, 0, n); if (outp.Length > MaxLength) { why = "That text is too long to be a layout."; return false; } }
                    string all = Encoding.UTF8.GetString(outp.ToArray()); int nl = all.IndexOf('\n');
                    if (nl > 0 && int.TryParse(all.Substring(0, nl), out var len) && all.Length - nl - 1 == len) d = LayoutData.Read(all.Substring(nl + 1));
                }
            }
            catch (Exception) { d = null; }
            if (d == null) { why = "That layout is damaged or incomplete."; return false; }
            Apply(d);
            return true;
        }
    }
}
