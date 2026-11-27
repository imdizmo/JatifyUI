using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Jatify.UI
{
    // Nameplates sit over creatures in the world, so there is nothing on screen to grab in Layout mode. This is their piece
    // (user): a small card with a creature's picture and a real nameplate over it, made from Valheim's own template as we
    // style it. Shown only in Layout mode. Its size, opacity and on / off switch are what every nameplate in the world then
    // uses (PlateLayout); where the card itself sits changes nothing in the world.
    internal static class NameplatePreview
    {
        internal const string Id = "nameplates";
        private static RectTransform _root;

        internal static void Show(bool on)
        {
            if (!on) { if (_root != null) _root.gameObject.SetActive(false); return; }
            if (_root == null) Build();
            if (_root != null) _root.gameObject.SetActive(true);
        }

        private static void Build()
        {
            var e = EnemyHud.instance; if (e == null || e.m_baseHud == null || Root.Canvas == null) return;
            var t = Plugin.Instance.ThemeData;
            _root = Kit.Node(Root.Canvas.transform, "jatify-nameplate-preview").At(300f, 300f, 200f, 190f);
            var (card, _) = Kit.Box(_root, "Card", Theme.C(t.glass), Theme.C(t.glassLine), 12); card.rectTransform.Fill(); card.raycastTarget = false;
            var cap = Kit.Text(_root, "Caption", "NAMEPLATES", Fonts.Mono, 10f, Theme.C(t.mute)); cap.characterSpacing = 8f; cap.alignment = TextAlignmentOptions.Center; cap.rectTransform.At(0f, 168f, 200f, 14f);
            // the picture: the greydwarf family's trophy (greylings drop none), as the boss bar's badge uses trophies
            var trophy = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab("TrophyGreydwarf")?.GetComponent<ItemDrop>() : null;
            var pic = Kit.Img(_root, "Creature", trophy != null ? trophy.m_itemData.GetIcon() : null, Color.white, false); pic.preserveAspect = true; pic.raycastTarget = false; pic.rectTransform.At(52f, 66f, 96f, 96f);
            pic.enabled = pic.sprite != null;
            // the plate: a copy of the creature template, as a creature's is
            var plate = Object.Instantiate(e.m_baseHud, _root); plate.name = "Plate"; plate.SetActive(true);
            foreach (var c in plate.GetComponents<MonoBehaviour>()) Object.Destroy(c);   // PlateFx / PlateLayout look for a creature; the piece itself scales and fades this card
            var pr = (RectTransform)plate.transform; pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 1f); pr.pivot = new Vector2(0.5f, 0.5f); pr.anchoredPosition = new Vector2(0f, -44f); pr.localScale = Vector3.one;
            var name = plate.transform.Find("Name")?.GetComponent<TMP_Text>(); if (name != null) name.text = "Greyling";
            foreach (var n in new[] { "Alerted", "Aware", "level_2", "level_3" }) { var o = plate.transform.Find(n); if (o != null) o.gameObject.SetActive(false); }
            foreach (var g in _root.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            Layout.Apply(Id, _root);
        }

        internal static void Destroy() { if (_root != null) Object.Destroy(_root.gameObject); _root = null; }
    }

    // on Valheim's creature, mount and player nameplate templates (Minimal): each plate made from them takes the Nameplates
    // piece's size, opacity and on / off. Looked up twice a second, every frame while Layout mode is on.
    internal sealed class PlateLayout : MonoBehaviour
    {
        private CanvasGroup _cg; private float _next;
        private void LateUpdate()
        {
            if (!LayoutMode.On && Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            var s = Cfg.Minimal ? LayoutStore.Get(NameplatePreview.Id) : null;
            float k = s != null ? Mathf.Clamp(s.scale, 0.3f, 3f) : 1f, a = s == null ? 1f : s.off ? 0f : s.alpha;
            if (Mathf.Abs(transform.localScale.x - k) > 0.001f) transform.localScale = new Vector3(k, k, 1f);
            if (a < 1f || _cg != null) { if (_cg == null) _cg = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>(); if (_cg.alpha != a) _cg.alpha = a; }
        }
    }
}
