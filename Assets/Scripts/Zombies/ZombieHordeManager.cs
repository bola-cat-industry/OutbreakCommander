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
        Behemoth,
        Kraken      // Seezombie: schwimmt nur im Wasser und greift Küsten und Flotten an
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
        // v8.7: Sonderzustände
        public bool IsGiant;
        public bool IsGolden;
        public bool IsKevin;
        public bool Revived;
        public float DanceTimer;
        // Kollision: wie lange schon von einem Gebäude aufgehalten
        public float BlockedTime;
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
        private float _danceTimer = 20f;
        private float _meteorTimer = 65f;
        private float _navyTimer = 75f;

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
            float hpMult = (evo != null ? evo.HpMultiplier : 1f) * earlyRamp * diff.ZombieHp * CityCaptureMultiplier * ThreatHpMultiplier;
            float spdMult = (evo != null ? evo.SpeedMultiplier : 1f) * Mathf.Lerp(0.68f, 1.0f, Mathf.Clamp01((elapsed - BuildupGraceSeconds) / 240f));
            float dmgMult = earlyRamp * diff.ZombieDamage * CityCaptureMultiplier * ThreatDamageMultiplier;
            if (kind == ZombieKind.Runner && evo != null && evo.Has(EvolutionId.SprinterSaison)) spdMult *= 1.6f;
            bool giant = evo != null && evo.Has(EvolutionId.Riesenwuchs) && kind != ZombieKind.Behemoth && Random.value < 0.2f;
            if (giant) { hpMult *= 2.5f; dmgMult *= 1.6f; spdMult *= 0.85f; }

            float baseHp = kind switch
            {
                ZombieKind.Runner => 46f,
                ZombieKind.Brute => 210f,
                ZombieKind.Flyer => 86f,
                ZombieKind.Behemoth => 1100f,
                ZombieKind.Kraken => 320f,
                _ => 68f
            };
            float baseSpeed = kind switch
            {
                ZombieKind.Runner => 8.4f,
                ZombieKind.Brute => 4.2f,
                ZombieKind.Flyer => 9.6f,
                ZombieKind.Behemoth => 3.8f,
                ZombieKind.Kraken => 7.4f,
                _ => 5.1f
            };
            float baseDmg = kind switch
            {
                ZombieKind.Runner => 10f,
                ZombieKind.Brute => 26f,
                ZombieKind.Flyer => 18f,
                ZombieKind.Behemoth => 72f,
                ZombieKind.Kraken => 30f,
                _ => 9f
            };

            bool isAir = kind == ZombieKind.Flyer;
            bool hasAcid = evo != null && evo.Has(EvolutionId.AcidSpitters);
            float range = kind == ZombieKind.Kraken ? 10f // Tentakel reichen vom Wasser an die Küste
                : hasAcid && kind != ZombieKind.Runner ? 17f : (kind == ZombieKind.Behemoth ? 6.0f : 2.9f);
            float radius = RadiusFor(kind);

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
                BobPhase = Random.Range(0f, Mathf.PI * 2f),
                IsGiant = giant
            });
            var spawned = _zombies[_zombies.Count - 1];
            if (giant) { spawned.Radius *= 1.5f; root.localScale = Vector3.one * 1.6f; }
            if (evo != null && evo.Has(EvolutionId.DiscoFieber)) TintZombie(spawned, RandomPartyColor());
        }

        // ---------------- v8.7: Bedrohung über die Zeit ----------------

        /// <summary>Bedrohungsstufe: steigt alle 2 Minuten nach der Aufbauzeit (1 = Start). Gleich auf allen Rechnern.</summary>
        public static int ThreatLevel
        {
            get
            {
                float elapsed = GameLoop.Instance != null ? GameLoop.Instance.MatchElapsedSeconds : 0f;
                return 1 + Mathf.Max(0, Mathf.FloorToInt((elapsed - BuildupGraceSeconds) / 120f));
            }
        }
        public static float ThreatHpMultiplier => Mathf.Min(4f, 1f + 0.06f * (ThreatLevel - 1));
        public static float ThreatDamageMultiplier => Mathf.Min(3f, 1f + 0.04f * (ThreatLevel - 1));
        public static float ThreatSpawnMultiplier => Mathf.Min(3.5f, 1f + 0.07f * (ThreatLevel - 1));

        private static Color RandomPartyColor() => Color.HSVToRGB(Random.value, 0.85f, 1f);

        /// <summary>Zombie einfärben (Disco, Goldener Zombie, Kevin). MaterialPropertyBlock, keine neuen Materialien.</summary>
        public static void TintZombie(ZombieEntity z, Color c)
        {
            if (z?.Root == null) return;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_Color", c);
            foreach (var r in z.Root.GetComponentsInChildren<Renderer>(true)) r.SetPropertyBlock(mpb);
        }

        /// <summary>Wird am Ende von TickHorde abgearbeitet (nicht mitten im Durchlauf der Liste spawnen).</summary>
        private readonly List<(ZombieKind kind, Vector3 pos, bool revived, float delay)> _pendingSpawns = new List<(ZombieKind, Vector3, bool, float)>();

        public void QueueSpawn(ZombieKind kind, Vector3 pos, bool revived = false, float delay = 0f) => _pendingSpawns.Add((kind, pos, revived, delay));

        /// <summary>Sonder-Zombie: Kevin (Riesenboss) oder Goldener Zombie (Belohnung beim Abschuss).</summary>
        public ZombieEntity SpawnSpecial(ZombieKind kind, Vector3 pos, ZombieEvolutionManager evo, float hpFactor, float scale, Color tint, bool golden, bool kevin)
        {
            int before = _zombies.Count;
            SpawnZombie(kind, pos, evo);
            if (_zombies.Count == before) return null;
            var z = _zombies[_zombies.Count - 1];
            z.Hp *= hpFactor;
            z.MaxHp *= hpFactor;
            z.Radius *= scale;
            z.IsGolden = golden;
            z.IsKevin = kevin;
            z.IsGiant = scale > 1.2f;
            if (z.Root != null) z.Root.localScale = Vector3.one * scale;
            TintZombie(z, tint);
            return z;
        }

        /// <summary>Alle (bzw. ein Anteil) Zombies frieren für eine Weile ein und „tanzen“.</summary>
        public void MakeZombiesDance(float share, float seconds)
        {
            for (int i = 0; i < _zombies.Count; i++)
                if (Random.value < share) _zombies[i].DanceTimer = Mathf.Max(_zombies[i].DanceTimer, seconds);
        }

        public void RecolorAll(System.Func<Color> color)
        {
            for (int i = 0; i < _zombies.Count; i++) TintZombie(_zombies[i], color());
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
                byte raw = kinds[i];
                var kind = (ZombieKind)(raw & 0x0F);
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
                        Radius = RadiusFor(kind),
                        BobPhase = Random.Range(0f, Mathf.PI * 2f)
                    };
                    _zombies.Add(found);
                    // Sonderzustände vom Host übernehmen
                    if ((raw & 0x40) != 0) { root.localScale = Vector3.one * 3f; TintZombie(found, Palette.Hex("#7CFF6B")); found.IsKevin = true; }
                    else if ((raw & 0x20) != 0) { root.localScale = Vector3.one * 1.3f; TintZombie(found, Palette.Hex("#FFD23F")); found.IsGolden = true; }
                    else if ((raw & 0x10) != 0) { root.localScale = Vector3.one * 1.6f; found.IsGiant = true; }
                    var evoMgr = MatchSimulation.Instance?.EvolutionManager;
                    if (evoMgr != null && evoMgr.Has(EvolutionId.DiscoFieber) && (raw & 0x60) == 0) TintZombie(found, RandomPartyColor());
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
                _spawnTimer -= dt * (evo != null ? evo.SpawnRateMultiplier : 1f) * DifficultySettings.Current.SpawnRate * CityCaptureMultiplier * ThreatSpawnMultiplier;
                if (_spawnTimer <= 0f)
                {
                    float activeTime = elapsed - BuildupGraceSeconds;
                    _spawnTimer = Mathf.Clamp(11.5f - activeTime * 0.015f, 3.8f, 11.5f);

                    for (int h = 0; h < hives.Count; h++)
                    {
                        var hive = hives[h];
                        if (hive == null || !hive.IsAlive) continue;

                        int batch = (hive.IsPrimary ? (activeTime < 120f ? 2 : 3) : 1) + (ThreatLevel - 1) / 4;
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

            // Seezombies: ab Minute 4 tauchen regelmäßig Kraken vor den Küsten bei Spielerbasen auf
            if (!inGrace && elapsed - BuildupGraceSeconds > 240f)
            {
                _navyTimer -= dt * DifficultySettings.Current.SpawnRate * ThreatSpawnMultiplier;
                if (_navyTimer <= 0f)
                {
                    _navyTimer = Mathf.Clamp(70f - (elapsed - BuildupGraceSeconds) * 0.02f, 32f, 70f);
                    SpawnNavyPack(grid, playerUnits, evo);
                }
            }

            ProcessPendingSpawns(dt, evo);

            bool amphibious = evo != null && evo.Has(EvolutionId.AmphibiousStrain);
            bool hasAcid = evo != null && evo.Has(EvolutionId.AcidSpitters);
            bool shieldLeech = evo != null && evo.Has(EvolutionId.ShieldLeeches);
            bool regen = evo != null && evo.Has(EvolutionId.Regeneration);
            bool geister = evo != null && evo.Has(EvolutionId.GeisterHorde);
            bool massEater = evo != null && evo.Has(EvolutionId.MasseFresser);
            bool vampire = evo != null && evo.Has(EvolutionId.EnergieVampire);
            bool wreckingBall = evo != null && evo.Has(EvolutionId.Abrissbirne);

            if (evo != null && evo.Has(EvolutionId.ZombieTanz))
            {
                _danceTimer -= dt;
                if (_danceTimer <= 0f) { _danceTimer = 20f; MakeZombiesDance(0.35f, 3f); }
            }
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
                if (z.Icon != null) z.Icon.gameObject.SetActive(iconMode && !geister);
                if (regen && z.Hp < z.MaxHp) z.Hp = Mathf.Min(z.MaxHp, z.Hp + z.MaxHp * 0.025f * dt);

                // Tanzende Zombies bleiben stehen und drehen sich
                if (z.DanceTimer > 0f)
                {
                    z.DanceTimer -= dt;
                    if (z.Root != null) z.Root.Rotate(0f, 540f * dt, 0f, Space.World);
                    continue;
                }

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
                            if (wreckingBall && targetUnit.Stats.IsBuilding) dmg *= 2f;
                            targetUnit.TakeDamage(dmg);
                            if (massEater || vampire)
                            {
                                var sim = MatchSimulation.Instance;
                                var eco = sim != null ? sim.Economies[Mathf.Clamp(targetUnit.PlayerId, 0, MatchSimulation.MaxCoopPlayers - 1)] : null;
                                eco?.Drain(vampire ? 30f : 0f, massEater ? 3f : 0f);
                            }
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

                if (!attacked && z.Kind == ZombieKind.Kraken)
                {
                    MoveKraken(z, dt, grid, playerUnits);
                }
                else if (!attacked)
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
                    float step = z.Speed * terrainMult * dt;
                    Vector3 nextPos = z.Position + moveDir * step;

                    if (z.IsAir)
                    {
                        z.Position = nextPos;
                    }
                    else if (grid.IsWalkableGround(nextPos, amphibious))
                    {
                        float zr = Mathf.Max(0.5f, z.Radius);
                        var simC = MatchSimulation.Instance;
                        if (simC != null && simC.IsBlockedByGroundUnit(z.Position, nextPos, zr))
                        {
                            // Eine Einheit steht im Weg: nicht hindurchlaufen (angegriffen wird über die Zielsuche)
                        }
                        else if (!ObstacleMap.Blocks(z.Position, nextPos, zr, out var blocker))
                        {
                            z.Position = nextPos;
                            z.BlockedTime = 0f;
                        }
                        else
                        {
                            // Erst seitlich am Hindernis vorbei; wer länger festhängt, beißt sich durch
                            z.BlockedTime += dt;
                            bool slid = false;
                            if (z.BlockedTime < 3f || !(blocker is UnitActor))
                            {
                                for (int a = 0; a < 4 && !slid; a++)
                                {
                                    float ang = (a < 2 ? 50f : 95f) * ((a & 1) == 0 ? 1f : -1f) * ((z.ZombieId & 1) == 0 ? 1f : -1f);
                                    Vector3 sd = Quaternion.Euler(0f, ang, 0f) * moveDir;
                                    Vector3 sp = z.Position + sd * step;
                                    if (grid.IsWalkableGround(sp, amphibious) && !ObstacleMap.Blocks(z.Position, sp, zr, out _))
                                    {
                                        z.Position = sp;
                                        slid = true;
                                    }
                                }
                            }
                            if (!slid && blocker is UnitActor wall && wall.IsAlive && wall.PlayerId >= 0 && z.Cooldown <= 0f)
                            {
                                z.Cooldown = 1.0f;
                                float dmg = z.Damage;
                                if (wreckingBall) dmg *= 2f;
                                wall.TakeDamage(dmg);
                            }
                        }
                    }

                    if (moveDir.sqrMagnitude > 0.01f)
                    {
                        z.Root.rotation = Quaternion.Slerp(z.Root.rotation, Quaternion.LookRotation(moveDir, Vector3.up), Mathf.Clamp01(dt * 8f));
                    }
                }

                z.BobPhase += dt * (z.Kind == ZombieKind.Runner ? 12f : 6.5f);
                float groundY = grid.SampleSurfaceY(z.Position, false);
                float yPos = z.IsAir ? (groundY + 7.5f + Mathf.Sin(z.BobPhase * 0.7f) * 0.45f)
                    : z.Kind == ZombieKind.Kraken ? grid.WaterLevel - 0.9f + Mathf.Sin(z.BobPhase * 0.5f) * 0.25f
                    : (grid.GetTerrainAt(z.Position) == CellTerrain.Ocean ? grid.WaterLevel - 0.35f : groundY + Mathf.Abs(Mathf.Sin(z.BobPhase)) * 0.22f);
                z.Root.position = new Vector3(z.Position.x, yPos, z.Position.z);
            }

            SeparateZombies(dt, grid, amphibious);
        }

        private readonly Dictionary<long, List<ZombieEntity>> _zBuckets = new Dictionary<long, List<ZombieEntity>>(512);
        private readonly Stack<List<ZombieEntity>> _zPool = new Stack<List<ZombieEntity>>();

        /// <summary>Bodenzombies stehen nicht ineinander: sanft auseinanderschieben (Raster 4 m).</summary>
        private void SeparateZombies(float dt, MapGrid grid, bool amphibious)
        {
            const float cell = 4f;
            foreach (var kv in _zBuckets) { kv.Value.Clear(); _zPool.Push(kv.Value); }
            _zBuckets.Clear();
            for (int i = 0; i < _zombies.Count; i++)
            {
                var z = _zombies[i];
                if (z.Hp <= 0f || z.IsAir) continue;
                long key = ((long)Mathf.FloorToInt(z.Position.x / cell) << 32) ^ (uint)Mathf.FloorToInt(z.Position.z / cell);
                if (!_zBuckets.TryGetValue(key, out var list))
                {
                    list = _zPool.Count > 0 ? _zPool.Pop() : new List<ZombieEntity>(8);
                    _zBuckets[key] = list;
                }
                list.Add(z);
            }

            float maxPush = 4f * dt;
            foreach (var kv in _zBuckets)
            {
                var list = kv.Value;
                int cx = (int)(kv.Key >> 32), cz = (int)(uint)kv.Key;
                for (int a = 0; a < list.Count; a++)
                {
                    var za = list[a];
                    Vector3 push = Vector3.zero;
                    int checkedCount = 0;
                    for (int dz = -1; dz <= 1 && checkedCount < 24; dz++)
                        for (int dx = -1; dx <= 1 && checkedCount < 24; dx++)
                        {
                            if (!_zBuckets.TryGetValue(((long)(cx + dx) << 32) ^ (uint)(cz + dz), out var other)) continue;
                            for (int b = 0; b < other.Count && checkedCount < 24; b++)
                            {
                                var zb = other[b];
                                if (zb == za) continue;
                                checkedCount++; // bei dichten Haufen nicht alles mit allem vergleichen
                                Vector3 d = za.Position - zb.Position;
                                d.y = 0f;
                                float min = (za.Radius + zb.Radius) * 0.8f;
                                float sq = d.sqrMagnitude;
                                if (sq >= min * min) continue;
                                float dist = Mathf.Sqrt(sq);
                                Vector3 n = dist > 0.01f ? d / dist : (za.ZombieId < zb.ZombieId ? Vector3.left : Vector3.right);
                                push += n * ((min - dist) * 0.5f);
                            }
                        }
                    if (push.sqrMagnitude < 0.0001f) continue;
                    Vector3 np = za.Position + Vector3.ClampMagnitude(push, maxPush);
                    if (grid.IsWalkableGround(np, amphibious) && !ObstacleMap.Blocks(za.Position, np, Mathf.Max(0.5f, za.Radius), out _))
                        za.Position = np;
                }
            }
        }

        /// <summary>Geplante Spawns (Zellteilung, Rückkehr der Toten) mit Verzögerung abarbeiten.</summary>
        private void ProcessPendingSpawns(float dt, ZombieEvolutionManager evo)
        {
            for (int i = _pendingSpawns.Count - 1; i >= 0; i--)
            {
                var p = _pendingSpawns[i];
                p.delay -= dt;
                if (p.delay > 0f) { _pendingSpawns[i] = p; continue; }
                _pendingSpawns.RemoveAt(i);
                int before = _zombies.Count;
                SpawnZombie(p.kind, p.pos, evo);
                if (p.revived && _zombies.Count > before)
                {
                    var z = _zombies[_zombies.Count - 1];
                    z.Revived = true;
                    z.Hp *= 0.5f;
                    CombatVfxManager.Instance?.SpawnBurst(p.pos + Vector3.up, Palette.ZombieMutant, 8, 5f, 0.7f);
                }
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
            SynthAudioManager.Instance?.PlayExplosion(0.75f, dropPos);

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

                // Belohnung an den Spieler, der getroffen hat (vorher immer an den Host)
                var sim = MatchSimulation.Instance;
                var killerEco = sim != null && attacker != null
                    ? sim.Economies[Mathf.Clamp(attacker.PlayerId, 0, MatchSimulation.MaxCoopPlayers - 1)]
                    : sim?.LocalEconomy;
                if (target.Kind == ZombieKind.Behemoth) killerEco?.AddReclaim(60f, 45f);
                else if (target.Kind == ZombieKind.Brute) killerEco?.AddReclaim(15f, 10f);
                if (target.IsGolden)
                {
                    killerEco?.AddReclaim(2500f, 500f);
                    CombatVfxManager.Instance?.SpawnMilestoneBurst(target.Position, Palette.EnergyAccent);
                    sim?.AnnounceToAll(attacker != null
                        ? $"GOLDENER ZOMBIE erlegt von Commander {attacker.PlayerId + 1}: +500 Masse, +2500 Energie!"
                        : "GOLDENER ZOMBIE erlegt!", Palette.EnergyAccent);
                }
                if (target.IsKevin)
                    sim?.BannerToAll("KEVIN IST BESIEGT! Die Breed trauert ein bisschen.", Palette.CivilianAccent);

                if (evo != null)
                {
                    bool small = target.Kind == ZombieKind.Walker || target.Kind == ZombieKind.Runner;
                    if (small && evo.Has(EvolutionId.KamikazeKriecher))
                    {
                        CombatVfxManager.Instance?.SpawnBurst(target.Position + Vector3.up, Palette.AlloyAccent, 12, 9f, 1f);
                        float boom = 60f * DifficultySettings.Current.ZombieDamage;
                        for (int i = 0; i < playerUnits.Count; i++)
                        {
                            var u = playerUnits[i];
                            if (u != null && u.IsAlive && !u.IsPlanned && (u.transform.position - target.Position).sqrMagnitude <= 25f)
                                u.TakeDamage(boom);
                        }
                    }
                    if (target.Kind == ZombieKind.Brute && evo.Has(EvolutionId.Zellteilung))
                        for (int k = 0; k < 3; k++)
                            QueueSpawn(ZombieKind.Runner, target.Position + new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f)));
                    if (evo.Has(EvolutionId.KonfettiTod))
                        for (int k = 0; k < 3; k++)
                            CombatVfxManager.Instance?.SpawnBurst(target.Position + Vector3.up * 1.5f, RandomPartyColor(), 6, 7f, 0.5f);
                    if (!target.Revived && !target.IsKevin && !target.IsGolden && evo.Has(EvolutionId.RueckkehrDerToten) && Random.value < 0.25f)
                        QueueSpawn(target.Kind, target.Position, revived: true, delay: 3f);
                }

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

        public ZombieEntity FindZombieById(int id)
        {
            for (int i = 0; i < _zombies.Count; i++)
                if (_zombies[i].ZombieId == id) return _zombies[i];
            return null;
        }

        /// <summary>Kann eine Waffe mit dieser Maske den Zombie treffen (Luft / Wasser / Boden)?</summary>
        public static bool MaskHits(ZombieEntity z, WeaponTargetMask mask, MapGrid grid)
        {
            WeaponTargetMask d = z.IsAir ? WeaponTargetMask.Air
                : z.Kind == ZombieKind.Kraken ? WeaponTargetMask.GroundAndWater
                : (grid != null && grid.GetTerrainAt(z.Position) == CellTerrain.Ocean ? WeaponTargetMask.Water : WeaponTargetMask.Ground);
            return (mask & d) != 0;
        }

        public ZombieEntity FindNearestZombie(Vector3 origin, float maxRange, WeaponTargetMask mask, MapGrid grid, System.Func<Vector3, bool> canTarget = null)
        {
            ZombieEntity best = null;
            float bestSqr = maxRange * maxRange;
            for (int i = 0; i < _zombies.Count; i++)
            {
                var z = _zombies[i];
                if (z.Hp <= 0f) continue;
                if (canTarget != null && !canTarget(z.Position)) continue;

                WeaponTargetMask zDomain;
                if (z.IsAir) zDomain = WeaponTargetMask.Air;
                else if (z.Kind == ZombieKind.Kraken) zDomain = WeaponTargetMask.GroundAndWater; // taucht auf: auch Küstengeschütze treffen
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

        /// <summary>Kraken schwimmt zur nächsten Spielereinheit, betritt aber nie Land.</summary>
        private void MoveKraken(ZombieEntity z, float dt, MapGrid grid, IReadOnlyList<UnitActor> playerUnits)
        {
            UnitActor target = FindNearestUnit(z.Position, playerUnits, 200f);
            Vector3 goal = target != null ? target.transform.position : z.Position + new Vector3(Mathf.Sin(z.BobPhase * 0.05f), 0f, Mathf.Cos(z.BobPhase * 0.05f)) * 10f;
            Vector3 dir = goal - z.Position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            dir.Normalize();
            float step = z.Speed * dt;
            float side = (z.ZombieId & 1) == 0 ? 1f : -1f;
            for (int a = 0; a < 7; a++)
            {
                float ang = a == 0 ? 0f : (a + 1) / 2 * 40f * ((a & 1) == 1 ? side : -side);
                Vector3 d = Quaternion.Euler(0f, ang, 0f) * dir;
                Vector3 np = z.Position + d * step;
                if (!grid.IsNavigableWater(np)) continue;
                z.Position = np;
                if (z.Root != null) z.Root.rotation = Quaternion.Slerp(z.Root.rotation, Quaternion.LookRotation(d, Vector3.up), Mathf.Clamp01(dt * 5f));
                return;
            }
        }

        /// <summary>Ein Rudel Kraken im Küstenwasser 60–120 m vor einem zufälligen Spielergebäude.</summary>
        private void SpawnNavyPack(MapGrid grid, IReadOnlyList<UnitActor> playerUnits, ZombieEvolutionManager evo)
        {
            if (grid == null || playerUnits == null || playerUnits.Count == 0) return;
            UnitActor anchor = null;
            for (int tries = 0; tries < 12 && anchor == null; tries++)
            {
                var u = playerUnits[Random.Range(0, playerUnits.Count)];
                if (u != null && u.IsAlive && u.PlayerId >= 0 && u.Stats.IsBuilding) anchor = u;
            }
            if (anchor == null) return;
            for (int tries = 0; tries < 40; tries++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(60f, 120f);
                Vector3 p = anchor.transform.position + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                if (!grid.IsNavigableWater(p) || !grid.IsCoastalWater(p, 40f)) continue;
                int count = 1 + ThreatLevel / 3;
                for (int k = 0; k < count; k++)
                {
                    Vector3 jp = p + new Vector3(Random.Range(-6f, 6f), 0f, Random.Range(-6f, 6f));
                    jp.y = grid.WaterLevel - 0.9f; // Clients setzen die Figur auf diese Höhe
                    if (grid.IsNavigableWater(jp)) SpawnZombie(ZombieKind.Kraken, jp, evo);
                }
                return;
            }
        }

        private static float RadiusFor(ZombieKind kind) => kind switch
        {
            ZombieKind.Behemoth => 2.6f,
            ZombieKind.Kraken => 1.8f,
            ZombieKind.Brute => 1.4f,
            _ => 0.9f
        };

        private static ZombieKind PickSpawnKind(ZombieEvolutionManager evo, float elapsed)
        {
            float r = Random.value;
            float behemoth = evo != null && evo.Has(EvolutionId.ApexBehemoths) ? 0.08f : 0f;
            if (r < behemoth) return ZombieKind.Behemoth;
            // Flieger gibt es jetzt auch ohne Evolution: ab Minute 2,5 langsam steigend bis 18 %, mit „Geflügelte“ 24 %
            float air = evo != null && evo.Has(EvolutionId.WingedFlyers) ? 0.24f
                : (elapsed > 150f ? Mathf.Min(0.18f, 0.05f + (elapsed - 150f) / 4000f) : 0f);
            if (r < behemoth + air) return ZombieKind.Flyer;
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
                if (u.Archetype == UnitArchetype.WallSegment) continue; // Mauern nur, wenn sie den Weg versperren (siehe Bewegung)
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
                ZombieKind.Kraken => MaterialLibrary.GetLit("ZombieKraken", Palette.Hex("#2E5C55"), 0.55f, 0.1f, Palette.ZombieMutant, 0.6f),
                _ => MaterialLibrary.GetLit("ZombieWalker", Palette.ZombiePrimary, 0.25f, 0.1f)
            };
            var eyeMat = MaterialLibrary.GetLit("ZombieEye", Palette.ZombieMutant, 0.5f, 0f, Palette.ZombieMutant, 2.4f);

            float scale = kind switch
            {
                ZombieKind.Runner => 0.85f,
                ZombieKind.Brute => 1.55f,
                ZombieKind.Flyer => 1.15f,
                ZombieKind.Behemoth => 2.85f,
                ZombieKind.Kraken => 1.9f,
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
            else if (kind == ZombieKind.Kraken)
            {
                // Tentakel rund um den Körper, ragen schräg aus dem Wasser
                for (int t = 0; t < 6; t++)
                {
                    var arm = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    Destroy(arm.GetComponent<Collider>());
                    arm.transform.SetParent(go.transform, false);
                    float a = t * 60f;
                    arm.transform.localRotation = Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(55f, 0f, 0f);
                    arm.transform.localPosition = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.9f * scale, 0.9f * scale);
                    arm.transform.localScale = new Vector3(0.32f * scale, 1.1f * scale, 0.32f * scale);
                    arm.GetComponent<Renderer>().sharedMaterial = bodyMat;
                }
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
