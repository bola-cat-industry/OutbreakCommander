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

        /// <summary>Gemeinsamer Knoten für alles, was zur Karte gehört (Gelände, Brücken, Städte, Masse, Nester).</summary>
        private Transform _worldRoot;

        /// <summary>Wird nach jedem Kartenaufbau ausgelöst (z. B. für Kamera/HUD).</summary>
        public event System.Action WorldRebuilt;

        private void Awake()
        {
            Instance = this;
            BuildCoreManagers();
            MapLibrary.CurrentIndex = GameSettings.LastMap;
            BuildWorld();

            if (OriginHive.Primary != null && StrategicCameraController.Instance != null)
                StrategicCameraController.Instance.FocusOn(OriginHive.Primary.transform.position, 82f);
        }

        /// <summary>
        /// Karte wechseln (Titel/Lobby): alte Welt abräumen und die neue aufbauen. Deterministisch, damit Host und
        /// Clients dieselben Bäume, Masse-Punkte, Brücken und Städte (gleiche IDs) haben.
        /// </summary>
        public void LoadMap(int index)
        {
            index = Mathf.Clamp(index, 0, MapLibrary.Count - 1);
            if (index == MapLibrary.CurrentIndex && _worldRoot != null) return;
            MapLibrary.CurrentIndex = index;
            StartLocations.SelectedIndex = StartLocations.Clamp(StartLocations.SelectedIndex);

            var sim = MatchSimulation.Instance;
            sim.ClearWorldForMapChange();
            if (_worldRoot != null) Destroy(_worldRoot.gameObject);
            _worldRoot = null;
            BuildWorld();
            Debug.Log($"[Karte] {MapLibrary.Current.Name} geladen ({sim.AlloyDeposits.Count} Masse-Punkte, {sim.Bridges.Count} Brücken, {sim.Districts.Count} Städte).");
        }

        private void BuildWorld()
        {
            var sim = MatchSimulation.Instance;
            _worldRoot = new GameObject($"World_{MapLibrary.CurrentIndex}").transform;
            _worldRoot.SetParent(transform, false);

            TerrainBuilder2120.BuildArchipelagoTerrain(_worldRoot, sim.MapGrid, sim.Reclaimables);
            sim.AssignTerrainPropIds();

            for (int i = 0; i < sim.PlayerStartSpots.Length; i++)
                sim.PlayerStartSpots[i] = StartLocations.Clamp(sim.PlayerStartSpots[i]);
            sim.PlayerStartSpots[0] = StartLocations.Clamp(StartLocations.SelectedIndex);
            sim.PlayerSpawnPoint = sim.GetPlayerSpawnPoint(MatchSimulation.LocalPlayerId);

            BuildSeaBridges();
            BuildCityDistrictsAnd2120Props();
            BuildStartSettlements();
            BuildMassDeposits();
            CurrentOutbreakRegionIndex = PickOutbreakRegionIndexFor(sim.PlayerStartSpots, 1);
            SpawnBreedOutbreakByRegionIndex(CurrentOutbreakRegionIndex, spawnGuardZombies: true);

            sim.SpawnFactionStartingForces(FactionDefinitions.Current);
            WorldRebuilt?.Invoke();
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
            var map = MapLibrary.Current;
            float deckY = TerrainBuilder2120.WaterLevel + 2.0f;
            int id = 1;

            // Brücken zwischen Regionen: Ufer werden automatisch gesucht
            for (int i = 0; i < map.BridgeLinks.Length; i++)
            {
                var link = map.BridgeLinks[i];
                Vector2 cA = map.Regions[link.a].Center;
                Vector2 cB = map.Regions[link.b].Center;
                Vector2 shoreA = FindShoreAnchor(sim.MapGrid, cA, cB);
                Vector2 shoreB = FindShoreAnchor(sim.MapGrid, cB, cA);
                AddBridge(sim, id++, link.name, new Vector3(shoreA.x, deckY, shoreA.y), new Vector3(shoreB.x, deckY, shoreB.y));
            }

            // Feste Brücken-Strecken (z. B. über Flüsse)
            for (int i = 0; i < map.BridgeSegments.Length; i++)
            {
                var seg = map.BridgeSegments[i];
                AddBridge(sim, id++, seg.name, new Vector3(seg.a.x, deckY, seg.a.y), new Vector3(seg.b.x, deckY, seg.b.y));
            }
        }

        private void AddBridge(MatchSimulation sim, int id, string name, Vector3 start, Vector3 end)
        {
            var go = new GameObject($"SeaBridge_{id}");
            go.transform.SetParent(_worldRoot, false);
            var b = go.AddComponent<BridgeStructure>();
            b.Initialize(id, name, start, end, 14f);
            sim.RegisterBridge(b);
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

            for (int i = 0; i < TerrainBuilder2120.Regions.Length; i++)
            {
                var r = TerrainBuilder2120.Regions[i];
                if (r.Civilians <= 0) continue;
                float y = sim.MapGrid.SampleHeight(r.Center.x, r.Center.y);
                Vector3 pos = new Vector3(r.Center.x, y, r.Center.y);

                var go = new GameObject($"CityDistrict_{i}");
                go.transform.SetParent(_worldRoot, false);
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
                go.transform.SetParent(_worldRoot, false);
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

            // Erweiterungs-Punkte der Karte (fest oder automatisch auf Land verteilt)
            Vector2[] expansion = MapLibrary.GetExpansionDeposits(MapLibrary.Current).ToArray();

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
                go.transform.SetParent(_worldRoot, false);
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
            primaryGo.transform.SetParent(_worldRoot, false);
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
                go.transform.SetParent(_worldRoot, false);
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
