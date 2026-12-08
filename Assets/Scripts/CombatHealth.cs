using System;
using UnityEngine;

/// <summary>
/// Small shared health component for the player and combat targets.
/// </summary>
public sealed class CombatHealth : MonoBehaviour
{
    [SerializeField, Min(1f)] private float maxHealth = 100f;

    private float currentHealth;
    private bool initialized;

    public float MaxHealth => maxHealth;
    public float CurrentHealth => currentHealth;
    public float NormalizedHealth => maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;
    public bool IsAlive => currentHealth > 0f;

    public event Action<CombatHealth, float> Damaged;
    public event Action<CombatHealth> Depleted;

    private void Awake()
    {
        maxHealth = Mathf.Max(1f, maxHealth);
        currentHealth = maxHealth;
        initialized = true;
    }

    public void SetMaxHealth(float value, bool refill)
    {
        maxHealth = Mathf.Max(1f, value);
        if (!initialized || refill)
        {
            currentHealth = maxHealth;
            initialized = true;
        }
        else
        {
            currentHealth = Mathf.Clamp(currentHealth, 0f, maxHealth);
        }
    }

    public bool TakeDamage(float amount)
    {
        if (!IsAlive || amount <= 0f)
        {
            return false;
        }

        float appliedDamage = Mathf.Min(amount, currentHealth);
        currentHealth = Mathf.Max(0f, currentHealth - appliedDamage);

        Action<CombatHealth, float> damaged = Damaged;
        if (damaged != null)
        {
            damaged(this, appliedDamage);
        }

        if (currentHealth <= 0f)
        {
            Action<CombatHealth> depleted = Depleted;
            if (depleted != null)
            {
                depleted(this);
            }
        }

        return true;
    }

    public void RestoreHealth(float amount)
    {
        if (amount > 0f && IsAlive)
        {
            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        }
    }
}
