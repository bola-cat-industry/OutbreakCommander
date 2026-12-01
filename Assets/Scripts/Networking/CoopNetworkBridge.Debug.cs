using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using OutbreakCommander.Audio;
using OutbreakCommander.Core;
using OutbreakCommander.Gameplay;
using OutbreakCommander.Units;
using OutbreakCommander.VFX;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.Networking
{
    /// <summary>Diagnose mit Startoption -netdebug: Zustandslog und automatischer Befehls-Selbsttest.</summary>
    public partial class CoopNetworkBridge
    {
        private static readonly bool NetDebug = Array.IndexOf(Environment.GetCommandLineArgs(), "-netdebug") >= 0;
        private float _netDebugTimer;
        private int _netSelfTestStep;
        private Vector3 _netSelfTestStartPos;

        /// <summary>Mit "-netdebug" alle 5 s den synchronisierten Zustand ins Log schreiben (Player.log).</summary>
        private void LogNetDebug()
        {
            if (!NetDebug || !IsSpawned || MatchSimulation.Instance == null) return;
            _netDebugTimer -= Time.unscaledDeltaTime;
            if (_netDebugTimer > 0f) return;
            _netDebugTimer = 5f;

            var sim = MatchSimulation.Instance;
            var sb = new System.Text.StringBuilder();
            sb.Append(IsServer ? "[NetDebug HOST]" : "[NetDebug CLIENT]");
            sb.Append($" state={GameLoop.Instance?.State} localPid={MatchSimulation.LocalPlayerId} players={sim.ActivePlayerCount} slots={LobbySlots.Count} units={sim.Units.Count}");
            for (int pid = 0; pid < sim.ActivePlayerCount; pid++)
            {
                var c = sim.Commanders[pid];
                var e = sim.Economies[pid];
                sb.Append($" | P{pid}: ACU={(c != null && c.IsAlive ? c.UnitId.ToString() : "-")} Masse={e.MassStored:0}/{e.MassCapacity:0} (+{e.MassIncome:0.0}) Energie={e.EnergyStored:0}/{e.EnergyCapacity:0} (+{e.EnergyIncome:0.0})");
            }
            sb.Append($" | Zombies={sim.HordeManager?.ActiveZombies.Count ?? 0}");
            int beams = 0, lines = 0, progress = 0, queued = 0;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null) continue;
                if (u.IsNanoBeamVisible) beams++;
                if (u.IsOrderLineVisible) lines++;
                if (u.TryGetActiveProgress(1f, out _, out _, out _)) progress++;
                queued += u.ProductionQueue.Count;
            }
            sb.Append($" | Strahlen={beams} Linien={lines} Fortschritt={progress} FabrikAufträge={queued}");
            int plannedHidden = 0, plannedOwn = 0;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u == null || !u.IsPlanned) continue;
                if (u.IsVisibleToLocalPlayer) plannedOwn++; else plannedHidden++;
            }
            int wrecks = 0, depleted = 0;
            for (int i = 0; i < sim.Reclaimables.Count; i++)
            {
                var p = sim.Reclaimables[i];
                if (p == null) continue;
                if (p.Kind == OutbreakCommander.World.ReclaimKind.Wreckage) wrecks++;
                else if (p.IsDepleted) depleted++;
            }
            int mine = 0;
            for (int i = 0; i < sim.Units.Count; i++) if (sim.Units[i] != null && sim.Units[i].PlayerId == MatchSimulation.LocalPlayerId) mine++;
            sb.Append($" | eigeneEinheiten={mine} Bedrohung={OutbreakCommander.Zombies.ZombieHordeManager.ThreatLevel} Mutationen={sim.EvolutionManager?.ActiveEvolutions.Count ?? 0}");
            sb.Append($" | Breed-Gebäude={sim.BreedStructures.Count} Wracks={wrecks} abgebaut={depleted} Raketen={StrategicMissileManager.Instance?.ActiveMissileCount ?? 0} Musik={OutbreakCommander.Audio.SynthAudioManager.Instance?.CurrentTrackName}");
            sb.Append($" | Baupläne eigen={plannedOwn} fremd(versteckt)={plannedHidden} Geschosse={OutbreakCommander.VFX.ProjectileVfx.SpawnedTotal} Teamfarben={UnitActor.ShowTeamColors} Stufe={DifficultySettings.Current.Name}");
            Debug.Log(sb.ToString());

            RunClientSelfTest(sim);
        }

        /// <summary>
        /// Nur mit "-netdebug" auf einem Client: prüft den Befehlsweg Client → Host einmal automatisch.
        /// Schickt einen Bewegungsbefehl für den eigenen ACU und meldet 10 s später, ob der Host ihn
        /// ausgeführt hat (die Position kommt per Snapshot zurück). Danach ein Screenshot ins Log-Verzeichnis.
        /// </summary>
        private void RunClientSelfTest(MatchSimulation sim)
        {
            if (IsServer || GameLoop.Instance == null || GameLoop.Instance.State != GameState.Playing) return;
            var acu = sim.LocalCommander;
            if (acu == null || !acu.IsAlive) return;

            if (_netSelfTestStep == 0)
            {
                _netSelfTestStartPos = acu.transform.position;
                sim.SubmitLocalCommand(new GameCommand
                {
                    Type = CommandType.MoveUnits,
                    TargetIds = new[] { acu.UnitId },
                    WorldPosition = _netSelfTestStartPos + new Vector3(18f, 0f, 18f),
                    FormationRight = Vector3.right
                });
                Debug.Log($"[NetDebug CLIENT] Selbsttest: Bewegungsbefehl für ACU {acu.UnitId} an den Host gesendet.");
                _netSelfTestStep = 1;
            }
            else if (_netSelfTestStep == 1)
            {
                _netSelfTestStep = 2; // 5 s Laufzeit abwarten
            }
            else if (_netSelfTestStep == 2)
            {
                float moved = Vector3.Distance(_netSelfTestStartPos, acu.transform.position);
                Debug.Log(moved > 3f
                    ? $"[NetDebug CLIENT] Selbsttest OK: ACU hat sich {moved:0.0} m bewegt (Befehl vom Host ausgeführt)."
                    : $"[NetDebug CLIENT] Selbsttest FEHLGESCHLAGEN: ACU nur {moved:0.0} m bewegt.");
                string shot = Path.Combine(Path.GetDirectoryName(Application.consoleLogPath) ?? Application.persistentDataPath, "coop-client.png");
                ScreenCapture.CaptureScreenshot(shot);
                Debug.Log($"[NetDebug CLIENT] Screenshot: {shot}");
                _netSelfTestStep = 3;
            }
        }
    }
}
