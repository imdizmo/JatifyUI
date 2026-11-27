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
        // left of Valheim's craft button, which here is over our recipe list. On the Craft / Upgrade row, left of our Repair pill.
        internal static bool RadiusShown => _radius != null && _radius.gameObject.activeInHierarchy;
        private static Image _radiusIcon; private static bool _radiusForMin;
        private static RectTransform _radius; private static Image _radiusLine, _radiusFill; private static TextMeshProUGUI _radiusText; private static TMP_Text _radiusOwn; internal static bool ForceRadius; private static float _radiusAsked; private static PropertyInfo _radiusOn; private static readonly Vector3[] _rc = new Vector3[4];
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
            // our own face, as the Repair pill has: PoV repaints its plate on hover and press, so restyling its parts never held (user)
            var face = _radius.Find("jatify-face") as RectTransform;
            // a face from before a reload (its parts are not ours any more), or built for the other look (a tab in Minimal, a pill
            // in Classic: after a switch it showed as half a tab on Classic's row; user): built again
            if (face != null && (_radiusText == null || _radiusForMin != Cfg.Minimal))
            {
                UnityEngine.Object.DestroyImmediate(face.gameObject); face = null;
                var mask = _radius.GetComponent<RectMask2D>(); if (mask != null) UnityEngine.Object.DestroyImmediate(mask);
            }
            if (face == null)
            {
                var (line, fill) = Kit.Box(_radius, "jatify-face", Theme.C(th.raised), Theme.C(th.glassLine), Cfg.Minimal ? 10 : 8); face = line.rectTransform; face.Fill(); line.raycastTarget = true;
                var t = Kit.Text(face, "T", "", Fonts.Medium, 13f, Theme.C(th.dim)); t.alignment = TextAlignmentOptions.Center; t.rectTransform.Fill(); t.raycastTarget = false;
                _radiusLine = line; _radiusFill = fill; _radiusText = t; _radiusOwn = null; _radiusIcon = null; _radiusForMin = Cfg.Minimal;
                if (Cfg.Minimal)
                {   // Minimal: a tab on the crafting panel's left edge, under Repair's (user): a chest icon, the name in its tooltip
                    face.offsetMax = new Vector2(12f, 0f); if (_radius.GetComponent<RectMask2D>() == null) _radius.gameObject.AddComponent<RectMask2D>();
                    t.gameObject.SetActive(false);
                    _radiusIcon = Kit.Img(face, "I", Kit.Icon("box"), Theme.C(th.dim), false); _radiusIcon.preserveAspect = true; _radiusIcon.rectTransform.At(14, 18, 24, 24);
                    var prefab = g.m_playerGrid != null ? g.m_playerGrid.m_elementPrefab?.GetComponent<UITooltip>()?.m_tooltipPrefab : null;
                    if (prefab != null) { var tip = line.gameObject.GetComponent<UITooltip>() ?? line.gameObject.AddComponent<UITooltip>(); tip.m_tooltipPrefab = prefab; tip.Set("Box radius", "Shows how far this station reaches for chests (Path of Valheiman)."); }
                }
            }
            _radius.GetComponentsInChildren(true, _g);
            foreach (var gr in _g)
            {
                if (gr.transform.IsChildOf(face)) continue;
                if (_radiusOwn == null && gr is TMP_Text own) _radiusOwn = own;
                if (gr.enabled) gr.enabled = false;
            }
            string label = _radiusOwn != null ? _radiusOwn.text : "Box radius"; bool on = label.StartsWith("✓"); if (on) label = label.Substring(1).Trim();
            if (_radiusText.text != label) _radiusText.text = label;
            var lc = Theme.C(on ? th.accent : Cfg.Minimal ? th.line2 : th.glassLine); if (_radiusLine.color != lc) _radiusLine.color = lc;
            var fc = Theme.C(on ? th.accentSoft : Cfg.Minimal ? th.glass : th.raised); if (_radiusFill.color != fc) _radiusFill.color = fc;
            if (_radiusIcon != null) { var ic = on ? Color.white : Theme.C(th.dim); if (_radiusIcon.color != ic) _radiusIcon.color = ic; }
            var tc = on ? Color.white : Theme.C(th.dim); if (_radiusText.color != tc) _radiusText.color = tc;
            // level with our Repair pill and the same height, just left of it; without one (no station), at the row's right end
            var panel = g.m_crafting; panel.GetWorldCorners(_rc); float unit = (_rc[2].x - _rc[0].x) / Mathf.Max(1f, panel.rect.width);
            float right = _rc[2].x - (Cfg.Minimal ? 12f : 4f) * unit, mid = _rc[1].y - (Cfg.Minimal ? 20f : 61f) * unit;   // Minimal: its tabs are in the header row; lower, it lay on the card's favourite star
            var rep = g.m_repairButton != null && g.m_repairButton.gameObject.activeInHierarchy ? (RectTransform)g.m_repairButton.transform : null;
            float mine = Mathf.Max(0.0001f, _radius.lossyScale.x), w = Mathf.Max(Cfg.Minimal ? 90f : 96f, Kit.W(_radiusText) + 26f);
            if (Cfg.Minimal)
            {   // Minimal: on the panel's left edge, under the Repair tab (or in its place)
                w = 52f; panel.GetWorldCorners(_rc); right = _rc[1].x + (1f - 13f) * unit;
                float top = _rc[1].y - (CraftingStyle.MinTabTop + (rep != null ? 66f : 0f)) * unit; mid = top - 30f * unit;
            }
            else if (rep != null && rep.localScale.x > 0.9f) { rep.GetWorldCorners(_rc); right = _rc[0].x - 6f * unit; mid = (_rc[0].y + _rc[1].y) * 0.5f; }
            var size = new Vector2(w * unit / mine, (Cfg.Minimal ? 60f : 30f) * unit / mine); if ((_radius.sizeDelta - size).sqrMagnitude > 0.01f) _radius.sizeDelta = size;
            _radius.GetWorldCorners(_rc); var d = new Vector3(right - _rc[2].x, mid - (_rc[0].y + _rc[1].y) * 0.5f, 0f);
            if (d.sqrMagnitude > 0.01f) _radius.position += d;
        }

        // PoV's Enchant window at its rune table (user: rework it): it is drawn inside Valheim's crafting panel, over our list and
        // card. Laid over the panel's body as an opaque page of ours; its buttons are copies of Valheim's craft button, which
        // carry our orange face and the word "Craft": each face follows its own button instead (its word; lit only when it is
        // the main action and can be pressed, or the picked kind); its texts in our fonts.
        private static RectTransform _enchant; private static float _enchantAsked; private static bool _enchantUp;
        private static readonly string[] EnchantHides = { "jatify-search", "jatify-chipbg", "jatify-chip", "jatify-subchips", "jatify-recipes", "jatify-viewseg", "jatify-listline", "jatify-ctopline" };   // ctopline: Classic's line (and knot) under its filter chips
        private static void Enchant()
        {
            var g = InventoryGui.instance; if (g == null || g.m_crafting == null || !InventoryGui.IsVisible()) return;
            if (_enchant == null) { if (Time.unscaledTime < _enchantAsked) return; _enchantAsked = Time.unscaledTime + 1f; _enchant = g.m_crafting.Find("PT_EnchantWindow") as RectTransform; if (_enchant == null) return; }
            bool up = _enchant.gameObject.activeInHierarchy;
            // our own list, search and filters make way while its window is up (PoV switches Valheim's list and card off itself),
            // so the window sits on the panel's glass like every other tab (user: no dark page behind it)
            if (up || _enchantUp)
            {   // every pass while it is up (our parts can be rebuilt under it), and once more when it goes
                _enchantUp = up; float want = up ? 0f : 1f;
                foreach (Transform c in g.m_crafting)
                {
                    if (System.Array.IndexOf(EnchantHides, c.name) < 0) continue;
                    var cg = c.GetComponent<CanvasGroup>(); if (cg == null) { if (!up) continue; cg = c.gameObject.AddComponent<CanvasGroup>(); }
                    if (cg.alpha != want) { cg.alpha = want; cg.blocksRaycasts = !up; }
                }
            }
            if (!up) return;
            var th = Plugin.Instance.ThemeData;
            // the panel's body: under the header (Minimal) or the tab row (Classic), to the panel's edges
            float top = Cfg.Minimal ? 38f : 92f;
            if (_enchant.anchorMin != Vector2.zero || _enchant.anchorMax != Vector2.one || _enchant.offsetMax != new Vector2(-2f, -top) || _enchant.offsetMin != new Vector2(2f, 2f))
            { _enchant.anchorMin = Vector2.zero; _enchant.anchorMax = Vector2.one; _enchant.offsetMin = new Vector2(2f, 2f); _enchant.offsetMax = new Vector2(-2f, -top); }
            if (_enchant.GetSiblingIndex() != _enchant.parent.childCount - 1) _enchant.SetAsLastSibling();
            var bg = _enchant.Find("Bg")?.GetComponent<Image>();
            if (bg != null && bg.color.a != 0f) bg.color = new Color(0f, 0f, 0f, 0f);
            EnchantLayout(th);
            _enchant.GetComponentsInChildren(false, _g);
            foreach (var gr in _g)
            {
                if (!(gr is TMP_Text tx)) continue;
                var owner = tx.transform.parent;
                if (owner != null && owner.name == "jatify-face")
                {   // our face on one of its buttons
                    var btn = owner.parent != null ? owner.parent.GetComponent<Button>() : null; if (btn == null) continue;
                    TMP_Text own = null; foreach (Transform c in btn.transform) if (c.name == "Text") { own = c.GetComponent<TMP_Text>(); break; }
                    bool main = btn.transform.parent == _enchant, on = main ? btn.interactable : !btn.interactable;
                    if (own != null && tx.text != own.text) tx.text = own.text;
                    var fc = on ? Theme.C(main ? th.accent : th.accentSoft) : Theme.C(th.raised2);
                    var face = owner.GetComponent<Image>(); if (face != null && face.color != fc) face.color = fc;
                    // a copy keeps pointing at the sprite and font of the load it was copied in: ours of now, if those are gone
                    if (face != null && face.sprite == null) { face.sprite = Kit.Rounded(8); face.type = Image.Type.Sliced; }
                    var ff = main ? Fonts.Bold : Fonts.Medium; if (ff != null && tx.font != ff) tx.font = ff;
                    var tc = on ? (main ? new Color(0.02f, 0.08f, 0.05f) : Color.white) : Theme.C(th.dim); if (tx.color != tc) tx.color = tc;
                    if (!main && tx.fontSize > 12f) tx.fontSize = 12f;
                    {   // the action in our Craft button's size; the kinds as small chips
                        if (main) { if (tx.enableAutoSizing) tx.enableAutoSizing = false; if (tx.fontSize != 15f) tx.fontSize = 15f; }
                        else { if (tx.fontSize != 12f) tx.fontSize = 12f; if (tx.alignment != TextAlignmentOptions.Center) { tx.alignment = TextAlignmentOptions.Center; tx.rectTransform.Fill(); } if (tx.textWrappingMode != TextWrappingModes.NoWrap) tx.textWrappingMode = TextWrappingModes.NoWrap; }
                    }
                    continue;
                }
                var font = tx.fontSize >= 15f ? Fonts.Bold : Fonts.Medium; if (font != null && tx.font != font && tx.font != Fonts.Mono) tx.font = font;
            }
        }

        // Both looks (user, second try): PoV's own arrangement, in our look and on the panel's glass. One line on top: the item
        // cell, its costs, PoV's note and the Enchant button. Under it the item kinds as chips that flow over two rows, each as
        // wide as its word. Then the properties list across the whole panel, which is the width PoV wrote its lines for. The
        // parts and what they do stay PoV's; only where they are and how big is ours, written when it differs.
        private static void Put(RectTransform r, float x, float y, float w, float h, float scale = 1f)
        {
            if (r == null) return;
            var a = new Vector2(0f, 1f); if (r.anchorMin != a || r.anchorMax != a || r.pivot != a) { r.anchorMin = r.anchorMax = r.pivot = a; }
            var at = new Vector2(x, -y); if ((r.anchoredPosition - at).sqrMagnitude > 0.01f) r.anchoredPosition = at;
            var sz = new Vector2(w, h); if ((r.sizeDelta - sz).sqrMagnitude > 0.01f) r.sizeDelta = sz;
            if (Mathf.Abs(r.localScale.x - scale) > 0.001f) r.localScale = new Vector3(scale, scale, 1f);
        }
        private static void EnchantLayout(ThemeData th)
        {
            float W = _enchant.rect.width, H = _enchant.rect.height;
            var frame = _enchant.Find("Frame") as RectTransform; if (frame == null) return;
            var fi = frame.GetComponent<Image>(); if (fi != null && fi.enabled) fi.enabled = false;
            Put(frame, 0f, 0f, W, H);
            foreach (var gone in new[] { "jatify-ench-kinds", "jatify-ench-line" }) { var old = _enchant.Find(gone); if (old != null) UnityEngine.Object.Destroy(old.gameObject); }   // the first try's column heading and divider
            // the top line
            Put(_enchant.Find("PT_EnchantCell") as RectTransform, 12f, 10f, 64f, 64f, 0.9f);
            Put(_enchant.Find("PT_EnchantCost0") as RectTransform, 80f, 16f, 64f, 64f, 0.72f);
            Put(_enchant.Find("PT_EnchantCost1") as RectTransform, 132f, 16f, 64f, 64f, 0.72f);
            const float BtnW = 150f;
            foreach (Transform c in _enchant) if (c.name == "PT_AnvilButton") { Put((RectTransform)c, W - 12f - BtnW, 22f, BtnW, 34f); break; }
            var why = _enchant.Find("Why") as RectTransform;
            if (why != null)
            {
                Put(why, 188f, 18f, W - 188f - BtnW - 24f, 44f);
                var wt = why.GetComponent<TMP_Text>(); if (wt != null) { if (wt.alignment != TextAlignmentOptions.MidlineLeft) wt.alignment = TextAlignmentOptions.MidlineLeft; if (wt.textWrappingMode != TextWrappingModes.Normal) wt.textWrappingMode = TextWrappingModes.Normal; }
            }
            // the kinds: chips flowing left to right, wrapping at the panel's edge
            float y = 78f;
            var types = frame.Find("Types") as RectTransform;
            if (types != null)
            {
                float x = 0f, row = 0f, room = W - 24f;
                for (int i = 0; i < types.childCount; i++)
                {
                    var c = types.GetChild(i) as RectTransform; if (c == null || !c.gameObject.activeSelf) continue;
                    var t = c.Find("jatify-face/T")?.GetComponent<TMP_Text>(); float w = Mathf.Max(40f, (t != null ? Kit.W(t) : 50f) + 16f);
                    if (x > 0f && x + w > room) { x = 0f; row += 26f; }
                    Put(c, x, row, w, 22f); x += w + 4f;
                }
                Put(types, 12f, y, room, row + 22f); y += row + 22f + 10f;
            }
            var list = frame.Find("List") as RectTransform; Put(list, 8f, y, W - 16f, H - y - 6f);
            if (list != null)
            {
                var sr = list.GetComponent<ScrollRect>(); if (sr != null && sr.scrollSensitivity != Kit.ScrollSpeed) sr.scrollSensitivity = Kit.ScrollSpeed;
                if (sr != null && list.Find("jatify-bar") == null)
                {   // the thin thumb our own lists have, so it shows that this one scrolls (user)
                    var bar = Kit.Node(list, "jatify-bar"); bar.anchorMin = new Vector2(1f, 0f); bar.anchorMax = Vector2.one; bar.pivot = new Vector2(1f, 0.5f); bar.sizeDelta = new Vector2(4f, -8f); bar.anchoredPosition = new Vector2(-1f, 0f);
                    var thumb = Kit.Panel(bar, "Handle", Theme.C(th.line2), 2); thumb.rectTransform.Fill();
                    var sb = bar.gameObject.AddComponent<Scrollbar>(); sb.direction = Scrollbar.Direction.BottomToTop; sb.handleRect = thumb.rectTransform; sb.targetGraphic = thumb;
                    sr.verticalScrollbar = sb; sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
                }
                // rows end left of the thumb
                var vp = list.Find("Viewport") as RectTransform; if (vp != null && vp.offsetMax.x != -10f) vp.offsetMax = new Vector2(-10f, vp.offsetMax.y);
                // a property's words on one line again, in our font (the first try had wrapped them for a narrow column)
                foreach (var t in list.GetComponentsInChildren<TMP_Text>(false))
                    if (t.name == "name" && (t.fontSize != 13.5f || t.textWrappingMode != TextWrappingModes.NoWrap))
                    { t.fontSize = 13.5f; if (Fonts.Medium != null) t.font = Fonts.Medium; t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis; t.lineSpacing = 0f; t.alignment = TextAlignmentOptions.MidlineLeft; }
            }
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
            Enchant();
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
