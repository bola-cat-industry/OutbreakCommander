using System;
using System.Collections.Generic;
using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;
using OutbreakCommander.Economy;
using OutbreakCommander.Units;
using OutbreakCommander.VFX;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Authentic Supreme Commander 2120 Simulation:
    /// - Start with T1 ACU Commander only (builds T1 structures)
    /// - Individual Factory Upgrades (T1 -> T2 -> T3) unlocking T1/T2/T3 Engineers & Units
    /// - T3 Engineers & T3-upgraded ACU build T4 Experimentals directly on terrain
    /// - ACU Self-Upgrades (Engineering Suite T2/T3, Heavy Weapon, Personal Shield)
    /// - True Build Power (NO self-building blueprints without an ACU/Engineer beaming!) + Assist + Reclaim
    /// - Mass & Energy Storages, Adjacency Bonuses (+50% Mass with 4 storages!), and real Energy Stall!
    /// </summary>
    public partial class MatchSimulation : MonoBehaviour
    {
        public static MatchSimulation Instance { get; private set; }

        public const int MaxCoopPlayers = 4;
        public static int LocalPlayerId { get; set; } = 0;

        public CommandBus CommandBus { get; private set; }
        public MapGrid MapGrid { get; private set; }
        public PlayerEconomy[] Economies { get; private set; }
        public readonly FactionId[] PlayerFactions = new FactionId[MaxCoopPlayers];
        public readonly UnitActor[] Commanders = new UnitActor[MaxCoopPlayers];
        public int ActivePlayerCount { get; private set; } = 1;
        public bool IsNetworkClientOnly { get; set; }

        public PlayerEconomy LocalEconomy => Economies[Mathf.Clamp(LocalPlayerId, 0, MaxCoopPlayers - 1)];
        public FactionConfig LocalFaction => GetPlayerFaction(LocalPlayerId);
        public UnitActor LocalCommander => Commanders[Mathf.Clamp(LocalPlayerId, 0, MaxCoopPlayers - 1)];

        // Overcharge-Abklingzeit je Spieler (der Host darf Gäste nicht mitblockieren)
        private readonly float[] _overchargeCooldowns = new float[MaxCoopPlayers];
        public float OverchargeCooldown => _overchargeCooldowns[Mathf.Clamp(LocalPlayerId, 0, MaxCoopPlayers - 1)];
        public string OutbreakIslandName { get; set; } = "Unbekannte Insel";
        public Vector3 PlayerSpawnPoint { get; set; } = new Vector3(-185f, 8.6f, -165f);

        public readonly List<UnitActor> Units = new List<UnitActor>();
        /// <summary>Schnelle Suche nach UnitId (Netzwerk-Snapshots fragen das für jede Einheit 12× pro Sekunde ab).</summary>
        private readonly Dictionary<int, UnitActor> _unitsById = new Dictionary<int, UnitActor>();
        public readonly List<BridgeStructure> Bridges = new List<BridgeStructure>();
        public readonly List<AlloyDeposit> AlloyDeposits = new List<AlloyDeposit>();
        public readonly List<CityDistrict> Districts = new List<CityDistrict>();
        public readonly List<OriginHive> Hives = new List<OriginHive>();
        public readonly List<ReclaimableProp> Reclaimables = new List<ReclaimableProp>();

        public ZombieEvolutionManager EvolutionManager { get; private set; }
        public ZombieHordeManager HordeManager { get; private set; }
        public CivilianCrowdManager CivilianCrowd { get; private set; }

        private int _nextUnitId = 1;
        private float _flowRefreshTimer;
        private float _titleDemoTimer;
        private float _clientAdjacencyTimer;
        private bool _clientPendingInitialSelect;

        /// <summary>Großes Banner oben – nur für neue Breed-Evolutionen.</summary>
        public event Action<string, Color> MilestoneAnnouncement;
        /// <summary>Kleine Hinweiszeile für den lokalen Spieler.</summary>
        public event Action<string, Color> Notice;
        /// <summary>Hinweis für alle Spieler (der Host leitet ihn an die Clients weiter).</summary>
        public event Action<string, Color> GlobalNotice;
        /// <summary>Hinweis für einen bestimmten Spieler, der nicht lokal ist (Host → dieser Client).</summary>
        public event Action<int, string, Color> RemotePlayerNotice;
        /// <summary>Großes Banner für alle (Breed-Warnungen); der Host leitet es an die Clients weiter.</summary>
        public event Action<string, Color> GlobalBanner;
        /// <summary>Sprachansage für alle (z. B. "nuke_detected").</summary>
        public event Action<string> VoiceToAll;
        public event Action<string> CommanderRadioQuote;
        public event Action<GameCommand> NetworkCommandSubmitted;

        /// <summary>Startplatz je Spieler (Index in <see cref="StartLocations.All"/>).</summary>
        public readonly int[] PlayerStartSpots = new int[MaxCoopPlayers];

        private void Awake()
        {
            Instance = this;
            LocalPlayerId = 0;
            ActivePlayerCount = 1;
            IsNetworkClientOnly = false;
            for (int i = 0; i < MaxCoopPlayers; i++)
            {
                PlayerFactions[i] = FactionDefinitions.SelectedFaction;
                PlayerStartSpots[i] = StartLocations.Clamp(i);
            }
            PlayerStartSpots[0] = StartLocations.Clamp(StartLocations.SelectedIndex);

            UnitActor.DeathExplosion -= HandleDeathExplosion;
            UnitActor.DeathExplosion += HandleDeathExplosion;
            UnitActor.AutoReclaimFinder = FindNearestReclaimableInArea;
            UnitActor.BomberTargetFinder = (pos, range) =>
            {
                // Nebel: Bomber suchen sich nur gesichtete oder per Radar erfasste Ziele
                var z = HordeManager?.FindNearestZombie(pos, range, WeaponTargetMask.GroundAndWater, MapGrid,
                    FogOfWar.Active ? FogOfWar.IsDetected : (System.Func<Vector3, bool>)null);
                return z != null ? z.Position : (Vector3?)null;
            };

            CommandBus = new CommandBus();
            CommandBus.CommandExecuted += ExecuteCommand;

            Economies = new PlayerEconomy[MaxCoopPlayers];
            for (int i = 0; i < MaxCoopPlayers; i++)
                Economies[i] = new PlayerEconomy(i);

            // 1000m x 1000m 3D Continental World (250 x 250 cells at 4m)
            MapGrid = new MapGrid(250, 250, 4f, TerrainBuilder2120.WaterLevel);
        }

        private void OnDestroy()
        {
            UnitActor.DeathExplosion -= HandleDeathExplosion;
            if (Instance == this) Instance = null;
        }

        public FactionConfig GetPlayerFaction(int playerId)
        {
            int idx = Mathf.Clamp(playerId, 0, MaxCoopPlayers - 1);
            return FactionDefinitions.Get(PlayerFactions[idx]);
        }

        public Vector3 GetPlayerSpawnPoint(int playerId)
        {
            int idx = Mathf.Clamp(playerId, 0, MaxCoopPlayers - 1);
            Vector2 p = StartLocations.Get(PlayerStartSpots[idx]).Position;
            return new Vector3(p.x, MapGrid.SampleSurfaceY(new Vector3(p.x, 0f, p.y), false), p.y);
        }

        public void SubmitLocalCommand(GameCommand cmd)
        {
            cmd.PlayerId = LocalPlayerId;
            if (IsNetworkClientOnly)
                NetworkCommandSubmitted?.Invoke(cmd);
            else
                CommandBus.Submit(cmd);
        }

        public void AttachZombieSystems(ZombieEvolutionManager evo, ZombieHordeManager horde, CivilianCrowdManager crowd = null)
        {
            EvolutionManager = evo;
            HordeManager = horde;
            CivilianCrowd = crowd;
            EvolutionManager.Initialize();
            EvolutionManager.EvolutionTriggered += OnEvolutionTriggered;
            EvolutionManager.EvolutionWarning += OnEvolutionWarning;
        }

        public void RegisterBridge(BridgeStructure bridge)
        {
            Bridges.Add(bridge);
            bridge.BridgeStateChanged += OnBridgeStateChanged;
            ApplyBridgeTerrain(bridge);
        }

        public void RegisterDistrict(CityDistrict district)
        {
            Districts.Add(district);
            district.CiviliansInfected += OnCiviliansInfected;
            district.DistrictEvacuated += OnDistrictEvacuated;
            district.DistrictRecaptured += OnDistrictRecaptured;
            CivilianCrowd?.SpawnCitizensForDistrict(district, MapGrid, 14);
        }

        public void RegisterHive(OriginHive hive)
        {
            Hives.Add(hive);
            hive.HiveDestroyed += OnHiveDestroyed;
        }

        public int TotalCiviliansAlive
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < Districts.Count; i++) sum += Districts[i].CiviliansAlive;
                return sum;
            }
        }

        public int TotalCiviliansMax
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < Districts.Count; i++) sum += Districts[i].MaxCivilians;
                return sum;
            }
        }

        public void BannerToAll(string msg, Color col)
        {
            MilestoneAnnouncement?.Invoke(msg, col);
            GlobalBanner?.Invoke(msg, col);
        }

        public void ShowReceivedBanner(string msg, Color col) => MilestoneAnnouncement?.Invoke(msg, col);

        public void PlayVoiceToAll(string voiceId)
        {
            SynthAudioManager.Instance?.PlayVoice(voiceId);
            VoiceToAll?.Invoke(voiceId);
        }

        /// <summary>Vom Host empfangener Hinweis (Client).</summary>
        public void ShowReceivedNotice(string msg, Color col) => Notice?.Invoke(msg, col);

        /// <summary>Hinweis an alle Spieler.</summary>
        public void AnnounceToAll(string msg, Color col)
        {
            Notice?.Invoke(msg, col);
            GlobalNotice?.Invoke(msg, col);
        }

        /// <summary>Rückmeldung an den Spieler, der einen Befehl gegeben hat (z. B. „Hier nicht baubar“).</summary>
        public void NotifyPlayer(int playerId, string msg, Color col)
        {
            if (playerId == LocalPlayerId) Notice?.Invoke(msg, col);
            else RemotePlayerNotice?.Invoke(playerId, msg, col);
        }

        private void Update()
        {
            var loop = GameLoop.Instance;
            if (loop == null) return;

            if (loop.State == GameState.Title)
            {
                _titleDemoTimer -= Time.unscaledDeltaTime;
                if (_titleDemoTimer <= 0f && OriginHive.Primary != null)
                {
                    _titleDemoTimer = 0.75f;
                    Vector3 p = OriginHive.Primary.transform.position + new Vector3(UnityEngine.Random.Range(-18f, 18f), 2f, UnityEngine.Random.Range(-18f, 18f));
                    CombatVfxManager.Instance?.SpawnBurst(p, UnityEngine.Random.value > 0.45f ? Palette.HiveCore : Palette.ZombieMutant, 8, 10f, 1.1f);
                }
                return;
            }

            if (!loop.IsSimulating) return;

            float dt = Time.deltaTime;
            for (int p = 0; p < _overchargeCooldowns.Length; p++)
                if (_overchargeCooldowns[p] > 0f) _overchargeCooldowns[p] = Mathf.Max(0f, _overchargeCooldowns[p] - dt);

            ApplyEvolutionGlobals();

            if (IsNetworkClientOnly)
            {
                for (int i = 0; i < Units.Count; i++)
                    Units[i]?.TickClientVisuals();
                // Nachbarschaftsboni nur für die Anzeige (z. B. „+60 % Rate“) auch auf dem Client berechnen
                _clientAdjacencyTimer -= dt;
                if (_clientAdjacencyTimer <= 0f)
                {
                    _clientAdjacencyTimer = 0.5f;
                    ComputeAdjacencyBonuses();
                }
                HordeManager?.TickClientVisuals(dt);
                StrategicMissileManager.Instance?.TickVisualOnly(dt);
                CivilianCrowd?.TickCitizens(dt, MapGrid, HordeManager?.ActiveZombies, Units, HordeManager, EvolutionManager);
                SelectClientCommanderIfPending();
                return;
            }

            CommandBus.ProcessPending();
            ObstacleMap.Rebuild(this);
            TickEconomyAndUnits(dt);
            SeparateGroundUnits(dt);
            TickProjectiles(dt);
            PruneDepletedWrecks(dt);

            EvolutionManager?.TickEvolution(dt);
            TickCityControl(dt);
            TickBreed(dt);
            TickHiveFortress(dt);
            TickSurprises(dt);
            TickTactical(dt);
            TickOrphanPlans(dt);
            HordeManager?.TickHorde(dt, MapGrid, EvolutionManager, Hives, Units, Districts);
            CivilianCrowd?.TickCitizens(dt, MapGrid, HordeManager?.ActiveZombies, Units, HordeManager, EvolutionManager);
            StrategicMissileManager.Instance?.TickStrategicMissiles(dt, this);

            _flowRefreshTimer -= dt;
            if (_flowRefreshTimer <= 0f)
            {
                _flowRefreshTimer = 5.0f;
                RebuildZombieFlowFields();
            }

            CheckEndConditions();
        }

        private readonly List<Vector3> _snapTemp = new List<Vector3>(16);
    }
}
