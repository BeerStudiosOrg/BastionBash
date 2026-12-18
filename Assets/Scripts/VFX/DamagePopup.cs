using TMPro;
using UnityEngine;

public class DamagePopup : MonoBehaviour {
    private TextMeshPro textMesh;
    private float elapsed;
    private float duration = 0.72f;
    private float floatSpeed = 1.15f;
    private Color startColor;
    private Vector3 baseScale;
    private System.Action<DamagePopup> onFinished;

    private void Awake() {
        textMesh = GetComponent<TextMeshPro>();
    }

    public void Setup(string text, Vector3 worldPos, Color color, float scaleMult, System.Action<DamagePopup> returnCallback) {
        if (textMesh == null) textMesh = GetComponent<TextMeshPro>();

        onFinished = returnCallback;
        transform.position = worldPos;
        baseScale = Vector3.one * scaleMult;
        transform.localScale = baseScale * 1.25f;

        startColor = color;
        textMesh.text = text;
        textMesh.color = color;
        elapsed = 0f;
        gameObject.SetActive(true);
    }

    private void Update() {
        elapsed += Time.deltaTime;
        float t = elapsed / duration;
        if (t >= 1f) {
            gameObject.SetActive(false);
            onFinished?.Invoke(this);
            return;
        }

        transform.position += Vector3.up * (floatSpeed * Time.deltaTime);

        if (t < 0.2f) {
            transform.localScale = Vector3.Lerp(baseScale * 1.25f, baseScale, t / 0.2f);
        }

        Color c = startColor;
        c.a = t > 0.5f ? Mathf.Lerp(1f, 0f, (t - 0.5f) / 0.5f) : 1f;
        textMesh.color = c;
    }
}

