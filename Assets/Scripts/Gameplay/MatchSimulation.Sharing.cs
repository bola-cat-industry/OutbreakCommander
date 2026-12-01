using UnityEngine;
using OutbreakCommander.Core;
using OutbreakCommander.Units;

namespace OutbreakCommander.Gameplay
{
    /// <summary>
    /// Teilen im Koop wie in Supreme Commander: Masse und Energie an einen Mitspieler schicken (was beim
    /// Empfänger nicht mehr in den Speicher passt, geht zurück) und Einheiten/Gebäude übergeben (außer ACU).
    /// </summary>
    public partial class MatchSimulation
    {
        private void ExecuteShareResources(GameCommand cmd)
        {
            int from = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            int to = cmd.ParamInt;
            if (to < 0 || to >= ActivePlayerCount || to == from) return;
            var src = Economies[from];
            var dst = Economies[to];

            float mass = Mathf.Clamp(cmd.WorldPosition.x, 0f, src.MassStored);
            float energy = Mathf.Clamp(cmd.WorldPosition.y, 0f, src.EnergyStored);
            if (mass < 0.5f && energy < 0.5f)
            {
                NotifyPlayer(from, "Nichts zu teilen – dein Speicher ist leer.", Palette.UiWarning);
                return;
            }
            src.Drain(energy, mass);
            dst.Deposit(energy, mass, out float eIn, out float mIn);
            src.Deposit(energy - eIn, mass - mIn, out _, out _); // Überlauf zurück

            string what = (mIn >= 0.5f ? $"{mIn:0} Masse" : "") + (mIn >= 0.5f && eIn >= 0.5f ? " und " : "") + (eIn >= 0.5f ? $"{eIn:0} Energie" : "");
            if (string.IsNullOrEmpty(what))
            {
                NotifyPlayer(from, $"Commander {to + 1} hat keinen Platz mehr im Speicher.", Palette.UiWarning);
                return;
            }
            NotifyPlayer(from, $"Du hast Commander {to + 1} {what} geschickt.", Palette.CivilianAccent);
            NotifyPlayer(to, $"Commander {from + 1} schickt dir {what}!", Palette.CivilianAccent);
        }

        private void ExecuteGiveUnits(GameCommand cmd)
        {
            int from = Mathf.Clamp(cmd.PlayerId, 0, MaxCoopPlayers - 1);
            int to = cmd.ParamInt;
            if (to < 0 || to >= ActivePlayerCount || to == from || cmd.TargetIds == null) return;
            var toCmdr = Commanders[to];
            if (toCmdr == null || !toCmdr.IsAlive)
            {
                NotifyPlayer(from, $"Commander {to + 1} ist gefallen – Übergabe nicht möglich.", Palette.UiWarning);
                return;
            }
            int given = 0;
            for (int i = 0; i < cmd.TargetIds.Length; i++)
            {
                var u = FindUnitById(cmd.TargetIds[i]);
                if (u == null || !u.IsAlive || u.PlayerId != from || u.Archetype == UnitArchetype.Commander || u.IsPlanned) continue;
                u.TransferOwnership(to);
                given++;
            }
            if (given == 0)
            {
                NotifyPlayer(from, "Keine übergebbaren Einheiten ausgewählt (ACU bleibt bei dir).", Palette.UiWarning);
                return;
            }
            NotifyPlayer(from, $"{given} Einheit(en) an Commander {to + 1} übergeben.", Palette.CivilianAccent);
            NotifyPlayer(to, $"Commander {from + 1} übergibt dir {given} Einheit(en)!", Palette.CivilianAccent);
        }
    }
}
