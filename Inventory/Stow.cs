using UnityEngine;

namespace Jatify.UI
{
    // Where an item goes when the cell it is in stops being shown (a look with fewer Food / Tools / Meads slots, a smaller
    // inventory): a free bag cell (worn stays worn), else the hold (released into the bag as room appears), else on the
    // ground at the player's feet. Never deleted. It leaves `from` only once it is safely somewhere else.
    internal static class Stow
    {
        internal enum Where { Bag, Hold, Feet }
        private static int _dropped; private static float _saidAt;

        internal static Where Put(Player p, Inventory from, ItemDrop.ItemData it)
        {
            var inv = p.GetInventory();
            var cell = AzuHold.Free(inv, Azu.Drives ? Azu.NormalRows : SpecialRows.Start);
            if (cell.x >= 0)
            {
                if (from == inv) { it.m_gridPos = cell; Changed(inv); return Where.Bag; }   // a move inside the bag: still worn
                if (inv.AddItem(it, cell)) { from.RemoveItem(it); return Where.Bag; }
            }
            if (p.IsItemEquiped(it)) p.UnequipItem(it, false);
            if (AzuHold.Hold(p, it)) { from.RemoveItem(it); return Where.Hold; }
            from.RemoveItem(it);
            ItemDrop.DropItem(it, it.m_stack, p.transform.position + p.transform.forward * 0.5f + Vector3.up, Quaternion.identity);
            _dropped++;
            if (Time.unscaledTime - _saidAt > 1f) { _saidAt = Time.unscaledTime; MessageHud.instance?.ShowMessage(MessageHud.MessageType.TopLeft, $"{_dropped} item(s) had no room and were dropped at your feet"); _dropped = 0; }
            return Where.Feet;
        }

        private static readonly System.Action<Inventory> Changed = inv => HarmonyLib.AccessTools.Method(typeof(Inventory), "Changed").Invoke(inv, new object[] { false, false });
    }
}
