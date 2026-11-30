using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.Units;
using OutbreakCommander.VFX;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.Gameplay
{
    public sealed class StrategicMissile
    {
        public bool IsPlayerNuke;
        public bool IsBreedNuke;
        public bool IsInterceptor;
        public Vector3 StartPos;
        public Vector3 TargetPos;
        public float FlightDuration;
        public float Elapsed;
        public float ApexHeight;
        public bool Intercepted;
        public bool InterceptorDispatched;
        public StrategicMissile InterceptTarget;
        public Transform VisualRoot;
        public GameObject ImpactMarker;

        public Vector3 CurrentPos
        {
            get
            {
                float t = Mathf.Clamp01(Elapsed / Mathf.Max(0.1f, FlightDuration));
                Vector3 p = Vector3.Lerp(StartPos, TargetPos, t);
                p.y += Mathf.Sin(t * Mathf.PI) * ApexHeight;
                return p;
            }
        }
    }

    /// <summary>
    /// Manages Strategic Ballistic Missiles (Player Nukes, Anti-Nuke Interceptors, and Late-Game Breed Spore-Nukes).
    /// - Player Nukes devastate a 35m radius (14,000 dmg).
    /// - Breed Spore-Nukes start charging after Minute 12 and target cities or player bases.
    /// - Constructed Anti-Nuke Defenses with loaded Interceptors automatically intercept incoming Spore-Nukes within 90m!
    /// </summary>
    public class StrategicMissileManager : MonoBehaviour
    {
        public static StrategicMissileManager Instance { get; private set; }

        public const float AntiNukeProtectRadius = 90f;
        public const float PlayerNukeBlastRadius = 35f;
        public const float BreedNukeBlastRadius = 32f;
        public const float BreedNukeUnlockSeconds = 720f; // Minute 12

        private readonly List<StrategicMissile> _missiles = new List<StrategicMissile>();

        public IReadOnlyList<StrategicMissile> ActiveMissiles => _missiles;
        public float BreedNukeCharge01 { get; private set; }
        public bool HasIncomingBreedNuke { get; private set; }
        public Vector3 IncomingImpactPos { get; private set; }
        public float IncomingSecondsRemaining { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        public void LaunchPlayerNuke(UnitActor silo, Vector3 targetPos)
        {
            if (silo == null || !silo.IsAlive) return;
            Vector3 start = silo.transform.position + Vector3.up * 5f;
            var marker = CreateImpactRing(targetPos, PlayerNukeBlastRadius, Palette.EnergyAccent);
            var vis = BuildMissileVisual(Palette.EnergyAccent, Palette.PlayerPrimary, scale: 1.5f);

            _missiles.Add(new StrategicMissile
            {
                IsPlayerNuke = true,
                StartPos = start,
                TargetPos = targetPos,
                FlightDuration = 14f,
                ApexHeight = 145f,
                VisualRoot = vis,
                ImpactMarker = marker
            });

            SynthAudioManager.Instance?.PlayExplosion(0.8f);
            MatchSimulation.Instance?.TriggerExternalMilestone("STRATEGISCHE NUKE GESTARTET — EINSCHLAG IN 14s!", Palette.EnergyAccent);
        }

        public void LaunchBreedSporeNuke(Vector3 targetPos)
        {
            if (OriginHive.Primary == null || !OriginHive.Primary.IsAlive) return;
            Vector3 start = OriginHive.Primary.transform.position + Vector3.up * 8f;
            var marker = CreateImpactRing(targetPos, BreedNukeBlastRadius, Palette.UiDanger);
            var vis = BuildMissileVisual(Palette.HiveCore, Palette.ZombieMutant, scale: 1.7f);

            _missiles.Add(new StrategicMissile
            {
                IsBreedNuke = true,
                StartPos = start,
                TargetPos = targetPos,
                FlightDuration = 16f,
                ApexHeight = 140f,
                VisualRoot = vis,
                ImpactMarker = marker
            });

            SynthAudioManager.Instance?.PlayExplosion(0.6f);
            MatchSimulation.Instance?.TriggerExternalMilestone("ACHTUNG: BREED SPOREN-NUKE IM ANFLUG (16s) — ANTI-NUKE BENÖTIGT!", Palette.UiDanger);
        }

        public void TickStrategicMissiles(float dt, MatchSimulation sim)
        {
            if (sim == null) return;

            // 1. Charge Breed Spore-Nuke after Minute 12 while Primary Hive is alive
            float elapsed = GameLoop.Instance != null ? GameLoop.Instance.MatchElapsedSeconds : 0f;
            if (elapsed >= BreedNukeUnlockSeconds && OriginHive.Primary != null && OriginHive.Primary.IsAlive)
            {
                float evoMult = 1f + (sim.EvolutionManager != null ? sim.EvolutionManager.ActiveEvolutions.Count * 0.08f : 0f);
                BreedNukeCharge01 += (dt / 180f) * evoMult;
                if (BreedNukeCharge01 >= 1f)
                {
                    BreedNukeCharge01 = 0f;
                    Vector3 tgt = PickBreedNukeTarget(sim);
                    LaunchBreedSporeNuke(tgt);
                }
            }

            HasIncomingBreedNuke = false;
            IncomingSecondsRemaining = 0f;

            // 2. Advance active missiles & check Anti-Nuke Interception
            for (int i = _missiles.Count - 1; i >= 0; i--)
            {
                var m = _missiles[i];
                if (m.Intercepted)
                {
                    CleanupMissile(m);
                    _missiles.RemoveAt(i);
                    continue;
                }

                m.Elapsed += dt;
                Vector3 pos = m.CurrentPos;

                if (m.IsInterceptor && m.InterceptTarget != null)
                {
                    m.TargetPos = m.InterceptTarget.CurrentPos;
                    pos = Vector3.Lerp(m.StartPos, m.TargetPos, Mathf.Clamp01(m.Elapsed / Mathf.Max(0.1f, m.FlightDuration)));
                    pos.y += Mathf.Sin(Mathf.Clamp01(m.Elapsed / m.FlightDuration) * Mathf.PI) * 18f;
                }

                if (m.VisualRoot != null)
                {
                    Vector3 prev = m.VisualRoot.position;
                    m.VisualRoot.position = pos;
                    Vector3 dir = pos - prev;
                    if (dir.sqrMagnitude > 0.001f)
                        m.VisualRoot.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }

                // Track warning HUD readout & trigger Anti-Nuke interception for Breed Nukes
                if (m.IsBreedNuke)
                {
                    HasIncomingBreedNuke = true;
                    IncomingImpactPos = m.TargetPos;
                    IncomingSecondsRemaining = Mathf.Max(0f, m.FlightDuration - m.Elapsed);

                    if (!m.InterceptorDispatched && m.Elapsed >= 5.0f)
                    {
                        UnitActor interceptorSilo = FindReadyAntiNuke(sim, m.TargetPos);
                        if (interceptorSilo != null && interceptorSilo.ConsumeMissile())
                        {
                            m.InterceptorDispatched = true;
                            SpawnInterceptor(interceptorSilo.transform.position + Vector3.up * 4f, m);
                        }
                    }
                }

                if (m.Elapsed >= m.FlightDuration)
                {
                    ResolveMissileArrival(m, sim);
                    CleanupMissile(m);
                    _missiles.RemoveAt(i);
                }
            }
        }

        private void SpawnInterceptor(Vector3 startPos, StrategicMissile targetBreedNuke)
        {
            var vis = BuildMissileVisual(Palette.PlayerPrimary, Palette.CivilianAccent, scale: 0.9f);
            _missiles.Add(new StrategicMissile
            {
                IsInterceptor = true,
                StartPos = startPos,
                TargetPos = targetBreedNuke.CurrentPos,
                FlightDuration = 2.6f,
                ApexHeight = 18f,
                InterceptTarget = targetBreedNuke,
                VisualRoot = vis
            });
            CombatVfxManager.Instance?.SpawnBurst(startPos, Palette.PlayerPrimary, 10, 6f, 0.7f);
            SynthAudioManager.Instance?.PlayShot(true);
        }

        private void ResolveMissileArrival(StrategicMissile m, MatchSimulation sim)
        {
            if (m.IsInterceptor)
            {
                if (m.InterceptTarget != null && !m.InterceptTarget.Intercepted)
                {
                    Vector3 blast = m.InterceptTarget.CurrentPos;
                    m.InterceptTarget.Intercepted = true;
                    CombatVfxManager.Instance?.SpawnBurst(blast, Palette.PlayerPrimary, 28, 16f, 1.4f);
                    CombatVfxManager.Instance?.SpawnMilestoneBurst(blast, Palette.CivilianAccent);
                    SynthAudioManager.Instance?.PlayExplosion(0.85f);
                    sim.TriggerExternalMilestone("ANTI-NUKE ERFOLGREICH — BREED SPOREN-NUKE ABGEFANGEN!", Palette.PlayerPrimary);
                }
                return;
            }

            if (m.IsPlayerNuke)
            {
                Vector3 hit = m.TargetPos;
                CombatVfxManager.Instance?.SpawnBridgeExplosion(hit);
                CombatVfxManager.Instance?.SpawnBurst(hit + Vector3.up * 4f, Palette.EnergyAccent, 32, 24f, 1.8f);
                SynthAudioManager.Instance?.PlayExplosion(1f);
                StrategicCameraController.Instance?.TriggerShake(3.0f);

                sim.HordeManager?.ApplySplashDamage(hit, PlayerNukeBlastRadius, 14000f, sim.EvolutionManager, sim.Units);
                float rSqr = PlayerNukeBlastRadius * PlayerNukeBlastRadius;
                for (int i = 0; i < sim.Hives.Count; i++)
                {
                    var h = sim.Hives[i];
                    if (h != null && h.IsAlive && (h.transform.position - hit).sqrMagnitude <= rSqr)
                        h.TakeDamage(14000f);
                }
                sim.TriggerExternalMilestone("NUKE DETONIERT — ENORMER SCHADEN IM ZIELGEBIET!", Palette.EnergyAccent);
                return;
            }

            if (m.IsBreedNuke)
            {
                Vector3 hit = m.TargetPos;
                CombatVfxManager.Instance?.SpawnBridgeExplosion(hit);
                CombatVfxManager.Instance?.SpawnBurst(hit + Vector3.up * 4f, Palette.HiveCore, 30, 22f, 1.6f);
                SynthAudioManager.Instance?.PlayExplosion(1f);
                StrategicCameraController.Instance?.TriggerShake(2.8f);

                float rSqr = BreedNukeBlastRadius * BreedNukeBlastRadius;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (u != null && u.IsAlive && (u.transform.position - hit).sqrMagnitude <= rSqr)
                        u.TakeDamage(3800f);
                }
                for (int i = 0; i < sim.Districts.Count; i++)
                {
                    var d = sim.Districts[i];
                    if (d != null && !d.IsFallen && !d.IsEvacuated && (d.transform.position - hit).sqrMagnitude <= rSqr * 1.4f)
                        d.ApplyZombieInfectionDamage(18f);
                }
                for (int k = 0; k < 6; k++)
                {
                    Vector3 zp = hit + new Vector3(Random.Range(-10f, 10f), 0f, Random.Range(-10f, 10f));
                    sim.HordeManager?.SpawnZombie(k < 2 ? ZombieKind.Brute : ZombieKind.Runner, zp, sim.EvolutionManager);
                }
                sim.TriggerExternalMilestone("SPOREN-NUKE EINGESCHLAGEN! BAUE ANTI-NUKE!", Palette.UiDanger);
            }
        }

        private static UnitActor FindReadyAntiNuke(MatchSimulation sim, Vector3 impactPos)
        {
            float rSqr = AntiNukeProtectRadius * AntiNukeProtectRadius;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsAlive || !u.IsConstructed || !u.IsAntiNuke) continue;
                if (u.MissileCount <= 0 || u.EmpDisabledTimer > 0f) continue;
                Vector2 d = new Vector2(u.transform.position.x - impactPos.x, u.transform.position.z - impactPos.z);
                if (d.sqrMagnitude <= rSqr) return u;
            }
            return null;
        }

        private static Vector3 PickBreedNukeTarget(MatchSimulation sim)
        {
            if (sim.Units.Count > 2 && Random.value > 0.45f)
            {
                var targets = new List<UnitActor>();
                for (int i = 0; i < sim.Units.Count; i++)
                    if (sim.Units[i] != null && sim.Units[i].IsAlive && sim.Units[i].Stats.IsBuilding) targets.Add(sim.Units[i]);
                if (targets.Count > 0)
                    return targets[Random.Range(0, targets.Count)].transform.position;
            }
            for (int i = 0; i < sim.Districts.Count; i++)
            {
                var d = sim.Districts[i];
                if (d != null && !d.IsFallen && !d.IsEvacuated) return d.transform.position;
            }
            return sim.PlayerSpawnPoint;
        }

        private static Transform BuildMissileVisual(Color bodyCol, Color tipCol, float scale)
        {
            var root = new GameObject("StrategicMissile").transform;
            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(root, false);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.9f * scale, 2.2f * scale, 0.9f * scale);
            body.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetLit("MissileBody", bodyCol, 0.5f, 0.2f, bodyCol, 1.4f);

            var tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(tip.GetComponent<Collider>());
            tip.transform.SetParent(root, false);
            tip.transform.localPosition = new Vector3(0f, 0f, 2.1f * scale);
            tip.transform.localScale = Vector3.one * (1.25f * scale);
            tip.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetLit("MissileTip", tipCol, 0.7f, 0.1f, tipCol, 2.8f);
            return root;
        }

        private static GameObject CreateImpactRing(Vector3 pos, float radius, Color col)
        {
            var ring = new GameObject("NukeImpactRing");
            ring.transform.position = pos;
            var lr = ring.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = true;
            lr.positionCount = 40;
            lr.startWidth = 0.7f;
            lr.endWidth = 0.7f;
            lr.sharedMaterial = MaterialLibrary.GetParticleMaterial("NukeRingMat", col);
            lr.startColor = col;
            lr.endColor = col;
            float y = MatchSimulation.Instance != null ? MatchSimulation.Instance.MapGrid.SampleSurfaceY(pos, false) + 0.8f : pos.y + 0.8f;
            for (int i = 0; i < 40; i++)
            {
                float a = (i / 40f) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(pos.x + Mathf.Cos(a) * radius, y, pos.z + Mathf.Sin(a) * radius));
            }
            return ring;
        }

        private static void CleanupMissile(StrategicMissile m)
        {
            if (m.VisualRoot != null) Destroy(m.VisualRoot.gameObject);
            if (m.ImpactMarker != null) Destroy(m.ImpactMarker);
        }
    }
}
