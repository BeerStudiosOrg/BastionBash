using TMPro;
using UnityEngine;

public class DamagePopup : MonoBehaviour {
    private TextMeshPro textMesh;
    private float elapsed;
    private float duration = 0.72f;
    private float velocityY = 1.15f;
    private float velocityX;
    private Color startColor;
    private Vector3 baseScale;
    private System.Action<DamagePopup> onFinished;

    private void Awake() {
        textMesh = GetComponent<TextMeshPro>();
    }

    public void Setup(string text, Vector3 worldPos, Color color, float scaleMult, float moveSpeedY, float driftX, System.Action<DamagePopup> returnCallback) {
        if (textMesh == null) textMesh = GetComponent<TextMeshPro>();

        onFinished = returnCallback;
        transform.position = worldPos;
        baseScale = Vector3.one * scaleMult;
        transform.localScale = baseScale * 1.32f;

        velocityY = moveSpeedY;
        velocityX = driftX;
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

        transform.position += new Vector3(velocityX, velocityY, 0f) * Time.deltaTime;
        velocityY *= Mathf.Exp(-1.8f * Time.deltaTime);

        if (t < 0.18f) {
            transform.localScale = Vector3.Lerp(baseScale * 1.32f, baseScale, t / 0.18f);
        }

        Color c = startColor;
        c.a = t > 0.52f ? Mathf.Lerp(1f, 0f, (t - 0.52f) / 0.48f) : 1f;
        textMesh.color = c;
    }
}
