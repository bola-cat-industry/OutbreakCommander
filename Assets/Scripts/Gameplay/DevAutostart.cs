using System;
using System.Collections;
using System.IO;
using UnityEngine;
using OutbreakCommander.CameraSystem;
using OutbreakCommander.Core;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Entwickler-Startoption zum Prüfen ohne Klicken:
    ///   OutbreakCommander -autostart [-fog] [-shots ORDNER]
    /// startet ein Solo-Spiel (mit -fog im Nebel des Krieges), speichert nach einigen Sekunden je ein Bild
    /// nah und aus der strategischen Draufsicht in ORDNER und beendet das Spiel.
    /// Ohne -autostart passiert nichts.
    /// </summary>
    public class DevAutostart : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-autostart") < 0) return;
            new GameObject("DevAutostart").AddComponent<DevAutostart>();
        }

        private IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs();
            bool fog = Array.IndexOf(args, "-fog") >= 0;
            int si = Array.IndexOf(args, "-shots");
            string dir = si >= 0 && si + 1 < args.Length ? args[si + 1] : null;

            yield return new WaitForSecondsRealtime(4f);
            MatchSimulation.Instance?.SelectFactionAndDeploy(FactionDefinitions.SelectedFaction);
            FogOfWar.EnabledThisMatch = fog; // nur für dieses Match, gespeicherte Einstellung bleibt unberührt
            if (Array.IndexOf(args, "-iconsample") >= 0) SpawnIconSample();
            Debug.Log($"[DevAutostart] Solo-Start, Nebel: {fog}");

            yield return new WaitForSecondsRealtime(6f);
            if (dir != null) yield return Shot(Path.Combine(dir, "close.png"));

            StrategicCameraController.Instance?.SetZoomImmediate(175f);
            yield return new WaitForSecondsRealtime(3f);
            if (dir != null) yield return Shot(Path.Combine(dir, "strategic.png"));

            Debug.Log($"[DevAutostart] Fertig. Nebel aktiv: {FogOfWar.Active}");
            Application.Quit();
        }

        /// <summary>Reihe aus T1–T4-Einheiten und Nebengebäuden neben dem Startpunkt, um die Icons zu vergleichen.</summary>
        private static void SpawnIconSample()
        {
            var sim = MatchSimulation.Instance;
            if (sim == null) return;
            Units.UnitArchetype[] row =
            {
                Units.UnitArchetype.RifleSquad, Units.UnitArchetype.LightTank, Units.UnitArchetype.MobileArtilleryT1,
                Units.UnitArchetype.GatlingBotT2, Units.UnitArchetype.HeavyTankT2, Units.UnitArchetype.FlameTank,
                Units.UnitArchetype.SiegeMech, Units.UnitArchetype.SniperBotT3, Units.UnitArchetype.MobileArtillery,
                Units.UnitArchetype.ExpTitanAegis, Units.UnitArchetype.Gunship, Units.UnitArchetype.AirScoutT1,
                Units.UnitArchetype.MassStorage, Units.UnitArchetype.EnergyStorage, Units.UnitArchetype.PowerGenerator, Units.UnitArchetype.DefenseTurret
            };
            Vector3 c = sim.PlayerSpawnPoint;
            for (int i = 0; i < row.Length; i++)
            {
                Vector3 p = c + new Vector3(-56f + i * 8f, 0f, 22f);
                p.y = sim.MapGrid.SampleHeight(p.x, p.z);
                sim.SpawnUnit(0, row[i], p, constructed: true);
            }
        }

        private static IEnumerator Shot(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSecondsRealtime(1.5f);
            Debug.Log($"[DevAutostart] Bild: {path}");
        }
    }
}
