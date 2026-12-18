using TMPro;
using UnityEngine;

[RequireComponent(typeof(TextMeshProUGUI))]
public class AnimatedCounterTMP : MonoBehaviour {
    [SerializeField] private string format = "{0}";
    [SerializeField] private float countSpeed = 12f;

    private TextMeshProUGUI tmp;
    private float displayedValue;
    private int targetValue;
    private int lastPrintedValue = int.MinValue;
    private Vector3 baseScale = Vector3.one;
    private float punchTimer;
    private bool initialized;

    private void Awake() {
        tmp = GetComponent<TextMeshProUGUI>();
        baseScale = transform.localScale == Vector3.zero ? Vector3.one : transform.localScale;
    }

    private void OnEnable() {
        if (tmp == null) tmp = GetComponent<TextMeshProUGUI>();
        if (baseScale == Vector3.zero) baseScale = Vector3.one;
        transform.localScale = baseScale;
    }

    public void ConfigureFormat(string customFormat) {
        if (!string.IsNullOrEmpty(customFormat)) {
            format = customFormat;
        }
    }

    public void SetValue(int newValue, bool instant = false) {
        if (tmp == null) tmp = GetComponent<TextMeshProUGUI>();
        if (!initialized || instant || !gameObject.activeInHierarchy) {
            initialized = true;
            targetValue = newValue;
            displayedValue = newValue;
            lastPrintedValue = newValue;
            if (tmp != null) tmp.text = string.Format(format, newValue);
            return;
        }

        if (newValue != targetValue) {
            targetValue = newValue;
            punchTimer = 0.18f;
        }
    }

    private void Update() {
        if (!initialized) return;
        float dt = Time.unscaledDeltaTime;

        if (Mathf.Abs(displayedValue - targetValue) > 0.1f) {
            displayedValue = Mathf.Lerp(displayedValue, targetValue, 1f - Mathf.Exp(-countSpeed * dt));
            int rounded = Mathf.RoundToInt(displayedValue);
            if (Mathf.Abs(displayedValue - targetValue) <= 0.6f) {
                displayedValue = targetValue;
                rounded = targetValue;
            }
            if (rounded != lastPrintedValue) {
                lastPrintedValue = rounded;
                if (tmp != null) tmp.text = string.Format(format, rounded);
            }
        } else if (lastPrintedValue != targetValue) {
            lastPrintedValue = targetValue;
            if (tmp != null) tmp.text = string.Format(format, targetValue);
        }

        if (punchTimer > 0f) {
            punchTimer = Mathf.Max(0f, punchTimer - dt);
            float bump = Mathf.Sin((punchTimer / 0.18f) * Mathf.PI) * 0.12f;
            transform.localScale = baseScale * (1f + bump);
        } else if (transform.localScale != baseScale) {
            transform.localScale = baseScale;
        }
    }
}

