using UnityEngine;

namespace OutbreakCommander.Economy
{
    /// <summary>
    /// Supreme-Commander-style streaming economy for one Commander (PlayerId 0..3 for 4-player Co-op).
    /// Resources flow continuously per second; overspending smoothly lowers build efficiency instead of hard-blocking.
    /// </summary>
    public sealed class PlayerEconomy
    {
        public int PlayerId { get; }

        public float EnergyStored { get; private set; }
        public float EnergyCapacity { get; private set; }
        public float EnergyIncome { get; private set; }
        public float EnergyDrain { get; private set; }

        public float AlloyStored { get; private set; }
        public float AlloyCapacity { get; private set; }
        public float AlloyIncome { get; private set; }
        public float AlloyDrain { get; private set; }

        public float Efficiency { get; private set; } = 1f;

        private float _frameEnergyIncome;
        private float _frameAlloyIncome;
        private float _frameEnergyDemand;
        private float _frameAlloyDemand;

        public PlayerEconomy(int playerId)
        {
            PlayerId = playerId;
            EnergyCapacity = 1500f;
            AlloyCapacity = 600f;
            EnergyStored = 650f;
            AlloyStored = 280f;
        }

        public void BeginTick(float baseEnergyIncome, float baseAlloyIncome, float civilianBonusEnergy, float extraEnergyCap, float extraAlloyCap)
        {
            EnergyCapacity = 1500f + extraEnergyCap;
            AlloyCapacity = 600f + extraAlloyCap;
            _frameEnergyIncome = baseEnergyIncome + civilianBonusEnergy;
            _frameAlloyIncome = baseAlloyIncome;
            _frameEnergyDemand = 0f;
            _frameAlloyDemand = 0f;
        }

        public void RegisterIncome(float energyPerSec, float alloyPerSec)
        {
            _frameEnergyIncome += energyPerSec;
            _frameAlloyIncome += alloyPerSec;
        }

        public void RegisterDemand(float energyPerSec, float alloyPerSec)
        {
            _frameEnergyDemand += energyPerSec;
            _frameAlloyDemand += alloyPerSec;
        }

        public void CompleteTick(float dt)
        {
            EnergyIncome = _frameEnergyIncome;
            AlloyIncome = _frameAlloyIncome;
            EnergyDrain = _frameEnergyDemand;
            AlloyDrain = _frameAlloyDemand;

            float energyEff = 1f;
            float alloyEff = 1f;

            float availableEnergy = EnergyStored + EnergyIncome * dt;
            float neededEnergy = EnergyDrain * dt;
            if (neededEnergy > 0.0001f && availableEnergy < neededEnergy)
            {
                energyEff = Mathf.Clamp(availableEnergy / neededEnergy, 0.12f, 1f);
            }

            float availableAlloy = AlloyStored + AlloyIncome * dt;
            float neededAlloy = AlloyDrain * dt;
            if (neededAlloy > 0.0001f && availableAlloy < neededAlloy)
            {
                alloyEff = Mathf.Clamp(availableAlloy / neededAlloy, 0.12f, 1f);
            }

            Efficiency = Mathf.Min(energyEff, alloyEff);

            EnergyStored = Mathf.Clamp(EnergyStored + (EnergyIncome - EnergyDrain * Efficiency) * dt, 0f, EnergyCapacity);
            AlloyStored = Mathf.Clamp(AlloyStored + (AlloyIncome - AlloyDrain * Efficiency) * dt, 0f, AlloyCapacity);
        }

        public bool TrySpendInstant(float energyCost, float alloyCost)
        {
            if (EnergyStored < energyCost || AlloyStored < alloyCost)
                return false;
            EnergyStored -= energyCost;
            AlloyStored -= alloyCost;
            return true;
        }

        public void AddReclaim(float energy, float alloy)
        {
            EnergyStored = Mathf.Clamp(EnergyStored + energy, 0f, EnergyCapacity);
            AlloyStored = Mathf.Clamp(AlloyStored + alloy, 0f, AlloyCapacity);
        }

        public float EnergyNet => EnergyIncome - EnergyDrain * Efficiency;
        public float AlloyNet => AlloyIncome - AlloyDrain * Efficiency;
    }
}
