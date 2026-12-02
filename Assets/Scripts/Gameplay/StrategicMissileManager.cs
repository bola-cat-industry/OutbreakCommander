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
        /// <summary>Abfangrakete der Breed (gegen Spieler-Nukes).</summary>
        public bool IsBreedInterceptor;
        /// <summary>Eindeutige ID (Host vergibt sie, Clients spiegeln die Rakete nur optisch).</summary>
        public int Id;
        /// <summary>Client: nur Darstellung, kein Schaden, keine Abfangentscheidung.</summary>
        public bool VisualOnly;
        public int InterceptTargetId;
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

        /// <summary>Host: eine Rakete wurde gestartet (Bridge schickt sie an die Clients).</summary>
        public event System.Action<StrategicMissile> MissileLaunched;
        public int ActiveMissileCount => _missiles.Count;
        private int _nextMissileId = 1;
        private bool _breedNukeWarned;

        private void Awake()
        {
            Instance = this;
        }

        private void AddMissile(StrategicMissile m)
        {
            if (m.Id == 0) m.Id = _nextMissileId++;
            _missiles.Add(m);
            if (!m.VisualOnly) MissileLaunched?.Invoke(m);
        }

        /// <summary>Client: vom Host gemeldete Rakete nur optisch nachfliegen lassen.</summary>
        public void SpawnRemoteMissile(int id, byte kind, Vector3 start, Vector3 target, float flight, float apex, int interceptTargetId)
        {
            bool breed = kind == 1, interceptor = kind == 2 || kind == 3, player = kind == 0;
            Transform vis = breed ? BuildMissileVisual(Palette.HiveCore, Palette.ZombieMutant, scale: 1.7f)
                : kind == 3 ? BuildMissileVisual(Palette.HiveCore, Palette.ZombieMutant, scale: 0.9f)
                : interceptor ? BuildMissileVisual(Palette.PlayerPrimary, Palette.CivilianAccent, scale: 0.9f)
                : BuildMissileVisual(Palette.EnergyAccent, Palette.PlayerPrimary, scale: 1.5f);
            GameObject marker = interceptor ? null : CreateImpactRing(target, breed ? BreedNukeBlastRadius : PlayerNukeBlastRadius, breed ? Palette.UiDanger : Palette.EnergyAccent);
            var m = new StrategicMissile
            {
                Id = id, VisualOnly = true,
                IsPlayerNuke = player, IsBreedNuke = breed, IsInterceptor = interceptor,
                StartPos = start, TargetPos = target, FlightDuration = flight, ApexHeight = apex,
                InterceptTargetId = interceptTargetId, VisualRoot = vis, ImpactMarker = marker
            };
            if (interceptor)
                m.InterceptTarget = _missiles.Find(x => x.Id == interceptTargetId);
            _missiles.Add(m);
            if (interceptor) CombatVfxManager.Instance?.SpawnBurst(start, Palette.PlayerPrimary, 10, 6f, 0.7f);
        }

        /// <summary>Client: Raketen nur bewegen und beim Ankommen die Explosion zeigen (Schaden rechnet der Host).</summary>
        public void TickVisualOnly(float dt)
        {
            HasIncomingBreedNuke = false;
            IncomingSecondsRemaining = 0f;
            for (int i = _missiles.Count - 1; i >= 0; i--)
            {
                var m = _missiles[i];
                if (m.Intercepted) { CleanupMissile(m); _missiles.RemoveAt(i); continue; }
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
                    Vector3 dir = pos - m.VisualRoot.position;
                    m.VisualRoot.position = pos;
                    if (dir.sqrMagnitude > 0.001f) m.VisualRoot.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }
                if (m.IsBreedNuke)
                {
                    HasIncomingBreedNuke = true;
                    IncomingImpactPos = m.TargetPos;
                    IncomingSecondsRemaining = Mathf.Max(0f, m.FlightDuration - m.Elapsed);
                }
                if (m.Elapsed >= m.FlightDuration)
                {
                    PlayArrivalVisuals(m);
                    CleanupMissile(m);
                    _missiles.RemoveAt(i);
                }
            }
        }

        private void PlayArrivalVisuals(StrategicMissile m)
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
                }
                return;
            }
            Vector3 hit = m.TargetPos;
            CombatVfxManager.Instance?.SpawnBridgeExplosion(hit);
            CombatVfxManager.Instance?.SpawnBurst(hit + Vector3.up * 4f, m.IsBreedNuke ? Palette.HiveCore : Palette.EnergyAccent, 30, 22f, 1.6f);
            SynthAudioManager.Instance?.PlayExplosion(1f);
            StrategicCameraController.Instance?.TriggerShake(2.8f);
        }

        public void LaunchPlayerNuke(UnitActor silo, Vector3 targetPos)
        {
            if (silo == null || !silo.IsAlive) return;
            Vector3 start = silo.transform.position + Vector3.up * 5f;
            var marker = CreateImpactRing(targetPos, PlayerNukeBlastRadius, Palette.EnergyAccent);
            var vis = BuildMissileVisual(Palette.EnergyAccent, Palette.PlayerPrimary, scale: 1.5f);

            AddMissile(new StrategicMissile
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
            MatchSimulation.Instance?.AnnounceToAll("STRATEGISCHE NUKE GESTARTET — EINSCHLAG IN 14s!", Palette.EnergyAccent);
            MatchSimulation.Instance?.PlayVoiceToAll("nuke_launched");
        }

        public void LaunchBreedSporeNuke(Vector3 targetPos)
        {
            if (OriginHive.Primary == null || !OriginHive.Primary.IsAlive) return;
            LaunchBreedSporeNukeFrom(OriginHive.Primary.transform.position + Vector3.up * 8f, targetPos);
        }

        /// <summary>Sporen-Nuke von beliebigem Startpunkt (Nest oder Sporen-Silo).</summary>
        public void LaunchBreedSporeNukeFrom(Vector3 start, Vector3 targetPos)
        {
            var marker = CreateImpactRing(targetPos, BreedNukeBlastRadius, Palette.UiDanger);
            var vis = BuildMissileVisual(Palette.HiveCore, Palette.ZombieMutant, scale: 1.7f);

            AddMissile(new StrategicMissile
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
            MatchSimulation.Instance?.BannerToAll("STRATEGISCHER START GEORTET — BREED SPOREN-NUKE IM ANFLUG (16s)!", Palette.UiDanger);
            MatchSimulation.Instance?.PlayVoiceToAll("nuke_detected");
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

                // Vorwarnung 60 s vor dem Start
                float secondsToLaunch = (1f - BreedNukeCharge01) * 180f / evoMult;
                if (!_breedNukeWarned && secondsToLaunch <= 60f)
                {
                    _breedNukeWarned = true;
                    sim.BannerToAll("WARNUNG: DIE BREED BEREITET EINE SPOREN-NUKE VOR — START IN 60 s! ANTI-NUKE BAUEN!", Palette.UiDanger);
                    sim.PlayVoiceToAll("breed_nuke_warning");
                }

                if (BreedNukeCharge01 >= 1f)
                {
                    BreedNukeCharge01 = 0f;
                    _breedNukeWarned = false;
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
                // Spieler-Nuke: ein Anti-Nuke-Knoten der Breed kann sie abfangen
                if (m.IsPlayerNuke && !m.VisualOnly && !m.InterceptorDispatched && m.Elapsed >= 5.0f)
                {
                    var node = sim.FindReadyBreedAntiNuke(m.TargetPos);
                    if (node != null)
                    {
                        node.NukeCharges--;
                        m.InterceptorDispatched = true;
                        var vis = BuildMissileVisual(Palette.HiveCore, Palette.ZombieMutant, scale: 0.9f);
                        AddMissile(new StrategicMissile
                        {
                            IsInterceptor = true,
                            IsBreedInterceptor = true,
                            InterceptTargetId = m.Id,
                            StartPos = node.MuzzlePosition,
                            TargetPos = m.CurrentPos,
                            FlightDuration = 2.6f,
                            ApexHeight = 18f,
                            InterceptTarget = m,
                            VisualRoot = vis
                        });
                        sim.BannerToAll("BREED-ANTI-NUKE AKTIV — eure Nuke wird abgefangen! Knoten zuerst zerstören.", Palette.UiDanger);
                    }
                }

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
            AddMissile(new StrategicMissile
            {
                IsInterceptor = true,
                InterceptTargetId = targetBreedNuke.Id,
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
                    if (m.IsBreedInterceptor)
                        sim.AnnounceToAll("Eure Nuke wurde von der Breed abgefangen.", Palette.UiDanger);
                    else
                    {
                        sim.AnnounceToAll("ANTI-NUKE ERFOLGREICH — BREED SPOREN-NUKE ABGEFANGEN!", Palette.PlayerPrimary);
                        sim.PlayVoiceToAll("nuke_intercepted");
                    }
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
                sim.AnnounceToAll("NUKE DETONIERT — ENORMER SCHADEN IM ZIELGEBIET!", Palette.EnergyAccent);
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
                sim.AnnounceToAll("SPOREN-NUKE EINGESCHLAGEN! BAUE ANTI-NUKE!", Palette.UiDanger);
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

        public static Vector3 PickBreedNukeTarget(MatchSimulation sim)
        {
            if (sim.Units.Count > 2 && Random.value > 0.45f)
            {
                var targets = new List<UnitActor>();
                for (int i = 0; i < sim.Units.Count; i++)
                    if (sim.Units[i] != null && sim.Units[i].IsAlive && sim.Units[i].Stats.IsBuilding && !sim.Units[i].IsPlanned) targets.Add(sim.Units[i]);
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
