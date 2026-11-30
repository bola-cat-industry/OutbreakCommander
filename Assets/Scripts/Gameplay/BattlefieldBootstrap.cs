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
    /// Bootstraps the complete Outbreak Commander 3D Battlefield on scene startup:
    /// Western Military & City Zone, Central River with 3 Destructible Bridges,
    /// Eastern Outbreak Zone with Origin Hive & 2 Spore Nests, 10 Fixed Alloy Extraction Nodes,
    /// 5 Living City Sectors with Civilians, Starting ACU Commander, Base Power/Alloy/Factory & Defense Squad.
    /// </summary>
    public class BattlefieldBootstrap : MonoBehaviour
    {
        private void Awake()
        {
            BuildCoreManagers();
            BuildTerrainAndRiver();
            BuildBridges();
            BuildCityDistricts();
            BuildAlloyDeposits();
            BuildHives();
            SpawnStartingForces();

            MatchSimulation.Instance.RebuildZombieFlowFields();
        }

        private void BuildCoreManagers()
        {
            var loop = gameObject.AddComponent<GameLoop>();
            var sim = gameObject.AddComponent<MatchSimulation>();
            var evo = gameObject.AddComponent<ZombieEvolutionManager>();
            var horde = gameObject.AddComponent<ZombieHordeManager>();
            sim.AttachZombieSystems(evo, horde);

            gameObject.AddComponent<SynthAudioManager>();
            gameObject.AddComponent<CombatVfxManager>();
            gameObject.AddComponent<RtsPlayerController>();

            var camCtrl = gameObject.AddComponent<StrategicCameraController>();
            camCtrl.InitializeRig(Camera.main);

            gameObject.AddComponent<GameHudController>();
        }

        private void BuildTerrainAndRiver()
        {
            var envRoot = new GameObject("BattlefieldTerrain").transform;
            envRoot.SetParent(transform, false);

            var urbanMat = MaterialLibrary.GetLit("GroundUrban", Palette.GroundUrban, 0.16f, 0.05f);
            var eastMat = MaterialLibrary.GetLit("GroundInfectedZone", Palette.ShadowDeep, 0.15f, 0.05f);
            var roadMat = MaterialLibrary.GetLit("RoadAsphalt", Palette.GroundRoad, 0.22f, 0.05f);
            var parkMat = MaterialLibrary.GetLit("CityPark", Palette.GroundPark, 0.18f, 0f);
            var riverMat = MaterialLibrary.GetLit("RiverWater", Palette.RiverWater, 0.72f, 0.15f);

            // West City & Defense Sector (-96 .. -8)
            Block("WestGround", envRoot, new Vector3(-52f, -0.5f, 0f), new Vector3(88f, 1f, 192f), urbanMat);

            // East Outbreak & Hive Sector (+8 .. +96)
            Block("EastGround", envRoot, new Vector3(52f, -0.5f, 0f), new Vector3(88f, 1f, 192f), eastMat);

            // Central River Channel (-8 .. +8)
            Block("CentralRiver", envRoot, new Vector3(0f, -0.72f, 0f), new Vector3(18f, 0.55f, 192f), riverMat);

            // Riverbank concrete embankments
            Block("WestBank", envRoot, new Vector3(-8.5f, -0.15f, 0f), new Vector3(1.4f, 0.9f, 192f), MaterialLibrary.GetLit("BankWall", Palette.BuildingRoof, 0.2f, 0.15f));
            Block("EastBank", envRoot, new Vector3(8.5f, -0.15f, 0f), new Vector3(1.4f, 0.9f, 192f), MaterialLibrary.GetLit("BankWall", Palette.BuildingRoof, 0.2f, 0.15f));

            // 3 East-West Highway Arteries leading across the 3 bridges
            float[] bridgeZs = { 46f, 0f, -46f };
            for (int i = 0; i < bridgeZs.Length; i++)
            {
                Block($"HighwayW_{i}", envRoot, new Vector3(-48f, 0.03f, bridgeZs[i]), new Vector3(78f, 0.08f, 7.5f), roadMat);
                Block($"HighwayE_{i}", envRoot, new Vector3(48f, 0.03f, bridgeZs[i]), new Vector3(78f, 0.08f, 7.5f), roadMat);
            }

            // North-South City Boulevard
            Block("CityBoulevard", envRoot, new Vector3(-34f, 0.035f, 0f), new Vector3(7f, 0.08f, 132f), roadMat);

            // Urban Park greenspaces
            Block("CentralPark", envRoot, new Vector3(-56f, 0.025f, 22f), new Vector3(18f, 0.06f, 14f), parkMat);
            Block("SouthPark", envRoot, new Vector3(-56f, 0.025f, -24f), new Vector3(18f, 0.06f, 14f), parkMat);

            // Mark River impassable in MapGrid (bridges override their spans to BridgeIntact!)
            MatchSimulation.Instance.MapGrid.SetRectTerrain(-8.5f, 8.5f, -96f, 96f, CellTerrain.River);
        }

        private void BuildBridges()
        {
            var sim = MatchSimulation.Instance;
            (string name, float z)[] specs =
            {
                ("North Steel Bridge", 46f),
                ("Central Metro Bridge", 0f),
                ("South Harbor Bridge", -46f)
            };

            for (int i = 0; i < specs.Length; i++)
            {
                var go = new GameObject($"Bridge_{i}");
                go.transform.SetParent(transform, false);
                var b = go.AddComponent<BridgeStructure>();
                b.Initialize(i + 1, specs[i].name, new Vector3(0f, 0f, specs[i].z), widthX: 19f, lengthZ: 9.5f);
                sim.RegisterBridge(b);
            }
        }

        private void BuildCityDistricts()
        {
            var sim = MatchSimulation.Instance;
            (string name, Vector3 pos, int civs)[] specs =
            {
                ("North Residential Sector", new Vector3(-24f, 0f, 32f), 90),
                ("Central Medical Plaza", new Vector3(-22f, 0f, -14f), 110),
                ("South Harbor Block", new Vector3(-24f, 0f, -58f), 80),
                ("Citadel Civic Core", new Vector3(-48f, 0f, 10f), 85),
                ("West Power District", new Vector3(-48f, 0f, -34f), 55)
            };

            for (int i = 0; i < specs.Length; i++)
            {
                var go = new GameObject($"CityDistrict_{i}");
                go.transform.SetParent(transform, false);
                var d = go.AddComponent<CityDistrict>();
                d.Initialize(i + 1, specs[i].name, specs[i].pos, specs[i].civs, 100 + i * 37);
                sim.RegisterDistrict(d);
            }
        }

        private void BuildAlloyDeposits()
        {
            var sim = MatchSimulation.Instance;
            Vector3[] positions =
            {
                // Safe base deposits
                new Vector3(-68f, 0f, 14f),
                new Vector3(-68f, 0f, -14f),
                new Vector3(-62f, 0f, -44f),
                new Vector3(-62f, 0f, 44f),
                // Mid-city contested deposits
                new Vector3(-16f, 0f, 56f),
                new Vector3(-16f, 0f, 14f),
                new Vector3(-16f, 0f, -34f),
                // High-reward East bank deposits (across bridges!)
                new Vector3(24f, 0f, 42f),
                new Vector3(24f, 0f, 0f),
                new Vector3(24f, 0f, -42f)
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

        private void BuildHives()
        {
            var sim = MatchSimulation.Instance;

            // Primary Origin Hive (Win Condition!)
            var primaryGo = new GameObject("PrimaryOriginHive");
            primaryGo.transform.SetParent(transform, false);
            var primary = primaryGo.AddComponent<OriginHive>();
            primary.Initialize(new Vector3(66f, 0f, 0f), maxHp: 4500f, isPrimary: true);
            sim.RegisterHive(primary);

            // 2 Forward Spore Nests flanking North & South bridges
            Vector3[] forwardPos = { new Vector3(42f, 0f, 46f), new Vector3(42f, 0f, -46f) };
            for (int i = 0; i < forwardPos.Length; i++)
            {
                var go = new GameObject($"SporeNest_{i}");
                go.transform.SetParent(transform, false);
                var nest = go.AddComponent<OriginHive>();
                nest.Initialize(forwardPos[i], maxHp: 1400f, isPrimary: false);
                sim.RegisterHive(nest);
            }
        }

        private void SpawnStartingForces()
        {
            var sim = MatchSimulation.Instance;

            // Player 0 Starting ACU Commander
            sim.SpawnUnit(MatchSimulation.LocalPlayerId, UnitArchetype.Commander, new Vector3(-56f, 0f, 0f), constructed: true);

            // Starting Base Infrastructure (1 Power, 1 Alloy Extractor on Deposit 0, 1 War Factory, 2 Bridgehead Turrets)
            sim.SpawnUnit(MatchSimulation.LocalPlayerId, UnitArchetype.PowerGenerator, new Vector3(-64f, 0f, 4f), constructed: true);

            var firstDeposit = sim.AlloyDeposits[0];
            firstDeposit.IsClaimed = true;
            var mex = sim.SpawnUnit(MatchSimulation.LocalPlayerId, UnitArchetype.AlloyExtractor, firstDeposit.transform.position, constructed: true);
            mex.ClaimedDeposit = firstDeposit;

            sim.SpawnUnit(MatchSimulation.LocalPlayerId, UnitArchetype.LandFactory, new Vector3(-52f, 0f, -12f), constructed: true);
            sim.SpawnUnit(MatchSimulation.LocalPlayerId, UnitArchetype.DefenseTurret, new Vector3(-14f, 0f, 4f), constructed: true);
            sim.SpawnUnit(MatchSimulation.LocalPlayerId, UnitArchetype.DefenseTurret, new Vector3(-14f, 0f, -4f), constructed: true);

            // Starting T1 Defense Detachment near Central Bridge
            sim.SpawnUnit(MatchSimulation.LocalPlayerId, UnitArchetype.Pioneer, new Vector3(-42f, 0f, -4f), constructed: true);
            sim.SpawnUnit(MatchSimulation.LocalPlayerId, UnitArchetype.RifleSquad, new Vector3(-18f, 0f, 4f), constructed: true);
            sim.SpawnUnit(MatchSimulation.LocalPlayerId, UnitArchetype.RifleSquad, new Vector3(-18f, 0f, -4f), constructed: true);
            sim.SpawnUnit(MatchSimulation.LocalPlayerId, UnitArchetype.LightTank, new Vector3(-22f, 0f, 0f), constructed: true);

            // Seed a few initial east-shore zombies so the live battlefield feels alive right from the Title screen!
            for (int i = 0; i < 8; i++)
            {
                Vector3 zPos = new Vector3(26f + Random.Range(-5f, 12f), 0f, Random.Range(-42f, 42f));
                sim.HordeManager.SpawnZombie(i % 3 == 0 ? ZombieKind.Runner : ZombieKind.Walker, zPos, sim.EvolutionManager);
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
