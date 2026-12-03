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
            // over the game's windows (Layout mode opens them all), under Layout mode's own movers and panels
            var cv = _root.gameObject.AddComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = 30590;
            var (card, _) = Kit.Box(_root, "Card", Theme.C(t.glass), Theme.C(t.glassLine), 12); card.rectTransform.Fill(); card.raycastTarget = false;
            var cap = Kit.Text(_root, "Caption", "NAMEPLATES", Fonts.Mono, 10f, Theme.C(t.mute)); cap.characterSpacing = 8f; cap.alignment = TextAlignmentOptions.Center; cap.rectTransform.At(0f, 168f, 200f, 14f);
            // the picture: the real creature (user), drawn once from its own model into a texture, as the character figure is
            var pic = Kit.Node(_root, "Creature").gameObject.AddComponent<RawImage>(); pic.raycastTarget = false; pic.rectTransform.At(40f, 52f, 120f, 120f); pic.enabled = false;
            _root.gameObject.AddComponent<CreatureShot>().Into = pic;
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

    // One still picture of a creature: a copy of its prefab stood far above the world (no network object, no AI, no physics),
    // left a moment to settle into its idle pose, drawn once by a camera of its own under two lights with the scene's lights and
    // fog off, then removed. The texture stays with the card.
    internal sealed class CreatureShot : MonoBehaviour
    {
        internal RawImage Into; internal string Prefab = "Greyling";
        private RenderTexture _rt; private GameObject _model; private Texture2D _cut;
        private System.Collections.IEnumerator Start()
        {
            var prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(Prefab) : null; if (prefab == null || Into == null) yield break;
            var at = new Vector3(60f, 6000f, 0f);
            ZNetView.m_forceDisableInit = true;
            try { _model = Instantiate(prefab, at, Quaternion.identity); } finally { ZNetView.m_forceDisableInit = false; }
            _model.name = "jatify-creature-shot";
            foreach (var c in _model.GetComponentsInChildren<Component>(true))
                if (c is MonoBehaviour || c is Rigidbody || c is Collider || c is ParticleSystem || c is Light || c.GetType().Name == "AudioSource") Destroy(c);
            foreach (var a in _model.GetComponentsInChildren<Animator>(true)) a.updateMode = AnimatorUpdateMode.Normal;
            yield return new WaitForSecondsRealtime(0.6f);
            if (_model == null) yield break;
            _rt = new RenderTexture(360, 360, 24, RenderTextureFormat.ARGB32) { name = "jatify-creature-shot", antiAliasing = 1 };
            var camGo = new GameObject("jatify-creature-camera"); var cam = camGo.AddComponent<Camera>();
            cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0); cam.targetTexture = _rt;
            cam.fieldOfView = 26f; cam.nearClipPlane = 0.3f; cam.farClipPlane = 12f; cam.allowHDR = false;
            // framed on what it draws: the model's bounds
            var b = new Bounds(_model.transform.position + Vector3.up * 0.6f, Vector3.one * 0.5f); bool any = false;
            foreach (var r in _model.GetComponentsInChildren<Renderer>(false)) { if (r is ParticleSystemRenderer) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            float reach = b.extents.y * 0.62f / Mathf.Tan(13f * Mathf.Deg2Rad) + b.extents.z + 0.3f;   // by its height: skinned bounds are much wider than the creature
            camGo.transform.position = b.center + _model.transform.forward * reach + Vector3.up * 0.1f; camGo.transform.LookAt(b.center);
            Light Lamp(Vector3 euler, float k, Color col) { var go = new GameObject("lamp"); go.transform.SetParent(camGo.transform, false); go.transform.rotation = _model.transform.rotation * Quaternion.Euler(euler); var l = go.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = k; l.color = col; l.shadows = LightShadows.None; return l; }
            var key = Lamp(new Vector3(28f, 150f, 0f), 1.3f, new Color(1f, 0.96f, 0.9f)); var fill = Lamp(new Vector3(10f, 230f, 0f), 0.5f, new Color(0.85f, 0.9f, 1f));
            var off = new System.Collections.Generic.List<Light>();
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l != key && l != fill && l.enabled) { l.enabled = false; off.Add(l); }
            bool fog = RenderSettings.fog; var amb = RenderSettings.ambientLight; var mode = RenderSettings.ambientMode;
            RenderSettings.fog = false; RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.35f, 0.36f, 0.4f);
            // Valheim's creature shader leaves the texture's alpha at 0, so the picture drew as nothing: drawn twice, on black and on
            // white, and the cut-out worked out from the difference (where the two agree, the creature covers the background)
            Texture2D cut = null; int covered = 0;
            try
            {
                Color32[] Grab(Color bg)
                {
                    cam.backgroundColor = bg; cam.Render();
                    var was = RenderTexture.active; RenderTexture.active = _rt;
                    var t2 = new Texture2D(_rt.width, _rt.height, TextureFormat.RGBA32, false); t2.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); t2.Apply();
                    RenderTexture.active = was; var px = t2.GetPixels32(); Destroy(t2); return px;
                }
                var onBlack = Grab(new Color(0f, 0f, 0f, 1f)); var onWhite = Grab(new Color(1f, 1f, 1f, 1f));
                for (int i = 0; i < onBlack.Length; i++)
                {
                    int d = Mathf.Max(onWhite[i].r - onBlack[i].r, Mathf.Max(onWhite[i].g - onBlack[i].g, onWhite[i].b - onBlack[i].b)); int a = 255 - Mathf.Clamp(d, 0, 255);
                    if (a > 0) { covered++; onBlack[i] = new Color32((byte)Mathf.Min(255, onBlack[i].r * 255 / a), (byte)Mathf.Min(255, onBlack[i].g * 255 / a), (byte)Mathf.Min(255, onBlack[i].b * 255 / a), (byte)a); }
                    else onBlack[i] = new Color32(0, 0, 0, 0);
                }
                cut = new Texture2D(_rt.width, _rt.height, TextureFormat.RGBA32, false) { name = "jatify-creature-shot" }; cut.SetPixels32(onBlack); cut.Apply();
            }
            finally { RenderSettings.fog = fog; RenderSettings.ambientLight = amb; RenderSettings.ambientMode = mode; foreach (var l in off) if (l != null) l.enabled = true; }
            if (Dev.Build) Log.Info($"creature shot: {Prefab} renderers {_model.GetComponentsInChildren<Renderer>(false).Length}, bounds {b.center} {b.size}, cam {camGo.transform.position}, any {any}");
            Destroy(camGo); Destroy(_model); _model = null;
            _rt.Release(); Destroy(_rt); _rt = null; _cut = cut;
            if (Dev.Build) Log.Info($"creature shot: {covered} of {(cut != null ? cut.width * cut.height : 0)} pixels covered");
            Into.texture = cut; Into.enabled = cut != null && covered > 0;
        }
        private void OnDestroy() { if (_model != null) Destroy(_model); if (_rt != null) { _rt.Release(); Destroy(_rt); } if (_cut != null) Destroy(_cut); }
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
