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
    /// Bootstraps the 2120 Island Archipelago Battlefield:
    /// Deep Ocean + 6 Futuristic Islands (with beaches, concrete seawalls, glass bio-domes & 2120 holo-billboards),
    /// 4 Destructible Sea-Bridges, Offshore & Island Alloy Deposits,
    /// Fixed Player Spawn Island, and Random Breed Outbreak Origin with guaranteed Minimum Safe Distance (>= 95m)!
    /// </summary>
    public class BattlefieldBootstrap : MonoBehaviour
    {
        private readonly struct IslandSpec
        {
            public readonly string Name;
            public readonly Vector3 Center;
            public readonly Vector2 Size;
            public readonly bool CanSpawnOutbreak;
            public readonly int Civilians;

            public IslandSpec(string name, Vector3 center, Vector2 size, bool canSpawnOutbreak, int civilians)
            {
                Name = name;
                Center = center;
                Size = size;
                CanSpawnOutbreak = canSpawnOutbreak;
                Civilians = civilians;
            }
        }

        private static readonly IslandSpec[] Islands =
        {
            // Fixed Safe Player Spawn Island (Southwest)
            new IslandSpec("Kommando-Halbinsel", new Vector3(-68f, 0f, -54f), new Vector2(54f, 52f), false, 0),
            // Central 2120 Metropolis Island
            new IslandSpec("Neo-Zentrum 2120", new Vector3(-12f, 0f, -6f), new Vector2(46f, 44f), false, 120),
            // North Harbor Island
            new IslandSpec("Nord-Hafen Arkologie", new Vector3(-56f, 0f, 52f), new Vector2(46f, 42f), true, 90),
            // South Bio-Dome Island
            new IslandSpec("Süd-Hygiene-Park", new Vector3(42f, 0f, -56f), new Vector2(46f, 42f), true, 85),
            // Northeast Quarantine Island
            new IslandSpec("Ost-Quarantäne-Ring", new Vector3(54f, 0f, 46f), new Vector2(48f, 44f), true, 95),
            // Far-East Isolated Atoll (reachable only by Ships / Hover / Air!)
            new IslandSpec("Solaris-Außenatoll", new Vector3(76f, 0f, -4f), new Vector2(30f, 30f), true, 50)
        };

        private void Awake()
        {
            BuildCoreManagers();
            BuildArchipelagoTerrain();
            BuildSeaBridges();
            BuildCityDistrictsAnd2120Props();
            BuildAlloyDeposits();
            SpawnRandomBreedOutbreak();

            // Pre-spawn default faction preview for the live Title Screen (re-applied when player picks Faction!)
            MatchSimulation.Instance.SpawnFactionStartingForces(FactionDefinitions.Current);

            // Aim Title camera directly at the live erupting Breed Outbreak Island!
            if (OriginHive.Primary != null && StrategicCameraController.Instance != null)
            {
                StrategicCameraController.Instance.FocusOn(OriginHive.Primary.transform.position, 56f);
            }
        }

        private void BuildCoreManagers()
        {
            gameObject.AddComponent<GameLoop>();
            var sim = gameObject.AddComponent<MatchSimulation>();
            sim.PlayerSpawnPoint = Islands[0].Center;

            var evo = gameObject.AddComponent<ZombieEvolutionManager>();
            var horde = gameObject.AddComponent<ZombieHordeManager>();
            sim.AttachZombieSystems(evo, horde);

            gameObject.AddComponent<SynthAudioManager>();
            gameObject.AddComponent<CombatVfxManager>();
            gameObject.AddComponent<RtsPlayerController>();

            var camCtrl = gameObject.AddComponent<StrategicCameraController>();
            camCtrl.mapMin = new Vector2(-104f, -104f);
            camCtrl.mapMax = new Vector2(104f, 104f);
            camCtrl.InitializeRig(Camera.main);

            gameObject.AddComponent<GameHudController>();
        }

        private void BuildArchipelagoTerrain()
        {
            var envRoot = new GameObject("Archipelago2120").transform;
            envRoot.SetParent(transform, false);

            var oceanDeepMat = MaterialLibrary.GetLit("OceanDeep", Palette.OceanDeep, 0.78f, 0.18f);
            var shallowMat = MaterialLibrary.GetLit("OceanShallow", Palette.OceanShallow, 0.72f, 0.12f);
            var beachMat = MaterialLibrary.GetLit("BeachSand", Palette.BeachSand, 0.15f, 0.02f);
            var urbanMat = MaterialLibrary.GetLit("GroundUrban", Palette.GroundUrban, 0.18f, 0.06f);
            var seawallMat = MaterialLibrary.GetLit("Seawall", Palette.BuildingRoof, 0.25f, 0.2f);
            var parkMat = MaterialLibrary.GetLit("CityPark", Palette.GroundPark, 0.2f, 0f);

            // Expansive Deep Ocean floor
            Block("DeepOcean", envRoot, new Vector3(0f, -1.15f, 0f), new Vector3(260f, 0.6f, 260f), oceanDeepMat);

            var grid = MatchSimulation.Instance.MapGrid;

            // Build each of the 6 islands with layered shallow shelf, beach/seawall & urban deck
            for (int i = 0; i < Islands.Length; i++)
            {
                var isl = Islands[i];
                float hw = isl.Size.x * 0.5f;
                float hd = isl.Size.y * 0.5f;

                // Shallow turquoise reef shelf
                Block($"Shelf_{i}", envRoot, new Vector3(isl.Center.x, -0.92f, isl.Center.z), new Vector3(isl.Size.x + 12f, 0.4f, isl.Size.y + 12f), shallowMat);
                // Sandy beach / concrete seawall rim
                Block($"Rim_{i}", envRoot, new Vector3(isl.Center.x, -0.58f, isl.Center.z), new Vector3(isl.Size.x + 3.5f, 0.8f, isl.Size.y + 3.5f), i == 0 ? seawallMat : beachMat);
                // Main walkable island urban plateau
                Block($"Island_{i}", envRoot, new Vector3(isl.Center.x, -0.35f, isl.Center.z), new Vector3(isl.Size.x, 0.75f, isl.Size.y), urbanMat);
                // Green park patch on each island
                Block($"Park_{i}", envRoot, new Vector3(isl.Center.x - hw * 0.28f, 0.04f, isl.Center.z + hd * 0.22f), new Vector3(isl.Size.x * 0.26f, 0.06f, isl.Size.y * 0.24f), parkMat);

                grid.SetRectTerrain(isl.Center.x - hw, isl.Center.x + hw, isl.Center.z - hd, isl.Center.z + hd, CellTerrain.Land);
            }
        }

        private void BuildSeaBridges()
        {
            var sim = MatchSimulation.Instance;
            // 4 Strategic Destructible Sea-Bridges connecting the islands!
            (string name, Vector3 pos, float wx, float lz)[] specs =
            {
                ("West-See-Brücke (Spawn ↔ Zentrum)", new Vector3(-39f, 0f, -28f), 26f, 10f),
                ("Nord-Hafen-Brücke (Zentrum ↔ Nord)", new Vector3(-34f, 0f, 24f), 11f, 28f),
                ("Süd-Arkologie-Brücke (Zentrum ↔ Süd)", new Vector3(16f, 0f, -32f), 26f, 10f),
                ("Ost-Quarantäne-Brücke (Zentrum ↔ Ost)", new Vector3(22f, 0f, 22f), 32f, 10f)
            };

            for (int i = 0; i < specs.Length; i++)
            {
                var go = new GameObject($"SeaBridge_{i}");
                go.transform.SetParent(transform, false);
                var b = go.AddComponent<BridgeStructure>();
                b.Initialize(i + 1, specs[i].name, specs[i].pos, specs[i].wx, specs[i].lz);
                sim.RegisterBridge(b);
            }
        }

        private void BuildCityDistrictsAnd2120Props()
        {
            var sim = MatchSimulation.Instance;
            var glassDomeMat = MaterialLibrary.GetUnlit("BioDomeGlass", Palette.WithAlpha(Palette.BuildingGlass, 0.16f), transparent: true);
            var holoMat = MaterialLibrary.GetLit("HoloSign2120", Palette.BuildingGlass, 0.6f, 0.1f, Palette.BuildingGlass, 2.2f);

            for (int i = 1; i < Islands.Length; i++)
            {
                var isl = Islands[i];
                var go = new GameObject($"CityDistrict_{i}");
                go.transform.SetParent(transform, false);
                var d = go.AddComponent<CityDistrict>();
                d.Initialize(i, isl.Name, isl.Center, isl.Civilians, 2120 + i * 53);
                sim.RegisterDistrict(d);

                // Playful 2120 futuristic glass Bio-Dome & floating Holo-Billboard next to each island city!
                var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(dome.GetComponent<Collider>());
                dome.name = $"BioDome_{i}";
                dome.transform.SetParent(go.transform, false);
                dome.transform.localPosition = new Vector3(-11f, 0.2f, 10f);
                dome.transform.localScale = new Vector3(9.5f, 6.2f, 9.5f);
                dome.GetComponent<Renderer>().sharedMaterial = glassDomeMat;

                var holo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(holo.GetComponent<Collider>());
                holo.name = $"HoloBillboard_{i}";
                holo.transform.SetParent(go.transform, false);
                holo.transform.localPosition = new Vector3(11f, 8.5f, -9f);
                holo.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
                holo.transform.localScale = new Vector3(5.6f, 2.4f, 0.25f);
                holo.GetComponent<Renderer>().sharedMaterial = holoMat;
            }
        }

        private void BuildAlloyDeposits()
        {
            var sim = MatchSimulation.Instance;
            Vector3[] positions =
            {
                // Home island safe nodes
                new Vector3(-84f, 0f, -66f),
                new Vector3(-52f, 0f, -68f),
                // Offshore Sea Alloy Platforms (defend with Ships!)
                new Vector3(-76f, 0f, -8f),
                new Vector3(4f, 0f, 58f),
                new Vector3(-10f, 0f, -72f),
                // Island city resource nodes
                new Vector3(-24f, 0f, -18f),
                new Vector3(-68f, 0f, 64f),
                new Vector3(52f, 0f, -66f),
                new Vector3(66f, 0f, 56f),
                new Vector3(82f, 0f, -12f)
            };

            for (int i = 0; i < positions.Length; i++)
            {
                var go = new GameObject($"AlloyDeposit_{i}");
                go.transform.SetParent(transform, false);
                var dep = go.AddComponent<AlloyDeposit>();
                dep.Initialize(i + 1, positions[i]);
                sim.AlloyDeposits.Add(dep);
            }
        }

        private void SpawnRandomBreedOutbreak()
        {
            var sim = MatchSimulation.Instance;
            Vector3 playerSpawn = sim.PlayerSpawnPoint;

            // Collect candidate islands with guaranteed Minimum Safe Distance >= 95m from Player Spawn!
            var candidates = new List<IslandSpec>();
            for (int i = 0; i < Islands.Length; i++)
            {
                if (!Islands[i].CanSpawnOutbreak) continue;
                if (Vector3.Distance(Islands[i].Center, playerSpawn) >= 95f)
                    candidates.Add(Islands[i]);
            }

            var chosen = candidates.Count > 0
                ? candidates[Random.Range(0, candidates.Count)]
                : Islands[4];

            sim.OutbreakIslandName = chosen.Name;

            // Primary Origin Hive on the randomly chosen distant island
            var primaryGo = new GameObject("PrimaryOriginHive");
            primaryGo.transform.SetParent(transform, false);
            var primary = primaryGo.AddComponent<OriginHive>();
            primary.Initialize(chosen.Center + new Vector3(8f, 0f, 8f), maxHp: 5000f, isPrimary: true);
            sim.RegisterHive(primary);

            // 2 Forward Spore Nests flanking the outbreak zone
            Vector3[] offsets = { new Vector3(-11f, 0f, 10f), new Vector3(10f, 0f, -11f) };
            for (int i = 0; i < offsets.Length; i++)
            {
                var go = new GameObject($"SporeNest_{i}");
                go.transform.SetParent(transform, false);
                var nest = go.AddComponent<OriginHive>();
                nest.Initialize(chosen.Center + offsets[i], maxHp: 1500f, isPrimary: false);
                sim.RegisterHive(nest);
            }

            // Seed initial erupting Breed zombies on the outbreak island (also visible live on the Start Screen!)
            for (int i = 0; i < 12; i++)
            {
                Vector3 zPos = chosen.Center + new Vector3(Random.Range(-14f, 14f), 0f, Random.Range(-14f, 14f));
                sim.HordeManager.SpawnZombie(i % 4 == 0 ? ZombieKind.Brute : (i % 2 == 0 ? ZombieKind.Runner : ZombieKind.Walker), zPos, sim.EvolutionManager);
            }
        }

        private static void Block(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
