using UnityEngine;

/// <summary>
/// Displays stylized crack overlays, persistent cartoon Part_SmokePuff wisps below 50%/20% HP,
/// and brief impact shake on Player Citadel / Enemy Stronghold per Siege Front production spec §3.4.
/// </summary>
[RequireComponent(typeof(CaveBase))]
public class FortressDamageVisuals : MonoBehaviour {
    [SerializeField] private SpriteRenderer crackOverlay;
    [SerializeField] private ParticleSystem smokeParticles;
    [SerializeField] private Sprite smokePuffSprite;

    private CaveBase cave;
    private UnitHealth health;
    private float lastRatio = 1f;
    private float smokeSpawnTimer;
    private float shakeTimer;
    private Vector3 restLocalPos;
    private bool restPosCaptured;

    private static readonly Color SmokeNormalColor = Color.white;
    private static readonly Color SmokeCriticalColor = new Color32(0x4A, 0x4E, 0x54, 0xFF);

    private void Awake() {
        cave = GetComponent<CaveBase>();
        health = cave != null ? cave.HealthComponent : GetComponent<UnitHealth>();
        CaptureRestPos();
        ApplyRatio(1f);
    }

    private void CaptureRestPos() {
        if (!restPosCaptured) {
            restLocalPos = transform.localPosition;
            restPosCaptured = true;
        }
    }

    private void OnEnable() {
        if (health == null) health = GetComponent<UnitHealth>();
        if (health != null) {
            health.OnHealthChanged.AddListener(HandleHealthChanged);
            health.OnDamaged.AddListener(HandleDamaged);
            float r = health.MaxHealth > 0 ? Mathf.Clamp01((float)health.CurrentHealth / health.MaxHealth) : 1f;
            ApplyRatio(r);
        }
    }

    private void OnDisable() {
        if (health != null) {
            health.OnHealthChanged.RemoveListener(HandleHealthChanged);
            health.OnDamaged.RemoveListener(HandleDamaged);
        }
        if (restPosCaptured) transform.localPosition = restLocalPos;
        shakeTimer = 0f;
    }

    private void HandleDamaged() {
        if (cave != null && cave.CaveFaction == Faction.Player) {
            shakeTimer = 0.08f;
        }
    }

    private void HandleHealthChanged(int current, int max) {
        float ratio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
        ApplyRatio(ratio);
    }

    private void ApplyRatio(float ratio) {
        lastRatio = ratio;
        if (crackOverlay != null) {
            bool show = ratio < 0.50f && ratio > 0f;
            crackOverlay.enabled = show;
            if (show) {
                Color c = crackOverlay.color;
                c.a = ratio < 0.20f ? 0.92f : 0.55f;
                crackOverlay.color = c;
            }
        }
        if (smokeParticles != null) {
            var emission = smokeParticles.emission;
            if (ratio < 0.20f && ratio > 0f) {
                // Spec §3.4: 1 puff every 0.4s (2.5/s), tinted charcoal #4A4E54
                emission.rateOverTime = 2.5f;
                var main = smokeParticles.main;
                main.startColor = SmokeCriticalColor;
                if (!smokeParticles.isPlaying) smokeParticles.Play();
            } else if (ratio < 0.50f && ratio > 0f) {
                // Spec §3.4: 1 puff every 0.8s (1.25/s)
                emission.rateOverTime = 1.25f;
                var main = smokeParticles.main;
                main.startColor = SmokeNormalColor;
                if (!smokeParticles.isPlaying) smokeParticles.Play();
            } else {
                emission.rateOverTime = 0f;
                if (smokeParticles.isPlaying) smokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }

    private void Update() {
        if (shakeTimer > 0f) {
            shakeTimer -= Time.deltaTime;
            if (shakeTimer <= 0f) {
                transform.localPosition = restLocalPos;
            } else {
                float off = Mathf.Sin(shakeTimer * 95f) * 0.06f * (shakeTimer / 0.08f);
                transform.localPosition = restLocalPos + new Vector3(off, 0f, 0f);
            }
        }

        // If no ParticleSystem is configured or smokePuffSprite is used via CombatVFXManager, emit crisp cartoon puffs!
        if (smokeParticles == null && smokePuffSprite != null && lastRatio > 0f && lastRatio < 0.50f) {
            smokeSpawnTimer -= Time.deltaTime;
            if (smokeSpawnTimer <= 0f) {
                bool critical = lastRatio < 0.20f;
                smokeSpawnTimer = critical ? 0.40f : 0.80f;
                if (CombatVFXManager.Instance != null) {
                    CombatVFXManager.Instance.SpawnDamageSmoke(
                        transform.position + new Vector3(Random.Range(-0.45f, 0.45f), 1.65f, 0f),
                        critical ? SmokeCriticalColor : SmokeNormalColor
                    );
                }
            }
        }
    }

    public float LastRatio => lastRatio;
}
