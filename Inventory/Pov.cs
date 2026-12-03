using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;

namespace Jatify.UI
{
    // Path of Valheiman 6: its equipment system keeps rings, trinkets, wallet and keys in 8 hidden rows under the bag of the
    // player inventory and sizes the grid itself (Player.SetInventorySize). Two mods reshaping one grid push gear out of it,
    // so while its equipment system is on, Jatify stands aside exactly as for AzuEPI / ExtraSlots: no rows of ours, no save
    // packing. PoV draws its own cells. Soft: its public Valheiman.Api by reflection.
    internal static class Pov
    {
        internal const string Guid = "treextr.pathofvalheiman";
        private static bool? _present;
        private static PropertyInfo _on, _cells; private static MethodInfo _gridPos; private static PropertyInfo _cellId;

        // installed at all (its equipment system on or not): whose chest crafting applies
        internal static bool Installed => BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(Guid);
        private static bool Present
        {
            get
            {
                if (_present != null) return _present.Value;
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out var info)) { if (Epic.Started) _present = false; return false; }   // plugins still loading: ask again
                if (info.Instance == null) return false;
                var eq = info.Instance.GetType().Assembly.GetType("Valheiman.Api.Equipment");
                _on = eq != null ? AccessTools.Property(eq, "On") : null;
                _cells = eq != null ? AccessTools.Property(eq, "Cells") : null;
                _gridPos = eq != null ? AccessTools.Method(eq, "GridPosition", new[] { typeof(Player), typeof(string) }) : null;
                _present = _on != null;
                Log.Info($"Path of Valheiman found: API {(_on != null && _gridPos != null ? "bound" : "missing (Jatify keeps its rows)")}");
                return _present.Value;
            }
        }

        // PoV's equipment rows are in the grid (it turns them off itself when AzuEPI / ExtraSlots are installed)
        private static int _frame = -1; private static bool _drives;
        internal static bool Drives
        {
            get
            {
                if (!Present) return false;
                if (_frame == UnityEngine.Time.frameCount) return _drives; _frame = UnityEngine.Time.frameCount;
                try { _drives = (bool)_on.GetValue(null); } catch (Exception e) { Log.Warn("PoV Equipment.On: " + e.Message); _present = false; _drives = false; }
                return _drives;
            }
        }

        // PoV draws its equipment in a window of its own, placed against Valheim's crafting panel: over our bag in Classic,
        // behind our crafting window in Minimal. Its cells are laid over our own slots instead (user: "map their slots to
        // ours"), as AzuEPI's are; its portrait, title and wooden board are not shown. PoV re-places its cells in its
        // LateUpdate, so ours runs right after it (a postfix on its sheet's Tick). Soft: by name, and if a name is gone the
        // cell just stays where PoV put it.
        private static UnityEngine.Transform _sheet;
        private static readonly System.Collections.Generic.HashSet<UnityEngine.RectTransform> _styled = new System.Collections.Generic.HashSet<UnityEngine.RectTransform>();
        private static Func<string, UnityEngine.RectTransform> _doll;
        private static Func<int, UnityEngine.RectTransform> _extra; private static Func<int, int, UnityEngine.RectTransform> _quick;
        internal static int SmallCount { get; private set; }
        // rings and the slots PoV unlocks later, in the order they fill our small-slot rows under the doll
        private static readonly string[] Small = { "Ring0", "Ring1", "Ring2", "Ring3", "Ring4", "Ring5", "Ring6", "Ring7", "Ring8", "Ring9", "Earring", "Tome" };
        private static readonly string[] Big = { "Trinket2", "Trinket3", "TrinketHand" };
        // its quiver and utility rows: a pouch each, opened from a tab on our panel's right edge like the key pouch (user)
        private static readonly string[][] Pouches = { new[] { "Quiver", "Arrow0", "Arrow1", "Arrow2" }, new[] { "UtilityWisp", "UtilityWishbone", "Utility", "BeltLantern" } };
        private static Func<int, int, UnityEngine.RectTransform> _popCell;
        private static readonly string[] Keys = { "Key0", "Key1", "Key2", "Key3", "Key4", "Key5", "Key6", "Key7" };
        private static Func<int, UnityEngine.RectTransform> _pouchCell;
        // under the bag: (cell, line, column)
        private static readonly (string pov, int row, int col)[] Quick = { ("Food0", 0, 0), ("Food1", 0, 1), ("Food2", 0, 2), ("Potion0", 0, 5), ("Potion1", 0, 6), ("Potion2", 0, 7),
            ("Tool0", 1, 0), ("Tool1", 1, 1), ("Tool2", 1, 2), ("Tool3", 1, 3), ("Tool4", 1, 4), ("Tool5", 1, 5), ("Tool6", 1, 6), ("Tool7", 1, 7) };
        private static readonly UnityEngine.Vector3[] _a = new UnityEngine.Vector3[4], _b = new UnityEngine.Vector3[4];
        private static readonly (string pov, string ours)[] DollMap = { ("Helmet", "Head"), ("Chest", "Chest"), ("Legs", "Legs"), ("Cape", "Cape"), ("Belt", "Belt"), ("Trinket", "Trinket") };
        private static readonly string[] Chrome = { "Opaque underlay", "Equipment and crafting frame", "Equipment and crafting frame/Crafting wood", "Portrait backdrop", "Character", "Extra rows", "Extra rows/Crafting wood" };   // the last two: the wooden strip its open rows sit on

        private static readonly System.Collections.Generic.List<BepInEx.Configuration.ConfigEntry<bool>> _wasOn = new System.Collections.Generic.List<BepInEx.Configuration.ConfigEntry<bool>>();
        private static void Quiet(BepInEx.Configuration.ConfigEntry<bool> e, bool value)
        {
            var f = e.ConfigFile; bool save = f.SaveOnConfigSet;
            f.SaveOnConfigSet = false; e.Value = value; f.SaveOnConfigSet = save;
        }
        // PoV's config file is written whenever one of its settings changes, and that wrote our two "off for now" values with
        // it: they then stayed off for good, with Jatify UI removed too. After each such write the file is written once more
        // with the player's own values. A change the player makes to one of the two is theirs from then on.
        private static BepInEx.Configuration.ConfigFile _povFile; private static bool _keeping;
        private static void KeepOn(object sender, BepInEx.Configuration.SettingChangedEventArgs a)
        {
            if (_keeping || _povFile == null) return;
            _wasOn.RemoveAll(e => ReferenceEquals(e, a.ChangedSetting));
            if (_wasOn.Count == 0 || !_povFile.SaveOnConfigSet) return;
            _keeping = true;
            try { foreach (var e in _wasOn) Quiet(e, true); _povFile.Save(); foreach (var e in _wasOn) Quiet(e, false); }
            catch (Exception e) { Log.Warn("PoV settings: " + e.Message); }
            finally { _keeping = false; }
        }
        internal static void Restore() { if (_povFile != null) { _povFile.SettingChanged -= KeepOn; _povFile = null; } Look.RemoveStatusBar("pov-shield"); _shieldAsked = false; _qsAsked = false; foreach (var e in _wasOn) Quiet(e, true); _wasOn.Clear(); if (_levelCg != null) _levelCg.alpha = 1f; if (_stripCg != null) _stripCg.alpha = 1f; if (_hudOwn != null) { _hudOwn.alpha = 1f; _hudOwn.blocksRaycasts = true; } if (_pageBack != null) UnityEngine.Object.Destroy(_pageBack.gameObject); }
        internal static void Hook(Harmony h)
        {
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out var info) || info.Instance == null) return;
            var tick = AccessTools.Method(info.Instance.GetType().Assembly.GetType("PassiveTree.Gear.Sheet"), "Tick");
            if (tick == null) { Log.Info("Path of Valheiman: its equipment sheet is not where 6.0.11 had it; its own window stays"); return; }
            h.Patch(tick, postfix: new HarmonyMethod(typeof(Pov), nameof(AfterTick)));
            // its skill-gem board inside our Skills tab: shown while that tab is open, and laid out for the place we give it
            var gp = info.Instance.GetType().Assembly.GetType("PassiveTree.Gems.GemBoardPanel");
            MethodInfo show = gp != null ? AccessTools.Method(gp, "Show") : null, fit = gp != null ? AccessTools.Method(gp, "Fit") : null;
            if (show != null && fit != null)
            {
                h.Patch(show, prefix: new HarmonyMethod(typeof(Pov), nameof(GemsShow)));
                h.Patch(fit, prefix: new HarmonyMethod(typeof(Pov), nameof(GemsFit)));
            }
            // two of its interface options off while we run: its block-layout item tooltip (user: ours instead; with it off PoV leaves
            // Valheim's tooltip alone, and ours reads that) and its category grid in the crafting panel (it is off by PoV's own
            // choice beside other crafting windows; ours is one). In memory only: its config file is not written by us, and the
            // values go back when we unload.
            foreach (var name in new[] { "CustomItemTooltip", "CraftByCategory" })
            {
                var e = AccessTools.Field(info.Instance.GetType(), name)?.GetValue(null) as BepInEx.Configuration.ConfigEntry<bool>;
                if (e == null || !e.Value) continue;
                Quiet(e, false); _wasOn.Add(e);
            }
            if (_wasOn.Count > 0) { _povFile = _wasOn[0].ConfigFile; _povFile.SettingChanged += KeepOn; }
        }

        private static readonly System.Collections.Generic.Dictionary<UnityEngine.RectTransform, bool> _tabOpen = new System.Collections.Generic.Dictionary<UnityEngine.RectTransform, bool>();
        // PoV holds Valheim's own skills at a fixed level (its "Disable vanilla progression", on by default)
        private static PropertyInfo _frozen; private static bool _frozenAsked;
        internal static bool SkillsFrozen
        {
            get
            {
                if (!Drives) return false;
                if (!_frozenAsked) { _frozenAsked = true; _frozen = AccessTools.Property(_on.DeclaringType.Assembly.GetType("Valheiman.Api.SkillFreeze"), "Frozen"); }
                try { return _frozen != null && (bool)_frozen.GetValue(null); } catch { return false; }
            }
        }
        internal static UnityEngine.RectTransform Gems;   // our Skills page's place for the board, or null while that page is closed
        private static void GemsShow(ref bool on) { if (Gems != null) on = true; }
        private static void GemsFit(ref UnityEngine.Vector2 pos, ref UnityEngine.Vector2 sz)
        {
            if (Gems == null || _sheet == null) return;
            Gems.GetWorldCorners(_a); var sr = (UnityEngine.RectTransform)_sheet;
            UnityEngine.Vector3 tl = sr.InverseTransformPoint(_a[1]), br = sr.InverseTransformPoint(_a[3]);
            pos = new UnityEngine.Vector2(tl.x - sr.rect.xMin, tl.y - sr.rect.yMax);
            sz = new UnityEngine.Vector2(UnityEngine.Mathf.Abs(br.x - tl.x), UnityEngine.Mathf.Abs(tl.y - br.y));
        }
        private static object _sheetObj;
        private static void AfterTick(object __instance) { _sheetObj = __instance; Lay(); CraftingStyle.RepairHome(); }
        // PoV's buttons have no names: its sheet's own fields say which is which. (field, our spot); a null spot hides it
        private static readonly (string field, string spot)[] Buttons = { ("foldTab", null), ("settingsButton", null), ("hudEditButton", null), ("ammoButton", null), ("utilityButton", null),
            ("keysButton", null) };   // its three row switches: those rows are always on our doll, the keys in our pouch
        private static Func<string, UnityEngine.RectTransform> _spot;

        // what PoV knows about an item (its implicits and affixes), as lines for our tooltip card's last block: PoV's own
        // tooltip is off beside ours, and those rows are not in Valheim's tooltip text. Through its public Valheiman.Api.Tooltip.
        private static MethodInfo _describe, _implicits; private static bool _tipBound;
        internal static void TipLines(ItemDrop.ItemData item, System.Collections.Generic.List<string> into)
        {
            if (item == null || into == null || !Present) return;
            try
            {
                if (!_tipBound)
                {
                    _tipBound = true;
                    var t = BepInEx.Bootstrap.Chainloader.PluginInfos[Guid].Instance.GetType().Assembly.GetType("Valheiman.Api.Tooltip");
                    _describe = t != null ? AccessTools.Method(t, "Describe") : null; _implicits = t != null ? AccessTools.Method(t, "Implicits") : null;
                }
                if (_implicits?.Invoke(null, new object[] { item }) is IEnumerable imp) foreach (var r in imp) Row(r, into);
                if (_describe != null)
                {
                    var args = new object[] { item, null }; var text = _describe.Invoke(null, args) as string;
                    if (args[1] is IEnumerable rows) foreach (var r in rows) Row(r, into);
                    if (!string.IsNullOrWhiteSpace(text)) foreach (var line in text.Split('\n')) if (line.Trim().Length > 0 && !into.Contains(line.Trim())) into.Add(line.Trim());
                }
            }
            catch (Exception e) { Log.Warn("PoV tooltip rows: " + e.Message); _describe = _implicits = null; }
        }
        private static void Row(object r, System.Collections.Generic.List<string> into)
        {
            var t = Traverse.Create(r); string name = t.Property("Name").GetValue<string>(), effect = t.Property("Effect").GetValue<string>();
            var tint = t.Property("Tint").GetValue<UnityEngine.Color>(); bool empty = t.Property("EmptySocket").GetValue<bool>();
            string head = string.IsNullOrEmpty(name) ? "" : $"<color=#{UnityEngine.ColorUtility.ToHtmlStringRGB(tint.a > 0f ? tint : UnityEngine.Color.white)}>{name}</color>";
            string line = empty ? (head.Length > 0 ? head : "Empty socket") : head.Length > 0 && !string.IsNullOrEmpty(effect) ? head + ": " + effect : head + effect;
            if (line.Length > 0) into.Add(line);
        }

        // PoV's quick cells for our HUD bars (its public Equipment API): kind "Food" / "Potion" / "Tool" / "Arrow", the cell's
        // place in its kind, what is in it, its key as PoV writes it, and whether the cell is unlocked
        internal struct HudCell { internal string Kind; internal int Index; internal ItemDrop.ItemData Item; internal string Key; internal bool Open; internal Vector2i Pos; }   // Pos: its cell in the player inventory (-1, -1 unknown)
        private static MethodInfo _itemIn, _isOpen, _keyLabel; private static PropertyInfo _cellKind, _cellIndex; private static bool _hudBound;
        private static readonly System.Collections.Generic.List<HudCell> _hud = new System.Collections.Generic.List<HudCell>();
        private static Player _hudFor; private static float _hudUntil;
        internal static System.Collections.Generic.List<HudCell> HudCells(Player p)
        {
            // asked five times a second, not every frame: each answer is a dozen reflection calls and strings per cell
            if (p == _hudFor && UnityEngine.Time.unscaledTime < _hudUntil) return _hud;
            _hudFor = p; _hudUntil = UnityEngine.Time.unscaledTime + 0.2f;
            _hud.Clear(); if (p == null || !Drives || _cells == null) return _hud;
            try
            {
                if (!_hudBound)
                {
                    _hudBound = true; var eq = _on.DeclaringType;
                    _itemIn = AccessTools.Method(eq, "ItemIn"); _isOpen = AccessTools.Method(eq, "IsOpen"); _keyLabel = AccessTools.Method(eq, "KeyLabel");
                }
                foreach (var c in (IEnumerable)_cells.GetValue(null))
                {
                    if (_cellId == null) _cellId = AccessTools.Property(c.GetType(), "Id");
                    if (_cellKind == null) { _cellKind = AccessTools.Property(c.GetType(), "Kind"); _cellIndex = AccessTools.Property(c.GetType(), "Index"); }
                    string kind = _cellKind.GetValue(c).ToString(); if (kind != "Food" && kind != "Potion" && kind != "Tool" && kind != "Arrow") continue;
                    string id = (string)_cellId.GetValue(c);
                    var at = new Vector2i(-1, -1); try { if (_gridPos != null) at = (Vector2i)_gridPos.Invoke(null, new object[] { p, id }); } catch { }
                    _hud.Add(new HudCell
                    {
                        Pos = at,
                        Kind = kind, Index = (int)_cellIndex.GetValue(c), Item = _itemIn?.Invoke(null, new object[] { p, id }) as ItemDrop.ItemData,
                        Key = (_keyLabel?.Invoke(null, new object[] { id }) as string ?? "").Replace("L-", "").Replace(" + ", " "), Open = _isOpen == null || (bool)_isOpen.Invoke(null, new object[] { p, id }),
                    });
                }
            }
            catch (Exception e) { Log.Warn("PoV HUD cells: " + (e.InnerException ?? e).Message); _hud.Clear(); }
            return _hud;
        }
        // PoV's own floating food / potion / arrow cells on the HUD: unseen while ours show them
        private static UnityEngine.CanvasGroup _hudOwn;
        // PoV's two level diamonds (character and craft level): under our minimap (user), not left of it where our effect icons
        // go. Claimed through its Valheiman.Api.HudPieces, so it stops placing the pair itself.
        private static UnityEngine.RectTransform _level; private static float _levelAsked; private static readonly UnityEngine.Vector3[] _lc = new UnityEngine.Vector3[4];
        // its level pair and its effects strip are HUD pieces that stayed up behind the open inventory, showing through the panels
        // (the numbers under our header tiles, the icons over the character): unseen while it is open, as our own HUD rows are
        private static UnityEngine.RectTransform _strip; private static UnityEngine.CanvasGroup _levelCg, _stripCg;
        private static void Quiet(UnityEngine.RectTransform piece, ref UnityEngine.CanvasGroup cg)
        {
            if (piece == null) return;
            if (cg == null) cg = piece.GetComponent<UnityEngine.CanvasGroup>() ?? piece.gameObject.AddComponent<UnityEngine.CanvasGroup>();
            // Layout mode shows it with the inventory open too, and its own fade and off switch apply
            float a = (InventoryGui.IsVisible() && !LayoutMode.On ? 0f : 1f) * (piece == _level ? Layout.Alpha("pov-level") : 1f);
            if (cg.alpha != a) { cg.alpha = a; cg.blocksRaycasts = a > 0f; }
        }
        // its rune shield (a second health pool): PoV draws it on Valheim's health bar, which our HUD replaces, so it was not on
        // screen at all. A bar of ours in the health column, from its public Valheiman.Api.Shield.
        private static bool _shieldAsked; private static System.Reflection.PropertyInfo _shOn, _shNow, _shMax;
        private static void ShieldBar()
        {
            if (_shieldAsked) return; _shieldAsked = true;
            var t = BepInEx.Bootstrap.Chainloader.PluginInfos[Guid].Instance.GetType().Assembly.GetType("Valheiman.Api.Shield"); if (t == null) return;
            _shOn = AccessTools.Property(t, "Enabled"); _shNow = AccessTools.Property(t, "Current"); _shMax = AccessTools.Property(t, "Max"); if (_shOn == null || _shNow == null || _shMax == null) return;
            Look.AddStatusBar("pov-shield", "Shield", new UnityEngine.Color(0.42f, 0.74f, 1f), () => { try { return (float)_shNow.GetValue(null); } catch { return 0f; } },
                () => { try { return (bool)_shOn.GetValue(null) ? (float)_shMax.GetValue(null) : 0f; } catch { return 0f; } }, -10);
        }
        // its quick stack and bag sort (a skill tree reward, "Tidy pack"): once the player has it, our To chests and Sort buttons
        // and keys run PoV's, by its rules (user: a mod that adds what we add keeps it). Its two small buttons give way to ours
        // through its API, and its stacking leaves our locked slots alone. False: not there (no node, or not found) - ours runs.
        private static bool _qsAsked; private static System.Reflection.PropertyInfo _qsOn; private static System.Reflection.MethodInfo _qsRun, _qsSort;
        private static bool Tidy()
        {
            if (!Drives) return false;
            if (!_qsAsked)
            {
                _qsAsked = true;
                var asm = BepInEx.Bootstrap.Chainloader.PluginInfos[Guid].Instance.GetType().Assembly; var api = asm.GetType("Valheiman.Api.QuickStack"); var own = asm.GetType("PassiveTree.QuickStack");
                _qsOn = AccessTools.Property(api, "Available"); _qsRun = AccessTools.Method(own, "Run", new[] { typeof(Player) }); _qsSort = AccessTools.Method(own, "Sort", new[] { typeof(Player) });
                try
                {
                    AccessTools.Method(api, "HostButtons")?.Invoke(null, new object[] { "Jatify UI" });
                    AccessTools.Method(api, "Lock")?.Invoke(null, new object[] { "Jatify UI", (Func<Player, Vector2i, bool>)((pl, at) => pl == Player.m_localPlayer && InvActions.Locked(at.x, at.y)) });
                }
                catch (Exception e) { Log.Warn("Path of Valheiman quick stack: " + (e.InnerException ?? e).Message); }
            }
            try { return _qsOn != null && (bool)_qsOn.GetValue(null); } catch { return false; }
        }
        internal static bool QuickStack(Player p) { if (!Tidy() || _qsRun == null) return false; _qsRun.Invoke(null, new object[] { p }); return true; }
        internal static bool Sort(Player p) { if (!Tidy() || _qsSort == null) return false; _qsSort.Invoke(null, new object[] { p }); return true; }

        internal static void LevelUnder(UnityEngine.RectTransform map)
        {
            Quiet(_level, ref _levelCg); if (_strip == null && Hud.instance != null && Hud.instance.m_rootObject != null) _strip = Hud.instance.m_rootObject.transform.Find("PT_BuffStrip") as UnityEngine.RectTransform;
            // its effects strip repeats what our effects row already shows (they are ordinary status effects): never drawn
            if (_strip != null) { if (_stripCg == null) _stripCg = _strip.GetComponent<UnityEngine.CanvasGroup>() ?? _strip.gameObject.AddComponent<UnityEngine.CanvasGroup>(); if (_stripCg.alpha != 0f) { _stripCg.alpha = 0f; _stripCg.blocksRaycasts = false; } }
            ShieldBar();
            Tidy();
            if (map == null || !map.gameObject.activeInHierarchy) return;
            if (_level == null)
            {
                if (UnityEngine.Time.unscaledTime < _levelAsked) return;
                _levelAsked = UnityEngine.Time.unscaledTime + 2f;
                var asm = BepInEx.Bootstrap.Chainloader.PluginInfos[Guid].Instance.GetType().Assembly;
                var w = AccessTools.Field(asm.GetType("PassiveTree.UI.HudWidget"), "Instance")?.GetValue(null) as UnityEngine.Component; if (w == null) return;
                _level = AccessTools.Property(w.GetType(), "PanelRect")?.GetValue(w) as UnityEngine.RectTransform; if (_level == null) return;
                AccessTools.Method(asm.GetType("Valheiman.Api.HudPieces"), "Claim")?.Invoke(null, new object[] { "level", "Jatify UI" });
            }
            map.GetWorldCorners(_lc); UnityEngine.Vector3 under = (_lc[0] + _lc[3]) * 0.5f; float unit = (_lc[3].x - _lc[0].x) / UnityEngine.Mathf.Max(1f, map.rect.width);
            _level.GetWorldCorners(_lc); float h = _lc[1].y - _lc[0].y;
            var at = new UnityEngine.Vector3(under.x, under.y - h * 0.5f - 10f * unit, _level.position.z);
            // placed here every pass, then Layout mode's saved place for it (Minimal): a piece of its own, "pov-level"
            if ((_level.position - at).sqrMagnitude > 0.01f) _level.position = at;
            Layout.Apply("pov-level", _level, 1f, holder: false, ownFade: true);
        }

        internal static void HideOwnHud()
        {
            if (_hudOwn == null)
            {
                var t = Hud.instance != null && Hud.instance.m_healthPanel != null ? Hud.instance.m_healthPanel.parent.Find("Valheiman food and arrows") : null; if (t == null) return;
                _hudOwn = t.GetComponent<UnityEngine.CanvasGroup>() ?? t.gameObject.AddComponent<UnityEngine.CanvasGroup>();
            }
            if (_hudOwn.alpha != 0f) { _hudOwn.alpha = 0f; _hudOwn.blocksRaycasts = false; }
        }

        // PoV's character sheet, read off its own stats page (it has no public list of these, formatted): kind 0 a "label value"
        // row, 1 a heading, 2 a note under the row before. The page is kept switched on but unseen, so PoV keeps it up to date.
        internal struct StatRow { internal int Kind; internal string Label, Value; }
        private static readonly System.Collections.Generic.List<StatRow> _stat = new System.Collections.Generic.List<StatRow>();
        private static readonly System.Collections.Generic.List<TMPro.TMP_Text> _tx = new System.Collections.Generic.List<TMPro.TMP_Text>();
        private static readonly System.Text.RegularExpressions.Regex Tags = new System.Text.RegularExpressions.Regex("</?(link|u|b|i|size|color|sprite|font|material|mark|nobr)[^>]*>");
        private static string Plain(TMPro.TMP_Text t) => t == null ? "" : Tags.Replace(t.text ?? "", "").Trim();
        internal static System.Collections.Generic.List<StatRow> StatRows()
        {
            _stat.Clear(); if (!Drives || _sheet == null) return null;
            var page = _sheet.Find("Character stats"); if (page == null) return null;
            // its sheet object: shown (its own switch, so it refreshes) and ticked by us, since PoV only does that on its Stats layer
            var stats = _sheetObj != null ? AccessTools.Property(_sheetObj.GetType(), "StatsSheet")?.GetValue(_sheetObj) : null; if (stats == null) return null;
            if (!page.gameObject.activeSelf) AccessTools.Method(stats.GetType(), "Show")?.Invoke(stats, new object[] { true });
            AccessTools.Method(stats.GetType(), "Tick")?.Invoke(stats, new object[] { Player.m_localPlayer });
            var cg = page.GetComponent<UnityEngine.CanvasGroup>() ?? page.gameObject.AddComponent<UnityEngine.CanvasGroup>(); if (cg.alpha != 0f) { cg.alpha = 0f; cg.blocksRaycasts = false; }
            try
            {
                var head = page.Find("Header");
                if (head != null)
                {
                    string level = ""; var attrs = new System.Collections.Generic.List<string>();
                    foreach (UnityEngine.Transform c in head)
                    {
                        if (c.name == "Text" && c.GetSiblingIndex() == 1) level = Plain(c.GetComponent<TMPro.TMP_Text>());
                        else if (c.name.StartsWith("Attribute")) { c.GetComponentsInChildren(false, _tx); if (_tx.Count >= 2) attrs.Add(Plain(_tx[1]) + " " + Plain(_tx[0])); }
                    }
                    if (level.Length > 0) _stat.Add(new StatRow { Kind = 1, Label = level });
                    foreach (var a in attrs) { int sp = a.LastIndexOf(' '); _stat.Add(new StatRow { Label = a.Substring(0, sp), Value = a.Substring(sp + 1) }); }
                }
                foreach (var block in new[] { "Vitals", "Defences", "Resistances" })
                {
                    var b = page.Find(block); if (b == null) continue;
                    if (block == "Resistances") _stat.Add(new StatRow { Kind = 1, Label = "Resistances" });
                    foreach (UnityEngine.Transform tile in b)
                    {
                        if (!tile.gameObject.activeSelf) continue; tile.GetComponentsInChildren(false, _tx); if (_tx.Count < 2) continue;
                        string sub = _tx.Count > 2 ? Plain(_tx[2]) : "";
                        if (block == "Resistances") _stat.Add(new StatRow { Label = Plain(_tx[1]), Value = Plain(_tx[0]) + (sub.Length > 0 ? " " + sub : "") });
                        else { _stat.Add(new StatRow { Label = Plain(_tx[1]), Value = Plain(_tx[0]) }); if (sub.Length > 0) _stat.Add(new StatRow { Kind = 2, Label = sub }); }
                    }
                }
                var list = page.Find("List/Viewport/Content");
                if (list != null)
                    foreach (UnityEngine.Transform row in list)
                    {
                        if (!row.gameObject.activeSelf) continue;
                        TMPro.TMP_Text a = null, v = null;
                        foreach (UnityEngine.Transform c in row) { var t = c.GetComponent<TMPro.TMP_Text>(); if (t == null || !c.gameObject.activeSelf) continue; if (a == null) a = t; else if (v == null) v = t; }
                        if (a == null) continue;
                        _stat.Add(v == null ? new StatRow { Kind = 1, Label = Plain(a) } : new StatRow { Label = Plain(a), Value = Plain(v) });
                    }
            }
            catch (Exception e) { Log.Warn("PoV stats page: " + e.Message); }
            return _stat;
        }
        // our Stats tab closed: its sheet off again (unless PoV itself is showing it)
        internal static void StatsOff()
        {
            var page = _sheet != null ? _sheet.Find("Character stats") : null; if (page == null || !page.gameObject.activeSelf || _sheetObj == null) return;
            var cg = page.GetComponent<UnityEngine.CanvasGroup>(); if (cg == null || cg.alpha != 0f) return;   // not ours to switch
            var stats = AccessTools.Property(_sheetObj.GetType(), "StatsSheet")?.GetValue(_sheetObj); if (stats != null) AccessTools.Method(stats.GetType(), "Show")?.Invoke(stats, new object[] { false });
        }
        // the lists on its sheet: "Damage", "Defence", "Other" ... (its own tab names, in its order), and which is open
        internal static void StatTabs(System.Collections.Generic.List<(string name, bool open, Action press)> into)
        {
            into.Clear(); var tabs = _sheet != null ? _sheet.Find("Character stats/Tabs") : null; if (tabs == null) return;
            foreach (UnityEngine.Transform c in tabs)
            {
                var b = c.GetComponent<UnityEngine.UI.Button>(); var img = c.GetComponent<UnityEngine.UI.Image>(); if (b == null || !c.gameObject.activeSelf) continue;
                into.Add((c.name.StartsWith("Tab ") ? c.name.Substring(4) : c.name, img != null && img.color.b < 0.9f, () => b.onClick.Invoke()));
            }
        }

        // where our doll cells are (null while the doll is not showing)
        internal static void Tidy(InventoryGui g, Func<string, UnityEngine.RectTransform> doll, Func<int, UnityEngine.RectTransform> extra, Func<int, int, UnityEngine.RectTransform> quick, Func<string, UnityEngine.RectTransform> spot, Func<int, UnityEngine.RectTransform> pouchCell, Func<int, int, UnityEngine.RectTransform> popCell, Func<bool, UnityEngine.RectTransform> purse)
        {
            _doll = doll; _extra = extra; _quick = quick; _spot = spot; _pouchCell = pouchCell; _popCell = popCell; _purse = purse;
            if (g != null && _sheet == null && Drives) _sheet = g.m_crafting.parent.Find("Valheiman equipment");
        }

        internal static void Lay()
        {
            try
            {
                if (_sheet == null || _doll == null || !_sheet.gameObject.activeInHierarchy) return;
                foreach (var n in Chrome)
                {   // the first child of each name: the portrait is the first "Character", the title the first "Label"
                    var gr = (_sheet.Find(n) ?? _sheet.parent.Find(n))?.GetComponent<UnityEngine.UI.Graphic>();
                    if (gr != null && gr.enabled) gr.enabled = false;
                }
                Rows();
                KeepCells();
                for (int i = 0; i < _sheet.childCount; i++)
                {   // every label of PoV's off; the quick slots' key labels come back on below
                    var l = _sheet.GetChild(i); if (l.name != "Label") continue;
                    var gr = l.GetComponent<UnityEngine.UI.Graphic>(); if (gr != null && gr.enabled) gr.enabled = false;
                }
                foreach (var (pov, ours) in DollMap) Over(_sheet.Find(pov) as UnityEngine.RectTransform, _doll(ours));
                for (int i = 0; i < Keys.Length; i++)
                {   // its keys in our pouch: inside the pouch's own layer while it is open (the pouch draws above the bag)
                    var c = _sheet.Find(Keys[i]) as UnityEngine.RectTransform; if (c == null) continue;
                    Layered(c, _pouchCell(i));
                }
                for (int g = 0; g < Pouches.Length; g++)
                    for (int i = 0; i < Pouches[g].Length; i++)
                    {
                        var c = _sheet.Find(Pouches[g][i]) as UnityEngine.RectTransform; if (c == null || !c.gameObject.activeSelf) continue;
                        Layered(c, _popCell(g, i));
                }
                Pages();
                Settings();
                Purse();
                TrashPlate(true);
                var info = InventoryGui.instance != null ? InventoryGui.instance.m_info : null;
                if (info != null)
                    for (int i = 0; i < info.childCount; i++)
                    {   // PoV draws Valheim's page buttons at 0.7: our tiles are those buttons, so three of seven came out small (user)
                        var c = info.GetChild(i) as UnityEngine.RectTransform; if (c == null) continue;
                        if (c.name == "PT_LootFilter")
                        {
                            if (c.localScale.x != 0.45f) c.localScale = UnityEngine.Vector3.one * 0.45f;
                            // Minimal: right beside our settings button at the tab row's end (user); it sat half off the top of the screen
                            var gear = info.Find("jatify-gear") as UnityEngine.RectTransform;
                            c.anchoredPosition = gear != null ? gear.anchoredPosition + new UnityEngine.Vector2(gear.sizeDelta.x / 2f + 22f, 0f) : new UnityEngine.Vector2(175f, 38f);
                        }   // its loot filter button: small, on the header's top line, off the tiles
                        else if ((c.name == "Texts" || c.name == "Trophies" || c.name == "Achievements" || c.name == "Skills" || c.name == "PVP") && c.localScale.x != 1f) c.localScale = UnityEngine.Vector3.one;
                    }
                int small = 0;
                foreach (var name in Small)
                {
                    var c = _sheet.Find(name) as UnityEngine.RectTransform; if (c == null) continue;
                    // PoV hides a closed, empty cell; the ones a player can open get a padlocked place of ours instead (user)
                    if (!c.gameObject.activeSelf) { if (Array.IndexOf(Reachable, name) >= 0) Locked(_extra(small++), true, name, c); continue; }
                    var at = _extra(small++); Locked(at, false, name); Over(c, at); Label(c, false);
                    Hint(c, name);
                }
                // its other trinkets: big slots down the right column, under the first (user)
                for (int i = 0; i < Big.Length; i++)
                {
                    var c = _sheet.Find(Big[i]) as UnityEngine.RectTransform; var at = Equipment.PovBig(i); if (c == null) continue;
                    if (!c.gameObject.activeSelf) { Locked(at, true, Big[i], c); continue; }
                    Locked(at, false, Big[i]); Over(c, at); Label(c, false);
                }
                SmallCount = small;
                for (int i = small; i < _lockedSeen; i++) Locked(_extra(i), false, null);
                _lockedSeen = small;
                for (int i = 0; i < _sheet.childCount; i++)
                {   // its two tabs, by name (the portrait is also called "Character", so: the ones that are buttons)
                    var c = _sheet.GetChild(i) as UnityEngine.RectTransform; if (c == null || !c.gameObject.activeSelf || c.GetComponent<UnityEngine.UI.Button>() == null) continue;
                    if (c.name == "Crafting" || c.name == "Character") Over(c, null);   // its two mode pills: our own tabs and button lead now (user)
                }
                if (_sheetObj != null)
                    foreach (var (field, spot) in Buttons)
                    {
                        var v = AccessTools.Field(_sheetObj.GetType(), field)?.GetValue(_sheetObj); var go = v as UnityEngine.GameObject ?? (v as UnityEngine.Component)?.gameObject; if (go == null || !go.activeSelf) continue;
                        var rt = (UnityEngine.RectTransform)go.transform; Over(rt, spot != null ? _spot(spot) : null, 8);
                    }
                foreach (var (pov, row, col) in Quick)
                {
                    var c = _sheet.Find(pov) as UnityEngine.RectTransform; if (c == null || !c.gameObject.activeSelf) continue;
                    var at = _quick(row, col); Over(c, at); Label(c, at != null);
                }
            }
            catch (Exception e) { Log.Warn("PoV cells: " + e.Message); _sheet = null; _doll = null; }
        }

        // a cell over a slot inside one of our pouches: a layer of its own above the pouch's (never re-parented: our panel is rebuilt
        // on a theme change, and PoV's cells must outlive it)
        private static void Layered(UnityEngine.RectTransform c, UnityEngine.RectTransform at)
        {
            Over(c, at); if (at == null) return;
            var cv = c.GetComponent<UnityEngine.Canvas>();
            if (cv == null) { cv = c.gameObject.AddComponent<UnityEngine.Canvas>(); c.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>(); }
            int order = (at.GetComponentInParent<UnityEngine.Canvas>()?.sortingOrder ?? 650) + 1;
            if (!cv.overrideSorting || cv.sortingOrder != order) { cv.overrideSorting = true; cv.sortingOrder = order; }
        }

        // PoV's ammo, utility and key rows are switched by three buttons of its own: here each row is open while our pouch for it is
        // (two tabs of ours for the quiver and utility rows, our key pouch for the keys)
        private static PropertyInfo _ammoRow, _utilRow, _keyRow;
        private static void Rows()
        {
            if (_sheetObj == null) return;
            if (_ammoRow == null)
            {
                var m = _sheetObj.GetType().Assembly.GetType("PassiveTree.Gear.Module"); if (m == null) return;
                _ammoRow = AccessTools.Property(m, "AmmoRowOpen"); _utilRow = AccessTools.Property(m, "UtilityRowOpen"); _keyRow = AccessTools.Property(m, "KeyRowOpen");
            }
            Set(_ammoRow, _popCell != null && _popCell(0, 0) != null); Set(_utilRow, _popCell != null && _popCell(1, 0) != null); Set(_keyRow, _pouchCell != null && _pouchCell(0) != null);
        }
        private static void Set(PropertyInfo p, bool on) { if (p != null && (bool)p.GetValue(null) != on) p.SetValue(null, on); }

        // PoV's purse: a wooden plate on Valheim's inventory panel showing the coin total; a click or a drop of coins on it is all
        // there is to it. The plate itself, without its wood and in our font, laid on a tab of ours on the panel's right edge.
        private static Func<bool, UnityEngine.RectTransform> _purse;
        private static void Purse()
        {
            var g = InventoryGui.instance; var plate = g != null ? g.m_player.Find("Purse") as UnityEngine.RectTransform : null; if (_purse == null) return;
            bool open = plate != null && plate.gameObject.activeSelf; var spot = _purse(open); if (!open || spot == null) return;
            var wood = plate.Find("bkg")?.GetComponent<UnityEngine.UI.Image>(); if (wood != null && wood.enabled) wood.enabled = false;
            var tx = plate.Find("weight_text")?.GetComponent<TMPro.TMP_Text>();
            if (tx != null) { if (Fonts.Mono != null && tx.font != Fonts.Mono) tx.font = Fonts.Mono; if (tx.color != UnityEngine.Color.white) tx.color = UnityEngine.Color.white; }
            // the coin picture in the tab's middle with the total under it (user): PoV has the picture above the plate's top edge,
            // where our tab cut it off, and the number alone in the middle
            var coin = plate.Find("weight_icon") as UnityEngine.RectTransform;
            if (coin != null) { var at = new UnityEngine.Vector2(0f, 9f); if (coin.anchoredPosition != at) coin.anchoredPosition = at; var sz = new UnityEngine.Vector2(34f, 34f); if (coin.sizeDelta != sz) coin.sizeDelta = sz; }
            if (tx != null)
            {
                var at = new UnityEngine.Vector2(0f, -21f); if (tx.rectTransform.anchoredPosition != at) tx.rectTransform.anchoredPosition = at;
                if (tx.alignment != TMPro.TextAlignmentOptions.Center) tx.alignment = TMPro.TextAlignmentOptions.Center;
            }
            Layered(plate, spot);
        }

        // PoV's wooden Delete plate (on Valheim's inventory panel): not shown, and not listening; our bin calls what it does
        private static UnityEngine.Component _plate; private static FieldInfo _act;
        private static void TrashPlate(bool hide)
        {
            if (_plate == null)
            {
                var g = InventoryGui.instance; var t = g != null ? g.m_player.Find("TrashMode") : null; if (t == null) return;
                _plate = t.GetComponent("PlateClick"); if (_plate == null) return;
                _act = AccessTools.Field(_plate.GetType(), "Act");
            }
            var cg = _plate.GetComponent<UnityEngine.CanvasGroup>() ?? _plate.gameObject.AddComponent<UnityEngine.CanvasGroup>();
            cg.alpha = hide ? 0f : 1f; cg.blocksRaycasts = !hide;
            ((UnityEngine.Behaviour)_plate).enabled = !hide;
        }
        internal static bool Trash()
        {
            if (!Drives || _plate == null || !(_act?.GetValue(_plate) is Action act)) return false;
            act(); return true;
        }

        // PoV's Character tab: it hides Valheim's crafting panel (ours lives in it) and shows its own pages (appearance, skills,
        // stats) in that place, on the wooden board we do not show. So: a glass panel of ours behind them while they are up; its
        // buttons, which PoV clones from Valheim's Craft button and so arrive wearing our orange "Craft" face, get their own
        // text back on a dark pill; and the copy of the hotbar it lays out in that mode is not shown (ours is in the panel).
        private static UnityEngine.RectTransform _pageBack; private static float _pagesAt; private static readonly UnityEngine.Vector3[] _craftAt = new UnityEngine.Vector3[4], _craftIn = new UnityEngine.Vector3[4]; private static bool _craftSeen;
        // PoV's skills and stats live inside our own Skills and Stats tabs (user), so crafting stays where it is. PoV's own strip of three tabs and its two mode pills are not
        // shown; an Appearance tile of ours, beside Crafting, opens its appearance page in the same slot.
        internal static int OurPage; internal static bool WantAppearance;
        internal static void ToggleAppearance() => WantAppearance = !WantAppearance;
        private static void Lead(InventoryGui g)
        {
            bool pages = !g.m_crafting.gameObject.activeSelf;
            var strip = _sheet.Find("Character layer");
            if (strip != null) { var cg = strip.GetComponent<UnityEngine.CanvasGroup>() ?? strip.gameObject.AddComponent<UnityEngine.CanvasGroup>(); if (cg.alpha != 0f) { cg.alpha = 0f; cg.blocksRaycasts = false; } }
            UnityEngine.UI.Button craft = null, chr = null;
            for (int i = 0; i < _sheet.childCount; i++)
            {
                var c = _sheet.GetChild(i); var b = c.GetComponent<UnityEngine.UI.Button>(); if (b == null) continue;
                if (c.name == "Crafting") craft = b;
                else if (c.name == "Character") chr = b;
            }
            if (OurPage != 2) StatsOff();
            if (Gems != null)
            {   // PoV fits the board in its own LateUpdate, which can be before our panel is in place for the frame: put it exactly on its place
                var bd = _sheet.Find("Skill board") as UnityEngine.RectTransform;
                if (bd != null && bd.gameObject.activeSelf) { Gems.GetWorldCorners(_a); bd.GetWorldCorners(_b); var d = _a[1] - _b[1]; if (d.sqrMagnitude > 0.0001f) bd.position += d; }
                if (bd != null && bd.gameObject.activeSelf)
                {   // its words in our fonts and colours, small enough for the column and wrapped; its braids and big title are not shown (the tab says "Skills")
                    var th = Plugin.Instance.ThemeData; float k = 1f / UnityEngine.Mathf.Max(0.1f, bd.lossyScale.x / UnityEngine.Mathf.Max(0.0001f, Gems.lossyScale.x));
                    bd.GetComponentsInChildren(false, _tx);
                    foreach (var t in _tx)
                    {
                        if (t.transform.parent != null && t.transform.parent.name.StartsWith("Cell")) continue;   // the gems' own marks
                        bool title = t.fontSize * bd.lossyScale.x / Gems.lossyScale.x > 20f && t.text != null && t.text.Length < 12;
                        if (title) { if (t.enabled) t.enabled = false; continue; }
                        float size = 12.5f * k; if (UnityEngine.Mathf.Abs(t.fontSize - size) > 0.05f) { t.enableAutoSizing = false; t.fontSize = size; }
                        if (t.textWrappingMode != TMPro.TextWrappingModes.Normal) t.textWrappingMode = TMPro.TextWrappingModes.Normal;
                        if (t.overflowMode != TMPro.TextOverflowModes.Overflow) t.overflowMode = TMPro.TextOverflowModes.Overflow;
                        if (Fonts.Medium != null && t.font != Fonts.Medium) t.font = Fonts.Medium;
                        var c = Theme.C(th.dim); if (t.color != c) t.color = c;
                        // PoV keeps its lines wider than our column: each one as wide as the column, centred on it
                        Gems.GetWorldCorners(_a); float want = (_a[2].x - _a[0].x) / UnityEngine.Mathf.Max(0.0001f, t.rectTransform.lossyScale.x);
                        if (UnityEngine.Mathf.Abs(t.rectTransform.rect.width - want) > 0.5f) t.rectTransform.SetSizeWithCurrentAnchors(UnityEngine.RectTransform.Axis.Horizontal, want);
                        t.rectTransform.GetWorldCorners(_b); float dx = _a[0].x - _b[0].x; if (UnityEngine.Mathf.Abs(dx) > 0.01f) t.rectTransform.position += new UnityEngine.Vector3(dx, 0f, 0f);
                        if (t.alignment != TMPro.TextAlignmentOptions.Center && t.alignment != TMPro.TextAlignmentOptions.Top) t.alignment = TMPro.TextAlignmentOptions.Top;
                    }
                    // the comb in the middle of the column (PoV centres it on its own, wider, layout)
                    var box = bd.Find("Board box") as UnityEngine.RectTransform;
                    if (box != null)
                    {
                        Gems.GetWorldCorners(_a); box.GetWorldCorners(_b);
                        float cx = (_a[0].x + _a[2].x) * 0.5f - (_b[0].x + _b[2].x) * 0.5f;
                        if (UnityEngine.Mathf.Abs(cx) > 0.01f) foreach (var n in new[] { "Board box", "Board", "Links" }) { var part = bd.Find(n); if (part != null) part.position += new UnityEngine.Vector3(cx, 0f, 0f); }
                    }
                    foreach (var n in new[] { "Header/Braid left", "Header/Braid right", "Separator" }) { var gr = bd.Find(n)?.GetComponentInChildren<UnityEngine.UI.Graphic>(); if (gr != null && gr.enabled) gr.enabled = false; }
                }
            }
            if (Gems != null && _sheetObj != null)
            {   // our Skills tab is open: its board on (PoV only switches it on for its own Skills layer; it switches it off again itself)
                var board = AccessTools.Property(_sheetObj.GetType(), "Board")?.GetValue(_sheetObj);
                if (board != null && AccessTools.Property(board.GetType(), "Shown")?.GetValue(board) is bool shown && !shown) AccessTools.Method(board.GetType(), "Show")?.Invoke(board, new object[] { true });
            }
            // our Appearance tile: PoV's appearance page for the worn piece, in the crafting panel's slot; any other tile, crafting back
            if (!InventoryGui.IsVisible()) WantAppearance = false;
            if (WantAppearance && !pages) { chr?.onClick.Invoke(); Press(strip, "Tab Appearance"); }
            else if (!WantAppearance && pages) craft?.onClick.Invoke();
        }
        private static void Press(UnityEngine.Transform strip, string name) { var b = strip != null ? strip.Find(name)?.GetComponent<UnityEngine.UI.Button>() : null; if (b != null) b.onClick.Invoke(); }

        // Where the crafting panel is, taken right after we place it and only while it shows: hidden, it is no longer kept in place,
        // and earlier in the frame Valheim's animator still has it a step to the right (the appearance page opened beside the slot
        // crafting and the other pages use, user).
        internal static void SeeCrafting(InventoryGui g)
        {
            if (g == null || !Drives) return;
            var own = g.m_crafting.Find("jatify-panel") as UnityEngine.RectTransform; if (own == null) return;
            if (!g.m_crafting.gameObject.activeInHierarchy && _craftSeen) return;
            own.GetWorldCorners(_craftAt); ((UnityEngine.RectTransform)g.m_crafting).GetWorldCorners(_craftIn);
            if (g.m_crafting.gameObject.activeInHierarchy) _craftSeen = true;
        }

        private static void Pages()
        {
            var g = InventoryGui.instance; if (g == null) return;
            Lead(g);
            var own = g.m_crafting.Find("jatify-panel") as UnityEngine.RectTransform;
            bool pages = !g.m_crafting.gameObject.activeSelf && _craftSeen && _sheet.gameObject.activeInHierarchy;
            if (pages && _pageBack == null)
            {
                for (int i = _sheet.parent.childCount - 1; i >= 0; i--) if (_sheet.parent.GetChild(i).name == "jatify-pov-pages") UnityEngine.Object.Destroy(_sheet.parent.GetChild(i).gameObject);   // one left by an earlier load of ours
                var t = Plugin.Instance.ThemeData;
                var (line, _) = Kit.Box(_sheet.parent, "jatify-pov-pages", Theme.C(t.glass), Theme.C(t.line2), 12); _pageBack = line.rectTransform; line.raycastTarget = true;
            }
            if (_pageBack != null)
            {
                if (_pageBack.gameObject.activeSelf != pages) _pageBack.gameObject.SetActive(pages);
                if (pages)
                {
                    int at = _sheet.GetSiblingIndex(); if (_pageBack.GetSiblingIndex() != at - 1 && _pageBack.GetSiblingIndex() > at) _pageBack.SetSiblingIndex(at);   // under PoV's pages
                    var p = (UnityEngine.RectTransform)_pageBack.parent; UnityEngine.Vector2 a = p.InverseTransformPoint(_craftAt[0]), b = p.InverseTransformPoint(_craftAt[2]);
                    _pageBack.anchorMin = _pageBack.anchorMax = new UnityEngine.Vector2(0.5f, 0.5f); _pageBack.pivot = new UnityEngine.Vector2(0.5f, 0.5f);
                    _pageBack.localPosition = (a + b) * 0.5f; _pageBack.sizeDelta = new UnityEngine.Vector2(UnityEngine.Mathf.Abs(b.x - a.x), UnityEngine.Mathf.Abs(b.y - a.y));
                }
            }
            if (pages)
            {   // PoV lays its pages over Valheim's crafting panel as it finds it in its own LateUpdate, which can be before we have
                // put that panel in place for the frame (Valheim's animator moves it first): the pages sat a step to the right
                System.Array.Copy(_craftIn, _a, 4);
                foreach (var name in new[] { "Appearance grid" })
                {
                    var pg = _sheet.Find(name) as UnityEngine.RectTransform; if (pg == null || !pg.gameObject.activeSelf) continue;
                    pg.GetWorldCorners(_b); var d = _a[1] - _b[1]; if (d.sqrMagnitude > 0.0001f) pg.position += d;
                }
            }
            for (int i = 0; i < _sheet.childCount; i++)
            {   // its copy of the hotbar
                var c = _sheet.GetChild(i); if (!c.name.StartsWith("Hotbar ") || !c.gameObject.activeSelf) continue;
                var cg = c.GetComponent<UnityEngine.CanvasGroup>() ?? c.gameObject.AddComponent<UnityEngine.CanvasGroup>(); if (cg.alpha != 0f) { cg.alpha = 0f; cg.blocksRaycasts = false; }
            }
            if (UnityEngine.Time.unscaledTime < _pagesAt) return; _pagesAt = UnityEngine.Time.unscaledTime + 0.25f;
            var th = Plugin.Instance.ThemeData;
            foreach (var face in _sheet.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                if (face.name != "jatify-face") continue;
                var btn = face.transform.parent;
                foreach (var tx in btn.GetComponentsInChildren<TMPro.TMP_Text>(true)) if (!tx.transform.IsChildOf(face.transform) && tx.rectTransform.localScale == UnityEngine.Vector3.zero) tx.rectTransform.localScale = UnityEngine.Vector3.one;
                var bg = btn.GetComponent<UnityEngine.UI.Image>(); if (bg != null) { bg.sprite = Kit.Rounded(8); bg.type = UnityEngine.UI.Image.Type.Sliced; bg.color = Theme.C(th.raised2); }
                UnityEngine.Object.Destroy(face.gameObject);
            }
        }

        // PoV's small equipment settings popup (behind its gear button) in our look: a glass card above our gear button, its
        // "[x] ..." lines as pills tinted while on. Its HUD-edit button and "Reset HUD cell positions" are gone with its floating
        // HUD cells (user: they cannot be moved any more, ours show them).
        private static readonly System.Collections.Generic.Dictionary<TMPro.TMP_Text, bool> _optOn = new System.Collections.Generic.Dictionary<TMPro.TMP_Text, bool>();
        private static void Settings()
        {
            var pop = _sheet.Find("Settings") as UnityEngine.RectTransform; if (pop == null || !pop.gameObject.activeSelf) return;
            if (_spot == null || _spot("settings") == null) { pop.gameObject.SetActive(false); return; }   // no gear of ours to open it from (user: not needed): never left open
            var th = Plugin.Instance.ThemeData; UnityEngine.Color glass = Theme.C(th.glass); glass.a = UnityEngine.Mathf.Max(glass.a, 0.97f);
            var wood = pop.Find("Crafting wood") as UnityEngine.RectTransform; var wi = wood != null ? wood.GetComponent<UnityEngine.UI.Image>() : null;
            // the popup's own see-through rectangle still reaches down over the reset line we hide, and so over our gear button: it took the click that should close it (user)
            var whole = pop.GetComponent<UnityEngine.UI.Image>(); if (whole != null && whole.raycastTarget) whole.raycastTarget = false;
            if (wi != null)
            {
                if (wi.sprite != Kit.Rounded(12)) { wi.sprite = Kit.Rounded(12); wi.type = UnityEngine.UI.Image.Type.Sliced; }
                if (wi.color != glass) wi.color = glass;
                if (wood.offsetMin.y != 32f) wood.offsetMin = new UnityEngine.Vector2(0f, 32f);   // the card ends above the reset line we do not show
            }
            for (int i = 0; i < pop.childCount; i++)
            {
                var c = pop.GetChild(i);
                if (c.name == "Label") { var l = c.GetComponent<TMPro.TMP_Text>(); if (l != null) { if (Fonts.Bold != null && l.font != Fonts.Bold) l.font = Fonts.Bold; if (l.color != UnityEngine.Color.white) l.color = UnityEngine.Color.white; } continue; }
                var b = c.GetComponent<UnityEngine.UI.Button>(); if (b == null) continue;
                if (c.name.StartsWith("Reset HUD")) { var cg = c.GetComponent<UnityEngine.CanvasGroup>() ?? c.gameObject.AddComponent<UnityEngine.CanvasGroup>(); if (cg.alpha != 0f) { cg.alpha = 0f; cg.blocksRaycasts = false; } continue; }
                var tx = c.GetComponentInChildren<TMPro.TMP_Text>(); var img = c.GetComponent<UnityEngine.UI.Image>(); if (tx == null || img == null) continue;
                string t = tx.text ?? "";
                if (t.StartsWith("[x] ") || t.StartsWith("[ ] ")) { _optOn[tx] = t[1] == 'x'; tx.text = t.Substring(4); }   // PoV just wrote the line
                bool on = _optOn.TryGetValue(tx, out var v) && v;
                if (Fonts.Medium != null && tx.font != Fonts.Medium) tx.font = Fonts.Medium;
                var ink = on ? UnityEngine.Color.white : Theme.C(th.dim); if (tx.color != ink) tx.color = ink;
                if (!tx.enableAutoSizing) { tx.enableAutoSizing = true; tx.fontSizeMax = tx.fontSize; tx.fontSizeMin = tx.fontSize * 0.75f; tx.textWrappingMode = TMPro.TextWrappingModes.NoWrap; }   // the long line stays inside its pill
                if (img.sprite != Kit.Rounded(7)) { img.sprite = Kit.Rounded(7); img.type = UnityEngine.UI.Image.Type.Sliced; }
                var fill = on ? UnityEngine.Color.Lerp(Theme.C(th.raised2), Theme.C(th.accent), 0.45f) : Theme.C(th.raised2); if (img.color != fill) img.color = fill;
            }
            var gear = _spot != null ? _spot("settings") : null;
            if (gear != null && wood != null)
            {   // above our gear button, right edges level
                gear.GetWorldCorners(_a); wood.GetWorldCorners(_b);
                var d = new UnityEngine.Vector3(_a[2].x - _b[2].x, _a[1].y + (_a[1].y - _a[0].y) * 0.2f - _b[0].y, 0f);
                if (d.sqrMagnitude > 0.0001f) pop.position += d;
            }
        }

        // In its Character layer (where its appearance page is) PoV switches its ring, food, potion and tool cells off. They are
        // in our panel, which does not change with that layer, so the ones that were on while crafting showed stay on (user).
        // Called right after PoV's own layout, so ours is the last word each frame.
        private static readonly System.Collections.Generic.HashSet<UnityEngine.GameObject> _keep = new System.Collections.Generic.HashSet<UnityEngine.GameObject>();
        private static void KeepCells()
        {
            var g = InventoryGui.instance; if (g == null) return;
            bool crafting = g.m_crafting.gameObject.activeSelf;
            if (crafting) _keep.Clear();
            void Each(string name)
            {
                var c = _sheet.Find(name); if (c == null) return;
                int i = c.GetSiblingIndex() + 1; var label = i < _sheet.childCount && _sheet.GetChild(i).name == "Label" ? _sheet.GetChild(i).gameObject : null;
                if (crafting) { if (c.gameObject.activeSelf) _keep.Add(c.gameObject); if (label != null && label.activeSelf) _keep.Add(label); }
                else { if (_keep.Contains(c.gameObject) && !c.gameObject.activeSelf) c.gameObject.SetActive(true); if (label != null && _keep.Contains(label) && !label.activeSelf) label.SetActive(true); }
            }
            foreach (var n in Small) Each(n);
            foreach (var n in Big) Each(n);
            foreach (var q in Quick) Each(q.pov);
        }

        // PoV's label for a cell is the next child: centred above the cell, or not shown
        // rings 7 to 10, the earring and the tome are left out: no player opens them through the tree
        private static readonly string[] Reachable = { "Ring0", "Ring1", "Ring2", "Ring3", "Ring4", "Ring5", "Trinket2", "Trinket3", "TrinketHand" };
        private static int _lockedSeen;
        // an open ring cell PoV has not given a slot picture yet (those past the first two) drew nothing at all: an empty,
        // invisible slot. The ring picture of a cell that has one, shown while the cell is empty.
        private static readonly System.Collections.Generic.HashSet<UnityEngine.UI.Image> _hinted = new System.Collections.Generic.HashSet<UnityEngine.UI.Image>();
        private static void Hint(UnityEngine.RectTransform cell, string name)
        {
            if (!name.StartsWith("Ring")) return;
            var h = cell.Find("Slot hint")?.GetComponent<UnityEngine.UI.Image>(); if (h == null) return;
            if (h.sprite == null)
            {
                UnityEngine.UI.Image src = null;
                foreach (var n in Reachable) { if (!n.StartsWith("Ring")) continue; var o = _sheet.Find(n + "/Slot hint")?.GetComponent<UnityEngine.UI.Image>(); if (o != null && o.sprite != null) { src = o; break; } }
                if (src == null) return;
                h.sprite = src.sprite; h.color = src.color; h.preserveAspect = src.preserveAspect; _hinted.Add(h);
            }
            if (!_hinted.Contains(h)) return;
            var icon = cell.Find("icon")?.GetComponent<UnityEngine.UI.Image>(); bool empty = icon == null || !icon.enabled;
            if (h.enabled != empty) h.enabled = empty;
        }
        private static void Locked(UnityEngine.RectTransform at, bool on, string name, UnityEngine.RectTransform cell = null)
        {
            if (at == null) return;
            var have = at.Find("jatify-pov-locked");
            if (have == null)
            {
                if (!on) return;
                // drawn from PoV's own closed cell (its slot hint, its padlock), so it reads as its other locked slots do (user)
                var line = Kit.Img(at, "jatify-pov-locked", null, new UnityEngine.Color(0f, 0f, 0f, 0f), false); line.rectTransform.Fill(); line.raycastTarget = true;   // no plate, as its open cells have none here; still catches the pointer for the tooltip
                foreach (var (part, size) in new[] { ("Slot hint", 45f / 64f), ("Lock", 35f / 64f) })
                {
                    var from = cell != null ? cell.Find(part)?.GetComponent<UnityEngine.UI.Image>() : null;
                    // a ring cell that was never open has no hint picture yet: the first ring cell's
                    if ((from == null || from.sprite == null) && part == "Slot hint" && name.StartsWith("Ring")) from = _sheet.Find("Ring0/Slot hint")?.GetComponent<UnityEngine.UI.Image>();
                    if (from == null || from.sprite == null) continue;
                    var im = Kit.Img(line.rectTransform, part, from.sprite, from.color, false); im.preserveAspect = true;
                    im.rectTransform.anchorMin = new UnityEngine.Vector2(0.5f - size / 2f, 0.5f - size / 2f); im.rectTransform.anchorMax = new UnityEngine.Vector2(0.5f + size / 2f, 0.5f + size / 2f); im.rectTransform.offsetMin = im.rectTransform.offsetMax = UnityEngine.Vector2.zero;
                }
                var prefab = InventoryGui.instance != null && InventoryGui.instance.m_playerGrid != null ? InventoryGui.instance.m_playerGrid.m_elementPrefab?.GetComponent<UITooltip>()?.m_tooltipPrefab : null;
                if (prefab != null) { var tip = line.gameObject.AddComponent<UITooltip>(); tip.m_tooltipPrefab = prefab; tip.Set(name.StartsWith("Ring") ? "Locked ring slot" : "Locked trinket slot", "Path of Valheiman's skill tree opens it."); }
                return;
            }
            if (have.gameObject.activeSelf != on) have.gameObject.SetActive(on);
        }
        private static float _a2w(UnityEngine.RectTransform cell) { cell.GetWorldCorners(_a); return _a[2].x - _a[0].x; }
        private static void Label(UnityEngine.RectTransform cell, bool show)
        {
            int i = cell.GetSiblingIndex() + 1; if (i >= _sheet.childCount) return;
            var l = _sheet.GetChild(i) as UnityEngine.RectTransform; if (l == null || l.name != "Label" || !l.gameObject.activeSelf) return;
            var gr = l.GetComponent<UnityEngine.UI.Graphic>(); if (gr != null && gr.enabled != show) gr.enabled = show;
            if (!show) return;
            // its key in the width of its slot: at full size the keys of neighbouring slots ran into one another (user's screenshot)
            var tx = gr as TMPro.TMP_Text;
            if (tx != null && !tx.enableAutoSizing) { tx.fontSizeMax = UnityEngine.Mathf.Min(tx.fontSize, 9f); tx.fontSizeMin = 4f; tx.enableAutoSizing = true; tx.textWrappingMode = TMPro.TextWrappingModes.NoWrap; }
            { float wantW = (_a2w(cell)) / UnityEngine.Mathf.Max(0.0001f, l.lossyScale.x); if (UnityEngine.Mathf.Abs(l.sizeDelta.x - wantW) > 0.5f) l.sizeDelta = new UnityEngine.Vector2(wantW, l.sizeDelta.y); }
            // as faint as its cell (Over sets that from the window the cell sits on): the key labels stood alone over a hidden Bag (user)
            var from = cell.GetComponent<UnityEngine.CanvasGroup>(); float seen = from != null ? from.alpha : 1f;
            var cg = l.GetComponent<UnityEngine.CanvasGroup>() ?? l.gameObject.AddComponent<UnityEngine.CanvasGroup>(); if (cg.alpha != seen) cg.alpha = seen;
            cell.GetWorldCorners(_a); l.GetWorldCorners(_b);
            var d = new UnityEngine.Vector3((_a[1].x + _a[2].x) * 0.5f - (_b[0].x + _b[3].x) * 0.5f, _a[1].y - _b[0].y + (_a[1].y - _a[0].y) * 0.04f, 0f);
            if (d.sqrMagnitude > 0.0001f) l.position += d;
        }

        private static readonly System.Collections.Generic.List<UnityEngine.CanvasGroup> _groups = new System.Collections.Generic.List<UnityEngine.CanvasGroup>();
        private static float Seen(UnityEngine.Transform t)
        {
            float a = 1f; t.GetComponentsInParent(true, _groups);
            for (int i = 0; i < _groups.Count; i++) { a *= _groups[i].alpha; if (_groups[i].ignoreParentGroups) break; }
            return a;
        }
        // one of PoV's cells exactly over one of our slots (same centre, same width); hidden while that slot is not showing
        private static void Over(UnityEngine.RectTransform cell, UnityEngine.RectTransform target, int radius = 10)
        {
            if (cell == null) return;
            var cg = cell.GetComponent<UnityEngine.CanvasGroup>() ?? cell.gameObject.AddComponent<UnityEngine.CanvasGroup>();
            bool show = target != null;
            // as faint as the window its place is in: PoV's cells are not children of our windows, so a window faded or hidden
            // (Layout mode's switches, its opacity) left them standing (user)
            float seen = show ? Seen(target) : 0f; show = seen > 0.01f;
            if (cg.alpha != seen) cg.alpha = seen; cg.blocksRaycasts = show;
            if (!show) return;
            target.GetWorldCorners(_a); cell.GetWorldCorners(_b);
            float tw = _a[2].x - _a[0].x, cw = _b[2].x - _b[0].x; if (cw < 0.01f || tw < 0.01f) return;
            if (_styled.Add(cell) && cell.GetComponent<UnityEngine.UI.Image>() is UnityEngine.UI.Image bg) { bg.sprite = Kit.Rounded(radius); bg.type = UnityEngine.UI.Image.Type.Sliced; if (radius != 10) bg.color = Theme.C(Plugin.Instance.ThemeData.raised2); }   // our slot shape under its item
            if (UnityEngine.Mathf.Abs(tw / cw - 1f) > 0.005f) { cell.localScale *= tw / cw; cell.GetWorldCorners(_b); }
            var d = (_a[0] + _a[2]) * 0.5f - (_b[0] + _b[2]) * 0.5f;
            if (d.sqrMagnitude > 0.0001f) cell.position += d;
        }

        // the bag rows: everything above its first equipment cell
        private static int _rowsFrame = -1, _rows = 4;
        internal static int NormalRows
        {
            get
            {
                if (_rowsFrame == UnityEngine.Time.frameCount) return _rows; _rowsFrame = UnityEngine.Time.frameCount;
                var p = Player.m_localPlayer; if (p == null) return _rows = 4;
                int min = int.MaxValue;
                if (_cells != null && _gridPos != null)
                    try
                    {
                        foreach (var c in (IEnumerable)_cells.GetValue(null))
                        {
                            if (_cellId == null) _cellId = AccessTools.Property(c.GetType(), "Id");
                            var pos = (Vector2i)_gridPos.Invoke(null, new object[] { p, (string)_cellId.GetValue(c) });
                            if (pos.y >= 0 && pos.y < min) min = pos.y;
                        }
                    }
                    catch (Exception e) { Log.Warn("PoV GridPosition: " + e.Message); _gridPos = null; }
                // ponytail: fallback assumes PoV's fixed 8 equipment rows (EquipRows.Rows)
                return _rows = Math.Max(1, min != int.MaxValue ? min : p.GetInventory().GetHeight() - 8);
            }
        }
    }
}
