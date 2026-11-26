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
