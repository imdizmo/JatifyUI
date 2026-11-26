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
        private static readonly UnityEngine.Vector3[] _a = new UnityEngine.Vector3[4], _b = new UnityEngine.Vector3[4];
        private static readonly (string pov, string ours)[] DollMap = { ("Helmet", "Head"), ("Chest", "Chest"), ("Legs", "Legs"), ("Cape", "Cape"), ("Belt", "Belt"), ("Trinket", "Trinket") };
        private static readonly string[] Chrome = { "Opaque underlay", "Equipment and crafting frame", "Equipment and crafting frame/Crafting wood", "Portrait backdrop", "Character", "Label" };

        internal static void Hook(Harmony h)
        {
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Guid, out var info) || info.Instance == null) return;
            var tick = AccessTools.Method(info.Instance.GetType().Assembly.GetType("PassiveTree.Gear.Sheet"), "Tick");
            if (tick == null) { Log.Info("Path of Valheiman: its equipment sheet is not where 6.0.11 had it; its own window stays"); return; }
            h.Patch(tick, postfix: new HarmonyMethod(typeof(Pov), nameof(Lay)));
        }

        // where our doll cells are (null while the doll is not showing)
        internal static void Tidy(InventoryGui g, Func<string, UnityEngine.RectTransform> doll)
        {
            _doll = doll;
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
                foreach (var (pov, ours) in DollMap) Over(_sheet.Find(pov) as UnityEngine.RectTransform, _doll(ours));
            }
            catch (Exception e) { Log.Warn("PoV cells: " + e.Message); _sheet = null; _doll = null; }
        }

        // one of PoV's cells exactly over one of our slots (same centre, same width); hidden while that slot is not showing
        private static void Over(UnityEngine.RectTransform cell, UnityEngine.RectTransform target)
        {
            if (cell == null) return;
            var cg = cell.GetComponent<UnityEngine.CanvasGroup>() ?? cell.gameObject.AddComponent<UnityEngine.CanvasGroup>();
            bool show = target != null;
            cg.alpha = show ? 1f : 0f; cg.blocksRaycasts = show;
            if (!show) return;
            target.GetWorldCorners(_a); cell.GetWorldCorners(_b);
            float tw = _a[2].x - _a[0].x, cw = _b[2].x - _b[0].x; if (cw < 0.01f || tw < 0.01f) return;
            if (_styled.Add(cell) && cell.GetComponent<UnityEngine.UI.Image>() is UnityEngine.UI.Image bg) { bg.sprite = Kit.Rounded(10); bg.type = UnityEngine.UI.Image.Type.Sliced; }   // our slot shape under its item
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
