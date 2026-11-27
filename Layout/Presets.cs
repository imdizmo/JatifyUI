using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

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
            + "|hotbar,-1,0,0,1,1,0,0,panel=1,hideempty=0|tools,-1,0,0,1,1,0,0,panel=1,heldonly=0,hideempty=0,tile=1|food,-1,0,0,1,1,0,0,panel=1,tile=1,hideempty=0|meads,-1,0,0,1,1,0,0,panel=1,tile=1,hideempty=0"
            + "|quiver,-1,0,0,1,1,0,0,panel=1,tile=1,hideempty=0|pov-arrows,-1,0,0,1,1,0,0,panel=1,tile=1,hideempty=0"
            + "|buffs,-1,0,0,1,1,0,0,frame=1|debuffs,-1,0,0,1,1,0,0,frame=1|minimap,-1,0,0,1,1,0,0,size=174,full=1,card=1|compass,-1,0,0,1,1,0,0,width=580,band=1"
            + "|nameplates,-1,0,0,1,1,0,0,framed=1";
        private const string Minimal = "v2|1|16|1|style:0";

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
                LayoutStore.Data = LayoutData.Read(Classic) ?? new LayoutData(); LayoutStore.Save();
            }
            data[Mark] = "1";
            return true;
        }

        internal static void Load(string name)
        {
            var d = LayoutData.Read(name == "Classic" ? Classic : name == "Minimal" ? Minimal : null); if (d == null) return;
            var now = LayoutStore.Data; d.grid = now.grid; d.gridSize = now.gridSize; d.snapPieces = now.snapPieces;
            Apply(d);
        }

        private static void Apply(LayoutData d)
        {
            LayoutStore.Push(); LayoutStore.Data = d; LayoutStore.Save();
            Layout.ReapplyAll(); Layout.Changed();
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
