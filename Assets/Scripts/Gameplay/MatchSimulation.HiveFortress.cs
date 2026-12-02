using UnityEngine;
using OutbreakCommander.Core;
using OutbreakCommander.World;
using OutbreakCommander.Zombies;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Nest-Festung (nur Host): Die Breed verteidigt ihre Insel.
    /// - Zu Spielbeginn steht ein fertiger Ring aus Säuretürmen, Sporen-Flak, einem Anti-Nuke-Knoten
    ///   und (ab Normal) einem Sporen-Werfer um das Ursprungs-Nest. Größe je nach Schwierigkeit.
    /// - Zerstörte Anlagen wachsen nach (alle 25–55 s eine, wieder 35 s verwundbar), und mit der
    ///   Bedrohungsstufe kommen weitere dazu.
    /// - Festungs-Anlagen haben 50 % mehr HP und zählen nicht gegen das normale Bau-Limit der Breed.
    /// Clients bekommen die Gebäude über den normalen Breed-Snapshot.
    /// </summary>
    public partial class MatchSimulation
    {
        private const float FortressRadius = 80f;
        private OriginHive _fortressHive;
        private float _fortressRegrowTimer;

        private void TickHiveFortress(float dt)
        {
            var hive = OriginHive.Primary;
            if (hive == null || !hive.IsAlive) return;
            if (GameLoop.Instance == null || GameLoop.Instance.State != GameState.Playing) return;

            if (_fortressHive != hive)
            {
                _fortressHive = hive;
                int n = FortressTargetCount();
                for (int k = 0; k < n; k++) PlaceFortressStructure(hive, k, n, startComplete: true);
                _fortressRegrowTimer = 60f;
                return;
            }

            _fortressRegrowTimer -= dt;
            if (_fortressRegrowTimer > 0f) return;
            _fortressRegrowTimer = Mathf.Lerp(55f, 25f, (int)DifficultySettings.Selected / 4f);

            int have = CountFortress(hive);
            int target = FortressTargetCount();
            if (have >= target) return;
            if (PlaceFortressStructure(hive, Random.Range(0, 16), 16, startComplete: false))
                AnnounceToAll("Die Breed verstärkt ihre Nest-Festung — eine neue Verteidigung wächst heran.", Palette.UiWarning);
        }

        /// <summary>Leicht 5, Normal 7, Schwer 9, Albtraum 11, Apokalypse 13 — plus 1 je 3 Bedrohungsstufen (max. +6).</summary>
        private static int FortressTargetCount()
        {
            int baseCount = 5 + 2 * (int)DifficultySettings.Selected;
            return baseCount + Mathf.Min(6, ZombieHordeManager.ThreatLevel / 3);
        }

        private int CountFortress(OriginHive hive)
        {
            int n = 0;
            Vector3 c = hive.transform.position;
            for (int i = 0; i < BreedStructures.Count; i++)
            {
                var s = BreedStructures[i];
                if (s != null && s.IsAlive && s.IsFortress && (s.transform.position - c).sqrMagnitude < FortressRadius * FortressRadius) n++;
            }
            return n;
        }

        private BreedStructureType PickFortressType(OriginHive hive)
        {
            int acid = 0, flak = 0, antiNuke = 0, werfer = 0;
            for (int i = 0; i < BreedStructures.Count; i++)
            {
                var s = BreedStructures[i];
                if (s == null || !s.IsAlive || !s.IsFortress) continue;
                switch (s.Type)
                {
                    case BreedStructureType.Saeureturm: acid++; break;
                    case BreedStructureType.SporenFlak: flak++; break;
                    case BreedStructureType.AntiNukeKnoten: antiNuke++; break;
                    case BreedStructureType.SporenWerfer: werfer++; break;
                }
            }
            if (antiNuke == 0) return BreedStructureType.AntiNukeKnoten;
            if (werfer == 0 && DifficultySettings.Selected >= Difficulty.Normal) return BreedStructureType.SporenWerfer;
            // etwa zwei Säuretürme je Flak
            return flak * 2 < acid ? BreedStructureType.SporenFlak : BreedStructureType.Saeureturm;
        }

        private bool PlaceFortressStructure(OriginHive hive, int slot, int slots, bool startComplete)
        {
            var type = PickFortressType(hive);
            Vector3 c = hive.transform.position;
            // Anti-Nuke dicht am Nest, Flak im inneren Ring, Säuretürme/Werfer außen
            float radius = type == BreedStructureType.AntiNukeKnoten ? 22f : (type == BreedStructureType.SporenFlak ? 30f : 42f);

            for (int attempt = 0; attempt < 24; attempt++)
            {
                float ang = (slot + attempt * 0.37f) / Mathf.Max(1, slots) * Mathf.PI * 2f + attempt * 0.9f;
                float r = radius + (attempt / 6) * 7f;
                var pos = new Vector3(c.x + Mathf.Cos(ang) * r, 0f, c.z + Mathf.Sin(ang) * r);
                if (!MapGrid.IsWalkableGround(pos, amphibious: false)) continue;
                pos.y = MapGrid.SampleSurfaceY(pos, false);
                if (IsBreedSiteBlocked(pos)) continue;

                var go = new GameObject($"BreedFortress_{type}_{_nextBreedId}");
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<BreedStructure>();
                s.Initialize(_nextBreedId++, type, pos, DifficultySettings.Current.ZombieHp * 1.5f, startComplete);
                s.IsFortress = true;
                BreedStructures.Add(s);
                return true;
            }
            return false;
        }
    }
}
