using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Core;
using OutbreakCommander.Units;

namespace OutbreakCommander.UI
{
    /// <summary>
    /// Bilder der Fraktionen statt Personen-Porträts:
    /// - Wappen, zur Laufzeit gezeichnet (Directorate: Schild mit Sanitätskreuz, Helix: Sechseck mit Doppelhelix,
    ///   Solaris: Sonne mit Strahlenkranz).
    /// - Commander-Bild: der echte ACU der Fraktion aus dem Spiel, einmal mit einer eigenen Kamera abfotografiert.
    /// </summary>
    public static class FactionVisuals
    {
        private const int PortraitLayer = 30;
        private static readonly Dictionary<FactionId, Sprite> Emblems = new Dictionary<FactionId, Sprite>();
        private static readonly Dictionary<FactionId, Sprite> Portraits = new Dictionary<FactionId, Sprite>();
        private static bool _rendering;

        /// <summary>Wird ausgelöst, sobald die Commander-Bilder fertig gerendert sind.</summary>
        public static event System.Action PortraitsReady;

        /// <summary>Alle drei Bilder vorhanden (und nicht zerstört – Editor ohne Domain-Reload behält die Liste).</summary>
        public static bool HasPortraits
        {
            get
            {
                for (int i = 0; i < 3; i++)
                    if (!Portraits.TryGetValue((FactionId)i, out var s) || s == null || s.texture == null) return false;
                return true;
            }
        }

        public static Sprite GetEmblem(FactionId id)
        {
            if (Emblems.TryGetValue(id, out var s) && s != null && s.texture != null) return s;
            s = DrawEmblem(id, 128);
            Emblems[id] = s;
            return s;
        }

        /// <summary>Commander-Bild oder null, solange es noch gerendert wird (dann das Wappen zeigen).</summary>
        public static Sprite GetPortrait(FactionId id) => Portraits.TryGetValue(id, out var s) && s != null && s.texture != null ? s : null;

        /// <summary>Alle drei Commander einmalig abfotografieren (braucht ein paar Bilder Zeit, daher Coroutine).</summary>
        public static void EnsurePortraits(MonoBehaviour host)
        {
            if (HasPortraits || _rendering || host == null) return;
            _rendering = true;
            host.StartCoroutine(RenderPortraits());
        }

        private static IEnumerator RenderPortraits()
        {
            var main = Camera.main;
            if (main != null) main.cullingMask &= ~(1 << PortraitLayer);

            for (int f = 0; f < 3; f++)
            {
                var id = (FactionId)f;
                var fac = FactionDefinitions.Get(id);
                var rig = new GameObject($"PortraitRig_{id}");
                rig.transform.position = new Vector3(f * 60f, -2000f, 0f);
                var model = new GameObject("Model").transform;
                model.SetParent(rig.transform, false);
                model.localRotation = Quaternion.Euler(0f, 205f, 0f);
                var built = UnitMeshFactory.BuildUnitVisuals(model, UnitArchetype.Commander, fac);
                if (built.SelectionRing != null) built.SelectionRing.gameObject.SetActive(false);
                if (built.HealthBarFill != null && built.HealthBarFill.parent != null) built.HealthBarFill.parent.gameObject.SetActive(false);
                if (built.StrategicIcon != null) built.StrategicIcon.gameObject.SetActive(false);
                foreach (var t in rig.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PortraitLayer;

                // Bildausschnitt aus den Umrissen des Modells
                var renderers = rig.GetComponentsInChildren<Renderer>();
                var b = new Bounds(rig.transform.position + Vector3.up * 2f, Vector3.one);
                foreach (var r in renderers) if (r.enabled && r.gameObject.activeInHierarchy) b.Encapsulate(r.bounds);

                var light = new GameObject("PortraitLight").AddComponent<Light>();
                light.transform.SetParent(rig.transform, false);
                light.type = LightType.Point;
                light.range = 40f;
                light.intensity = 6f;
                light.color = Color.Lerp(Color.white, fac.AccentColor, 0.25f);
                light.cullingMask = 1 << PortraitLayer;
                light.transform.position = b.center + new Vector3(-4f, 5f, -6f);

                var camGo = new GameObject("PortraitCam");
                camGo.transform.SetParent(rig.transform, false);
                var cam = camGo.AddComponent<Camera>();
                cam.cullingMask = 1 << PortraitLayer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.fieldOfView = 26f;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 200f;
                float extent = Mathf.Max(b.extents.y, Mathf.Max(b.extents.x, b.extents.z));
                Vector3 dir = new Vector3(0.35f, 0.32f, -1f).normalized;
                cam.transform.position = b.center + dir * (extent / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.15f);
                cam.transform.LookAt(b.center);
                var rt = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                cam.targetTexture = rt;

                yield return null;
                yield return new WaitForEndOfFrame();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(256, 256, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                cam.targetTexture = null;
                rt.Release();
                Object.Destroy(rt);
                Object.Destroy(rig);

                Portraits[id] = Sprite.Create(tex, new Rect(0, 0, 256, 256), new Vector2(0.5f, 0.5f));
            }
            _rendering = false;
            PortraitsReady?.Invoke();
        }

        // ---------------- Wappen ----------------

        private static Sprite DrawEmblem(FactionId id, int size)
        {
            var fac = FactionDefinitions.Get(id);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            Color prim = fac.PrimaryColor, sec = fac.SecondaryColor, acc = fac.AccentColor;
            Color dark = new Color(0.07f, 0.09f, 0.12f, 1f);
            float aa = 1.5f / size;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Koordinaten -1..1, y nach oben
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    Color c = new Color(0f, 0f, 0f, 0f);
                    switch (id)
                    {
                        case FactionId.Directorate: c = Directorate(u, v, prim, acc, dark, aa); break;
                        case FactionId.Helix: c = Helix(u, v, prim, sec, acc, dark, aa); break;
                        default: c = Solaris(u, v, prim, acc, dark, aa); break;
                    }
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Color Over(Color under, Color over, float a)
        {
            a = Mathf.Clamp01(a) * over.a;
            return new Color(Mathf.Lerp(under.r, over.r, a), Mathf.Lerp(under.g, over.g, a), Mathf.Lerp(under.b, over.b, a), Mathf.Max(under.a, a));
        }

        private static float Fill(float sd, float aa) => Mathf.Clamp01(0.5f - sd / aa);

        /// <summary>Schild (oben gerade, unten Spitze) mit weißem Sanitätskreuz.</summary>
        private static Color Directorate(float u, float v, Color prim, Color acc, Color dark, float aa)
        {
            // Schild-Abstand: Rechteck oben, Dreieck unten
            float top = v - 0.82f, side = Mathf.Abs(u) - 0.78f;
            float lowerEdge = -(v + 0.92f) + Mathf.Abs(u) * 1.15f; // Spitze unten
            float shield = Mathf.Max(top, Mathf.Max(side, v < 0f ? lowerEdge * 0.75f : -1f));
            var c = new Color(0f, 0f, 0f, 0f);
            c = Over(c, dark, Fill(shield - 0.08f, aa));
            c = Over(c, prim, Fill(shield, aa));
            c = Over(c, Color.Lerp(prim, Color.white, 0.18f), Fill(shield + 0.12f, aa) * (v > 0.2f ? 0.35f : 0f));
            float cross = Mathf.Min(Mathf.Max(Mathf.Abs(u) - 0.16f, Mathf.Abs(v - 0.05f) - 0.5f), Mathf.Max(Mathf.Abs(u) - 0.5f, Mathf.Abs(v - 0.05f) - 0.16f));
            c = Over(c, dark, Fill(cross - 0.05f, aa) * Fill(shield, aa));
            c = Over(c, Color.white, Fill(cross, aa));
            return c;
        }

        /// <summary>Sechseck mit Doppelhelix.</summary>
        private static Color Helix(float u, float v, Color prim, Color sec, Color acc, Color dark, float aa)
        {
            Vector2 p = new Vector2(Mathf.Abs(u), Mathf.Abs(v));
            float hex = Mathf.Max(p.x * 0.866f + p.y * 0.5f, p.y) - 0.86f;
            var c = new Color(0f, 0f, 0f, 0f);
            c = Over(c, dark, Fill(hex - 0.07f, aa));
            c = Over(c, Color.Lerp(dark, prim, 0.55f), Fill(hex, aa));
            c = Over(c, prim, Fill(Mathf.Abs(hex + 0.04f) - 0.035f, aa)); // Rand
            float inside = Fill(hex + 0.08f, aa);
            // zwei Stränge: u = ±0.32 sin(v·π·1.6)
            float s1 = Mathf.Abs(u - 0.32f * Mathf.Sin(v * Mathf.PI * 1.6f)) - 0.07f;
            float s2 = Mathf.Abs(u + 0.32f * Mathf.Sin(v * Mathf.PI * 1.6f)) - 0.07f;
            // Sprossen
            float rung = (Mathf.Abs(Mathf.Repeat(v + 0.1f, 0.25f) - 0.125f) - 0.025f);
            float rungMask = Mathf.Abs(u) < Mathf.Abs(0.32f * Mathf.Sin(v * Mathf.PI * 1.6f)) ? 1f : 0f;
            float vMask = Fill(Mathf.Abs(v) - 0.66f, aa);
            c = Over(c, sec, Fill(rung, aa) * rungMask * vMask * inside);
            c = Over(c, acc, Fill(s1, aa) * vMask * inside);
            c = Over(c, Color.Lerp(acc, Color.white, 0.35f), Fill(s2, aa) * vMask * inside);
            return c;
        }

        /// <summary>Sonne mit Strahlenkranz und Ring.</summary>
        private static Color Solaris(float u, float v, Color prim, Color acc, Color dark, float aa)
        {
            float r = Mathf.Sqrt(u * u + v * v);
            float ang = Mathf.Atan2(v, u);
            float rays = 0.68f + 0.24f * Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 6f)), 3f);
            var c = new Color(0f, 0f, 0f, 0f);
            c = Over(c, dark, Fill(r - rays - 0.06f, aa));
            c = Over(c, prim, Fill(r - rays, aa));
            c = Over(c, dark, Fill(Mathf.Abs(r - 0.56f) - 0.05f, aa));
            c = Over(c, acc, Fill(r - 0.46f, aa));
            c = Over(c, Color.Lerp(acc, Color.white, 0.55f), Fill(r - 0.22f, aa));
            return c;
        }
    }
}
