using UnityEngine;

/// <summary>
/// Displays stylized crack overlays and light rising smoke wisps on Player Citadel / Enemy Stronghold
/// when HP drops below 50% and 20%. Pure presentation; does not affect collider or combat state.
/// </summary>
[RequireComponent(typeof(CaveBase))]
public class FortressDamageVisuals : MonoBehaviour {
    [SerializeField] private SpriteRenderer crackOverlay;
    [SerializeField] private ParticleSystem smokeParticles;

    private CaveBase cave;
    private UnitHealth health;
    private float lastRatio = 1f;

    private void Awake() {
        cave = GetComponent<CaveBase>();
        health = cave != null ? cave.HealthComponent : GetComponent<UnitHealth>();
        ApplyRatio(1f);
    }

    private void OnEnable() {
        if (health == null) health = GetComponent<UnitHealth>();
        if (health != null) {
            health.OnHealthChanged.AddListener(HandleHealthChanged);
            float r = health.MaxHealth > 0 ? Mathf.Clamp01((float)health.CurrentHealth / health.MaxHealth) : 1f;
            ApplyRatio(r);
        }
    }

    private void OnDisable() {
        if (health != null) health.OnHealthChanged.RemoveListener(HandleHealthChanged);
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
                emission.rateOverTime = 9f;
                if (!smokeParticles.isPlaying) smokeParticles.Play();
            } else if (ratio < 0.50f && ratio > 0f) {
                emission.rateOverTime = 3.5f;
                if (!smokeParticles.isPlaying) smokeParticles.Play();
            } else {
                emission.rateOverTime = 0f;
                if (smokeParticles.isPlaying) smokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }

    public float LastRatio => lastRatio;
}
