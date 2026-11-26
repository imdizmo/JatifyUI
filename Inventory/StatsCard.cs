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
        private TextMeshProUGUI _povL, _povR; private float _povH; private string _povKey; private RectTransform _povTabs;
        private readonly List<(string name, bool open, System.Action press)> _tabs = new List<(string, bool, System.Action)>();
        private bool PovTick()
        {
            var rows = Pov.StatRows(); if (rows == null || rows.Count == 0) { _povH = 0f; return false; }
            if (_povL == null)
            {
                _povL = Kit.Text(_root, "PovLabels", "", Fonts.Medium, 12.5f, Theme.C(_t.dim)); _povL.richText = true; _povL.lineSpacing = 18f;
                _povR = Kit.Text(_root, "PovValues", "", Fonts.Medium, 12.5f, Color.white); _povR.richText = true; _povR.lineSpacing = 18f; _povR.alignment = TextAlignmentOptions.TopRight;
                _povTabs = Kit.Node(_root, "PovTabs");
            }
            Pov.StatTabs(_tabs);
            var l = new System.Text.StringBuilder(); var r = new System.Text.StringBuilder(); int lines = 0, tabsAt = -1;
            for (int i = 0; i < rows.Count && lines < 40; i++)
            {
                var row = rows[i];
                if (tabsAt < 0 && row.Kind == 1 && i > 0 && rows[i - 1].Label != null && row.Label != "Resistances" && rows[i - 1].Kind != 1 && lines > 8) { tabsAt = lines; l.Append("\n\n"); r.Append("\n\n"); lines += 2; }   // the pills' line, before the first list heading
                // every line the same height in both columns (a smaller size on one side only let the values drift down the list)
                if (row.Kind == 1) { l.Append($"<color={Hex(_t.mute)}><cspace=1.5><b>{row.Label.ToUpperInvariant()}</b></cspace></color>\n"); r.Append("\n"); }
                else if (row.Kind == 2) { l.Append($"<color={Hex(_t.mute)}>{row.Label}</color>\n"); r.Append("\n"); }
                else { l.Append(row.Label).Append("\n"); r.Append(row.Value).Append("\n"); }
                lines++;
            }
            string key = l.ToString() + r + string.Join(",", _tabs.ConvertAll(t => t.name + t.open));
            float line = 12.5f * 1.2f + 18f * 0.125f;
            if (key != _povKey)
            {
                _povKey = key; _povL.text = l.ToString(); _povR.text = r.ToString();
                _povH = Mathf.Max(_povL.GetPreferredValues(_povL.text, 240f, 0f).y, lines * line);
                _povL.rectTransform.At(0, 36, 240, _povH); _povR.rectTransform.At(110, 36, 130, _povH); _povL.textWrappingMode = TextWrappingModes.NoWrap; _povL.overflowMode = TextOverflowModes.Overflow;
                for (int i = _povTabs.childCount - 1; i >= 0; i--) Object.Destroy(_povTabs.GetChild(i).gameObject);
                float per = _povH / Mathf.Max(1, lines), x = 0f;
                _povTabs.At(0, 36 + (tabsAt < 0 ? 0 : tabsAt) * per + 4f, 240, 24); _povTabs.gameObject.SetActive(tabsAt >= 0 && _tabs.Count > 1);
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
            if (_povL != null) { if (_povL.gameObject.activeSelf != pov) { _povL.gameObject.SetActive(pov); _povR.gameObject.SetActive(pov); if (!pov) _povTabs.gameObject.SetActive(false); } }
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
