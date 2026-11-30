using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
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
    /// Manages the active zombie horde using Flow-Field navigation, dynamic bridge routing,
    /// civilian infection, ranged Acid Spitter evolution, Amphibious river crossing, Winged Flyers,
    /// EMP Shriekers, and Apex Behemoths.
    /// </summary>
    public class ZombieHordeManager : MonoBehaviour
    {
        public const int MaxActiveZombies = 140;

        private readonly List<ZombieEntity> _zombies = new List<ZombieEntity>();
        private float _spawnTimer = 6f;

        public IReadOnlyList<ZombieEntity> ActiveZombies => _zombies;
        public int ActiveCount => _zombies.Count;

        public void SpawnZombie(ZombieKind kind, Vector3 pos, ZombieEvolutionManager evo)
        {
            if (_zombies.Count >= MaxActiveZombies) return;

            float hpMult = evo != null ? evo.HpMultiplier : 1f;
            float spdMult = evo != null ? evo.SpeedMultiplier : 1f;

            float baseHp = kind switch
            {
                ZombieKind.Runner => 52f,
                ZombieKind.Brute => 240f,
                ZombieKind.Flyer => 95f,
                ZombieKind.Behemoth => 950f,
                _ => 85f
            };
            float baseSpeed = kind switch
            {
                ZombieKind.Runner => 11.4f,
                ZombieKind.Brute => 5.4f,
                ZombieKind.Flyer => 11.8f,
                ZombieKind.Behemoth => 4.8f,
                _ => 6.8f
            };
            float baseDmg = kind switch
            {
                ZombieKind.Runner => 14f,
                ZombieKind.Brute => 34f,
                ZombieKind.Flyer => 22f,
                ZombieKind.Behemoth => 75f,
                _ => 12f
            };

            bool isAir = kind == ZombieKind.Flyer;
            bool hasAcid = evo != null && evo.Has(EvolutionId.AcidSpitters);
            float range = hasAcid && kind != ZombieKind.Runner ? 15f : (kind == ZombieKind.Behemoth ? 5.5f : 2.8f);
            float radius = kind == ZombieKind.Behemoth ? 2.4f : (kind == ZombieKind.Brute ? 1.4f : 0.9f);

            var root = BuildZombieVisual(kind, pos, out var icon);

            _zombies.Add(new ZombieEntity
            {
                Kind = kind,
                Root = root,
                Icon = icon,
                Position = pos,
                Hp = baseHp * hpMult,
                MaxHp = baseHp * hpMult,
                Speed = baseSpeed * spdMult,
                Damage = baseDmg,
                Range = range,
                Cooldown = 0f,
                Radius = radius,
                IsAir = isAir,
                BobPhase = Random.Range(0f, Mathf.PI * 2f)
            });
        }

        public void TickHorde(
            float dt,
            MapGrid grid,
            ZombieEvolutionManager evo,
            IReadOnlyList<OriginHive> hives,
            IReadOnlyList<UnitActor> playerUnits,
            IReadOnlyList<CityDistrict> districts)
        {
            // Periodic spawns from live hives
            _spawnTimer -= dt * (evo != null ? evo.SpawnRateMultiplier : 1f);
            if (_spawnTimer <= 0f)
            {
                float elapsed = GameLoop.Instance != null ? GameLoop.Instance.MatchElapsedSeconds : 0f;
                _spawnTimer = Mathf.Clamp(7.5f - elapsed * 0.012f, 2.8f, 7.5f);

                for (int h = 0; h < hives.Count; h++)
                {
                    var hive = hives[h];
                    if (hive == null || !hive.IsAlive) continue;

                    int batch = hive.IsPrimary ? 3 : 2;
                    for (int k = 0; k < batch; k++)
                    {
                        Vector3 jitter = new Vector3(Random.Range(-6f, 6f), 0f, Random.Range(-6f, 6f));
                        ZombieKind kind = PickSpawnKind(evo, elapsed);
                        SpawnZombie(kind, hive.transform.position + jitter, evo);
                    }
                }
            }

            bool amphibious = evo != null && evo.Has(EvolutionId.AmphibiousStrain);
            bool hasAcid = evo != null && evo.Has(EvolutionId.AcidSpitters);
            bool iconMode = StrategicCameraController.Instance != null && StrategicCameraController.Instance.IsStrategicIconMode;

            for (int i = _zombies.Count - 1; i >= 0; i--)
            {
                var z = _zombies[i];
                if (z.Hp <= 0f)
                {
                    if (z.Root != null) Destroy(z.Root.gameObject);
                    _zombies.RemoveAt(i);
                    continue;
                }

                if (z.Cooldown > 0f) z.Cooldown -= dt;
                if (z.Icon != null) z.Icon.gameObject.SetActive(iconMode);

                // Find nearest player unit or non-fallen city district within aggro radius
                UnitActor targetUnit = FindNearestUnit(z.Position, playerUnits, 24f);
                CityDistrict targetDistrict = targetUnit == null ? FindNearestLivingDistrict(z.Position, districts, 22f) : null;

                bool attacked = false;
                if (targetUnit != null)
                {
                    float d = Vector3.Distance(z.Position, targetUnit.transform.position);
                    if (d <= z.Range + targetUnit.Stats.Radius)
                    {
                        attacked = true;
                        if (z.Cooldown <= 0f)
                        {
                            z.Cooldown = 1.05f;
                            targetUnit.TakeDamage(z.Damage);
                            if (hasAcid && d > 4.5f)
                            {
                                CombatVfxManager.Instance?.SpawnTracer(
                                    z.Position + Vector3.up * 1.6f,
                                    targetUnit.transform.position + Vector3.up * 1.5f,
                                    Palette.ZombieMutant, 0.2f, 0.14f);
                            }
                        }
                    }
                }
                else if (targetDistrict != null)
                {
                    float d = Vector3.Distance(z.Position, targetDistrict.transform.position);
                    if (d <= z.Range + 7.5f)
                    {
                        attacked = true;
                        if (z.Cooldown <= 0f)
                        {
                            z.Cooldown = 1.1f;
                            targetDistrict.ApplyZombieInfectionDamage(z.Kind == ZombieKind.Behemoth ? 5f : 1.6f);
                        }
                    }
                }

                if (!attacked)
                {
                    Vector3 moveDir;
                    if (z.IsAir)
                    {
                        Vector3 airTarget = targetUnit != null ? targetUnit.transform.position
                            : (targetDistrict != null ? targetDistrict.transform.position : new Vector3(-42f, 0f, 0f));
                        moveDir = (airTarget - z.Position);
                        moveDir.y = 0f;
                        moveDir = moveDir.sqrMagnitude > 0.01f ? moveDir.normalized : Vector3.left;
                    }
                    else if (targetUnit != null && Vector3.Distance(z.Position, targetUnit.transform.position) < 16f)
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
                            moveDir = Vector3.left;
                    }

                    // Slow slightly when swimming with Amphibious Strain
                    float terrainMult = (!z.IsAir && grid.GetTerrainAt(z.Position) == CellTerrain.River) ? 0.52f : 1f;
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
                float yPos = z.IsAir ? (5.5f + Mathf.Sin(z.BobPhase * 0.7f) * 0.45f) : Mathf.Abs(Mathf.Sin(z.BobPhase)) * 0.22f;
                z.Root.position = new Vector3(z.Position.x, yPos, z.Position.z);
            }
        }

        public void DamageZombie(ZombieEntity target, float dmg, ZombieEvolutionManager evo, IReadOnlyList<UnitActor> playerUnits)
        {
            if (target == null || target.Hp <= 0f) return;
            target.Hp -= dmg;
            if (target.Hp <= 0f)
            {
                GameLoop.Instance?.RegisterZombieKill();
                CombatVfxManager.Instance?.SpawnBurst(
                    target.Position + Vector3.up * 1.2f,
                    target.Kind == ZombieKind.Behemoth || target.Kind == ZombieKind.Flyer ? Palette.ZombieMutant : Palette.ZombiePrimary,
                    target.Kind == ZombieKind.Behemoth ? 20 : 7,
                    8f,
                    target.Kind == ZombieKind.Behemoth ? 1.2f : 0.6f);

                // EMP Shrieker Evolution: Brute/Behemoth disrupts nearby player shields & turrets on death!
                if (evo != null && evo.Has(EvolutionId.EmpShriekers) && (target.Kind == ZombieKind.Brute || target.Kind == ZombieKind.Behemoth))
                {
                    CombatVfxManager.Instance?.SpawnBurst(target.Position + Vector3.up * 2f, Palette.SelectionRing, 18, 13f, 1.1f);
                    for (int i = 0; i < playerUnits.Count; i++)
                    {
                        var u = playerUnits[i];
                        if (u != null && u.IsAlive && Vector3.Distance(u.transform.position, target.Position) <= 13f)
                        {
                            u.ApplyEmpDisruption(3.0f);
                        }
                    }
                }
            }
        }

        public ZombieEntity FindNearestZombie(Vector3 origin, float maxRange)
        {
            ZombieEntity best = null;
            float bestSqr = maxRange * maxRange;
            for (int i = 0; i < _zombies.Count; i++)
            {
                var z = _zombies[i];
                if (z.Hp <= 0f) continue;
                float sqr = (z.Position - origin).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = z;
                }
            }
            return best;
        }

        public void ApplySplashDamage(Vector3 center, float radius, float dmg, ZombieEvolutionManager evo, IReadOnlyList<UnitActor> playerUnits)
        {
            float rSqr = radius * radius;
            for (int i = 0; i < _zombies.Count; i++)
            {
                var z = _zombies[i];
                if (z.Hp <= 0f) continue;
                if ((z.Position - center).sqrMagnitude <= rSqr)
                {
                    DamageZombie(z, dmg, evo, playerUnits);
                }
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
                if (u == null || !u.IsAlive) continue;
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
                ZombieKind.Behemoth => MaterialLibrary.GetLit("ZombieBehemoth", Palette.HiveCore, 0.35f, 0.2f, Palette.HiveCore, 1.4f),
                _ => MaterialLibrary.GetLit("ZombieWalker", Palette.ZombiePrimary, 0.25f, 0.1f)
            };
            var eyeMat = MaterialLibrary.GetLit("ZombieEye", Palette.ZombieMutant, 0.5f, 0f, Palette.ZombieMutant, 2.4f);

            float scale = kind switch
            {
                ZombieKind.Runner => 0.85f,
                ZombieKind.Brute => 1.55f,
                ZombieKind.Flyer => 1.15f,
                ZombieKind.Behemoth => 2.55f,
                _ => 1.0f
            };

            var torso = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(torso.GetComponent<Collider>());
            torso.transform.SetParent(go.transform, false);
            torso.transform.localPosition = new Vector3(0f, 1.0f * scale, 0f);
            torso.transform.localRotation = Quaternion.Euler(14f, 0f, 0f); // hunched zombie posture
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
                // Distinct swept mutant wings
                var wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(wing.GetComponent<Collider>());
                wing.transform.SetParent(go.transform, false);
                wing.transform.localPosition = new Vector3(0f, 1.2f * scale, -0.1f);
                wing.transform.localScale = new Vector3(3.6f * scale, 0.16f, 0.9f * scale);
                wing.GetComponent<Renderer>().sharedMaterial = bodyMat;
            }
            else if (kind == ZombieKind.Behemoth)
            {
                // Dorsal glowing spikes
                var spike = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(spike.GetComponent<Collider>());
                spike.transform.SetParent(go.transform, false);
                spike.transform.localPosition = new Vector3(0f, 2.2f * scale, -0.35f * scale);
                spike.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
                spike.transform.localScale = new Vector3(0.9f, 2.4f, 0.9f);
                spike.GetComponent<Renderer>().sharedMaterial = eyeMat;
            }

            // Strategic Zoom red/toxic icon
            var ic = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(ic.GetComponent<Collider>());
            ic.transform.SetParent(go.transform, false);
            ic.transform.localPosition = new Vector3(0f, 12f, 0f);
            float icSize = kind == ZombieKind.Behemoth ? 5.5f : (kind == ZombieKind.Brute ? 3.2f : 2.3f);
            ic.transform.localScale = new Vector3(icSize, 0.3f, icSize);
            ic.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetUnlit($"ZIcon_{kind}", kind == ZombieKind.Flyer ? Palette.ZombieMutant : Palette.HiveCore);
            ic.SetActive(false);
            icon = ic.transform;

            return go.transform;
        }
    }
}
