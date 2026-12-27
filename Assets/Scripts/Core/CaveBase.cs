using System;
using System.Collections;
using MyLib.Events;
using UnityEngine;

public enum Faction {
    Player,
    Enemy
}

public struct OnCaveDestroyedEvent : IEvent {
    public CaveBase cave;
}

public class CaveBase : MonoBehaviour {
    [field: SerializeField] public Faction CaveFaction { get; private set; }
    [SerializeField] private UnitHealth healthComponent;
    [SerializeField] private Collider2D caveCollider;
    [SerializeField] private SpriteRenderer caveRenderer;
    [SerializeField] private SpriteHitFlash hitFlash;

    private Coroutine sacrificeRoutine;
    private Vector3 baseLocalPos;
    private Color baseColor = Color.white;
    private bool isSacrificing;
    private bool destructionSubscribed;
    private bool bossWaveMode;
    private bool alarm50Fired;
    private bool alarm20Fired;

    public UnitHealth HealthComponent => healthComponent;
    public bool IsBossWaveMode => bossWaveMode;

    /// <summary>
    /// During boss waves the stronghold cannot simply be razed to skip the boss: reaching 0 HP
    /// instead raises <see cref="EnemyCaveBreachedEvent"/> so the WaveManager summons the boss early.
    /// </summary>
    public void SetBossWaveMode(bool enabled) {
        bossWaveMode = enabled;
    }

    private void Awake() {
        if (healthComponent == null) healthComponent = GetComponent<UnitHealth>();
        if (caveCollider == null) caveCollider = GetComponent<Collider2D>();
        if (caveRenderer == null) caveRenderer = GetComponentInChildren<SpriteRenderer>();
        if (hitFlash == null) hitFlash = GetComponent<SpriteHitFlash>();

        baseLocalPos = transform.localPosition;
        if (caveRenderer != null) baseColor = caveRenderer.color;
        BattlefieldBounds.RegisterCave(this);
    }

    private void OnDestroy() {
        BattlefieldBounds.UnregisterCave(this);
    }

    private void OnEnable() {
        if (healthComponent != null) {
            healthComponent.OnDeath.RemoveListener(HandleDestruction);
            healthComponent.OnDeath.AddListener(HandleDestruction);
            healthComponent.OnDamaged.RemoveListener(HandleDamaged);
            healthComponent.OnDamaged.AddListener(HandleDamaged);
            destructionSubscribed = true;
        }
    }

    private void HandleDamaged() {
        hitFlash?.PlayFlash();
        if (CaveFaction == Faction.Player && healthComponent != null && healthComponent.MaxHealth > 0 && !healthComponent.IsDead) {
            float ratio = (float)healthComponent.CurrentHealth / healthComponent.MaxHealth;
            if (!alarm20Fired && ratio <= 0.20f) {
                alarm20Fired = true;
                alarm50Fired = true;
                EventBus.Publish(new CitadelHealthThresholdEvent { thresholdPercent = 20 });
            } else if (!alarm50Fired && ratio <= 0.50f) {
                alarm50Fired = true;
                EventBus.Publish(new CitadelHealthThresholdEvent { thresholdPercent = 50 });
            }
        }
    }

    private void HandleDestruction() {
        if (isSacrificing) return;

        if (bossWaveMode) {
            EventBus.Publish(new EnemyCaveBreachedEvent { cave = this });
            return;
        }

        EventBus.Publish(new SpecialAbilityTriggeredEvent {
            abilityKey = "cave_destroyed",
            worldPosition = transform.position,
            radius = 3.5f,
            shakeCamera = true
        });
        EventBus.Publish(new OnCaveDestroyedEvent { cave = this });
    }

    public void ResetCave(int newMaxHealth) {
        if (sacrificeRoutine != null) {
            StopCoroutine(sacrificeRoutine);
            sacrificeRoutine = null;
        }

        isSacrificing = false;
        alarm50Fired = false;
        alarm20Fired = false;
        gameObject.SetActive(true);
        transform.localPosition = baseLocalPos;

        if (caveCollider != null) caveCollider.enabled = true;
        if (hitFlash != null) hitFlash.RestoreColors();
        if (caveRenderer != null) caveRenderer.color = baseColor;

        if (healthComponent != null) {
            if (!destructionSubscribed) {
                healthComponent.OnDeath.RemoveListener(HandleDestruction);
                healthComponent.OnDeath.AddListener(HandleDestruction);
                healthComponent.OnDamaged.RemoveListener(HandleDamaged);
                healthComponent.OnDamaged.AddListener(HandleDamaged);
                destructionSubscribed = true;
            }
            healthComponent.Initialize(newMaxHealth);
        }
    }

    public void SetThemeVisual(Sprite sprite, Color tint) {
        baseColor = tint;
        if (caveRenderer != null) {
            if (sprite != null) caveRenderer.sprite = sprite;
            caveRenderer.color = tint;
        }
        hitFlash?.SetBaseColor(tint);
    }

    public void CancelBossSacrifice() {
        if (sacrificeRoutine != null) {
            StopCoroutine(sacrificeRoutine);
            sacrificeRoutine = null;
        }
        isSacrificing = false;
        transform.localPosition = baseLocalPos;
        if (caveRenderer != null) caveRenderer.color = baseColor;
    }

    public void TriggerBossSacrifice(Action onSacrificeComplete) {
        if (isSacrificing) return;
        isSacrificing = true;

        if (healthComponent != null) {
            healthComponent.OnDeath.RemoveListener(HandleDestruction);
            destructionSubscribed = false;
        }
        if (caveCollider != null) caveCollider.enabled = false;

        sacrificeRoutine = StartCoroutine(SacrificeRoutine(onSacrificeComplete));
    }

    private IEnumerator SacrificeRoutine(Action onSacrificeComplete) {
        EventBus.Publish(new SpecialAbilityTriggeredEvent {
            abilityKey = "cave_sacrifice",
            worldPosition = transform.position,
            radius = 4f,
            shakeCamera = true
        });

        float elapsed = 0f;
        const float duration = 1.2f;
        Color pulseTarget = new Color(0.95f, 0.25f, 0.85f, 1f);

        while (elapsed < duration) {
            elapsed += Time.deltaTime;
            float progress = elapsed / duration;
            float shakeOffset = Mathf.Sin(elapsed * 48f) * 0.08f * (1f - progress * 0.3f);
            transform.localPosition = baseLocalPos + new Vector3(shakeOffset, 0f, 0f);

            if (caveRenderer != null) {
                float flash = Mathf.PingPong(elapsed * 5f, 1f);
                caveRenderer.color = Color.Lerp(baseColor, pulseTarget, flash);
            }
            yield return null;
        }

        transform.localPosition = baseLocalPos;
        if (caveRenderer != null) caveRenderer.color = baseColor;
        sacrificeRoutine = null;
        isSacrificing = false;

        onSacrificeComplete?.Invoke();
        gameObject.SetActive(false);
    }

    private void OnDisable() {
        if (sacrificeRoutine != null) {
            StopCoroutine(sacrificeRoutine);
            sacrificeRoutine = null;
        }
        isSacrificing = false;
        if (healthComponent != null) {
            healthComponent.OnDeath.RemoveListener(HandleDestruction);
            healthComponent.OnDamaged.RemoveListener(HandleDamaged);
        }
        destructionSubscribed = false;
    }
}
