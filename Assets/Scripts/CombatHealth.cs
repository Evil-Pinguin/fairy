using System;
using UnityEngine;

/// <summary>
/// Shared health, temporary invulnerability, and durability-based shielding for combat actors.
/// </summary>
public sealed class CombatHealth : MonoBehaviour
{
    [SerializeField, Min(1f)] private float maxHealth = 100f;

    private float currentHealth;
    private float invulnerableUntil;
    private float shieldIntegrity;
    private float shieldCapacity;
    private bool damageEnabled = true;
    private bool cinematicInvulnerable;
    private bool initialized;

    public float MaxHealth => maxHealth;
    public float CurrentHealth => currentHealth;
    public float NormalizedHealth => maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;
    public bool IsAlive => currentHealth > 0f;
    public bool IsInvulnerable => cinematicInvulnerable || Time.time < invulnerableUntil;
    public bool IsDamageEnabled => damageEnabled;
    public bool HasShield => shieldIntegrity > 0f;
    public float ShieldIntegrity => shieldIntegrity;
    public float ShieldCapacity => shieldCapacity;

    public event Action<CombatHealth, float> Damaged;
    public event Action<CombatHealth, float> DamageAvoided;
    public event Action<CombatHealth, Component> DamageParried;
    public event Action<CombatHealth, float, float> Shielded;
    public event Action<CombatHealth, float, float> ShieldChanged;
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

    public void GrantTemporaryInvulnerability(float duration)
    {
        if (duration > 0f)
        {
            invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + duration);
        }
    }

    public void SetCinematicInvulnerable(bool enabled)
    {
        cinematicInvulnerable = enabled;
    }

    public void SetDamageEnabled(bool enabled)
    {
        damageEnabled = enabled;
    }

    /// <summary>
    /// Grants a barrier whose integrity is reduced by incoming attack damage. Each hit is
    /// completely absorbed, so one heavy hit or several lighter hits can break it.
    /// </summary>
    public void GrantShield(float capacity)
    {
        if (!IsAlive || capacity <= 0f)
        {
            return;
        }

        shieldCapacity = capacity;
        shieldIntegrity = capacity;
        Action<CombatHealth, float, float> changed = ShieldChanged;
        if (changed != null)
        {
            changed(this, shieldIntegrity, shieldCapacity);
        }
    }

    public void ClearShield()
    {
        if (shieldCapacity <= 0f && shieldIntegrity <= 0f)
        {
            return;
        }

        shieldIntegrity = 0f;
        shieldCapacity = 0f;
        Action<CombatHealth, float, float> changed = ShieldChanged;
        if (changed != null)
        {
            changed(this, shieldIntegrity, shieldCapacity);
        }
    }

    public bool TakeDamage(float amount)
    {
        return TakeDamage(amount, null, false);
    }

    public bool TakeDamage(float amount, Component attacker, bool parryable)
    {
        if (!damageEnabled || !IsAlive || amount <= 0f)
        {
            return false;
        }

        Player player = GetComponent<Player>();
        if (player != null && player.TryHandleParry(attacker, parryable))
        {
            Action<CombatHealth, Component> parried = DamageParried;
            if (parried != null) parried(this, attacker);
            return false;
        }

        if (IsInvulnerable)
        {
            Action<CombatHealth, float> avoided = DamageAvoided;
            if (avoided != null)
            {
                avoided(this, amount);
            }
            return false;
        }

        if (shieldIntegrity > 0f)
        {
            shieldIntegrity = Mathf.Max(0f, shieldIntegrity - amount);
            Action<CombatHealth, float, float> shielded = Shielded;
            if (shielded != null)
            {
                shielded(this, amount, shieldIntegrity);
            }

            Action<CombatHealth, float, float> changed = ShieldChanged;
            if (changed != null)
            {
                changed(this, shieldIntegrity, shieldCapacity);
            }
            return true;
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
