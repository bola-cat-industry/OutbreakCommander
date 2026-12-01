using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.Gameplay;
using OutbreakCommander.Units;
using OutbreakCommander.VFX;
using OutbreakCommander.World;

namespace OutbreakCommander.Zombies
{
    public enum ZombieKind
    {
        Walker,
        Runner,
        Brute,
        Flyer,
        Behemoth
    }

    public sealed class ZombieEntity
    {
        public int ZombieId;
        public ZombieKind Kind;
        public Transform Root;
        public Transform Icon;
        public Vector3 Position;
        public float Hp;
        public float MaxHp;
        public float Speed;
        public float Damage;
        public float Range;
        public float Cooldown;
        public float Radius;
        public bool IsAir;
        public float BobPhase;
    }

    /// <summary>
    /// Manages "The Breed" zombie horde across the 2120 Island Archipelago.
    /// Supports Flow-Field steering, Deep-Sea Kraken swimming, Winged Flyers,
    /// Spore Meteor drops onto random islands, EMP Shriekers, Shield Leeches, and Omega Leviathans.
    /// </summary>
    public class ZombieHordeManager : MonoBehaviour
    {
        // Abhängig von der Schwierigkeitsstufe (Core/DifficultySettings)
        public static int MaxActiveZombies => DifficultySettings.Current.MaxActiveZombies;
        public static float BuildupGraceSeconds => DifficultySettings.Current.BuildupGrace;

        /// <summary>
        /// Stärke durch überrannte Städte: 1 + Bonus × Anzahl gefallener Städte. Wirkt auf HP, Schaden und
        /// Nachschub neuer Zombies. Wird von der Simulation gesetzt; Rückeroberung senkt den Wert wieder.
        /// </summary>
        public float CityCaptureMultiplier { get; set; } = 1f;

        private readonly List<ZombieEntity> _zombies = new List<ZombieEntity>();
        private int _nextZombieId = 1;
        private float _spawnTimer = 11.5f;
        private float _cityNestTimer = 30f;
        private float _meteorTimer = 65f;

        public IReadOnlyList<ZombieEntity> ActiveZombies => _zombies;
        public int ActiveCount => _zombies.Count;
        public float BuildupRemainingSeconds
        {
            get
            {
                float elapsed = GameLoop.Instance != null ? GameLoop.Instance.MatchElapsedSeconds : 0f;
                return Mathf.Max(0f, BuildupGraceSeconds - elapsed);
            }
        }
        public bool IsInBuildupPhase => BuildupRemainingSeconds > 0.1f;

        public void SpawnZombie(ZombieKind kind, Vector3 pos, ZombieEvolutionManager evo)
        {
            if (_zombies.Count >= MaxActiveZombies) return;

            float elapsed = GameLoop.Instance != null ? GameLoop.Instance.MatchElapsedSeconds : 0f;
            // Smooth early-game ramp: 0.58x strength/speed at start -> 1.0x by minute 6
            float earlyRamp = Mathf.Lerp(0.58f, 1.0f, Mathf.Clamp01((elapsed - BuildupGraceSeconds) / 270f));

            var diff = DifficultySettings.Current;
            float hpMult = (evo != null ? evo.HpMultiplier : 1f) * earlyRamp * diff.ZombieHp * CityCaptureMultiplier;
            float spdMult = (evo != null ? evo.SpeedMultiplier : 1f) * Mathf.Lerp(0.68f, 1.0f, Mathf.Clamp01((elapsed - BuildupGraceSeconds) / 240f));
            float dmgMult = earlyRamp * diff.ZombieDamage * CityCaptureMultiplier;

            float baseHp = kind switch
            {
                ZombieKind.Runner => 46f,
                ZombieKind.Brute => 210f,
                ZombieKind.Flyer => 86f,
                ZombieKind.Behemoth => 1100f,
                _ => 68f
            };
            float baseSpeed = kind switch
            {
                ZombieKind.Runner => 8.4f,
                ZombieKind.Brute => 4.2f,
                ZombieKind.Flyer => 9.6f,
                ZombieKind.Behemoth => 3.8f,
                _ => 5.1f
            };
            float baseDmg = kind switch
            {
                ZombieKind.Runner => 10f,
                ZombieKind.Brute => 26f,
                ZombieKind.Flyer => 18f,
                ZombieKind.Behemoth => 72f,
                _ => 9f
            };

            bool isAir = kind == ZombieKind.Flyer;
            bool hasAcid = evo != null && evo.Has(EvolutionId.AcidSpitters);
            float range = hasAcid && kind != ZombieKind.Runner ? 17f : (kind == ZombieKind.Behemoth ? 6.0f : 2.9f);
            float radius = kind == ZombieKind.Behemoth ? 2.6f : (kind == ZombieKind.Brute ? 1.4f : 0.9f);

            var root = BuildZombieVisual(kind, pos, out var icon);

            _zombies.Add(new ZombieEntity
            {
                ZombieId = _nextZombieId++,
                Kind = kind,
                Root = root,
                Icon = icon,
                Position = pos,
                Hp = baseHp * hpMult,
                MaxHp = baseHp * hpMult,
                Speed = baseSpeed * spdMult,
                Damage = baseDmg * dmgMult,
                Range = range,
                Cooldown = 0f,
                Radius = radius,
                IsAir = isAir,
                BobPhase = Random.Range(0f, Mathf.PI * 2f)
            });
        }

        public void ClearAllZombies()
        {
            for (int i = 0; i < _zombies.Count; i++)
                if (_zombies[i]?.Root != null) Destroy(_zombies[i].Root.gameObject);
            _zombies.Clear();
            _nextZombieId = 1;
        }

        public void TickClientVisuals(float dt)
        {
            for (int i = 0; i < _zombies.Count; i++)
            {
                var z = _zombies[i];
                if (z?.Root == null) continue;
                z.BobPhase += dt * 4.5f;
                Vector3 p = Vector3.Lerp(z.Root.position, z.Position + (z.IsAir ? Vector3.up * (6.2f + Mathf.Sin(z.BobPhase) * 0.45f) : Vector3.zero), Mathf.Clamp01(dt * 12f));
                z.Root.position = p;
            }
        }

        // Wiederverwendete Puffer für den Client-Abgleich (7× pro Sekunde)
        private readonly Dictionary<int, ZombieEntity> _netZombieIndex = new Dictionary<int, ZombieEntity>();
        private readonly HashSet<int> _netKeepIds = new HashSet<int>();

        public void ApplyNetworkSnapshot(int[] ids, byte[] kinds, Vector3[] positions, byte[] hpRatios)
        {
            int n = ids != null ? ids.Length : 0;

            // Vorhandene Zombies einmal nach ID indizieren statt für jeden Eintrag die Liste zu durchsuchen.
            var byId = _netZombieIndex;
            byId.Clear();
            for (int k = 0; k < _zombies.Count; k++) byId[_zombies[k].ZombieId] = _zombies[k];
            var keep = _netKeepIds;
            keep.Clear();

            for (int i = 0; i < n; i++)
            {
                int id = ids[i];
                keep.Add(id);
                byId.TryGetValue(id, out ZombieEntity found);
                var kind = (ZombieKind)kinds[i];
                if (found == null)
                {
                    var root = BuildZombieVisual(kind, positions[i], out var icon);
                    found = new ZombieEntity
                    {
                        ZombieId = id,
                        Kind = kind,
                        Root = root,
                        Icon = icon,
                        Position = positions[i],
                        MaxHp = 100f,
                        Hp = Mathf.Max(1f, hpRatios[i] / 255f * 100f),
                        IsAir = kind == ZombieKind.Flyer,
                        Radius = kind == ZombieKind.Behemoth ? 2.6f : (kind == ZombieKind.Brute ? 1.4f : 0.9f),
                        BobPhase = Random.Range(0f, Mathf.PI * 2f)
                    };
                    _zombies.Add(found);
                }
                else
                {
                    found.Position = positions[i];
                    found.Hp = (hpRatios[i] / 255f) * found.MaxHp;
                }
            }

            for (int i = _zombies.Count - 1; i >= 0; i--)
            {
                if (!keep.Contains(_zombies[i].ZombieId))
                {
                    if (_zombies[i].Root != null) Destroy(_zombies[i].Root.gameObject);
                    _zombies.RemoveAt(i);
                }
            }
        }

        public void TickHorde(
            float dt,
            MapGrid grid,
            ZombieEvolutionManager evo,
            IReadOnlyList<OriginHive> hives,
            IReadOnlyList<UnitActor> playerUnits,
            IReadOnlyList<CityDistrict> districts)
        {
            float elapsed = GameLoop.Instance != null ? GameLoop.Instance.MatchElapsedSeconds : 0f;
            bool inGrace = elapsed < BuildupGraceSeconds;

            // Periodic spawns only begin AFTER the 90-second SupCom buildup grace period!
            if (!inGrace)
            {
                _spawnTimer -= dt * (evo != null ? evo.SpawnRateMultiplier : 1f) * DifficultySettings.Current.SpawnRate * CityCaptureMultiplier;
                if (_spawnTimer <= 0f)
                {
                    float activeTime = elapsed - BuildupGraceSeconds;
                    _spawnTimer = Mathf.Clamp(11.5f - activeTime * 0.015f, 3.8f, 11.5f);

                    for (int h = 0; h < hives.Count; h++)
                    {
                        var hive = hives[h];
                        if (hive == null || !hive.IsAlive) continue;

                        int batch = hive.IsPrimary ? (activeTime < 120f ? 2 : 3) : 1;
                        for (int k = 0; k < batch; k++)
                        {
                            Vector3 jitter = new Vector3(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f));
                            ZombieKind kind = PickSpawnKind(evo, activeTime);
                            SpawnZombie(kind, hive.transform.position + jitter, evo);
                        }
                    }
                }
            }

            // Überrannte Städte werden zu kleinen Nestern, solange sie nicht zurückerobert sind
            if (!inGrace && districts != null)
            {
                _cityNestTimer -= dt * DifficultySettings.Current.SpawnRate;
                if (_cityNestTimer <= 0f)
                {
                    _cityNestTimer = 30f;
                    for (int d = 0; d < districts.Count; d++)
                    {
                        var city = districts[d];
                        if (city == null || !city.IsFallen) continue;
                        if (city.RecaptureProgress > 0.01f) continue; // Spieler halten die Stadt gerade: kein Nachschub dort
                        for (int k = 0; k < 2; k++)
                        {
                            Vector3 p = city.transform.position + new Vector3(Random.Range(-10f, 10f), 0f, Random.Range(-10f, 10f));
                            SpawnZombie(k == 0 ? ZombieKind.Runner : ZombieKind.Walker, p, evo);
                        }
                    }
                }
            }

            // Extreme Evolution: Spore Meteors fire bio-pods across islands!
            if (evo != null && evo.Has(EvolutionId.SporeMeteors) && OriginHive.Primary != null && OriginHive.Primary.IsAlive)
            {
                _meteorTimer -= dt;
                if (_meteorTimer <= 0f)
                {
                    _meteorTimer = 48f;
                    LaunchSporeMeteor(districts, evo);
                }
            }

            bool amphibious = evo != null && evo.Has(EvolutionId.AmphibiousStrain);
            bool hasAcid = evo != null && evo.Has(EvolutionId.AcidSpitters);
            bool shieldLeech = evo != null && evo.Has(EvolutionId.ShieldLeeches);
            bool iconMode = StrategicCameraController.Instance != null && StrategicCameraController.Instance.IsStrategicIconMode;

            for (int i = _zombies.Count - 1; i >= 0; i--)
            {
                var z = _zombies[i];
                if (z.Hp <= 0f)
                {
                    if (z.Kind == ZombieKind.Brute || z.Kind == ZombieKind.Behemoth)
                        SpawnBiomassWreckage(z.Position, z.Kind == ZombieKind.Behemoth ? 280f : 45f);
                    if (z.Root != null) Destroy(z.Root.gameObject);
                    _zombies.RemoveAt(i);
                    continue;
                }

                if (z.Cooldown > 0f) z.Cooldown -= dt;
                if (z.Icon != null) z.Icon.gameObject.SetActive(iconMode);

                // During the 90s buildup phase, zombies stay near the Origin Hive instead of rushing early!
                if (inGrace && OriginHive.Primary != null)
                {
                    Vector3 toHive = OriginHive.Primary.transform.position - z.Position;
                    toHive.y = 0f;
                    if (toHive.magnitude > 28f)
                    {
                        Vector3 backDir = toHive.normalized;
                        Vector3 np = z.Position + backDir * (z.Speed * 0.5f * dt);
                        if (grid.IsWalkableGround(np, false)) z.Position = np;
                    }
                    z.BobPhase += dt * 4.5f;
                    float gy = grid.SampleSurfaceY(z.Position, false);
                    z.Root.position = new Vector3(z.Position.x, gy + Mathf.Abs(Mathf.Sin(z.BobPhase)) * 0.14f, z.Position.z);
                    continue;
                }

                UnitActor targetUnit = FindNearestUnit(z.Position, playerUnits, 26f);
                CityDistrict targetDistrict = targetUnit == null ? FindNearestLivingDistrict(z.Position, districts, 24f) : null;

                bool attacked = false;
                if (targetUnit != null)
                {
                    float d = Vector3.Distance(z.Position, targetUnit.transform.position);
                    if (d <= z.Range + targetUnit.Stats.Radius)
                    {
                        attacked = true;
                        if (z.Cooldown <= 0f)
                        {
                            z.Cooldown = 1.0f;
                            float dmg = z.Damage * (shieldLeech && targetUnit.CurrentShield > 1f ? 2.0f : 1f);
                            targetUnit.TakeDamage(dmg);
                            if (hasAcid && d > 4.5f)
                            {
                                CombatVfxManager.Instance?.SpawnTracer(
                                    z.Position + Vector3.up * 1.6f,
                                    targetUnit.transform.position + Vector3.up * 1.5f,
                                    Palette.ZombieMutant, 0.22f, 0.14f);
                            }
                        }
                    }
                }
                else if (targetDistrict != null)
                {
                    float d = Vector3.Distance(z.Position, targetDistrict.transform.position);
                    if (d <= z.Range + 8.0f)
                    {
                        attacked = true;
                        if (z.Cooldown <= 0f)
                        {
                            z.Cooldown = 1.1f;
                            targetDistrict.ApplyZombieInfectionDamage(z.Kind == ZombieKind.Behemoth ? 6f : 1.7f);
                        }
                    }
                }

                if (!attacked)
                {
                    Vector3 moveDir;
                    if (z.IsAir)
                    {
                        Vector3 airTarget = targetUnit != null ? targetUnit.transform.position
                            : (targetDistrict != null ? targetDistrict.transform.position : new Vector3(-68f, 0f, -54f));
                        moveDir = (airTarget - z.Position);
                        moveDir.y = 0f;
                        moveDir = moveDir.sqrMagnitude > 0.01f ? moveDir.normalized : Vector3.left;
                    }
                    else if (targetUnit != null && Vector3.Distance(z.Position, targetUnit.transform.position) < 18f)
                    {
                        Vector3 direct = (targetUnit.transform.position - z.Position);
                        direct.y = 0f;
                        Vector3 directDir = direct.sqrMagnitude > 0.01f ? direct.normalized : Vector3.left;
                        Vector3 test = z.Position + directDir * (z.Speed * dt);
                        moveDir = grid.IsWalkableGround(test, amphibious) ? directDir : grid.SampleFlowDirection(z.Position, amphibious);
                    }
                    else
                    {
                        moveDir = grid.SampleFlowDirection(z.Position, amphibious);
                        if (moveDir.sqrMagnitude < 0.01f)
                            moveDir = (new Vector3(-68f, 0f, -54f) - z.Position).normalized;
                    }

                    bool inOcean = !z.IsAir && grid.GetTerrainAt(z.Position) == CellTerrain.Ocean;
                    float terrainMult = inOcean ? 0.58f : 1f;
                    Vector3 nextPos = z.Position + moveDir * (z.Speed * terrainMult * dt);

                    if (z.IsAir || grid.IsWalkableGround(nextPos, amphibious))
                    {
                        z.Position = nextPos;
                    }

                    if (moveDir.sqrMagnitude > 0.01f)
                    {
                        z.Root.rotation = Quaternion.Slerp(z.Root.rotation, Quaternion.LookRotation(moveDir, Vector3.up), Mathf.Clamp01(dt * 8f));
                    }
                }

                z.BobPhase += dt * (z.Kind == ZombieKind.Runner ? 12f : 6.5f);
                float groundY = grid.SampleSurfaceY(z.Position, false);
                float yPos = z.IsAir ? (groundY + 7.5f + Mathf.Sin(z.BobPhase * 0.7f) * 0.45f)
                    : (grid.GetTerrainAt(z.Position) == CellTerrain.Ocean ? grid.WaterLevel - 0.35f : groundY + Mathf.Abs(Mathf.Sin(z.BobPhase)) * 0.22f);
                z.Root.position = new Vector3(z.Position.x, yPos, z.Position.z);
            }
        }

        private void LaunchSporeMeteor(IReadOnlyList<CityDistrict> districts, ZombieEvolutionManager evo)
        {
            if (districts.Count == 0) return;
            var target = districts[Random.Range(0, districts.Count)];
            Vector3 dropPos = target.transform.position + new Vector3(Random.Range(-10f, 10f), 0f, Random.Range(-10f, 10f));

            CombatVfxManager.Instance?.SpawnTracer(
                OriginHive.Primary.transform.position + Vector3.up * 12f,
                dropPos + Vector3.up,
                Palette.ZombieMutant, 0.9f, 0.45f);
            CombatVfxManager.Instance?.SpawnBridgeExplosion(dropPos);
            SynthAudioManager.Instance?.PlayExplosion(0.75f);

            for (int k = 0; k < 4; k++)
            {
                SpawnZombie(k == 0 ? ZombieKind.Brute : ZombieKind.Runner, dropPos + new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f)), evo);
            }
        }

        public void DamageZombie(ZombieEntity target, float dmg, ZombieEvolutionManager evo, IReadOnlyList<UnitActor> playerUnits, UnitActor attacker = null)
        {
            if (target == null || target.Hp <= 0f) return;
            target.Hp -= dmg;
            if (target.Hp <= 0f)
            {
                GameLoop.Instance?.RegisterZombieKill();
                attacker?.RegisterKill();

                // Salvage small Alloy biomass reclaim on heavy kills!
                if (target.Kind == ZombieKind.Behemoth)
                    MatchSimulation.Instance?.LocalEconomy.AddReclaim(60f, 45f);
                else if (target.Kind == ZombieKind.Brute)
                    MatchSimulation.Instance?.LocalEconomy.AddReclaim(15f, 10f);

                CombatVfxManager.Instance?.SpawnBurst(
                    target.Position + Vector3.up * 1.2f,
                    target.Kind == ZombieKind.Behemoth || target.Kind == ZombieKind.Flyer ? Palette.ZombieMutant : Palette.ZombiePrimary,
                    target.Kind == ZombieKind.Behemoth ? 24 : 7,
                    8f,
                    target.Kind == ZombieKind.Behemoth ? 1.3f : 0.6f);

                if (evo != null && evo.Has(EvolutionId.EmpShriekers) && (target.Kind == ZombieKind.Brute || target.Kind == ZombieKind.Behemoth))
                {
                    CombatVfxManager.Instance?.SpawnBurst(target.Position + Vector3.up * 2f, Palette.SelectionRing, 18, 13f, 1.1f);
                    for (int i = 0; i < playerUnits.Count; i++)
                    {
                        var u = playerUnits[i];
                        if (u != null && u.IsAlive && Vector3.Distance(u.transform.position, target.Position) <= 13f)
                            u.ApplyEmpDisruption(3.0f);
                    }
                }
            }
        }

        public int CountZombiesNear(Vector3 center, float radius)
        {
            int n = 0;
            float r2 = radius * radius;
            for (int i = 0; i < _zombies.Count; i++)
            {
                var z = _zombies[i];
                if (z.Hp <= 0f) continue;
                float dx = z.Position.x - center.x, dz = z.Position.z - center.z;
                if (dx * dx + dz * dz <= r2) n++;
            }
            return n;
        }

        public ZombieEntity FindNearestZombie(Vector3 origin, float maxRange)
            => FindNearestZombie(origin, maxRange, WeaponTargetMask.All, null);

        public ZombieEntity FindNearestZombie(Vector3 origin, float maxRange, WeaponTargetMask mask, MapGrid grid)
        {
            ZombieEntity best = null;
            float bestSqr = maxRange * maxRange;
            for (int i = 0; i < _zombies.Count; i++)
            {
                var z = _zombies[i];
                if (z.Hp <= 0f) continue;

                WeaponTargetMask zDomain;
                if (z.IsAir) zDomain = WeaponTargetMask.Air;
                else if (grid != null && grid.GetTerrainAt(z.Position) == CellTerrain.Ocean) zDomain = WeaponTargetMask.Water;
                else zDomain = WeaponTargetMask.Ground;

                if ((mask & zDomain) == 0) continue;

                float sqr = (z.Position - origin).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = z;
                }
            }
            return best;
        }

        public void ApplySplashDamage(Vector3 center, float radius, float dmg, ZombieEvolutionManager evo, IReadOnlyList<UnitActor> playerUnits, UnitActor attacker = null)
        {
            float rSqr = radius * radius;
            for (int i = 0; i < _zombies.Count; i++)
            {
                var z = _zombies[i];
                if (z.Hp <= 0f) continue;
                if ((z.Position - center).sqrMagnitude <= rSqr)
                    DamageZombie(z, dmg, evo, playerUnits, attacker);
            }
        }

        private static ZombieKind PickSpawnKind(ZombieEvolutionManager evo, float elapsed)
        {
            float r = Random.value;
            if (evo != null && evo.Has(EvolutionId.ApexBehemoths) && r < 0.08f) return ZombieKind.Behemoth;
            if (evo != null && evo.Has(EvolutionId.WingedFlyers) && r < 0.24f) return ZombieKind.Flyer;
            if (elapsed > 35f && r < 0.42f) return ZombieKind.Brute;
            if (r < 0.72f) return ZombieKind.Runner;
            return ZombieKind.Walker;
        }

        private static UnitActor FindNearestUnit(Vector3 origin, IReadOnlyList<UnitActor> units, float range)
        {
            UnitActor best = null;
            float bestSqr = range * range;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.IsAlive || u.IsPlanned) continue; // reine Baupläne sind keine Ziele
                float sqr = (u.transform.position - origin).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = u;
                }
            }
            return best;
        }

        private static CityDistrict FindNearestLivingDistrict(Vector3 origin, IReadOnlyList<CityDistrict> districts, float range)
        {
            CityDistrict best = null;
            float bestSqr = range * range;
            for (int i = 0; i < districts.Count; i++)
            {
                var d = districts[i];
                if (d == null || d.IsFallen || d.IsEvacuated) continue;
                float sqr = (d.transform.position - origin).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = d;
                }
            }
            return best;
        }

        private Transform BuildZombieVisual(ZombieKind kind, Vector3 pos, out Transform icon)
        {
            var go = new GameObject($"Zombie_{kind}");
            go.transform.SetParent(transform, false);
            go.transform.position = pos;

            var bodyMat = kind switch
            {
                ZombieKind.Runner => MaterialLibrary.GetLit("ZombieRunner", Palette.ZombieRunner, 0.3f, 0.1f),
                ZombieKind.Brute => MaterialLibrary.GetLit("ZombieBrute", Palette.ZombieBrute, 0.22f, 0.15f),
                ZombieKind.Flyer => MaterialLibrary.GetLit("ZombieFlyer", Palette.ZombieMutant, 0.4f, 0.1f, Palette.ZombieMutant, 1.4f),
                ZombieKind.Behemoth => MaterialLibrary.GetLit("ZombieBehemoth", Palette.HiveCore, 0.35f, 0.2f, Palette.HiveCore, 1.5f),
                _ => MaterialLibrary.GetLit("ZombieWalker", Palette.ZombiePrimary, 0.25f, 0.1f)
            };
            var eyeMat = MaterialLibrary.GetLit("ZombieEye", Palette.ZombieMutant, 0.5f, 0f, Palette.ZombieMutant, 2.4f);

            float scale = kind switch
            {
                ZombieKind.Runner => 0.85f,
                ZombieKind.Brute => 1.55f,
                ZombieKind.Flyer => 1.15f,
                ZombieKind.Behemoth => 2.85f,
                _ => 1.0f
            };

            var torso = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(torso.GetComponent<Collider>());
            torso.transform.SetParent(go.transform, false);
            torso.transform.localPosition = new Vector3(0f, 1.0f * scale, 0f);
            torso.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            torso.transform.localScale = new Vector3(0.85f * scale, 1.15f * scale, 0.65f * scale);
            torso.GetComponent<Renderer>().sharedMaterial = bodyMat;

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(head.GetComponent<Collider>());
            head.transform.SetParent(go.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.8f * scale, 0.22f * scale);
            head.transform.localScale = Vector3.one * (0.58f * scale);
            head.GetComponent<Renderer>().sharedMaterial = bodyMat;

            var glow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(glow.GetComponent<Collider>());
            glow.transform.SetParent(go.transform, false);
            glow.transform.localPosition = new Vector3(0f, 1.85f * scale, 0.45f * scale);
            glow.transform.localScale = new Vector3(0.42f * scale, 0.14f * scale, 0.16f * scale);
            glow.GetComponent<Renderer>().sharedMaterial = eyeMat;

            if (kind == ZombieKind.Flyer)
            {
                var wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(wing.GetComponent<Collider>());
                wing.transform.SetParent(go.transform, false);
                wing.transform.localPosition = new Vector3(0f, 1.2f * scale, -0.1f);
                wing.transform.localScale = new Vector3(3.6f * scale, 0.16f, 0.9f * scale);
                wing.GetComponent<Renderer>().sharedMaterial = bodyMat;
            }
            else if (kind == ZombieKind.Behemoth)
            {
                var spike = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(spike.GetComponent<Collider>());
                spike.transform.SetParent(go.transform, false);
                spike.transform.localPosition = new Vector3(0f, 2.2f * scale, -0.35f * scale);
                spike.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
                spike.transform.localScale = new Vector3(0.95f, 2.6f, 0.95f);
                spike.GetComponent<Renderer>().sharedMaterial = eyeMat;
            }

            icon = null;
            return go.transform;
        }

        private static void SpawnBiomassWreckage(Vector3 pos, float massValue)
        {
            var sim = MatchSimulation.Instance;
            if (sim == null) return;
            var wreck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wreck.name = "BiomassWreckage";
            wreck.transform.position = new Vector3(pos.x, sim.MapGrid.SampleSurfaceY(pos, false) + 0.5f, pos.z);
            wreck.transform.rotation = Quaternion.Euler(14f, Random.Range(0f, 360f), 8f);
            float s = massValue > 100f ? 2.4f : 1.3f;
            wreck.transform.localScale = new Vector3(s * 1.2f, s * 0.7f, s);
            wreck.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetLit("WreckageMat", Palette.Hex("#5B4E5C"), 0.25f, 0.35f, Palette.ZombieMutant, 0.35f);
            var prop = wreck.AddComponent<ReclaimableProp>();
            prop.Initialize(ReclaimKind.Wreckage, massValue, massValue * 0.4f);
            prop.InitialRadius = s;
            sim.RegisterWreck(prop);
        }
    }
}
