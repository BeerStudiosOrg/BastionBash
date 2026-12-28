using MyLib.Combat;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Poolable health component implementing MyLib's IHealth and IDamageable contracts.
/// Unlike MyLib.Combat.Health, this supports runtime MaxHealth initialization and reset on pool reuse.
/// </summary>
public class UnitHealth : MonoBehaviour, IHealth, IDamageable {
    [SerializeField] private int maxHealth = 100;

    [SerializeField] private UnityEvent<int, int> onHealthChanged = new UnityEvent<int, int>();
    [SerializeField] private UnityEvent onDeath = new UnityEvent();
    [SerializeField] private UnityEvent onDamaged = new UnityEvent();

    public int CurrentHealth { get; private set; }
    public int MaxHealth => maxHealth;
    public bool IsDead { get; private set; }

    public UnityEvent<int, int> OnHealthChanged => onHealthChanged;
    public UnityEvent OnDeath => onDeath;
    public UnityEvent OnDamaged => onDamaged;

    /// <summary>Optional boss shield hook: intercepts raw and post-armor damage before HP mutates.</summary>
    public BossColorShield ShieldInterceptor { get; set; }

    public bool IsTargetable => this != null && !IsDead && gameObject.activeInHierarchy;

    private void Awake() {
        if (maxHealth < 1) maxHealth = 1;
        CurrentHealth = maxHealth;
        IsDead = false;
    }

    public void Initialize(int newMaxHealth) {
        maxHealth = Mathf.Max(1, newMaxHealth);
        ResetHealth();
    }

    public void ResetHealth() {
        CurrentHealth = maxHealth;
        IsDead = false;
        ShieldInterceptor?.ResetForMaxHealth(maxHealth);
        onHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    public void DamageTaken(int damage) {
        ApplyDamageInternal(damage, damage, DamageType.Blunt, false, out _, out _);
    }

    /// <summary>Typed damage entry point used by TroopCombat so BossColorShield sees raw damage & damage type.</summary>
    public int DamageTakenTyped(int rawDamage, int armorAdjustedDamage, DamageType damageType, out bool blockedByShield, out bool shieldJustBroken) {
        return ApplyDamageInternal(rawDamage, armorAdjustedDamage, damageType, true, out blockedByShield, out shieldJustBroken);
    }

    private int ApplyDamageInternal(int rawDamage, int adjustedDamage, DamageType damageType, bool hasDamageType, out bool blockedByShield, out bool shieldJustBroken) {
        blockedByShield = false;
        shieldJustBroken = false;
        if (IsDead) return 0;

        int hpDamage = adjustedDamage;
        if (ShieldInterceptor != null) {
            hpDamage = ShieldInterceptor.InterceptDamage(CurrentHealth, maxHealth, rawDamage, adjustedDamage, damageType, hasDamageType, out blockedByShield, out shieldJustBroken);
            if (blockedByShield) return 0;
            if (hpDamage <= 0) return 0;
        } else if (hpDamage <= 0) {
            return 0;
        }

        CurrentHealth = Mathf.Max(0, CurrentHealth - hpDamage);
        onDamaged?.Invoke();
        onHealthChanged?.Invoke(CurrentHealth, maxHealth);

        if (CurrentHealth <= 0) {
            IsDead = true;
            onDeath?.Invoke();
        }
        return hpDamage;
    }

    public void Heal(int amount) {
        if (IsDead || amount <= 0) return;

        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
        onHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }
}

