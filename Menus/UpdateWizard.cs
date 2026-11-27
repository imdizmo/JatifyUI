using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jatify.UI
{
    // The look is per character (kept in its save as "jatify.look"). A character loaded without one gets this once, in the
    // world: keep the UI as it was (Classic), switch to Minimal, or set up their own (Layout mode is not there yet: that path
    // lands on Minimal with a note). Until they choose, the look is Classic for a player updating from 0.2.0 and Minimal on a
    // fresh install. It closes only through a choice ("Keep my UI" is the safe one), never by Esc or a click outside, and holds
    // the cursor and game input while open (Typing).
    internal static class UpdateWizard
    {
        internal enum Path { Keep, Minimal, Own }
        internal const string Key = "jatify.look";
        private static RectTransform _root;
        private static string _builtFor;   // the character and layout the UI was last rebuilt for
        private static Player _for; private static bool _pending;   // the loaded character, and whether it has no look yet
        internal static bool Visible => _root != null;

        // every frame (cheap): a character loaded gets its look, or the wizard; leaving the world closes it
        internal static void Tick()
        {
            var p = Player.m_localPlayer;
            if (p == _for) return;
            _for = p; _pending = false; Close();
            if (p == null) { LayoutStore.Load((System.Collections.Generic.Dictionary<string, string>)null); return; }   // back at the menus: nobody's layout
            LayoutStore.Load(p);   // the character's own layout (Layout mode)
            if (p.m_customData.TryGetValue(Key, out var v) && System.Enum.TryParse(v, out Cfg.LookKind k))
            {
                if (Cfg.Look.Value != k) Cfg.Look.Value = k;
                // the update that made Classic a preset: this character's first load with it
                if (Presets.Migrate(p.m_customData, k == Cfg.LookKind.Classic)) Log.Info($"layout: {p.GetPlayerName()} moved to the {k} preset");
                // the HUD was built before this character's layout was read: its pieces take their options and places now
                // (only when it is another character or another layout: a game that respawns the player every frame, as a broken
                // mod can make it, must not have us rebuild every frame)
                string sig = p.GetPlayerName() + "\n" + (p.m_customData.TryGetValue(LayoutStore.Key, out var saved) ? saved : "");
                if (sig != _builtFor) { _builtFor = sig; Plugin.Instance.Rebuild(); }
                return;
            }
            _pending = true;
            var start = Cfg.Updated ? Cfg.LookKind.Classic : Cfg.LookKind.Minimal;
            if (Cfg.Look.Value != start) Cfg.Look.Value = start;
            ShowIf(Plugin.Headless);
        }

        // dev and tests: treat the loaded character as just loaded
        internal static void Reload() { _for = null; _builtFor = null; Tick(); }

        // Look changed (settings page, a choice here): the loaded character keeps it; not while its first choice is pending
        internal static void Remember() { var p = Player.m_localPlayer; if (p != null && p == _for && !_pending) p.m_customData[Key] = Cfg.Look.Value.ToString(); }

        internal static void ShowIf(bool headless)
        {
            if (headless || Visible || Root.Canvas == null) return;
            var t = Plugin.Instance.ThemeData;
            _root = Kit.Node(Root.Canvas.transform, "jatify-update-wizard").Fill();
            // over the inventory's panels, as What's new is: on a character with no look chosen yet it opened under an open
            // inventory, where it could not be read or clicked (user)
            var cv = _root.gameObject.AddComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 32004; _root.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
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
            _pending = false;
            Cfg.Look.Value = p == Path.Keep ? Cfg.LookKind.Classic : Cfg.LookKind.Minimal;
            Remember();   // also when the look did not change (no SettingChanged then)
            var pl = Player.m_localPlayer; if (pl != null && Presets.Migrate(pl.m_customData, p == Path.Keep)) Plugin.Instance.Rebuild();   // its preset: Classic for "keep", else Minimal
            Log.Info($"update wizard: {p}");
            if (p == Path.Own && _root != null) { Buttons(_root.Find("Card") as RectTransform, Plugin.Instance.ThemeData, true); return; }
            Close();
        }

        internal static void Close() { if (_root != null) Object.Destroy(_root.gameObject); _root = null; }
    }
}
