using System.Collections.Generic;
using UnityEngine;

/// <summary>Builds FAYA's ultimate energy from real damage dealt to enemies.</summary>
public sealed class UltimateEnergy : MonoBehaviour
{
    [SerializeField, Min(1f)] private float maximumEnergy = 100f;
    [SerializeField, Min(0f)] private float energyPerDamageEvent = 4f;
    [SerializeField, Min(0f)] private float defeatBonus = 12f;

    private readonly HashSet<CombatHealth> tracked = new HashSet<CombatHealth>();
    private float nextScanAt;

    public float Energy { get; private set; }
    public float MaximumEnergy => maximumEnergy;
    public float NormalizedEnergy => maximumEnergy > 0f ? Mathf.Clamp01(Energy / maximumEnergy) : 0f;
    public bool IsFull => Energy >= maximumEnergy;

    private void OnEnable()
    {
        ScanEnemies();
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextScanAt)
        {
            nextScanAt = Time.unscaledTime + 1f;
            ScanEnemies();
        }
    }

    public void AddEnergy(float amount)
    {
        if (amount <= 0f || FairyDomain.IsActive) return;
        Energy = Mathf.Clamp(Energy + amount, 0f, maximumEnergy);
    }

    public bool TrySpendAll()
    {
        if (!IsFull) return false;
        Energy = 0f;
        return true;
    }

    private void ScanEnemies()
    {
        CombatHealth[] allHealth = FindObjectsOfType<CombatHealth>();
        for (int i = 0; i < allHealth.Length; i++)
        {
            CombatHealth candidate = allHealth[i];
            if (candidate == null || candidate.GetComponent<EnemyAgent>() == null &&
                candidate.GetComponent<DarkFayaAgent>() == null || tracked.Contains(candidate))
                continue;

            tracked.Add(candidate);
            candidate.Damaged += HandleEnemyDamaged;
            candidate.Depleted += HandleEnemyDefeated;
        }

        tracked.RemoveWhere(item => item == null);
    }

    private void HandleEnemyDamaged(CombatHealth health, float amount)
    {
        if (health != null && amount > 0f) AddEnergy(energyPerDamageEvent);
    }

    private void HandleEnemyDefeated(CombatHealth health)
    {
        AddEnergy(defeatBonus);
    }

    private void OnDisable()
    {
        foreach (CombatHealth health in tracked)
        {
            if (health == null) continue;
            health.Damaged -= HandleEnemyDamaged;
            health.Depleted -= HandleEnemyDefeated;
        }
        tracked.Clear();
    }
}