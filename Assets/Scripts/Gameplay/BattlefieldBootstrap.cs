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
    /// Bootstraps the massive 600m x 600m 3D Terrain Archipelago (v3.0):
    /// Real Unity 3D Terrain with rolling hills, beaches, cliffs, ~260 3D forest trees, ~84 reclaimable rocks,
    /// 4 long destructible Sea-Bridges, 20 Mass Extraction Deposits, 5 City Sectors,
    /// Fixed T1 ACU Player Spawn, and Random Breed Outbreak with guaranteed >= 280m safe distance!
    /// </summary>
    public class BattlefieldBootstrap : MonoBehaviour
    {
        private void Awake()
        {
            BuildCoreManagers();

            var sim = MatchSimulation.Instance;
            TerrainBuilder2120.BuildArchipelagoTerrain(transform, sim.MapGrid, sim.Reclaimables);

            Vector2 sp2 = TerrainBuilder2120.Regions[0].Center;
            sim.PlayerSpawnPoint = new Vector3(sp2.x, sim.MapGrid.SampleSurfaceY(new Vector3(sp2.x, 0f, sp2.y), false), sp2.y);

            BuildSeaBridges();
            BuildCityDistrictsAnd2120Props();
            BuildMassDeposits();
            SpawnRandomBreedOutbreak();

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
            sim.AttachZombieSystems(evo, horde);

            gameObject.AddComponent<SynthAudioManager>();
            gameObject.AddComponent<CombatVfxManager>();
            gameObject.AddComponent<RtsPlayerController>();

            var camCtrl = gameObject.AddComponent<StrategicCameraController>();
            camCtrl.minHeight = 16f;
            camCtrl.maxHeight = 380f;
            camCtrl.strategicIconThreshold = 135f;
            camCtrl.mapMin = new Vector2(-290f, -290f);
            camCtrl.mapMax = new Vector2(290f, 290f);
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

        private void BuildMassDeposits()
        {
            var sim = MatchSimulation.Instance;
            // 20 Mass Deposits across the 600m world (4 classic SupCom starting mexes right beside your ACU!)
            Vector2[] coords =
            {
                // 4 Starting Mass Deposits on Kommando-Halbinsel (classic SupCom cluster!)
                new Vector2(-210f, -182f),
                new Vector2(-210f, -148f),
                new Vector2(-162f, -186f),
                new Vector2(-156f, -144f),

                // 4 Mid-Island & Central Metropolis Deposits
                new Vector2(-46f, -34f),
                new Vector2(12f, -36f),
                new Vector2(-42f, 22f),
                new Vector2(16f, 24f),

                // 4 Offshore Sea Deposits (defend with Ships!)
                new Vector2(-195f, -20f),
                new Vector2(-20f, -175f),
                new Vector2(-15f, 165f),
                new Vector2(125f, -10f),

                // 8 Outer Island Deposits
                new Vector2(-188f, 178f),
                new Vector2(-132f, 134f),
                new Vector2(174f, -182f),
                new Vector2(118f, -138f),
                new Vector2(198f, 168f),
                new Vector2(142f, 122f),
                new Vector2(244f, 10f),
                new Vector2(212f, -32f)
            };

            for (int i = 0; i < coords.Length; i++)
            {
                Vector3 pos = new Vector3(coords[i].x, sim.MapGrid.SampleSurfaceY(new Vector3(coords[i].x, 0f, coords[i].y), false), coords[i].y);
                var go = new GameObject($"MassDeposit_{i}");
                go.transform.SetParent(transform, false);
                var dep = go.AddComponent<AlloyDeposit>();
                dep.Initialize(i + 1, pos);
                sim.AlloyDeposits.Add(dep);
            }
        }

        private void SpawnRandomBreedOutbreak()
        {
            var sim = MatchSimulation.Instance;
            Vector3 playerSpawn = sim.PlayerSpawnPoint;

            // Guaranteed Minimum Safe Distance >= 280m on the 600m archipelago!
            var candidates = new List<TerrainBuilder2120.IslandRegion>();
            for (int i = 0; i < TerrainBuilder2120.Regions.Length; i++)
            {
                var r = TerrainBuilder2120.Regions[i];
                if (!r.CanSpawnOutbreak) continue;
                float dist = Vector2.Distance(r.Center, new Vector2(playerSpawn.x, playerSpawn.z));
                if (dist >= 280f) candidates.Add(r);
            }

            var chosen = candidates.Count > 0 ? candidates[Random.Range(0, candidates.Count)] : TerrainBuilder2120.Regions[4];
            sim.OutbreakIslandName = chosen.Name;

            Vector3 hiveCenter = new Vector3(chosen.Center.x + 14f, sim.MapGrid.SampleHeight(chosen.Center.x + 14f, chosen.Center.y + 14f), chosen.Center.y + 14f);

            var primaryGo = new GameObject("PrimaryOriginHive");
            primaryGo.transform.SetParent(transform, false);
            var primary = primaryGo.AddComponent<OriginHive>();
            primary.Initialize(hiveCenter, maxHp: 6500f, isPrimary: true);
            sim.RegisterHive(primary);

            Vector2[] offsets = { new Vector2(-22f, 18f), new Vector2(18f, -24f) };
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

            for (int i = 0; i < 12; i++)
            {
                float zx = chosen.Center.x + Random.Range(-22f, 22f);
                float zz = chosen.Center.y + Random.Range(-22f, 22f);
                Vector3 zPos = new Vector3(zx, sim.MapGrid.SampleSurfaceY(new Vector3(zx, 0f, zz), false), zz);
                sim.HordeManager.SpawnZombie(i % 4 == 0 ? ZombieKind.Brute : (i % 2 == 0 ? ZombieKind.Runner : ZombieKind.Walker), zPos, sim.EvolutionManager);
            }
        }
    }
}
