using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.UI;
using OutbreakCommander.Units;
using OutbreakCommander.VFX;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Bootstraps the massive 1000m x 1000m 3D Terrain Archipelago (v3.0):
    /// Real Unity 3D Terrain with rolling hills, beaches, cliffs, ~260 3D forest trees, ~84 reclaimable rocks,
    /// 4 long destructible Sea-Bridges, 20 Mass Extraction Deposits, 5 City Sectors,
    /// Fixed T1 ACU Player Spawn, and Random Breed Outbreak with guaranteed >= 280m safe distance!
    /// </summary>
    public class BattlefieldBootstrap : MonoBehaviour
    {
        public static BattlefieldBootstrap Instance { get; private set; }
        public int CurrentOutbreakRegionIndex { get; private set; } = 4;

        private void Awake()
        {
            Instance = this;
            BuildCoreManagers();

            var sim = MatchSimulation.Instance;
            TerrainBuilder2120.BuildArchipelagoTerrain(transform, sim.MapGrid, sim.Reclaimables);
            sim.AssignTerrainPropIds();

            sim.PlayerSpawnPoint = sim.GetPlayerSpawnPoint(MatchSimulation.LocalPlayerId);

            BuildSeaBridges();
            BuildCityDistrictsAnd2120Props();
            BuildStartSettlements();
            BuildMassDeposits();
            CurrentOutbreakRegionIndex = PickOutbreakRegionIndexFor(sim.PlayerStartSpots, 1);
            SpawnBreedOutbreakByRegionIndex(CurrentOutbreakRegionIndex, spawnGuardZombies: true);

            sim.SpawnFactionStartingForces(FactionDefinitions.Current);

            if (OriginHive.Primary != null && StrategicCameraController.Instance != null)
            {
                StrategicCameraController.Instance.FocusOn(OriginHive.Primary.transform.position, 82f);
            }
        }

        private void BuildCoreManagers()
        {
            gameObject.AddComponent<GameLoop>();
            var sim = gameObject.AddComponent<MatchSimulation>();

            var evo = gameObject.AddComponent<ZombieEvolutionManager>();
            var horde = gameObject.AddComponent<ZombieHordeManager>();
            var crowd = gameObject.AddComponent<CivilianCrowdManager>();
            sim.AttachZombieSystems(evo, horde, crowd);

            gameObject.AddComponent<SynthAudioManager>();
            gameObject.AddComponent<CombatVfxManager>();
            gameObject.AddComponent<ProjectileVfx>();
            gameObject.AddComponent<StrategicMissileManager>();
            gameObject.AddComponent<RtsPlayerController>();

            var camCtrl = gameObject.AddComponent<StrategicCameraController>();
            camCtrl.minHeight = 16f;
            camCtrl.maxHeight = 620f;
            camCtrl.strategicIconThreshold = 155f;
            camCtrl.mapMin = new Vector2(-490f, -490f);
            camCtrl.mapMax = new Vector2(490f, 490f);
            camCtrl.InitializeRig(Camera.main);

            gameObject.AddComponent<GameHudController>();
        }

        private void BuildSeaBridges()
        {
            var sim = MatchSimulation.Instance;
            float deckY = TerrainBuilder2120.WaterLevel + 2.0f;

            // 4 Strategic Sea-Bridges dynamically anchored shore-to-shore between Neo-Zentrum 2120 and the outer islands!
            (string name, int islandA, int islandB)[] links =
            {
                ("West-See-Brücke (Spawn ↔ Zentrum)", 0, 1),
                ("Nord-Hafen-Brücke (Zentrum ↔ Nord)", 1, 2),
                ("Süd-Arkologie-Brücke (Zentrum ↔ Süd)", 1, 3),
                ("Ost-Quarantäne-Brücke (Zentrum ↔ Ost)", 1, 4)
            };

            for (int i = 0; i < links.Length; i++)
            {
                Vector2 cA = TerrainBuilder2120.Regions[links[i].islandA].Center;
                Vector2 cB = TerrainBuilder2120.Regions[links[i].islandB].Center;

                Vector2 shoreA = FindShoreAnchor(sim.MapGrid, cA, cB);
                Vector2 shoreB = FindShoreAnchor(sim.MapGrid, cB, cA);

                Vector3 start = new Vector3(shoreA.x, deckY, shoreA.y);
                Vector3 end = new Vector3(shoreB.x, deckY, shoreB.y);

                var go = new GameObject($"SeaBridge_{i}");
                go.transform.SetParent(transform, false);
                var b = go.AddComponent<BridgeStructure>();
                b.Initialize(i + 1, links[i].name, start, end, 14f);
                sim.RegisterBridge(b);
            }
        }

        private static Vector2 FindShoreAnchor(MapGrid grid, Vector2 fromCenter, Vector2 toCenter)
        {
            Vector2 dir = (toCenter - fromCenter).normalized;
            float totalDist = Vector2.Distance(fromCenter, toCenter);
            float shoreDist = totalDist * 0.25f;

            for (float d = 10f; d < totalDist - 10f; d += 2f)
            {
                Vector2 p = fromCenter + dir * d;
                if (grid.SampleHeight(p.x, p.y) < TerrainBuilder2120.WaterLevel + 0.7f)
                {
                    shoreDist = Mathf.Max(12f, d - 12f); // Anchor 12m onto solid sandy beach!
                    break;
                }
            }
            return fromCenter + dir * shoreDist;
        }

        private void BuildCityDistrictsAnd2120Props()
        {
            var sim = MatchSimulation.Instance;
            var glassDomeMat = MaterialLibrary.GetUnlit("BioDomeGlass", Palette.WithAlpha(Palette.BuildingGlass, 0.16f), transparent: true);
            var holoMat = MaterialLibrary.GetLit("HoloSign2120", Palette.BuildingGlass, 0.6f, 0.1f, Palette.BuildingGlass, 2.2f);

            for (int i = 1; i < TerrainBuilder2120.Regions.Length; i++)
            {
                var r = TerrainBuilder2120.Regions[i];
                float y = sim.MapGrid.SampleHeight(r.Center.x, r.Center.y);
                Vector3 pos = new Vector3(r.Center.x, y, r.Center.y);

                var go = new GameObject($"CityDistrict_{i}");
                go.transform.SetParent(transform, false);
                var d = go.AddComponent<CityDistrict>();
                d.Initialize(i, r.Name, pos, r.Civilians, 2120 + i * 53);
                sim.RegisterDistrict(d);

                var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(dome.GetComponent<Collider>());
                dome.name = $"BioDome_{i}";
                dome.transform.SetParent(go.transform, false);
                dome.transform.localPosition = new Vector3(-13f, 0.4f, 12f);
                dome.transform.localScale = new Vector3(11f, 7f, 11f);
                dome.GetComponent<Renderer>().sharedMaterial = glassDomeMat;

                var holo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(holo.GetComponent<Collider>());
                holo.name = $"HoloBillboard_{i}";
                holo.transform.SetParent(go.transform, false);
                holo.transform.localPosition = new Vector3(13f, 9f, -11f);
                holo.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
                holo.transform.localScale = new Vector3(6.2f, 2.6f, 0.3f);
                holo.GetComponent<Renderer>().sharedMaterial = holoMat;
            }
        }

        /// <summary>
        /// Jeder Startplatz soll Zivilisten in der eigenen Basis haben. Liegt keine Stadt näher als 100 m,
        /// entsteht eine kleine Siedlung auf festem Land, mit Abstand zu Startplatz und Start-Masse-Punkten.
        /// Die Platzwahl ist deterministisch, damit Host und Clients dieselbe Stadt-Reihenfolge haben.
        /// </summary>
        private void BuildStartSettlements()
        {
            var sim = MatchSimulation.Instance;
            int nextId = 100;
            for (int s = 0; s < StartLocations.Count; s++)
            {
                var loc = StartLocations.All[s];
                bool hasCity = false;
                for (int d = 0; d < sim.Districts.Count; d++)
                {
                    Vector3 dp = sim.Districts[d].transform.position;
                    if (Vector2.Distance(loc.Position, new Vector2(dp.x, dp.z)) < 100f) { hasCity = true; break; }
                }
                if (hasCity) continue;

                Vector2? site = null;
                for (int k = 0; k < 16 && !site.HasValue; k++)
                {
                    float ang = k * Mathf.PI / 8f + Mathf.PI / 4f;
                    Vector2 c = loc.Position + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 58f;
                    if (IsGoodSettlementSite(sim, c, loc)) site = c;
                }
                if (!site.HasValue) continue;

                Vector2 p2 = site.Value;
                Vector3 pos = new Vector3(p2.x, sim.MapGrid.SampleHeight(p2.x, p2.y), p2.y);
                var go = new GameObject($"StartSettlement_{s}");
                go.transform.SetParent(transform, false);
                var district = go.AddComponent<CityDistrict>();
                district.Initialize(nextId++, $"Siedlung {loc.Name}", pos, 60, 4040 + s * 31);
                sim.RegisterDistrict(district);
            }
        }

        private static bool IsGoodSettlementSite(MatchSimulation sim, Vector2 c, StartLocations.StartLocation loc)
        {
            // fester, flacher Boden im ganzen Stadtbereich
            for (int dx = -12; dx <= 12; dx += 6)
                for (int dz = -12; dz <= 12; dz += 6)
                    if (sim.MapGrid.SampleHeight(c.x + dx, c.y + dz) < TerrainBuilder2120.WaterLevel + 1.2f) return false;
            // nicht auf Start-Masse-Punkten
            for (int m = 0; m < StartLocations.StartMassOffsets.Length; m++)
                if (Vector2.Distance(c, loc.Position + StartLocations.StartMassOffsets[m]) < 26f) return false;
            return true;
        }

        private void BuildMassDeposits()
        {
            var sim = MatchSimulation.Instance;
            // 28 Mass Deposits across the 1000m Continental World (4 classic SupCom starting mexes + expansion spots!)
            var coords = new List<Vector2>();

            // 4 Start-Masse-Punkte an jedem wählbaren Startplatz (StartLocations)
            for (int s = 0; s < StartLocations.Count; s++)
                for (int k = 0; k < StartLocations.StartMassOffsets.Length; k++)
                    coords.Add(StartLocations.All[s].Position + StartLocations.StartMassOffsets[k]);
            int startDepositCount = coords.Count;

            Vector2[] expansion =
            {
                // 4 Expansion Deposits on Kommando-Kontinent (North peninsula & East headland)
                new Vector2(-395f, -155f),
                new Vector2(-350f, -135f),
                new Vector2(-175f, -365f),
                new Vector2(-145f, -335f),

                // 4 Central Heartland Metropolis Deposits
                new Vector2(-62f, -48f),
                new Vector2(36f, -52f),
                new Vector2(-60f, 38f),
                new Vector2(42f, 40f),

                // 4 Strategic Offshore Sea Deposits (Naval control!)
                new Vector2(-340f, 60f),
                new Vector2(40f, -340f),
                new Vector2(20f, 340f),
                new Vector2(250f, -15f),

                // 12 Outer Continent & Atoll Deposits
                new Vector2(-285f, 320f),
                new Vector2(-205f, 265f),
                new Vector2(-105f, 345f),
                new Vector2(305f, -320f),
                new Vector2(225f, -255f),
                new Vector2(355f, -155f),
                new Vector2(335f, 310f),
                new Vector2(245f, 240f),
                new Vector2(150f, 355f),
                new Vector2(385f, 145f),
                new Vector2(425f, 12f),
                new Vector2(385f, -42f),

                // 8 Punkte auf den Landbrücken (v8.9) — lohnende Ausbau-Ziele zwischen den Kontinenten
                new Vector2(-405f, -40f),
                new Vector2(-380f, 120f),
                new Vector2(-60f, -392f),
                new Vector2(120f, -372f),
                new Vector2(-40f, 386f),
                new Vector2(105f, 388f),
                new Vector2(372f, -118f),
                new Vector2(392f, 100f)
            };

            // Erweiterungs-Punkte, die einem Startplatz im Weg stehen, weglassen
            for (int e = 0; e < expansion.Length; e++)
            {
                bool blocked = false;
                for (int s = 0; s < StartLocations.Count && !blocked; s++)
                    blocked = Vector2.Distance(expansion[e], StartLocations.All[s].Position) < 26f;
                for (int c = 0; c < startDepositCount && !blocked; c++)
                    blocked = Vector2.Distance(expansion[e], coords[c]) < 22f;
                if (!blocked) coords.Add(expansion[e]);
            }

            for (int i = 0; i < coords.Count; i++)
            {
                Vector3 pos = new Vector3(coords[i].x, sim.MapGrid.SampleSurfaceY(new Vector3(coords[i].x, 0f, coords[i].y), false), coords[i].y);
                var go = new GameObject($"MassDeposit_{i}");
                go.transform.SetParent(transform, false);
                var dep = go.AddComponent<AlloyDeposit>();
                dep.Initialize(i + 1, pos);
                sim.AlloyDeposits.Add(dep);
            }
        }

        /// <summary>
        /// Lost die Ausbruchs-Insel aus: nie eine Insel, auf der ein Spieler startet, und möglichst weit
        /// von allen Startplätzen entfernt (zufällig unter allen mit mindestens 450 m Abstand, sonst die weiteste).
        /// </summary>
        public int PickOutbreakRegionIndexFor(int[] startSpots, int playerCount)
        {
            int n = Mathf.Clamp(playerCount, 1, startSpots != null ? startSpots.Length : 1);
            var farEnough = new List<int>();
            int best = -1;
            float bestScore = -1f;

            for (int i = 0; i < TerrainBuilder2120.Regions.Length; i++)
            {
                var r = TerrainBuilder2120.Regions[i];
                if (!r.CanSpawnOutbreak) continue;

                bool occupied = false;
                float minDist = float.MaxValue;
                for (int p = 0; p < n; p++)
                {
                    var loc = StartLocations.Get(startSpots != null ? startSpots[p] : 0);
                    if (loc.RegionIndex == i) occupied = true;
                    minDist = Mathf.Min(minDist, Vector2.Distance(r.Center, loc.Position));
                }
                if (occupied) continue;

                if (minDist >= 450f) farEnough.Add(i);
                if (minDist > bestScore) { bestScore = minDist; best = i; }
            }

            if (farEnough.Count > 0) return farEnough[Random.Range(0, farEnough.Count)];
            return best >= 0 ? best : TerrainBuilder2120.Regions.Length - 1;
        }

        public void SpawnBreedOutbreakByRegionIndex(int regionIndex, bool spawnGuardZombies = true)
        {
            var sim = MatchSimulation.Instance;
            int idx = Mathf.Clamp(regionIndex, 0, TerrainBuilder2120.Regions.Length - 1);
            CurrentOutbreakRegionIndex = idx;

            for (int i = 0; i < sim.Hives.Count; i++)
                if (sim.Hives[i] != null) Destroy(sim.Hives[i].gameObject);
            sim.Hives.Clear();
            sim.HordeManager?.ClearAllZombies();

            var chosen = TerrainBuilder2120.Regions[idx];
            sim.OutbreakIslandName = chosen.Name;

            Vector3 hiveCenter = new Vector3(chosen.Center.x + 18f, sim.MapGrid.SampleHeight(chosen.Center.x + 18f, chosen.Center.y + 18f), chosen.Center.y + 18f);

            var primaryGo = new GameObject("PrimaryOriginHive");
            primaryGo.transform.SetParent(transform, false);
            var primary = primaryGo.AddComponent<OriginHive>();
            primary.Initialize(hiveCenter, maxHp: 6800f, isPrimary: true);
            sim.RegisterHive(primary);

            Vector2[] offsets = { new Vector2(-28f, 24f), new Vector2(24f, -30f) };
            for (int i = 0; i < offsets.Length; i++)
            {
                float nx = chosen.Center.x + offsets[i].x;
                float nz = chosen.Center.y + offsets[i].y;
                Vector3 nPos = new Vector3(nx, sim.MapGrid.SampleHeight(nx, nz), nz);
                var go = new GameObject($"SporeNest_{i}");
                go.transform.SetParent(transform, false);
                var nest = go.AddComponent<OriginHive>();
                nest.Initialize(nPos, maxHp: 1800f, isPrimary: false);
                sim.RegisterHive(nest);
            }

            if (spawnGuardZombies && sim.HordeManager != null)
            {
                // Modest initial outbreak guard (only 6 slow walkers during the 90s buildup phase!)
                for (int i = 0; i < 6; i++)
                {
                    float zx = chosen.Center.x + Random.Range(-22f, 22f);
                    float zz = chosen.Center.y + Random.Range(-22f, 22f);
                    Vector3 zPos = new Vector3(zx, sim.MapGrid.SampleSurfaceY(new Vector3(zx, 0f, zz), false), zz);
                    sim.HordeManager.SpawnZombie(ZombieKind.Walker, zPos, sim.EvolutionManager);
                }
            }
        }
    }
}
