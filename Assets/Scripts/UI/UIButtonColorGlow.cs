using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pulses a subtle bright inner color overlay on a target UI button while this object is active,
/// giving an unmistakable "ready / glowing" affordance with zero external ring border.
/// </summary>
public class UIButtonColorGlow : MonoBehaviour {
    [SerializeField] private Image targetOverlay;
    [SerializeField] private Color glowColor = new Color(0.85f, 0.96f, 1f, 1f);
    [SerializeField] private float minAlpha = 0.04f;
    [SerializeField] private float maxAlpha = 0.42f;
    [SerializeField] private float pulseSpeed = 3.2f;

    private float phase;

    private void OnEnable() {
        phase = 0f;
        ApplyAlpha(maxAlpha * 0.65f);
    }

    private void OnDisable() {
        ApplyAlpha(0f);
    }

    private void Update() {
        phase += Time.unscaledDeltaTime * pulseSpeed;
        float t = (Mathf.Sin(phase) + 1f) * 0.5f;
        ApplyAlpha(Mathf.Lerp(minAlpha, maxAlpha, t));
    }

    private void ApplyAlpha(float a) {
        if (targetOverlay == null) return;
        targetOverlay.color = new Color(glowColor.r, glowColor.g, glowColor.b, a);
        targetOverlay.enabled = a > 0.005f;
    }
}
