using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Core;

namespace OutbreakCommander.VFX
{
    /// <summary>
    /// Pooled palette-only particle bursts, tracer beams, and ambient battlefield dust motes.
    /// Zero Instantiate/Destroy per combat shot; uses Sprites/Default tinted strictly from Palette.
    /// </summary>
    public class CombatVfxManager : MonoBehaviour
    {
        public static CombatVfxManager Instance { get; private set; }

        private ParticleSystem _burstSystem;
        private ParticleSystem _ambientMotes;
        private readonly List<TracerSlot> _tracers = new List<TracerSlot>();
        private int _nextTracer;

        private sealed class TracerSlot
        {
            public LineRenderer Line;
            public float Remaining;
            public float Duration;
        }

        private void Awake()
        {
            Instance = this;
            SetupBurstSystem();
            SetupAmbientMotes();
            SetupTracerPool(36);
        }

        private void SetupBurstSystem()
        {
            var go = new GameObject("PooledBurstParticles");
            go.transform.SetParent(transform, false);
            _burstSystem = go.AddComponent<ParticleSystem>();

            var main = _burstSystem.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.35f);
            main.startColor = Palette.EnergyAccent;
            main.gravityModifier = 0.65f;
            main.maxParticles = 600;

            var emission = _burstSystem.emission;
            emission.enabled = false;

            var sizeOverLife = _burstSystem.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = MaterialLibrary.GetParticleMaterial("Burst", Palette.UiTextLight);
        }

        private void SetupAmbientMotes()
        {
            var go = new GameObject("BattlefieldAmbientMotes");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, 10f, 0f);
            _ambientMotes = go.AddComponent<ParticleSystem>();

            var main = _ambientMotes.main;
            main.loop = true;
            main.startLifetime = 8f;
            main.startSpeed = 1.2f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
            main.startColor = Palette.WithAlpha(Palette.AmbientSky, 0.35f);
            main.maxParticles = 40;

            var emission = _ambientMotes.emission;
            emission.rateOverTime = 5f;

            var shape = _ambientMotes.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(160f, 14f, 160f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = MaterialLibrary.GetParticleMaterial("AmbientMotes", Palette.AmbientSky);
        }

        private void SetupTracerPool(int count)
        {
            var mat = MaterialLibrary.GetParticleMaterial("Tracer", Palette.UiTextLight);
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject($"Tracer_{i}");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.useWorldSpace = true;
                lr.sharedMaterial = mat;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.enabled = false;
                _tracers.Add(new TracerSlot { Line = lr });
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < _tracers.Count; i++)
            {
                var slot = _tracers[i];
                if (slot.Remaining <= 0f) continue;
                slot.Remaining -= dt;
                if (slot.Remaining <= 0f)
                {
                    slot.Line.enabled = false;
                }
            }
        }

        public void SpawnTracer(Vector3 from, Vector3 to, Color color, float width = 0.22f, float duration = 0.11f)
        {
            if (_tracers.Count == 0) return;
            var slot = _tracers[_nextTracer];
            _nextTracer = (_nextTracer + 1) % _tracers.Count;

            slot.Line.SetPosition(0, from);
            slot.Line.SetPosition(1, to);
            slot.Line.startWidth = width;
            slot.Line.endWidth = width * 0.45f;
            slot.Line.startColor = color;
            slot.Line.endColor = Palette.WithAlpha(color, 0.25f);
            slot.Line.enabled = true;
            slot.Duration = duration;
            slot.Remaining = duration;
        }

        public void SpawnBurst(Vector3 pos, Color color, int count = 10, float speed = 7f, float size = 0.7f)
        {
            if (_burstSystem == null) return;
            var ep = new ParticleSystem.EmitParams
            {
                position = pos,
                startColor = color,
                startSize = size,
                startLifetime = Random.Range(0.28f, 0.62f)
            };

            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.85f + 0.2f;
                ep.velocity = dir.normalized * Random.Range(speed * 0.45f, speed * 1.25f);
                _burstSystem.Emit(ep, 1);
            }
        }

        public void SpawnBridgeExplosion(Vector3 pos)
        {
            SpawnBurst(pos + Vector3.up * 1.5f, Palette.AlloyAccent, 38, 19f, 2.2f);
            SpawnBurst(pos + Vector3.up * 2.5f, Palette.EnergyAccent, 24, 15f, 1.5f);
            SpawnBurst(pos + Vector3.up * 1.0f, Palette.ShadowDeep, 20, 9f, 2.8f);
        }

        public void SpawnMilestoneBurst(Vector3 pos, Color accent)
        {
            SpawnBurst(pos + Vector3.up * 3f, accent, 32, 13f, 1.25f);
            SpawnBurst(pos + Vector3.up * 2f, Palette.PlayerSecondary, 16, 10f, 0.9f);
        }

        public int ActiveParticleCount => _burstSystem != null ? _burstSystem.particleCount : 0;
    }
}
