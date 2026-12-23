using UnityEngine;

/// <summary>
/// Gentle idle breathing scale pulse (1.0 -> 1.03) and optional slow rotation (for Victory sunburst rays)
/// using unscaled time so it animates smoothly regardless of timeScale.
/// </summary>
public class UIBreathingPulse : MonoBehaviour {
    [SerializeField] private float amplitude = 0.03f;
    [SerializeField] private float frequency = 2.6f;
    [SerializeField] private float rotateDegreesPerSecond;

    private Vector3 baseScale = Vector3.one;
    private bool captured;

    private void Awake() {
        Capture();
    }

    private void OnEnable() {
        Capture();
        transform.localScale = baseScale;
    }

    private void OnDisable() {
        if (captured) transform.localScale = baseScale;
    }

    private void Capture() {
        if (captured) return;
        baseScale = transform.localScale == Vector3.zero ? Vector3.one : transform.localScale;
        captured = true;
    }

    private void Update() {
        if (amplitude > 0.0001f) {
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * frequency);
            transform.localScale = baseScale * (1f + wave * amplitude);
        }
        if (Mathf.Abs(rotateDegreesPerSecond) > 0.01f) {
            transform.Rotate(0f, 0f, -rotateDegreesPerSecond * Time.unscaledDeltaTime);
        }
    }
}
