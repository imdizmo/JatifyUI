using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;

namespace Jatify.UI
{
    // Character stats under the hands row (user's pick for the empty space): armour and block (weight is in the header),
    // movement, comfort, max health / stamina / eitr, and the resistances your gear and effects give
    // (Valheim's own GetDamageModifiers, so meads and set bonuses count). Shown only when the panel has room.
    internal sealed class StatsCard
    {
        private readonly RectTransform _root;
        private readonly TextMeshProUGUI _left, _right, _resist;
        private readonly ThemeData _t;
        private string _key; private float _next;
        internal const float Needed = 210f;
        internal float Height => (_povH > 0f ? 36f + _povH + 14f : 210f) + (_fxCount > 0 ? 34f + ((_fxCount + 6) / 7) * 36f : 0f);   // grows with the effects block
        // Path of Valheiman: its character sheet's rows instead of ours (it has its own armour, block and resistances), its
        // Damage / Defence / Other lists picked with small pills
        private RectTransform _povRows, _povView, _povContent; private const float PovMax = 190f; private float _povH; private string _povKey; private RectTransform _povTabs;
        private readonly List<(string name, bool open, System.Action press)> _tabs = new List<(string, bool, System.Action)>();
        private bool PovTick()
        {
            var rows = Pov.StatRows(); if (rows == null || rows.Count == 0) { _povH = 0f; return false; }
            if (_povRows == null)
            {
                // a fixed window that scrolls: its lists are long, and the panel must not grow with them (user)
                _povView = Kit.Node(_root, "PovView"); _povView.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color(0, 0, 0, 0); _povView.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
                _povContent = Kit.Node(_povView, "Content"); _povContent.anchorMin = new Vector2(0f, 1f); _povContent.anchorMax = new Vector2(0f, 1f); _povContent.pivot = new Vector2(0f, 1f); _povContent.anchoredPosition = Vector2.zero;
                var sr = _povView.gameObject.AddComponent<UnityEngine.UI.ScrollRect>(); sr.content = _povContent; sr.horizontal = false; sr.scrollSensitivity = Kit.ScrollSpeed; sr.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
                // the thin thumb the crafting lists have, in the margin right of the values (user)
                var bar = Kit.Node(_povView, "Bar"); bar.anchorMin = new Vector2(1f, 0f); bar.anchorMax = Vector2.one; bar.pivot = new Vector2(1f, 0.5f); bar.sizeDelta = new Vector2(4f, -4f); bar.anchoredPosition = Vector2.zero;
                var thumb = Kit.Panel(bar, "Handle", Theme.C(_t.line2), 2); thumb.rectTransform.Fill();
                var sb = bar.gameObject.AddComponent<UnityEngine.UI.Scrollbar>(); sb.direction = UnityEngine.UI.Scrollbar.Direction.BottomToTop; sb.handleRect = thumb.rectTransform; sb.targetGraphic = thumb;
                sr.verticalScrollbar = sb; sr.verticalScrollbarVisibility = UnityEngine.UI.ScrollRect.ScrollbarVisibility.AutoHide;
                _povRows = Kit.Node(_root, "PovRows"); _povTabs = Kit.Node(_root, "PovTabs");
            }
            Pov.StatTabs(_tabs);
            var list = new List<(int kind, string label, string value)>(); int tabsAt = -1;
            for (int i = 0; i < rows.Count && list.Count < 40; i++)
            {
                var row = rows[i];
                // the pills' line, before the first list heading
                if (tabsAt < 0 && row.Kind == 1 && i > 0 && rows[i - 1].Label != null && row.Label != "Resistances" && rows[i - 1].Kind != 1 && list.Count > 8) tabsAt = list.Count;
                list.Add((row.Kind, row.Label ?? "", row.Kind == 0 ? row.Value ?? "" : ""));
            }
            string key = string.Join("\n", list.ConvertAll(x => x.kind + x.label + "|" + x.value)) + tabsAt + string.Join(",", _tabs.ConvertAll(t => t.name + t.open));
            if (key != _povKey)
            {
                _povKey = key;
                for (int i = _povRows.childCount - 1; i >= 0; i--) Object.Destroy(_povRows.GetChild(i).gameObject);
                for (int i = _povContent.childCount - 1; i >= 0; i--) Object.Destroy(_povContent.GetChild(i).gameObject);
                // its own stats and resistances stay put, then the pills, then the picked list in a window that scrolls
                // one row per stat: the name wraps in the space left of its value, so a long name never runs under the number
                float y = 0f, headH = -1f; RectTransform into = _povRows;
                for (int i = 0; i < list.Count; i++)
                {
                    if (i == tabsAt) { headH = y; y = 0f; into = _povContent; }
                    var (kind, label, value) = list[i]; float vw = 0f;
                    if (value.Length > 0)
                    {
                        var v = Kit.Text(into, "V", value, Fonts.Medium, 12.5f, Color.white); v.richText = true; v.textWrappingMode = TextWrappingModes.NoWrap; v.alignment = TextAlignmentOptions.TopRight;
                        vw = Kit.W(v) + 8f; v.rectTransform.At(0, y, 240, 17);
                    }
                    var t = Kit.Text(into, "L", kind == 1 ? $"<cspace=1.5><b>{label.ToUpperInvariant()}</b></cspace>" : label, Fonts.Medium, 12.5f, Theme.C(kind == 0 ? _t.dim : _t.mute));
                    t.richText = true; t.textWrappingMode = TextWrappingModes.Normal; t.lineSpacing = 0f; t.alignment = TextAlignmentOptions.TopLeft;
                    float lw = Mathf.Max(100f, 240f - vw), h = Mathf.Max(17f, t.GetPreferredValues(t.text, lw, 0f).y);
                    t.rectTransform.At(0, y, lw, h); y += h + 1.25f;
                }
                bool split = headH >= 0f; float listH = split ? Mathf.Min(y, PovMax) : 0f; if (!split) headH = y;
                _povRows.At(0, 36, 240, headH); _povContent.sizeDelta = new Vector2(240f, split ? y : 0f); _povContent.anchoredPosition = Vector2.zero;
                _povView.At(0, 36 + headH + 32f, 250, listH); _povView.gameObject.SetActive(split);
                _povH = split ? headH + 32f + listH : headH;
                _povTabs.At(0, 36 + headH + 4f, 240, 24); _povTabs.gameObject.SetActive(tabsAt >= 0 && _tabs.Count > 1);
                float x = 0f;
                for (int i = _povTabs.childCount - 1; i >= 0; i--) Object.Destroy(_povTabs.GetChild(i).gameObject);
                foreach (var (name, open, press) in _tabs)
                {
                    var tx = Kit.Text(_povTabs, "T", name, Fonts.Medium, 11.5f, open ? Color.white : Theme.C(_t.dim)); float w = Kit.W(tx) + 16f; if (x + w > 240f) { Object.Destroy(tx.gameObject); break; }
                    var (b, f) = Kit.Box(_povTabs, name, open ? Color.Lerp(Theme.C(_t.raised2), Theme.C(_t.accent), 0.45f) : Theme.C(_t.raised2), Theme.C(_t.line2), 7); b.rectTransform.At(x, 0, w, 22); b.raycastTarget = true;
                    tx.transform.SetParent(b.transform, false); tx.alignment = TextAlignmentOptions.Center; tx.rectTransform.Fill(); tx.raycastTarget = false;
                    var act = press; Kit.Lit(b.gameObject.AddComponent<UnityEngine.UI.Button>(), f).onClick.AddListener(() => { act(); _next = 0f; });
                    x += w + 5f;
                }
            }
            return true;
        }
        private readonly RectTransform _fx; private readonly TextMeshProUGUI _fxLabel;
        private int _fxCount; private string _fxKey;
        private readonly List<StatusEffect> _effects = new List<StatusEffect>();

        internal StatsCard(RectTransform frame, ThemeData t)
        {
            _t = t;
            _root = Kit.Node(frame, "jatify-stats");
            // no line or knot over it: on its own tab it sits right under the tabs (user)
            var l = Kit.Text(_root, "Label", "STATS", Fonts.Mono, 11f, Theme.C(t.mute)); l.characterSpacing = 8f; l.rectTransform.At(0, 15, 240, 14);
            // two columns of "Label  value" lines
            _left = Kit.Text(_root, "Left", "", Fonts.Medium, 12.5f, Theme.C(t.dim)); _left.richText = true; _left.lineSpacing = 18f; _left.rectTransform.At(0, 36, 116, 90);
            _right = Kit.Text(_root, "Right", "", Fonts.Medium, 12.5f, Theme.C(t.dim)); _right.richText = true; _right.lineSpacing = 18f; _right.rectTransform.At(124, 36, 116, 90);
            var rl = Kit.Text(_root, "ResistLabel", "RESISTANCES", Fonts.Mono, 11f, Theme.C(t.mute)); rl.characterSpacing = 8f; rl.rectTransform.At(0, 120, 240, 14);
            _resist = Kit.Text(_root, "Resist", "", Fonts.Medium, 12.5f, Theme.C(t.dim)); _resist.richText = true; _resist.textWrappingMode = TextWrappingModes.Normal; _resist.lineSpacing = 14f; _resist.rectTransform.At(0, 140, 240, 70);
            // effects you have now (user): ailments first in red frames, then buffs; hover for Valheim's tooltip
            _fxLabel = Kit.Text(_root, "EffectsLabel", "EFFECTS", Fonts.Mono, 11f, Theme.C(t.mute)); _fxLabel.characterSpacing = 8f; _fxLabel.rectTransform.At(0, 214, 240, 14);
            _fx = Kit.Node(_root, "Effects").At(0, 234, 240, 120);
        }

        internal Transform Root => _root;
        internal void Place(bool show, float top)
        {
            if (_root.gameObject.activeSelf != show) _root.gameObject.SetActive(show);
            if (show) _root.At(19, top, 240, Height);
        }

        private void TickEffects(Player p)
        {
            _effects.Clear(); p.GetSEMan().GetHUDStatusEffects(_effects);
            var list = new List<StatusEffect>();
            foreach (var se in _effects) if (se.m_icon != null && HudView.IsDebuff(se)) list.Add(se);
            foreach (var se in _effects) if (se.m_icon != null && !HudView.IsDebuff(se)) list.Add(se);
            var key = string.Join(",", list.Select(se => se.name));
            _fxCount = list.Count;
            _fxLabel.gameObject.SetActive(list.Count > 0);
            if (key == _fxKey) return;
            _fxKey = key;
            foreach (Transform c in _fx) Object.Destroy(c.gameObject);
            var prefab = InventoryGui.instance != null ? InventoryGui.instance.m_playerGrid.m_elementPrefab.GetComponent<UITooltip>()?.m_tooltipPrefab : null;
            for (int i = 0; i < list.Count; i++)
            {
                var se = list[i]; bool bad = HudView.IsDebuff(se);
                var (b, _) = Kit.Box(_fx, se.name, Theme.C(_t.glass), Theme.C(bad ? _t.health : _t.line2), 7); b.rectTransform.At((i % 7) * 34, (i / 7) * 36, 30, 30);
                var ic = Kit.Img(b.rectTransform, "I", se.m_icon, Color.white, false); ic.rectTransform.At(3, 3, 24, 24); ic.preserveAspect = true;
                b.raycastTarget = true;
                if (prefab != null)
                {
                    var tip = b.gameObject.AddComponent<UITooltip>(); tip.m_tooltipPrefab = prefab;
                    var text = se.GetTooltipString();
                    tip.Set(Localization.instance.Localize(se.m_name), Localization.instance.Localize(string.IsNullOrEmpty(text) ? "" : text));
                }
            }
        }

        private static string Hex(string c) => "#" + ColorUtility.ToHtmlStringRGB(Theme.C(c));
        private string Pair(string label, string value) => $"{label}  <color=#FFFFFF>{value}</color>";

        internal void Tick(Player p, float block)
        {
            if (p == null || !_root.gameObject.activeInHierarchy || Time.unscaledTime < _next) return;
            TickEffects(p);
            _next = Time.unscaledTime + 0.5f;
            bool pov = Pov.Drives && PovTick();
            foreach (var g in new UnityEngine.UI.Graphic[] { _left, _right, _resist }) if (g.gameObject.activeSelf == pov) g.gameObject.SetActive(!pov);
            var ownLabel = _root.Find("ResistLabel"); if (ownLabel != null && ownLabel.gameObject.activeSelf == pov) ownLabel.gameObject.SetActive(!pov);
            if (_povRows != null) { if (_povRows.gameObject.activeSelf != pov) { _povRows.gameObject.SetActive(pov); if (!pov) _povView.gameObject.SetActive(false); if (!pov) _povTabs.gameObject.SetActive(false); } }
            float fxTop = pov ? 36f + _povH + 14f : 214f; _fxLabel.rectTransform.At(0, fxTop, 240, 14); _fx.At(0, fxTop + 20f, 240, 120);
            if (pov) return;
            int armour = Mathf.RoundToInt(p.GetBodyArmor());
            float w = p.GetInventory().GetTotalWeight(), max = p.GetMaxCarryWeight();
            int move = Mathf.RoundToInt(p.GetEquipmentMovementModifier() * 100f);
            var mods = p.GetDamageModifiers();
            var res = new List<string>();
            foreach (var (name, m) in new[] { ("Blunt", mods.m_blunt), ("Slash", mods.m_slash), ("Pierce", mods.m_pierce), ("Fire", mods.m_fire), ("Frost", mods.m_frost), ("Lightning", mods.m_lightning), ("Poison", mods.m_poison), ("Spirit", mods.m_spirit) })
            {
                var word = Word(m); if (word == null) continue;
                bool good = m == HitData.DamageModifier.Resistant || m == HitData.DamageModifier.VeryResistant || m == HitData.DamageModifier.SlightlyResistant || m == HitData.DamageModifier.Immune || m == HitData.DamageModifier.Ignore;
                res.Add($"{name} <color={(good ? Hex(_t.accent) : Hex(_t.ember))}>{word}</color>");
            }
            var key = $"{armour}|{block}|{w:0}|{max:0}|{move}|{p.GetComfortLevel()}|{p.GetMaxHealth():0}|{p.GetMaxStamina():0}|{p.GetMaxEitr():0}|{string.Join(",", res)}";
            if (key == _key) return;
            _key = key;
            var moveText = move == 0 ? "0%" : (move > 0 ? "+" : "−") + Mathf.Abs(move) + "%";
            _left.text = Pair("Armour", armour.ToString()) + "\n" + Pair("Comfort", p.GetComfortLevel().ToString()) + "\n" + Pair("Health", p.GetMaxHealth().ToString("0"));   // weight: the header chip
            _right.text = Pair("Block", Mathf.RoundToInt(block).ToString()) + "\n" + Pair("Speed", moveText) + "\n" + Pair("Stamina", p.GetMaxStamina().ToString("0")) + "\n" + Pair("Eitr", p.GetMaxEitr().ToString("0"));
            _resist.text = res.Count == 0 ? $"<color={Hex(_t.mute)}>No resistances</color>" : string.Join("   ", res);
        }

        private static string Word(HitData.DamageModifier m)
        {
            switch (m)
            {
                case HitData.DamageModifier.Resistant: return "resistant";
                case HitData.DamageModifier.VeryResistant: return "very resistant";
                case HitData.DamageModifier.SlightlyResistant: return "slightly resistant";
                case HitData.DamageModifier.Immune: case HitData.DamageModifier.Ignore: return "immune";
                case HitData.DamageModifier.Weak: return "weak";
                case HitData.DamageModifier.VeryWeak: return "very weak";
                case HitData.DamageModifier.SlightlyWeak: return "slightly weak";
                default: return null;
            }
        }

        internal void Destroy() { if (_root != null) Object.Destroy(_root.gameObject); }
    }
}
