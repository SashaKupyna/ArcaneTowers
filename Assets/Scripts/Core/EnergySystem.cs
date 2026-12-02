using System;
using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Manages energy regeneration, spending, and 1x / 2x / 3x energy acceleration.
    /// Shared identically by both the Player and the AI opponent.
    /// </summary>
    public class EnergySystem : MonoBehaviour
    {
        [Header("Energy Rules")]
        [SerializeField] private float maxEnergy = 10f;
        [SerializeField] private float startingEnergy = 5f;
        [SerializeField] private float normalRegenPerSecond = 0.5f;  // 1x: 1 energy every 2.0s
        [SerializeField] private float doubleRegenPerSecond = 1.0f;  // 2x: 1 energy every 1.0s
        [SerializeField] private float tripleRegenPerSecond = 1.5f;  // 3x: 1 energy every 0.67s

        public float CurrentEnergy { get; private set; }
        public float MaxEnergy => maxEnergy;
        public int EnergyMultiplier { get; private set; } = 1;
        public bool IsDoubleEnergy => EnergyMultiplier >= 2;

        public event Action<float, float> OnEnergyChanged;
        public event Action<int> OnEnergySpent;

        private bool isRunning = true;

        public void Initialize()
        {
            CurrentEnergy = Mathf.Clamp(startingEnergy, 0f, maxEnergy);
            EnergyMultiplier = 1;
            isRunning = true;
            OnEnergyChanged?.Invoke(CurrentEnergy, maxEnergy);
        }

        public void SetEnergyMultiplier(int multiplier)
        {
            EnergyMultiplier = Mathf.Clamp(multiplier, 1, 3);
        }

        public void SetDoubleEnergy(bool enabled)
        {
            SetEnergyMultiplier(enabled ? 2 : 1);
        }

        public void SetRunning(bool running)
        {
            isRunning = running;
        }

        private void Update()
        {
            if (!isRunning || CurrentEnergy >= maxEnergy)
                return;

            float rate = EnergyMultiplier switch
            {
                >= 3 => tripleRegenPerSecond,
                2 => doubleRegenPerSecond,
                _ => normalRegenPerSecond
            };
            CurrentEnergy = Mathf.Min(maxEnergy, CurrentEnergy + rate * Time.deltaTime);
            OnEnergyChanged?.Invoke(CurrentEnergy, maxEnergy);
        }

        public bool CanAfford(int cost)
        {
            return CurrentEnergy >= cost;
        }

        public bool TrySpend(int cost)
        {
            if (!CanAfford(cost))
                return false;

            CurrentEnergy -= cost;
            OnEnergyChanged?.Invoke(CurrentEnergy, maxEnergy);
            OnEnergySpent?.Invoke(cost);
            return true;
        }
    }
}
