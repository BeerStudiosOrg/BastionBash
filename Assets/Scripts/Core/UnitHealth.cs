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
        onHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    public void DamageTaken(int damage) {
        if (IsDead || damage <= 0) return;

        CurrentHealth = Mathf.Max(0, CurrentHealth - damage);
        onDamaged?.Invoke();
        onHealthChanged?.Invoke(CurrentHealth, maxHealth);

        if (CurrentHealth <= 0) {
            IsDead = true;
            onDeath?.Invoke();
        }
    }

    public void Heal(int amount) {
        if (IsDead || amount <= 0) return;

        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
        onHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }
}

