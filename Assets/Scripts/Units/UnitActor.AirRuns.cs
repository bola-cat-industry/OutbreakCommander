using UnityEngine;
using OutbreakCommander.World;

namespace OutbreakCommander.Units
{
    /// <summary>
    /// Bomber fliegen echte Anflüge statt in der Luft zu stehen: konstante Geschwindigkeit, begrenzter Wendekreis.
    /// Sie steuern auf Zombies zu, werfen beim Überflug ab, fliegen geradeaus weiter und drehen für den nächsten
    /// Anflug. Ohne Auftrag kreisen sie über dem letzten Ziel. (Kampfhubschrauber und Jäger schweben weiter.)
    /// </summary>
    public partial class UnitActor
    {
        /// <summary>Nächstes Bodenziel für Bomber (setzt die Simulation): Position oder null.</summary>
        public static System.Func<Vector3, float, Vector3?> BomberTargetFinder { get; set; }

        /// <summary>Bombe nur abwerfen, wenn das Ziel fast direkt unter dem Bomber ist.</summary>
        public const float BombDropRadius = 7f;

        private Vector3 _flightHeading = Vector3.forward;
        private Vector3? _loiterCenter;
        private float _passStraightTimer;

        public bool IsBomberAircraft
        {
            get
            {
                if (!Stats.IsAir) return false;
                var kind = WeaponProfiles.KindOf(Archetype, Stats);
                return kind == WeaponKind.Bomb || Archetype == UnitArchetype.TorpedoBomberT2;
            }
        }

        private void TickBomberFlight(float dt, MapGrid grid)
        {
            Vector3 pos = transform.position;
            if (_flightHeading.sqrMagnitude < 0.01f) _flightHeading = transform.forward;

            // Angriff: wenn angriffsbereit (Angriffsbewegung oder kein Fahrbefehl) und ein Ziel in Reichweite
            Vector3? attack = null;
            if ((IsAttackMoving || !_currentMoveTarget.HasValue) && BomberTargetFinder != null)
                attack = BomberTargetFinder(pos, EffectiveAttackRange + 35f);

            Vector3? steerTo = null;
            if (attack.HasValue)
            {
                float d = Flat(attack.Value - pos).magnitude;
                if (d < BombDropRadius + 2f) _passStraightTimer = 1.4f; // über dem Ziel: geradeaus durchziehen
                steerTo = attack.Value;
            }
            else if (_currentMoveTarget.HasValue)
            {
                Vector3 t = _currentMoveTarget.Value;
                if (Flat(t - pos).magnitude <= 10f)
                {
                    if (_waypoints.Count > 0) _currentMoveTarget = _waypoints.Dequeue();
                    else if (IsPatrolling)
                    {
                        float dA = Flat(PatrolPointA - pos).magnitude;
                        _currentMoveTarget = dA < 12f ? PatrolPointB : PatrolPointA;
                    }
                    else
                    {
                        _loiterCenter = t;
                        _currentMoveTarget = null;
                    }
                }
                steerTo = _currentMoveTarget;
            }
            else if (_loiterCenter.HasValue)
            {
                // Warteschleife: Punkt vor uns auf einem 28-m-Kreis um das letzte Ziel
                Vector3 fromCenter = Flat(pos - _loiterCenter.Value);
                if (fromCenter.sqrMagnitude < 1f) fromCenter = _flightHeading;
                Vector3 tangent = Vector3.Cross(Vector3.up, fromCenter.normalized);
                steerTo = _loiterCenter.Value + fromCenter.normalized * 28f + tangent * 18f;
            }
            else
            {
                _loiterCenter = pos;
            }

            if (_passStraightTimer > 0f) _passStraightTimer -= dt;
            else if (steerTo.HasValue)
            {
                Vector3 desired = Flat(steerTo.Value - pos);
                if (desired.sqrMagnitude > 0.01f)
                    _flightHeading = Vector3.RotateTowards(_flightHeading, desired.normalized, 1.6f * dt, 0f); // ~90°/s
            }
            _flightHeading = Flat(_flightHeading).normalized;

            Vector3 next = pos + _flightHeading * (EffectiveMoveSpeed * dt);
            next.x = Mathf.Clamp(next.x, -495f, 495f);
            next.z = Mathf.Clamp(next.z, -495f, 495f);
            next.y = grid.SampleSurfaceY(next, false);
            transform.position = next;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(_flightHeading, Vector3.up), Mathf.Clamp01(dt * 6f));
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
