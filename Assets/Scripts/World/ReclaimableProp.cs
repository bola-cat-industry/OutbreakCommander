using UnityEngine;
using OutbreakCommander.Core;
using OutbreakCommander.VFX;

namespace OutbreakCommander.World
{
    public enum ReclaimKind
    {
        Tree,
        Rock,
        Wreckage
    }

    /// <summary>
    /// Reclaimable 3D world prop (Forest Trees give Energy + Mass; Boulders & Wreckage give Mass).
    /// Engineers & ACU can reclaim these directly just like in Supreme Commander!
    /// </summary>
    public class ReclaimableProp : MonoBehaviour
    {
        public ReclaimKind Kind { get; private set; }
        public float MassRemaining { get; private set; }
        public float EnergyRemaining { get; private set; }
        public bool IsDepleted => MassRemaining <= 0.1f && EnergyRemaining <= 0.1f;

        /// <summary>Eindeutige ID: Gelände-Objekte 1…n (gleiche Reihenfolge auf allen Rechnern), Wracks ab 100000.</summary>
        public int Id { get; set; }
        /// <summary>Client: vom Host gespiegeltes Wrack (altert nicht selbst, der Host entscheidet).</summary>
        public bool IsNetworkMirror { get; set; }

        /// <summary>Wracks verschwinden nach dieser Zeit (die letzten Sekunden versinken sie im Boden).</summary>
        public const float WreckLifetime = 240f;
        private const float WreckSinkSeconds = 15f;
        private float _age;
        public float InitialRadius { get; set; } = 1f;

        private float _initialTotal;
        private Vector3 _initialScale;

        public void Initialize(ReclaimKind kind, float massValue, float energyValue)
        {
            Kind = kind;
            MassRemaining = massValue;
            EnergyRemaining = energyValue;
            _initialTotal = Mathf.Max(1f, massValue + energyValue);
            _initialScale = transform.localScale;
        }

        private void Update()
        {
            if (Kind != ReclaimKind.Wreckage || IsNetworkMirror || IsDepleted) return;
            _age += Time.deltaTime;
            float sinkStart = WreckLifetime - WreckSinkSeconds;
            if (_age > sinkStart)
                transform.position += Vector3.down * (Time.deltaTime * 0.12f);
            if (_age >= WreckLifetime) ForceDeplete();
        }

        /// <summary>Sofort aufbrauchen (Wrack abgelaufen oder vom Host als verbraucht gemeldet).</summary>
        public void ForceDeplete()
        {
            MassRemaining = 0f;
            EnergyRemaining = 0f;
            gameObject.SetActive(false);
        }

        /// <summary>Client: Restmasse vom Host übernehmen (Wrack schrumpft beim Abbauen).</summary>
        public void ApplyNetworkMass(float mass)
        {
            if (Mathf.Abs(mass - MassRemaining) < 0.5f) return;
            MassRemaining = mass;
            float ratio = Mathf.Clamp01((MassRemaining + EnergyRemaining) / _initialTotal);
            transform.localScale = _initialScale * Mathf.Lerp(0.25f, 1f, ratio);
        }

        public void Harvest(float buildPower, float dt, out float massGained, out float energyGained)
        {
            massGained = 0f;
            energyGained = 0f;
            if (IsDepleted) return;

            float rate = buildPower * 3.8f * dt;
            if (MassRemaining > 0f)
            {
                massGained = Mathf.Min(MassRemaining, rate);
                MassRemaining -= massGained;
            }
            if (EnergyRemaining > 0f)
            {
                energyGained = Mathf.Min(EnergyRemaining, rate * 1.5f);
                EnergyRemaining -= energyGained;
            }

            float ratio = Mathf.Clamp01((MassRemaining + EnergyRemaining) / _initialTotal);
            transform.localScale = _initialScale * Mathf.Lerp(0.25f, 1f, ratio);

            if (IsDepleted)
            {
                CombatVfxManager.Instance?.SpawnBurst(transform.position + Vector3.up * 1.5f,
                    Kind == ReclaimKind.Tree ? Palette.CivilianAccent : Palette.AlloyAccent, 6, 4f, 0.5f);
                gameObject.SetActive(false);
            }
        }
    }
}
