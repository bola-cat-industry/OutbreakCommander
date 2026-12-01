using UnityEngine;

namespace OutbreakCommander.Economy
{
    /// <summary>
    /// Authentic Supreme Commander Streaming Economy (Mass & Energy + Storages + Real Energy/Mass Stall).
    /// - Mass is essential (from Mass Extractors + Adjacency Mass Storages + Reclaiming Trees/Rocks/Wrecks).
    /// - Energy powers everything; if Energy hits 0 while draining, all construction/production slows down
    ///   and Energy Shields collapse offline until power recovers!
    /// </summary>
    public sealed class PlayerEconomy
    {
        public int PlayerId { get; }

        public float EnergyStored { get; private set; }
        public float EnergyCapacity { get; private set; }
        public float EnergyIncome { get; private set; }
        public float EnergyDrain { get; private set; }

        public float MassStored { get; private set; }
        public float MassCapacity { get; private set; }
        public float MassIncome { get; private set; }
        public float MassDrain { get; private set; }

        public float EnergyEfficiency { get; private set; } = 1f;
        public float MassEfficiency { get; private set; } = 1f;
        public float Efficiency { get; private set; } = 1f;

        public bool IsEnergyStalled => EnergyStored <= 1f && EnergyDrain > EnergyIncome + 0.5f;
        public bool IsMassStalled => MassStored <= 1f && MassDrain > MassIncome + 0.1f;
        public bool ShieldsPowered => !IsEnergyStalled;

        // Backward-compatible aliases
        public float AlloyStored => MassStored;
        public float AlloyCapacity => MassCapacity;
        public float AlloyIncome => MassIncome;
        public float AlloyDrain => MassDrain;
        public float AlloyNet => MassNet;

        private float _frameEnergyIncome;
        private float _frameMassIncome;
        private float _frameEnergyDemand;
        private float _frameMassDemand;

        public PlayerEconomy(int playerId)
        {
            PlayerId = playerId;
            EnergyCapacity = 3000f;
            MassCapacity = 500f;
            EnergyStored = 1500f;
            MassStored = 250f;
        }

        public void BeginTick(float baseEnergyIncome, float baseMassIncome, float civilianBonusEnergy, float extraEnergyCap, float extraMassCap)
        {
            EnergyCapacity = 3000f + extraEnergyCap;
            MassCapacity = 500f + extraMassCap;
            _frameEnergyIncome = baseEnergyIncome + civilianBonusEnergy;
            _frameMassIncome = baseMassIncome;
            _frameEnergyDemand = 0f;
            _frameMassDemand = 0f;
        }

        public void RegisterIncome(float energyPerSec, float massPerSec)
        {
            _frameEnergyIncome += energyPerSec;
            _frameMassIncome += massPerSec;
        }

        public void RegisterDemand(float energyPerSec, float massPerSec)
        {
            _frameEnergyDemand += energyPerSec;
            _frameMassDemand += massPerSec;
        }

        public void CompleteTick(float dt)
        {
            EnergyIncome = _frameEnergyIncome;
            MassIncome = _frameMassIncome;
            EnergyDrain = _frameEnergyDemand;
            MassDrain = _frameMassDemand;

            float eEff = 1f;
            float mEff = 1f;

            float availE = EnergyStored + EnergyIncome * dt;
            float needE = EnergyDrain * dt;
            if (needE > 0.0001f && availE < needE)
                eEff = Mathf.Clamp(availE / needE, 0.08f, 1f);

            float availM = MassStored + MassIncome * dt;
            float needM = MassDrain * dt;
            if (needM > 0.0001f && availM < needM)
                mEff = Mathf.Clamp(availM / needM, 0.08f, 1f);

            EnergyEfficiency = eEff;
            MassEfficiency = mEff;
            Efficiency = Mathf.Min(eEff, mEff);

            EnergyStored = Mathf.Clamp(EnergyStored + (EnergyIncome - EnergyDrain * Efficiency) * dt, 0f, EnergyCapacity);
            MassStored = Mathf.Clamp(MassStored + (MassIncome - MassDrain * Efficiency) * dt, 0f, MassCapacity);
        }

        /// <summary>Ressourcen abziehen, so viel da ist (Masse-Fresser, Energie-Vampire, Teilen).</summary>
        public void Drain(float energy, float mass)
        {
            EnergyStored = Mathf.Max(0f, EnergyStored - energy);
            MassStored = Mathf.Max(0f, MassStored - mass);
        }

        /// <summary>Gutschrift bis zur Speichergrenze; gibt zurück, was tatsächlich angekommen ist.</summary>
        public void Deposit(float energy, float mass, out float energyAccepted, out float massAccepted)
        {
            energyAccepted = Mathf.Min(energy, Mathf.Max(0f, EnergyCapacity - EnergyStored));
            massAccepted = Mathf.Min(mass, Mathf.Max(0f, MassCapacity - MassStored));
            EnergyStored += energyAccepted;
            MassStored += massAccepted;
        }

        public bool TrySpendInstant(float energyCost, float massCost)
        {
            if (EnergyStored < energyCost || MassStored < massCost)
                return false;
            EnergyStored -= energyCost;
            MassStored -= massCost;
            return true;
        }

        public void AddReclaim(float energy, float mass)
        {
            EnergyStored = Mathf.Clamp(EnergyStored + energy, 0f, EnergyCapacity);
            MassStored = Mathf.Clamp(MassStored + mass, 0f, MassCapacity);
        }

        public void ApplyNetworkSnapshot(float eStored, float eCap, float eInc, float eDrain, float mStored, float mCap, float mInc, float mDrain, float eff)
        {
            EnergyStored = eStored;
            EnergyCapacity = Mathf.Max(1f, eCap);
            EnergyIncome = eInc;
            EnergyDrain = eDrain;
            MassStored = mStored;
            MassCapacity = Mathf.Max(1f, mCap);
            MassIncome = mInc;
            MassDrain = mDrain;
            Efficiency = Mathf.Clamp(eff, 0.08f, 1f);
            EnergyEfficiency = Efficiency;
            MassEfficiency = Efficiency;
        }

        public float EnergyNet => EnergyIncome - EnergyDrain * Efficiency;
        public float MassNet => MassIncome - MassDrain * Efficiency;
    }
}
