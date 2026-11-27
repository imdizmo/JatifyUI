using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jatify.UI
{
    // Our recipe list (design: "Ready to craft" / "Missing something" sections; list rows with icon,
    // name and what is missing, or a 4-wide grid of 42 px cells with an ember dot when something is
    // missing). Data is Valheim's own m_availableRecipes; clicking calls Valheim's SetRecipe, so the
    // detail card, crafting and upgrading stay vanilla. Vanilla's list stays alive but invisible.
    internal sealed class RecipeView
    {
        private static readonly FieldInfo Avail = AccessTools.Field(typeof(InventoryGui), "m_availableRecipes");
        private static readonly MethodInfo SetRecipe = AccessTools.Method(typeof(InventoryGui), "SetRecipe");
        private static readonly MethodInfo Selected = AccessTools.Method(typeof(InventoryGui), "GetSelectedRecipeIndex");
        private readonly RectTransform _root, _content;
        private readonly ThemeData _t;
        private string _key;

        // Favourite recipes (design: star on the detail card, ★ in the list), saved with the character.
        internal const string FavKey = "jatify.favs";
        internal static string Favs => Player.m_localPlayer != null && Player.m_localPlayer.m_customData.TryGetValue(FavKey, out var v) ? v : "";
        internal static bool IsFav(Recipe r) => r != null && ("," + Favs + ",").Contains("," + r.name + ",");
        internal static void ToggleFav(Recipe r)
        {
            var p = Player.m_localPlayer; if (p == null || r == null) return;
            var set = new List<string>(Favs.Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries));
            if (!set.Remove(r.name)) set.Add(r.name);
            if (set.Count == 0) p.m_customData.Remove(FavKey); else p.m_customData[FavKey] = string.Join(",", set);
        }

        private RectTransform _sep, _bar, _ctop, _desc; private float _top;
        private struct Entry { public Recipe Recipe; public ItemDrop.ItemData Item; public bool Can; public int Index; }

        // Minimal: the list's bottom edge raised by this much (room for buttons under it)
        internal void Lift(float by) { if (_root != null && Mathf.Abs(_root.sizeDelta.y - (416f - by)) > 0.5f) _root.sizeDelta = new Vector2(_root.sizeDelta.x, 416f - by); }
        internal RecipeView(RectTransform crafting, ThemeData t, Ledger l)
        {
            _t = t;
            var vanilla = crafting.Find("RecipeList");
            if (vanilla != null)
            {
                var cg = vanilla.GetComponent<CanvasGroup>() ?? l.Added(vanilla.gameObject.AddComponent<CanvasGroup>());
                var (a0, b0) = (cg.alpha, cg.blocksRaycasts);
                l.Do(() => { cg.alpha = 0f; cg.blocksRaycasts = false; }, () => { if (cg != null) { cg.alpha = a0; cg.blocksRaycasts = b0; } });
            }
            // design: list column 210 wide + 18/10 padding, a line on its right; here 236 wide from x 4, y 178
            _root = Kit.Node(crafting, "jatify-recipes"); l.Own(_root);
            if (Cfg.Minimal) _root.At(0, 76, 196, 416); else _root.At(4, 196, 236, 590);   // Minimal: the left column under the search, 196 wide
            var hit = _root.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);
            _root.gameObject.AddComponent<RectMask2D>();
            var sep = Kit.Img(crafting, "jatify-listline", null, Theme.C(t.glassLine)); l.Own(sep); if (Cfg.Minimal) sep.rectTransform.At(204, 44, 1, 448); else sep.rectTransform.At(244, 191, 1, 599);
            _sep = sep.rectTransform;
            _ctop = crafting.Find("jatify-ctopline") as RectTransform; _desc = crafting.Find("Decription") as RectTransform;
            _content = Kit.Node(_root, "Content");
            _content.anchorMin = new Vector2(0f, 1f); _content.anchorMax = new Vector2(1f, 1f); _content.pivot = new Vector2(0.5f, 1f); _content.anchoredPosition = Vector2.zero;
            var sr = _root.gameObject.AddComponent<ScrollRect>(); sr.content = _content; sr.horizontal = false; sr.scrollSensitivity = Kit.ScrollSpeed; sr.movementType = ScrollRect.MovementType.Clamped;
            // a thin thumb on the right shows how far down you are (#35), only while the list is longer than its view; it can be dragged
            var bar = _bar = Kit.Node(_root, "Bar").At(231, 2, 4, 586);
            var track = bar.gameObject.AddComponent<Image>(); track.color = Color.clear; track.raycastTarget = true;   // a click beside the thumb pages
            var thumb = Kit.Panel(bar, "Handle", Theme.C(t.line2), 2); thumb.rectTransform.Fill(); thumb.raycastTarget = true;
            var sb = bar.gameObject.AddComponent<Scrollbar>(); sb.direction = Scrollbar.Direction.BottomToTop; sb.handleRect = thumb.rectTransform; sb.targetGraphic = thumb;
            sr.verticalScrollbar = sb; sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        // RecipeDataPair's getters, looked up once (Traverse per recipe per frame cost ~2 ms with 177 recipes)
        private static readonly System.Type Pair = Avail.FieldType.GetGenericArguments()[0];
        private static readonly PropertyInfo PRecipe = AccessTools.Property(Pair, "Recipe"), PItem = AccessTools.Property(Pair, "ItemData"), PCan = AccessTools.Property(Pair, "CanCraft");
        private readonly List<Entry> _entries = new List<Entry>();
        private List<Entry> Read(InventoryGui g)
        {
            _entries.Clear();
            if (!(Avail.GetValue(g) is IList raw)) return _entries;
            for (int i = 0; i < raw.Count; i++)
            {
                var o = raw[i];
                _entries.Add(new Entry { Recipe = (Recipe)PRecipe.GetValue(o), Item = (ItemDrop.ItemData)PItem.GetValue(o), Can = (bool)PCan.GetValue(o), Index = i });
            }
            return _entries;
        }
        private readonly System.Text.StringBuilder _sb = new System.Text.StringBuilder();
        private int _selShown = -2; private float _next;

        internal void Tick(InventoryGui g)
        {
            if (g == null || !InventoryGui.IsVisible()) return;
            float top = !Cfg.Minimal && CraftFilter.SubRow ? 32f : 0f;   // under Weapons / Armour the kinds' row takes the list's top (Minimal has no kinds row)
            if (top != _top)
            {
                _top = top; _root.At(4, 196 + top, 236, 590 - top); _sep.At(244, 191 + top, 1, 599 - top); _bar.At(231, 2, 4, 586 - top);
                if (_ctop != null) _ctop.At(-14, 191 + top, 670, 1);
                if (_desc != null) { _desc.anchoredPosition = new Vector2(-4f, -196f - top); _desc.sizeDelta = new Vector2(386f, 590f - top); }   // as CraftingStyle sets it; its undo puts vanilla's back
            }
            int sel = (int)Selected.Invoke(g, new object[] { false });
            if (sel == _selShown && Time.unscaledTime < _next && !_force) return;
            _force = false;   // a pick shows at once; the rest is checked 4 times a second
            _selShown = sel; _next = Time.unscaledTime + 0.25f;
            var entries = Read(g);
            _sb.Clear().Append(CraftFilter.Grid).Append('|').Append(CraftFilter.ByAvail).Append('|').Append(Favs).Append('|').Append(sel).Append('|').Append(CraftingStyle.Salvaging).Append('|');
            foreach (var c in _shut) _sb.Append(c).Append(',');
            foreach (var e in entries) _sb.Append('|').Append(e.Recipe.name).Append(e.Can ? '1' : '0').Append(e.Item?.m_quality ?? 0);
            var key = _sb.ToString();
            if (key == _key) return;                       // rebuilt only when the list or selection changes
            _key = key;
            foreach (Transform c in _content) Object.Destroy(c.gameObject);
            if (Cfg.Minimal)
            {
                float h = Grouped(entries, sel, g);
                if (entries.Count == 0) { var none = Kit.Text(_content, "None", CraftFilter.Query.Length > 0 ? "No recipes match." : CraftFilter.ReadyOnly ? "Nothing you can make here yet." : "No recipes here.", Fonts.Medium, 12f, Theme.C(_t.mute)); none.rectTransform.At(8, 8, 180, 40); none.textWrappingMode = TextWrappingModes.Normal; h = 48f; }
                _content.sizeDelta = new Vector2(0f, h + 6f); return;
            }
            var ready = entries.Where(e => e.Can).ToList(); var missing = entries.Where(e => !e.Can).ToList();
            float y = 6f;
            if (CraftFilter.ByAvail)
            {
                y = Section($"{(CraftingStyle.Salvaging ? "CAN SALVAGE" : "READY TO CRAFT")} · {ready.Count}", Theme.C(_t.accent), ready, sel, g, y);
                y = Section($"MISSING SOMETHING · {missing.Count}", Theme.SoftEmber(_t), missing, sel, g, y + 8f);
            }
            else y = Section($"ALL RECIPES · {entries.Count}", Theme.C(_t.mute), entries, sel, g, y);
            _content.sizeDelta = new Vector2(0f, y + 10f);
        }

        // Minimal (WoW professions style): the recipes under their category (Weapons, Armour, ...), each heading folds; a row is
        // the icon, the name and how many you can make now
        private static readonly HashSet<string> _shut = new HashSet<string>();
        internal static void Fold(string cat) { if (!_shut.Remove(cat)) _shut.Add(cat); Refresh(); }
        private static bool _force;
        internal static void Refresh() => _force = true;   // a fold, search or filter change: checked on the next frame   // dev: as a click on the heading
        private float Grouped(List<Entry> entries, int sel, InventoryGui g)
        {
            float y = 2f;
            foreach (var cat in CraftFilter.Cats.Skip(1))
            {
                var list = entries.Where(e => CraftFilter.CatOf(e.Recipe.m_item.m_itemData) == cat).ToList(); if (list.Count == 0) continue;
                bool shut = _shut.Contains(cat);
                var head = Kit.Img(_content, "Cat", null, new Color(0, 0, 0, 0)); head.rectTransform.At(2, y, 190, 22); head.raycastTarget = true;
                var chev = Kit.Img(head.rectTransform, "Caret", Kit.Caret(), Theme.C(_t.dim), false); chev.rectTransform.At(4, 6.5f, 9, 9); chev.rectTransform.pivot = new Vector2(0.5f, 0.5f); chev.rectTransform.anchoredPosition += new Vector2(4.5f, -4.5f); chev.rectTransform.localEulerAngles = new Vector3(0f, 0f, shut ? 90f : 0f);   // ▾ open, ▸ folded
                var ht = Kit.Text(head.rectTransform, "T", cat.ToUpperInvariant(), Fonts.Mono, 10f, Theme.C(_t.dim)); ht.characterSpacing = 8f; ht.rectTransform.At(16, 2, 140, 20); ht.alignment = TextAlignmentOptions.MidlineLeft;
                var hn = Kit.Text(head.rectTransform, "N", list.Count.ToString(), Fonts.Mono, 10f, Theme.C(_t.mute)); hn.alignment = TextAlignmentOptions.MidlineRight; hn.rectTransform.At(150, 2, 36, 20);
                var c0 = cat; head.gameObject.AddComponent<Button>().onClick.AddListener(() => Fold(c0));
                y += 24f;
                if (shut) continue;
                foreach (var e in list) y = MiniRow(e, y, e.Index == sel, g);
            }
            return y;
        }

        private float MiniRow(Entry e, float y, bool on, InventoryGui g)
        {
            var (bg, fill) = Kit.Box(_content, "Row", on ? Theme.C(_t.accentSoft) : new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), 5);
            bg.rectTransform.At(2, y, 190, 26);
            if (on) { var edge = Kit.Img(bg.rectTransform, "Edge", null, Theme.C(_t.accent)); edge.rectTransform.At(0, 3, 2, 20); }
            var icon = Kit.Img(bg.rectTransform, "Icon", e.Recipe.m_item.m_itemData.GetIcon(), e.Can ? Color.white : new Color(1f, 1f, 1f, 0.5f), false);
            icon.rectTransform.At(7, 4, 18, 18); icon.preserveAspect = true;
            var name = Kit.Text(bg.rectTransform, "Name", Name(e), Fonts.Medium, 12.5f, e.Can ? Theme.C(_t.text) : Theme.C(_t.mute));
            name.rectTransform.At(31, 0, 128, 26); name.alignment = TextAlignmentOptions.MidlineLeft; name.overflowMode = TextOverflowModes.Ellipsis;
            int n = e.Item == null ? CanMake(e.Recipe) : 0;   // upgrades: one at a time, no count
            if (n > 0) { var ct = Kit.Text(bg.rectTransform, "N", n > 99 ? "99+" : n.ToString(), Fonts.Mono, 10.5f, Theme.C(_t.accent)); ct.alignment = TextAlignmentOptions.MidlineRight; ct.rectTransform.At(150, 0, 34, 26); }
            Click(bg, fill, e, g, on);
            return y + 26f;
        }

        // how many you can make now, from the bag and (when on) nearby chests
        private static int CanMake(Recipe r)
        {
            var p = Player.m_localPlayer; if (p == null) return 0; int max = int.MaxValue;
            foreach (var res in r.m_resources)
            {
                if (!Stock.Applies(p, res)) continue; int need = res.GetAmount(1); if (need <= 0) continue;
                max = Mathf.Min(max, Stock.Count(p, res.m_resItem.m_itemData.m_shared.m_name) / need);
            }
            return max == int.MaxValue ? 0 : max;
        }

        private float Section(string title, Color c, List<Entry> list, int sel, InventoryGui g, float y)
        {
            if (list.Count == 0) return y;
            var l = Kit.Text(_content, "Label", title, Fonts.Mono, 12.5f, c); l.characterSpacing = 8f; l.rectTransform.At(10, y, 220, 18);   // crafting text: +2 px (user)
            y += 22f;
            if (CraftFilter.Grid)
            {
                for (int i = 0; i < list.Count; i++) Cell(list[i], 10 + (i % 4) * 47, y + (i / 4) * 47, list[i].Index == sel, g);
                return y + ((list.Count + 3) / 4) * 47f;
            }
            foreach (var e in list) y = Row(e, y, e.Index == sel, g);
            return y;
        }

        private float Row(Entry e, float y, bool on, InventoryGui g)
        {
            var miss = e.Can ? "" : Missing(e);
            float h = miss.Length > 0 ? 52f : 44f;
            var (bg, fill) = Kit.Box(_content, "Row", on ? Theme.C(_t.accentSoft) : new Color(0, 0, 0, 0), on ? Theme.C(_t.accent) : new Color(0, 0, 0, 0), 8);
            bg.rectTransform.At(4, y, 226, h);
            if (e.Item != null && Epic.On) { var tile = Kit.Node(bg.rectTransform, "RarityTile").At(6, (h - 32) / 2f, 32, 32); new RarityBg(tile, null, null, 7).Set(e.Item); }   // upgrading your own item: its rarity
            // a row you can't craft yet reads as clearly as the others: its Missing line says so (#16; dimmed, the names were hard to make out)
            var icon = Kit.Img(bg.rectTransform, "Icon", e.Recipe.m_item.m_itemData.GetIcon(), Color.white, false);
            icon.rectTransform.At(8, (h - 28) / 2f, 28, 28); icon.preserveAspect = true;
            var name = Kit.Text(bg.rectTransform, "Name", Name(e), Fonts.Medium, 15.5f, Theme.C(_t.text));
            bool fav = IsFav(e.Recipe);
            name.rectTransform.At(46, miss.Length > 0 ? 6 : 0, fav ? 160 : 176, miss.Length > 0 ? 22 : h); name.alignment = TextAlignmentOptions.MidlineLeft; name.overflowMode = TextOverflowModes.Ellipsis;
            if (fav) { var fs = Kit.Img(bg.rectTransform, "Fav", Kit.Star(), Theme.C(_t.stamina), false); fs.rectTransform.At(208, miss.Length > 0 ? 11 : (h - 10) / 2f, 10, 10); }
            if (miss.Length > 0) { var m = Kit.Text(bg.rectTransform, "Missing", "Missing: " + miss, Fonts.Medium, 13f, Theme.SoftEmber(_t)); m.rectTransform.At(46, 28, 176, 18); m.overflowMode = TextOverflowModes.Ellipsis; }
            Click(bg, fill, e, g, on);
            return y + h + 4f;
        }

        private void Cell(Entry e, float x, float y, bool on, InventoryGui g)
        {
            if (on) { var glow = Kit.Panel(_content, "Glow", Theme.C(_t.accentSoft), 11); glow.rectTransform.At(x - 3, y - 3, 48, 48); }
            var (bg, fill) = Kit.Box(_content, "Cell", Theme.C(_t.raised), on ? Theme.C(_t.accent) : Theme.C(_t.glassLine), 9);
            bg.rectTransform.At(x, y, 42, 42);
            var icon = Kit.Img(bg.rectTransform, "Icon", e.Recipe.m_item.m_itemData.GetIcon(), e.Can ? Color.white : new Color(0.45f, 0.45f, 0.45f, 1f), false);
            icon.rectTransform.At(6, 6, 30, 30); icon.preserveAspect = true;
            if (e.Item != null && Epic.On) new RarityBg(bg.rectTransform, icon, on ? null : bg, 8).Set(e.Item);   // the picked cell keeps its accent border
            if (e.Recipe.m_amount > 1) { var c = Kit.Text(bg.rectTransform, "Count", e.Recipe.m_amount.ToString(), Fonts.Mono, 10f, Color.white); c.alignment = TextAlignmentOptions.TopRight; c.rectTransform.At(2, 1, 37, 14); }
            if (IsFav(e.Recipe)) { var fs = Kit.Img(bg.rectTransform, "Fav", Kit.Star(), Theme.C(_t.stamina), false); fs.rectTransform.At(4, 4, 9, 9); }
            if (!e.Can) { var dot = Kit.Img(bg.rectTransform, "Dot", Kit.Circle(), Theme.SoftEmber(_t), false); dot.rectTransform.At(32, 32, 6, 6); }
            Click(bg, fill, e, g, on);
            var tip = bg.gameObject.AddComponent<UITooltip>(); var vt = g.m_playerGrid.m_elementPrefab.GetComponent<UITooltip>();
            if (vt != null) { tip.m_tooltipPrefab = vt.m_tooltipPrefab; tip.Set(Name(e), e.Can ? "" : "Missing: " + Missing(e)); ItemTip.For(tip, () => e.Recipe.m_item.m_itemData, e.Item != null ? e.Item.m_quality + 1 : 1, crafting: true, note: e.Can ? null : "Missing: " + Missing(e)); }
        }

        private static void Click(Image bg, Image fill, Entry e, InventoryGui g, bool on)
        {
            bg.raycastTarget = true;
            var b = bg.gameObject.AddComponent<Button>(); b.targetGraphic = fill;
            var cb = b.colors; cb.highlightedColor = new Color(1.35f, 1.35f, 1.4f); b.colors = cb;
            int idx = e.Index; b.onClick.AddListener(() => SetRecipe.Invoke(g, new object[] { idx, false }));
        }

        private static string Name(Entry e)
        {
            var n = Localization.instance.Localize(e.Recipe.m_item.m_itemData.m_shared.m_name);
            if (e.Item != null) n += $" · level {e.Item.m_quality + 1}";
            else if (e.Recipe.m_amount > 1) n += " ×" + e.Recipe.m_amount;
            return n;
        }

        private static string Missing(Entry e)
        {
            var p = Player.m_localPlayer; if (p == null) return "";
            int q = e.Item != null ? e.Item.m_quality + 1 : 1;
            var parts = new List<string>();
            foreach (var r in e.Recipe.m_resources)
            {
                if (!Stock.Applies(p, r)) continue;   // upgrader resources only at an upgrader station
                int need = r.GetAmount(q), have = Stock.Count(p, r.m_resItem.m_itemData.m_shared.m_name);
                if (need > have) parts.Add($"{Localization.instance.Localize(r.m_resItem.m_itemData.m_shared.m_name)} ×{need - have}");
            }
            return string.Join(", ", parts);
        }
    }
}
