using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jatify.UI
{
    // Another mod works with chests (Stock.Others): Jatify UI's own chest crafting, chest building and Automation step aside
    // for it. Said once per such mod, in a window like What's new (user): those features are that mod's now, we only fit our
    // look around them, so problems with them go to its author. Which mods were told is kept in the config.
    internal static class TakenOver
    {
        private static bool _checked; private static RectTransform _root; private static BepInEx.Configuration.ConfigEntry<string> _seen;

        internal static void Tick()
        {
            if (_checked || Root.Canvas == null || !Epic.Started) return;   // every plugin has loaded
            _checked = true;
            var guid = Stock.OtherGuid; if (guid == null) return;
            _seen = Plugin.Instance.Config.Bind("Notices", "TakenOverSeen", "", "Mods Jatify UI has already told you take over its chest features (the notice shows once for each).");
            if (System.Array.IndexOf(_seen.Value.Split(','), guid) >= 0) return;
            Show(guid);
        }

        private static void Show(string guid)
        {
            var t = Plugin.Instance.ThemeData;
            string name = BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(guid, out var info) && !string.IsNullOrEmpty(info.Metadata.Name) ? info.Metadata.Name : guid;
            _root = Kit.Node(Root.Canvas.transform, "jatify-takenover").Fill();
            var cv = _root.gameObject.AddComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 32001; _root.gameObject.AddComponent<GraphicRaycaster>();   // under What's new and the warnings
            var dim = _root.gameObject.AddComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.6f);
            var (box, fill) = Kit.Box(_root, "Box", Theme.C(t.glass), Theme.C(t.accent), 14);
            fill.color = new Color(fill.color.r, fill.color.g, fill.color.b, Mathf.Max(fill.color.a, 0.97f));
            var b = box.rectTransform; b.anchorMin = b.anchorMax = b.pivot = new Vector2(0.5f, 0.5f);
            Knots.DialogTop(b, 16f, Theme.C(t.accent));
            var title = Kit.Text(b, "Title", "Handled by another mod", Fonts.Norse, 26f, Theme.C(t.text)); title.alignment = TextAlignmentOptions.Center; title.rectTransform.At(0, 40, 600, 36);
            string dimHex = ColorUtility.ToHtmlStringRGB(Theme.C(t.dim));
            var body = $"<b>{name}</b> is installed and works with chests, so Jatify UI leaves these to it and switches its own off:"
                + $"\n\n<color=#{dimHex}>•  Crafting and building from nearby chests\n•  Stations that top themselves up (Automation, and its tile in the inventory)\n•  The \"Used for crafting\" switch on chests</color>"
                + $"\n\nJatify UI only fits its look around them. It does not decide how they work, so if one of them misbehaves, please report it to the author of <b>{name}</b>, not to Jatify UI."
                + $"\n\n<color=#{dimHex}>Your Jatify UI settings are kept and come back if {name} is removed. This is shown once.</color>";
            var tx = Kit.Text(b, "Body", body, Fonts.Medium, 15f, Theme.C(t.text)); tx.richText = true; tx.textWrappingMode = TextWrappingModes.Normal; tx.alignment = TextAlignmentOptions.TopLeft; tx.lineSpacing = 6f;
            float th = tx.GetPreferredValues(body, 536f, 0f).y; tx.rectTransform.At(32, 92, 536, th);
            float bh = 92f + th + 28f;
            var ok = Kit.Panel(b, "Ok", Theme.C(t.raised2), 9); ok.rectTransform.At(200, bh, 200, 42); ok.raycastTarget = true;
            var ot = Kit.Text(ok.rectTransform, "T", "Got it", Fonts.Bold, 15f, Color.white); ot.alignment = TextAlignmentOptions.Center; ot.rectTransform.Fill();
            Kit.Lit(ok.gameObject.AddComponent<Button>()).onClick.AddListener(() =>
            {
                if (_seen != null && System.Array.IndexOf(_seen.Value.Split(','), guid) < 0) _seen.Value = _seen.Value.Length > 0 ? _seen.Value + "," + guid : guid;
                Close();
            });
            b.sizeDelta = new Vector2(600f, bh + 42f + 26f);
        }

        internal static void Close() { if (_root != null) Object.Destroy(_root.gameObject); _root = null; }
        internal static void Destroy() { Close(); _checked = false; }   // unload: a reload looks again
        internal static void DevShow() { Close(); Show(Stock.OtherGuid ?? Pov.Guid); }   // dev: the window as players see it
    }
}
