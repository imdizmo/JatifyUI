using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jatify.UI
{
    // Once, for a player updating from 0.2.0 (Cfg.Updated): keep their UI, switch to Minimal, or set up their own (Layout mode
    // is not there yet: that path lands on Minimal with a note). Over the title screen; it closes only through a choice
    // ("Keep my UI" is the safe one), never by Esc or a click outside.
    internal static class UpdateWizard
    {
        internal enum Path { Keep, Minimal, Own }
        private static RectTransform _root;
        internal static bool Visible => _root != null;

        // the title screen, once: Plugin.Update calls it every frame (cheap until it shows)
        internal static void Tick()
        {
            if (Visible || Cfg.WizardDone == null || Cfg.WizardDone.Value || !Cfg.Updated || FejdStartup.instance == null || Root.Canvas == null) return;
            ShowIf(Plugin.Headless);
        }

        internal static void ShowIf(bool headless)
        {
            if (headless || Visible || Root.Canvas == null) return;
            var t = Plugin.Instance.ThemeData;
            _root = Kit.Node(Root.Canvas.transform, "jatify-update-wizard").Fill();
            var dim = Kit.Img(_root, "Dim", null, new Color(0f, 0f, 0f, 0.55f)); dim.rectTransform.Fill(); dim.raycastTarget = true;   // nothing behind it takes clicks
            var (card, _) = Kit.Box(_root, "Card", new Color(0.059f, 0.063f, 0.067f, 0.94f), Theme.C(t.glassLine), 16);
            var c = card.rectTransform; c.anchorMin = c.anchorMax = c.pivot = new Vector2(0.5f, 0.5f); c.anchoredPosition = Vector2.zero; c.sizeDelta = new Vector2(720f, 250f);
            var title = Kit.Text(c, "Title", "Jatify UI has a new look", Fonts.Norse, 30f, new Color(0.957f, 0.937f, 0.902f)); title.rectTransform.At(38f, 32f, 644f, 36f);
            var body = Kit.Text(c, "Body", "Minimal keeps the screen clear: one hotbar with food and meads beside it, your tools on Alt, and slimmer bars. Your items stay where they are; anything in a slot Minimal hides moves to your bag.",
                Fonts.Medium, 15f, Theme.C(t.dim));
            body.textWrappingMode = TextWrappingModes.Normal; body.rectTransform.At(38f, 80f, 644f, 70f);
            Buttons(c, t, false);
            Log.Info("update wizard: shown");
        }

        private static void Buttons(RectTransform c, ThemeData t, bool note)
        {
            foreach (Transform x in c) if (x.name.StartsWith("Btn") || x.name == "Note") Object.Destroy(x.gameObject);
            if (note)
            {
                var n = Kit.Text(c, "Note", "Layout mode is coming in a later update: you start on Minimal and can arrange everything once it arrives.", Fonts.Medium, 13f, Theme.C(t.mute));
                n.textWrappingMode = TextWrappingModes.Normal; n.rectTransform.At(38f, 150f, 644f, 36f);
                Button(c, "Btn-done", "Got it", true, 38f, 644f, t, Close);
                return;
            }
            float w = (644f - 20f) / 3f;
            Button(c, "Btn-keep", "Keep my UI", false, 38f, w, t, () => Choose(Path.Keep));
            Button(c, "Btn-min", "Switch to Minimal", true, 38f + w + 10f, w, t, () => Choose(Path.Minimal));
            Button(c, "Btn-own", "Set up my own", false, 38f + 2f * (w + 10f), w, t, () => Choose(Path.Own));
        }

        private static void Button(RectTransform parent, string name, string label, bool accent, float x, float w, ThemeData t, System.Action click)
        {
            var (line, fill) = Kit.Box(parent, name, accent ? Theme.C(t.accent) : new Color(1f, 1f, 1f, 0.06f), accent ? Theme.C(t.accent) : Theme.C(t.line2), 9);
            line.rectTransform.At(x, 186f, w, 44f); line.raycastTarget = true;
            var b = line.gameObject.AddComponent<UnityEngine.UI.Button>(); b.targetGraphic = fill; b.onClick.AddListener(() => click());
            var tx = Kit.Text(line.rectTransform, "T", label, Fonts.Bold, 14f, accent ? new Color(0.024f, 0.082f, 0.051f) : Theme.C(t.text));
            tx.alignment = TextAlignmentOptions.Center; tx.rectTransform.Fill();
        }

        // the choice: the look (its slot keys follow through Look's SettingChanged), the wizard done; "Own" shows its note first
        internal static void Choose(Path p)
        {
            var was = Cfg.Look.Value;
            Cfg.Look.Value = p == Path.Keep ? Cfg.LookKind.Classic : Cfg.LookKind.Minimal;
            if (p != Path.Keep && was == Cfg.Look.Value) SpecialRows.ApplyLookKeys(Cfg.Look.Value);   // no change, no SettingChanged: Minimal's keys anyway ("Keep" never touches keys)
            Cfg.WizardDone.Value = true;
            Log.Info($"update wizard: {p}");
            if (p == Path.Own && _root != null) { Buttons(_root.Find("Card") as RectTransform, Plugin.Instance.ThemeData, true); return; }
            Close();
        }

        internal static void Close() { if (_root != null) Object.Destroy(_root.gameObject); _root = null; }
    }
}
