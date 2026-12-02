using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Core;
using OutbreakCommander.Units;
using OutbreakCommander.World;

namespace OutbreakCommander.VFX
{
    /// <summary>
    /// Sichtbare Geschosse, je Waffenart eigenes Aussehen (rein optisch – Schaden rechnet der Host):
    /// - MG (Bullet): dünne gelbe Leuchtspur, kleines Mündungsfeuer.
    /// - Kanone: kurze, helle Granate, Mündungsblitz mit Rauch.
    /// - Artillerie: dicke Granate im hohen Bogen, Rauchfahne, großer Einschlag mit Staubwolke.
    /// - Rakete / taktische Rakete: schlanker Körper, glühender Antrieb hinten, weiße Rauchspur (Rakete leicht schlingernd).
    /// - Flak: schnelle Leuchtspur, Luftdetonation mit schwarzer Rauchwolke.
    /// - Bombe: dunkler Körper ohne Leuchten, schwerer Einschlag mit Feuerball.
    /// - Torpedo: läuft auf Wasserhöhe mit weißem Kielwasser, Einschlag als Wasserfontäne.
    /// - Laser / Overcharge: Strahl mit hellem Kern, Funken am Ziel. Flammenwerfer: Feuerstrahl aus Teilchen.
    /// Fehlschüsse schlagen sichtbar daneben ein (Staub bzw. Wasserspritzer).
    /// Läuft auf Host und Clients gleich (Clients bekommen die Schüsse per Netzwerk).
    /// </summary>
    public class ProjectileVfx : MonoBehaviour
    {
        public static ProjectileVfx Instance { get; private set; }

        /// <summary>Für Diagnose (-netdebug): wie viele Geschosse insgesamt gezeichnet wurden.</summary>
        public static int SpawnedTotal { get; private set; }

        private const int PoolSize = 220;

        private static readonly Color SmokeGrey = new Color(0.62f, 0.62f, 0.64f, 0.75f);
        private static readonly Color SmokeDark = new Color(0.16f, 0.16f, 0.18f, 0.85f);
        private static readonly Color DustBrown = new Color(0.55f, 0.48f, 0.38f, 0.7f);
        private static readonly Color WaterFoam = new Color(0.85f, 0.95f, 1f, 0.9f);
        private static readonly Color MissileBody = new Color(0.86f, 0.88f, 0.91f);
        private static readonly Color BombBody = new Color(0.17f, 0.19f, 0.22f);
        private static readonly Color TorpedoBody = new Color(0.22f, 0.28f, 0.34f);
        private static readonly Color Exhaust = new Color(1f, 0.72f, 0.3f);

        /// <summary>Aussehen einer Waffenart im Flug.</summary>
        private readonly struct Look
        {
            public readonly Vector3 Scale;       // Körper (z = Flugrichtung)
            public readonly bool BodyTinted;     // true = Waffenfarbe, false = BodyColor
            public readonly Color BodyColor;
            public readonly bool Exhaust;        // glühender Antrieb hinten
            public readonly float TrailTime, TrailWidth;
            public readonly bool SmokyTrail;     // Schweif grau statt Waffenfarbe
            public readonly float MuzzleFlash;   // Größe des Mündungsblitzes (0 = keiner)
            public readonly int MuzzleSmoke;     // Rauchteilchen an der Mündung
            public readonly float SmokeInterval; // Rauchfahne unterwegs (0 = keine)
            public readonly float SmokeSize;
            public readonly float Wobble;        // seitliches Schlingern (m)

            public Look(Vector3 scale, bool tinted, Color body, bool exhaust, float trailTime, float trailWidth, bool smoky,
                float flash, int muzzleSmoke, float smokeInterval, float smokeSize, float wobble)
            {
                Scale = scale; BodyTinted = tinted; BodyColor = body; Exhaust = exhaust;
                TrailTime = trailTime; TrailWidth = trailWidth; SmokyTrail = smoky;
                MuzzleFlash = flash; MuzzleSmoke = muzzleSmoke; SmokeInterval = smokeInterval; SmokeSize = smokeSize; Wobble = wobble;
            }
        }

        private static Look LookFor(WeaponKind kind) => kind switch
        {
            WeaponKind.Bullet => new Look(new Vector3(0.10f, 0.10f, 1.9f), true, default, false, 0.05f, 0.09f, false, 0.7f, 0, 0f, 0f, 0f),
            WeaponKind.Cannon => new Look(new Vector3(0.28f, 0.28f, 0.95f), true, default, false, 0.12f, 0.22f, false, 1.6f, 2, 0f, 0f, 0f),
            WeaponKind.Artillery => new Look(new Vector3(0.5f, 0.5f, 0.8f), true, default, false, 0.45f, 0.42f, true, 2.8f, 6, 0.06f, 0.9f, 0f),
            WeaponKind.Missile => new Look(new Vector3(0.16f, 0.16f, 1.05f), false, MissileBody, true, 0.7f, 0.3f, true, 0.8f, 2, 0.05f, 0.5f, 0.6f),
            WeaponKind.TacticalMissile => new Look(new Vector3(0.36f, 0.36f, 2.1f), false, MissileBody, true, 1.4f, 0.7f, true, 1.8f, 6, 0.04f, 1.1f, 0f),
            WeaponKind.Flak => new Look(new Vector3(0.12f, 0.12f, 1.3f), true, default, false, 0.06f, 0.1f, false, 0.8f, 0, 0f, 0f, 0f),
            WeaponKind.Bomb => new Look(new Vector3(0.34f, 0.34f, 0.8f), false, BombBody, false, 0.14f, 0.14f, true, 0f, 0, 0f, 0f, 0f),
            WeaponKind.Torpedo => new Look(new Vector3(0.2f, 0.2f, 1.15f), false, TorpedoBody, false, 1.2f, 0.9f, false, 0f, 0, 0f, 0f, 0f),
            _ => new Look(Vector3.one * 0.4f, true, default, false, 0.12f, 0.3f, false, 0.8f, 0, 0f, 0f, 0f)
        };

        private sealed class Shot
        {
            public Transform Body;
            public TrailRenderer Trail;
            public Renderer Renderer;
            public Transform Glow;
            public Renderer GlowRenderer;
            public Vector3 From;
            public Vector3 To;
            public float Arc;
            public float Duration;
            public float Elapsed;
            public WeaponKind Kind;
            public Color Color;
            public bool Hit;
            public bool Active;
            public float SmokeTimer;
            public float WobbleSeed;
        }

        private readonly List<Shot> _pool = new List<Shot>(PoolSize);
        private int _next;
        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            Instance = this;
            _mpb = new MaterialPropertyBlock();
            var bodyMat = MaterialLibrary.GetUnlit("ProjectileBody", Color.white);
            var trailMat = MaterialLibrary.GetParticleMaterial("ProjectileTrail", Color.white);
            for (int i = 0; i < PoolSize; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(go.GetComponent<Collider>());
                go.name = $"Projectile_{i}";
                go.transform.SetParent(transform, false);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = bodyMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                var trail = go.AddComponent<TrailRenderer>();
                trail.sharedMaterial = trailMat;
                trail.time = 0.18f;
                trail.minVertexDistance = 0.3f;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.emitting = false;

                // Antriebsglühen hinten (nur Raketen)
                var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(glow.GetComponent<Collider>());
                glow.name = "Exhaust";
                glow.transform.SetParent(go.transform, false);
                glow.transform.localPosition = new Vector3(0f, 0f, -0.55f);
                glow.transform.localScale = new Vector3(1.5f, 1.5f, 0.5f);
                var gr = glow.GetComponent<Renderer>();
                gr.sharedMaterial = MaterialLibrary.GetUnlit("ProjectileExhaust", Exhaust);
                gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                glow.SetActive(false);

                go.SetActive(false);
                _pool.Add(new Shot { Body = go.transform, Trail = trail, Renderer = r, Glow = glow.transform, GlowRenderer = gr });
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Ein Geschoss abfeuern. duration = Flugzeit; 0 = sofort (Laser, Overcharge).</summary>
        public void Spawn(WeaponKind kind, Vector3 from, Vector3 to, float duration, bool hit, Color? overrideColor = null)
        {
            SpawnedTotal++;
            var vfx = CombatVfxManager.Instance;
            if (kind == WeaponKind.Explosion)
            {
                // Gebäude-Explosion (vom Host gemeldet): duration trägt Radius / 10
                float radius = duration * 10f;
                vfx?.SpawnFlash(to + Vector3.up * 2f, WeaponProfiles.Get(kind).Color, radius * 0.9f, 0.15f);
                vfx?.SpawnBridgeExplosion(to);
                vfx?.SpawnBurst(to + Vector3.up * 2f, WeaponProfiles.Get(kind).Color, Mathf.RoundToInt(10 + radius), radius * 1.4f, 1.2f + radius * 0.04f);
                vfx?.SpawnSmoke(to + Vector3.up * 2f, SmokeDark, 8 + Mathf.RoundToInt(radius * 0.5f), 2.2f + radius * 0.1f, 2.6f, radius * 0.3f);
                return;
            }
            var p = WeaponProfiles.Get(kind);
            Color c = overrideColor ?? p.Color;
            Vector3 dir = to - from;
            Vector3 dirN = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;

            if (kind == WeaponKind.Laser || kind == WeaponKind.Overcharge || duration <= 0.01f && kind != WeaponKind.Flame)
            {
                bool oc = kind == WeaponKind.Overcharge;
                float width = oc ? 0.9f : Mathf.Max(0.18f, p.Size);
                vfx?.SpawnBeam(from, to, c, width, oc ? 0.28f : 0.12f);
                vfx?.SpawnFlash(from, c, oc ? 2.2f : 0.9f);
                Impact(kind, to, c, hit, dirN);
                return;
            }

            if (kind == WeaponKind.Flame)
            {
                // Flammenstrahl: Feuerteilchen fliegen in ~0,35 s bis zum Ziel, dort brennt es kurz
                float dist = dir.magnitude;
                vfx?.SpawnSpray(from, dirN * (dist / 0.35f), c, 12, 1.1f, 0.38f, 0.1f);
                vfx?.SpawnSpray(from, dirN * (dist / 0.45f), new Color(1f, 0.35f, 0.1f), 6, 1.4f, 0.45f, 0.14f);
                vfx?.SpawnBurst(to, c, 5, 3.5f, 1f);
                vfx?.SpawnSmoke(to + Vector3.up, SmokeDark, 2, 1.2f, 1.2f, 0.8f);
                return;
            }

            var look = LookFor(kind);

            // Torpedos laufen an der Wasseroberfläche, ohne Bogen
            if (kind == WeaponKind.Torpedo)
            {
                float wy = TerrainBuilder2120.WaterLevel + 0.15f;
                from.y = wy;
                to.y = Mathf.Max(wy, to.y - 0.6f);
            }

            // Mündung: Blitz und Rauch
            if (look.MuzzleFlash > 0f) vfx?.SpawnFlash(from + dirN * 0.6f, c, look.MuzzleFlash);
            if (look.MuzzleSmoke > 0) vfx?.SpawnSmoke(from + dirN * 1.2f, SmokeGrey, look.MuzzleSmoke, look.MuzzleFlash * 0.5f, 0.9f, 0.4f, dirN * 2f);
            if (kind == WeaponKind.Torpedo) vfx?.SpawnSpray(from, Vector3.up * 5f, WaterFoam, 5, 0.7f, 0.5f, 0.5f);

            var shot = _pool[_next];
            _next = (_next + 1) % _pool.Count;

            shot.From = from;
            shot.To = to;
            shot.Arc = kind == WeaponKind.Torpedo ? 0f : p.Arc * Vector3.Distance(from, to);
            shot.Duration = duration;
            shot.Elapsed = 0f;
            shot.Kind = kind;
            shot.Color = c;
            shot.Hit = hit;
            shot.Active = true;
            shot.SmokeTimer = 0f;
            shot.WobbleSeed = Random.Range(0f, 100f);

            shot.Body.gameObject.SetActive(true);
            shot.Body.position = from;
            shot.Body.rotation = Quaternion.LookRotation(dirN);
            shot.Body.localScale = look.Scale;

            Color body = look.BodyTinted ? Color.Lerp(c, Color.white, kind == WeaponKind.Bullet || kind == WeaponKind.Flak ? 0.35f : 0.15f) : look.BodyColor;
            _mpb.SetColor("_BaseColor", body);
            _mpb.SetColor("_Color", body);
            shot.Renderer.SetPropertyBlock(_mpb);

            shot.Glow.gameObject.SetActive(look.Exhaust);
            if (look.Exhaust)
            {
                Color ex = overrideColor.HasValue ? Color.Lerp(c, Exhaust, 0.4f) : Exhaust;
                _mpb.SetColor("_BaseColor", ex);
                _mpb.SetColor("_Color", ex);
                shot.GlowRenderer.SetPropertyBlock(_mpb);
            }

            Color trailCol = kind == WeaponKind.Torpedo ? WaterFoam : (look.SmokyTrail ? Color.Lerp(SmokeGrey, c, 0.25f) : c);
            shot.Trail.Clear();
            shot.Trail.time = look.TrailTime;
            shot.Trail.startWidth = look.TrailWidth;
            shot.Trail.endWidth = look.SmokyTrail ? look.TrailWidth * 2.2f : 0f; // Rauch weitet sich auf
            shot.Trail.startColor = trailCol;
            shot.Trail.endColor = Palette.WithAlpha(trailCol, 0f);
            shot.Trail.emitting = true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            var vfx = CombatVfxManager.Instance;
            for (int i = 0; i < _pool.Count; i++)
            {
                var s = _pool[i];
                if (!s.Active) continue;
                s.Elapsed += dt;
                float t = Mathf.Clamp01(s.Elapsed / s.Duration);
                Vector3 pos = Vector3.Lerp(s.From, s.To, t) + Vector3.up * (4f * s.Arc * t * (1f - t));

                var look = LookFor(s.Kind);
                if (look.Wobble > 0f)
                {
                    // Raketen schlingern leicht, am Ziel wieder genau
                    Vector3 side = Vector3.Cross(Vector3.up, (s.To - s.From).normalized);
                    pos += side * (Mathf.Sin(s.WobbleSeed + s.Elapsed * 9f) * look.Wobble * Mathf.Sin(t * Mathf.PI));
                }

                Vector3 dir = pos - s.Body.position;
                s.Body.position = pos;
                if (dir.sqrMagnitude > 0.0001f) s.Body.rotation = Quaternion.LookRotation(dir);

                if (look.SmokeInterval > 0f && vfx != null)
                {
                    s.SmokeTimer -= dt;
                    if (s.SmokeTimer <= 0f)
                    {
                        s.SmokeTimer = look.SmokeInterval;
                        vfx.SpawnSmoke(pos - s.Body.forward * 0.6f, s.Kind == WeaponKind.Artillery ? Color.Lerp(SmokeGrey, s.Color, 0.2f) : SmokeGrey,
                            1, look.SmokeSize, s.Kind == WeaponKind.TacticalMissile ? 1.8f : 1.0f, 0.15f);
                    }
                }

                if (t >= 1f)
                {
                    s.Active = false;
                    s.Trail.emitting = false;
                    s.Glow.gameObject.SetActive(false);
                    s.Body.gameObject.SetActive(false);
                    Impact(s.Kind, s.To, s.Color, s.Hit, dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.down);
                }
            }
        }

        private static void Impact(WeaponKind kind, Vector3 at, Color c, bool hit, Vector3 incoming)
        {
            var vfx = CombatVfxManager.Instance;
            if (vfx == null) return;
            bool water = at.y <= TerrainBuilder2120.WaterLevel + 0.6f;

            if (!hit && kind != WeaponKind.Artillery && kind != WeaponKind.Bomb && kind != WeaponKind.TacticalMissile)
            {
                // Fehlschuss: Wasserspritzer oder Staubwolke am Boden
                if (water) vfx.SpawnSpray(at, Vector3.up * 7f, WaterFoam, 6, 0.6f, 0.6f, 0.35f);
                else vfx.SpawnSmoke(at, DustBrown, 2, 0.8f, 0.8f, 0.3f);
                return;
            }

            switch (kind)
            {
                case WeaponKind.Artillery:
                case WeaponKind.Bomb:
                    vfx.SpawnFlash(at + Vector3.up, c, kind == WeaponKind.Bomb ? 5f : 4.2f, 0.12f);
                    vfx.SpawnBurst(at, c, 14, 10f, 1.2f);
                    if (water) vfx.SpawnSpray(at, Vector3.up * 16f, WaterFoam, 18, 1.2f, 1.1f, 0.25f);
                    else
                    {
                        vfx.SpawnSpray(at, Vector3.up * 9f, DustBrown, 8, 1.0f, 0.9f, 0.6f);
                        vfx.SpawnSmoke(at + Vector3.up * 1.5f, SmokeDark, 5, 2.4f, 2.2f, 1.4f);
                    }
                    break;
                case WeaponKind.TacticalMissile:
                    vfx.SpawnFlash(at + Vector3.up * 2f, c, 8f, 0.16f);
                    vfx.SpawnBridgeExplosion(at);
                    vfx.SpawnBurst(at + Vector3.up * 2f, c, 18, 12f, 1.4f);
                    vfx.SpawnSmoke(at + Vector3.up * 2f, SmokeDark, 10, 3.2f, 3f, 2.5f);
                    break;
                case WeaponKind.Missile:
                    vfx.SpawnFlash(at, Exhaust, 2.4f, 0.1f);
                    vfx.SpawnBurst(at, c, 8, 6f, 0.9f);
                    vfx.SpawnSmoke(at, SmokeGrey, 3, 1.4f, 1.4f, 0.6f);
                    break;
                case WeaponKind.Torpedo:
                    vfx.SpawnSpray(at, Vector3.up * 14f, WaterFoam, 16, 1.0f, 1.0f, 0.22f);
                    vfx.SpawnFlash(at, c, 2f, 0.1f);
                    break;
                case WeaponKind.Flak:
                    // Luftdetonation: schwarze Wolke mit Splittern
                    vfx.SpawnFlash(at, c, 2.2f, 0.08f);
                    vfx.SpawnSmoke(at, SmokeDark, 4, 1.8f, 1.6f, 0.7f);
                    vfx.SpawnBurst(at, c, 6, 7f, 0.5f);
                    break;
                case WeaponKind.Overcharge:
                    vfx.SpawnFlash(at + Vector3.up, c, 6f, 0.15f);
                    vfx.SpawnBridgeExplosion(at);
                    break;
                case WeaponKind.Laser:
                    vfx.SpawnFlash(at, c, 1.4f, 0.08f);
                    vfx.SpawnSpray(at, -incoming * 6f + Vector3.up * 3f, c, 5, 0.35f, 0.35f, 0.6f);
                    break;
                case WeaponKind.Cannon:
                    vfx.SpawnFlash(at, c, 1.6f, 0.08f);
                    vfx.SpawnBurst(at, c, 5, 5f, 0.55f);
                    vfx.SpawnSmoke(at, water ? WaterFoam : DustBrown, 2, 1.1f, 1.0f, 0.4f);
                    break;
                default: // MG
                    vfx.SpawnFlash(at, c, 0.7f, 0.06f);
                    vfx.SpawnSpray(at, -incoming * 4f + Vector3.up * 2f, c, 3, 0.25f, 0.25f, 0.7f);
                    break;
            }
        }
    }
}
