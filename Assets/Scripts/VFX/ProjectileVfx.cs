using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Core;
using OutbreakCommander.Units;

namespace OutbreakCommander.VFX
{
    /// <summary>
    /// Sichtbare Geschosse: kleine leuchtende Körper mit Schweif, die auf einer Bogenbahn zum Einschlagpunkt
    /// fliegen und dort aufblitzen. Rein optisch – Schaden rechnet die Simulation auf dem Host.
    /// Läuft auf Host und Clients gleich (Clients bekommen die Schüsse per Netzwerk).
    /// </summary>
    public class ProjectileVfx : MonoBehaviour
    {
        public static ProjectileVfx Instance { get; private set; }

        /// <summary>Für Diagnose (-netdebug): wie viele Geschosse insgesamt gezeichnet wurden.</summary>
        public static int SpawnedTotal { get; private set; }

        private const int PoolSize = 180;

        private sealed class Shot
        {
            public Transform Body;
            public TrailRenderer Trail;
            public Renderer Renderer;
            public Vector3 From;
            public Vector3 To;
            public float Arc;
            public float Duration;
            public float Elapsed;
            public WeaponKind Kind;
            public Color Color;
            public bool Hit;
            public bool Active;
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
                trail.minVertexDistance = 0.4f;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.emitting = false;
                go.SetActive(false);
                _pool.Add(new Shot { Body = go.transform, Trail = trail, Renderer = r });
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
            if (kind == WeaponKind.Explosion)
            {
                // Gebäude-Explosion (vom Host gemeldet): duration trägt Radius / 10
                float radius = duration * 10f;
                CombatVfxManager.Instance?.SpawnBridgeExplosion(to);
                CombatVfxManager.Instance?.SpawnBurst(to + Vector3.up * 2f, WeaponProfiles.Get(kind).Color, Mathf.RoundToInt(10 + radius), radius * 1.4f, 1.2f + radius * 0.04f);
                return;
            }
            var p = WeaponProfiles.Get(kind);
            Color c = overrideColor ?? p.Color;

            if (duration <= 0.01f || kind == WeaponKind.Laser || kind == WeaponKind.Overcharge)
            {
                // Strahl ohne Flugzeit
                float width = kind == WeaponKind.Overcharge ? 0.9f : p.Size;
                CombatVfxManager.Instance?.SpawnTracer(from, to, c, width, kind == WeaponKind.Overcharge ? 0.25f : 0.1f);
                Impact(kind, to, c, hit);
                return;
            }

            if (kind == WeaponKind.Flame)
            {
                // Flammenstoß: kurzer, breiter Strahl plus Feuerwolke am Ziel
                CombatVfxManager.Instance?.SpawnTracer(from, to, c, 0.9f, 0.16f);
                CombatVfxManager.Instance?.SpawnBurst(to, c, 6, 4f, 0.9f);
                return;
            }

            var shot = _pool[_next];
            _next = (_next + 1) % _pool.Count;

            shot.From = from;
            shot.To = to;
            shot.Arc = p.Arc * Vector3.Distance(from, to);
            shot.Duration = duration;
            shot.Elapsed = 0f;
            shot.Kind = kind;
            shot.Color = c;
            shot.Hit = hit;
            shot.Active = true;

            shot.Body.gameObject.SetActive(true);
            shot.Body.position = from;
            float size = p.Size;
            shot.Body.localScale = kind == WeaponKind.Missile || kind == WeaponKind.Torpedo || kind == WeaponKind.TacticalMissile
                ? new Vector3(size * 0.6f, size * 0.6f, size * 1.6f)
                : Vector3.one * size;
            _mpb.SetColor("_BaseColor", c);
            _mpb.SetColor("_Color", c);
            shot.Renderer.SetPropertyBlock(_mpb);
            shot.Trail.Clear();
            shot.Trail.startWidth = size * 0.8f;
            shot.Trail.endWidth = 0f;
            shot.Trail.startColor = c;
            shot.Trail.endColor = Palette.WithAlpha(c, 0f);
            shot.Trail.time = kind == WeaponKind.TacticalMissile ? 0.9f : (kind == WeaponKind.Missile ? 0.45f : (kind == WeaponKind.Artillery ? 0.3f : 0.12f));
            shot.Trail.emitting = true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < _pool.Count; i++)
            {
                var s = _pool[i];
                if (!s.Active) continue;
                s.Elapsed += dt;
                float t = Mathf.Clamp01(s.Elapsed / s.Duration);
                Vector3 pos = Vector3.Lerp(s.From, s.To, t) + Vector3.up * (4f * s.Arc * t * (1f - t));
                Vector3 dir = pos - s.Body.position;
                s.Body.position = pos;
                if (dir.sqrMagnitude > 0.0001f) s.Body.rotation = Quaternion.LookRotation(dir);

                if (t >= 1f)
                {
                    s.Active = false;
                    s.Trail.emitting = false;
                    s.Body.gameObject.SetActive(false);
                    Impact(s.Kind, s.To, s.Color, s.Hit);
                }
            }
        }

        private static void Impact(WeaponKind kind, Vector3 at, Color c, bool hit)
        {
            var vfx = CombatVfxManager.Instance;
            if (vfx == null) return;
            if (!hit && kind != WeaponKind.Artillery && kind != WeaponKind.Bomb)
            {
                // Fehlschuss: kleiner Staub-/Wassereinschlag
                vfx.SpawnBurst(at, new Color(0.55f, 0.5f, 0.42f), 4, 3f, 0.45f);
                return;
            }
            switch (kind)
            {
                case WeaponKind.Artillery:
                case WeaponKind.Bomb:
                    vfx.SpawnBurst(at, c, 12, 9f, 1.2f);
                    break;
                case WeaponKind.TacticalMissile:
                    vfx.SpawnBridgeExplosion(at);
                    vfx.SpawnBurst(at + Vector3.up * 2f, c, 18, 12f, 1.4f);
                    break;
                case WeaponKind.Missile:
                case WeaponKind.Torpedo:
                    vfx.SpawnBurst(at, c, 8, 6f, 0.9f);
                    break;
                case WeaponKind.Flak:
                    vfx.SpawnBurst(at, c, 6, 7f, 0.7f);
                    break;
                case WeaponKind.Overcharge:
                    vfx.SpawnBridgeExplosion(at);
                    break;
                default:
                    vfx.SpawnBurst(at, c, 3, 4f, 0.45f);
                    break;
            }
        }
    }
}
