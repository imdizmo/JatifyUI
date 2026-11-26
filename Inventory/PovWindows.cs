using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jatify.UI
{
    // Path of Valheiman's Loot filter window in our look (user): restyled in place, by the names PoV gives its parts. PoV
    // rebuilds the groups whenever the lists change and recolours parts on hover, so the pass runs each frame the window is
    // up and only writes what differs. Nothing of ours is added to it; closing or rebuilding it needs no undo.
    internal static class PovWindows
    {
        private static FieldInfo _inst; private static bool _asked; private static float _next;
        private static readonly Dictionary<Image, bool> _hot = new Dictionary<Image, bool>();
        private static readonly List<Graphic> _g = new List<Graphic>();

        // PoV's "Box radius" switch (shows how far its craft-from-chests reaches; there once a craft node gives that): it sat
        // left of Valheim's craft button, which here is over our recipe list. One of our chips, on the Craft / Upgrade row's right.
        private static RectTransform _radius; internal static bool ForceRadius; private static float _radiusAsked; private static PropertyInfo _radiusOn; private static readonly Vector3[] _rc = new Vector3[4];
        private static void Radius()
        {
            var g = InventoryGui.instance; if (g == null || g.m_craftButton == null || g.m_crafting == null || !InventoryGui.IsVisible()) return;
            if (_radius == null) { _radius = g.m_craftButton.transform.parent.Find("Btn_Box radius") as RectTransform; if (_radius == null) return; }
            if (ForceRadius && !_radius.gameObject.activeSelf) _radius.gameObject.SetActive(true);
            // PoV switches the button off while no node gives chest crafting, and its watcher sits on the button itself, so it
            // never runs again to switch it back on (until a relog): woken here when PoV says chest crafting is there
            if (!_radius.gameObject.activeSelf && Time.unscaledTime > _radiusAsked)
            {
                _radiusAsked = Time.unscaledTime + 0.5f;
                if (_radiusOn == null) _radiusOn = AccessTools.Property(BepInEx.Bootstrap.Chainloader.PluginInfos[Pov.Guid].Instance.GetType().Assembly.GetType("Valheiman.Api.Conveniences"), "CraftFromChests");
                if (_radiusOn != null && (bool)_radiusOn.GetValue(null)) _radius.gameObject.SetActive(true);
            }
            if (!_radius.gameObject.activeSelf) return;
            var th = Plugin.Instance.ThemeData;
            var shadow = _radius.Find("SurfaceShadow")?.GetComponent<Image>(); if (shadow != null && shadow.enabled) shadow.enabled = false;
            var bg = _radius.Find("Background")?.GetComponent<Image>(); if (bg != null) Set(bg, Kit.Rounded(8), Theme.C(th.raised));
            var tx = _radius.GetComponentInChildren<TMP_Text>();
            if (tx != null)
            {
                if (Fonts.Medium != null && tx.font != Fonts.Medium) tx.font = Fonts.Medium;
                if (tx.fontSize != 12.5f) tx.fontSize = 12.5f;
                var c = tx.text.StartsWith("✓") ? Color.white : Theme.C(th.dim); if (tx.color != c) tx.color = c;
            }
            var panel = g.m_crafting; panel.GetWorldCorners(_rc); float unit = (_rc[2].x - _rc[0].x) / Mathf.Max(1f, panel.rect.width);
            var want = new Vector3(_rc[2].x - (20f + 65f) * unit, _rc[1].y - 73f * unit, 0f);
            _radius.GetWorldCorners(_rc); var now = (_rc[0] + _rc[2]) * 0.5f; var d = want - now; d.z = 0f;
            if (d.sqrMagnitude > 0.01f) _radius.position += d;
        }

        internal static void Tick()
        {
            if (!Pov.Drives) return;
            if (!_asked)
            {
                _asked = true;
                var t = BepInEx.Bootstrap.Chainloader.PluginInfos[Pov.Guid].Instance.GetType().Assembly.GetType("PassiveTree.UI.LootFilterWindow");
                _inst = t != null ? AccessTools.Field(t, "Instance") : null;
            }
            Radius();
            var w = _inst?.GetValue(null) as Component; if (w == null || !w.gameObject.activeInHierarchy) { if (_hot.Count > 0) _hot.Clear(); return; }
            if (Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.05f;   // 20 times a second is enough for hover colours, and a third of the cost
            var th = Plugin.Instance.ThemeData;
            Color glass = Theme.C(th.glass); glass.a = Mathf.Max(glass.a, 0.97f);
            foreach (var sr in w.GetComponentsInChildren<ScrollRect>(true)) if (sr.scrollSensitivity != Kit.ScrollSpeed) sr.scrollSensitivity = Kit.ScrollSpeed;   // PoV's lists scrolled a few pixels a notch (user)
            foreach (var sr in w.GetComponentsInChildren<ScrollRect>(false))
                foreach (var et in sr.GetComponentsInChildren<UnityEngine.EventSystems.EventTrigger>(false))
                {   // PoV's cells listen with an EventTrigger, which takes every pointer event, the wheel included: over an item the list
                    // did not scroll (user). The wheel is handed on to the list.
                    if (et.triggers.Exists(x => x.eventID == UnityEngine.EventSystems.EventTriggerType.Scroll)) continue;
                    var list = sr; var en = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.Scroll };
                    en.callback.AddListener(d => { if (list != null && d is UnityEngine.EventSystems.PointerEventData pd) list.OnScroll(pd); });
                    et.triggers.Add(en);
                }
            w.GetComponentsInChildren(false, _g);
            foreach (var g in _g)
            {
                var n = g.name; var parent = g.transform.parent != null ? g.transform.parent.name : "";
                if (g is TMP_Text tx)
                {
                    bool title = n == "Title", note = n == "Note" || n == "Status";
                    var font = title ? Fonts.Bold : Fonts.Medium; if (font != null && tx.font != font) tx.font = font;
                    var c = note ? Theme.C(th.mute) : n == "Glyph" || n == "None" || n == "Plus" ? Theme.C(th.dim) : Color.white;
                    if (tx.color != c) tx.color = c;
                    continue;
                }
                if (!(g is Image i)) continue;
                switch (n)
                {
                    case "SurfaceShadow": case "HeaderMiddle": case "HeaderLeft": case "HeaderRight": case "Clasp": if (i.enabled) i.enabled = false; break;
                    case "Window": Set(i, Kit.Rounded(14), glass); break;   // the whole card, title line included (PoV's Body stops under its wooden header)
                    case "Body": if (i.enabled) i.enabled = false; break;
                    case "Picker": Set(i, Kit.Rounded(12), glass); break;
                    case "Close": Set(i, Kit.Icon("x"), Theme.C(th.dim), Image.Type.Simple); break;
                    case "Volume": case "Search": Set(i, Kit.Rounded(5), Theme.C(th.raised2)); break;
                    case "Fill": Set(i, Kit.Rounded(5), Theme.C(th.accent)); break;
                    case "Knob": Set(i, Kit.Circle(), Color.white, Image.Type.Simple); break;
                    case "FilterOn": case "NoDrop": Set(i, Kit.Rounded(5), Theme.C(th.raised2)); break;
                    case "Tick": Set(i, Kit.Icon("check"), Theme.C(th.accent), Image.Type.Simple); break;
                    case "Mark": case "Play": case "Cell": Two(i, Kit.Rounded(8), Theme.C(th.raised2), Theme.C(th.line2)); break;
                    default: if (n.StartsWith("Group")) Set(i, Kit.Rounded(10), Theme.C(th.raised)); break;
                }
            }
        }

        private static void Set(Image i, Sprite s, Color c, Image.Type type = Image.Type.Sliced)
        {
            if (i.sprite != s) { i.sprite = s; i.type = type; }
            if (i.color != c) i.color = c;
        }

        // a part PoV colours in two states (idle, and lit while hovered or active): its own colour says which, ours follow
        private static void Two(Image i, Sprite s, Color idle, Color lit)
        {
            if (i.sprite != s) { i.sprite = s; i.type = Image.Type.Sliced; }
            if (i.color != idle && i.color != lit) _hot[i] = i.color.grayscale > 0.27f;   // PoV just wrote one of its own
            var c = _hot.TryGetValue(i, out var on) && on ? lit : idle;
            if (i.color != c) i.color = c;
        }
    }
}
