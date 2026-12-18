using UnityEngine;
using UnityEngine.UI;

public class SmoothHealthBar : MonoBehaviour {
    [SerializeField] private Image primaryFill;
    [SerializeField] private Image damageTrailFill;
    [SerializeField] private RectTransform shakeTarget;
    [SerializeField] private float fillLerpSpeed = 14f;
    [SerializeField] private float trailDelay = 0.25f;
    [SerializeField] private float trailLerpSpeed = 4.5f;

    private float targetRatio = 1f;
    private float currentRatio = 1f;
    private float trailRatio = 1f;
    private float trailWaitTimer;
    private float shakeTimer;
    private Vector2 baseAnchoredPos;
    private bool baseCaptured;

    private void Awake() {
        CaptureBase();
    }

    private void OnEnable() {
        CaptureBase();
        shakeTimer = 0f;
        if (shakeTarget != null && baseCaptured) {
            shakeTarget.anchoredPosition = baseAnchoredPos;
        }
    }

    private void CaptureBase() {
        if (baseCaptured) return;
        if (shakeTarget == null) shakeTarget = transform as RectTransform;
        if (shakeTarget != null) {
            baseAnchoredPos = shakeTarget.anchoredPosition;
            baseCaptured = true;
        }
    }

    public void SetInstant(float ratio) {
        float clamped = Mathf.Clamp01(ratio);
        targetRatio = clamped;
        currentRatio = clamped;
        trailRatio = clamped;
        trailWaitTimer = 0f;
        shakeTimer = 0f;

        if (primaryFill != null) primaryFill.fillAmount = clamped;
        if (damageTrailFill != null) damageTrailFill.fillAmount = clamped;
        if (shakeTarget != null && baseCaptured) shakeTarget.anchoredPosition = baseAnchoredPos;
    }

    public void SetTarget(float ratio, bool isDamage = false) {
        float clamped = Mathf.Clamp01(ratio);
        bool lostHp = clamped < targetRatio - 0.001f;
        targetRatio = clamped;

        if (primaryFill != null) {
            // Immediate feedback snap if frame update is disabled or minimal change
            if (!gameObject.activeInHierarchy) {
                currentRatio = clamped;
                primaryFill.fillAmount = clamped;
            }
        }

        if (lostHp || isDamage) {
            trailWaitTimer = trailDelay;
            shakeTimer = 0.16f;
        } else if (clamped > trailRatio) {
            trailRatio = clamped;
            if (damageTrailFill != null) damageTrailFill.fillAmount = trailRatio;
        }
    }

    private void Update() {
        float dt = Time.unscaledDeltaTime;

        if (Mathf.Abs(currentRatio - targetRatio) > 0.0005f) {
            currentRatio = Mathf.Lerp(currentRatio, targetRatio, 1f - Mathf.Exp(-fillLerpSpeed * dt));
            if (Mathf.Abs(currentRatio - targetRatio) <= 0.001f) currentRatio = targetRatio;
            if (primaryFill != null) primaryFill.fillAmount = currentRatio;
        }

        if (damageTrailFill != null) {
            if (trailWaitTimer > 0f) {
                trailWaitTimer -= dt;
            } else if (trailRatio > targetRatio + 0.0005f) {
                trailRatio = Mathf.Lerp(trailRatio, targetRatio, 1f - Mathf.Exp(-trailLerpSpeed * dt));
                if (trailRatio <= targetRatio + 0.001f) trailRatio = targetRatio;
                damageTrailFill.fillAmount = trailRatio;
            } else if (trailRatio < targetRatio) {
                trailRatio = targetRatio;
                damageTrailFill.fillAmount = trailRatio;
            }
        }

        if (shakeTarget != null && baseCaptured) {
            if (shakeTimer > 0f) {
                shakeTimer = Mathf.Max(0f, shakeTimer - dt);
                float strength = (shakeTimer / 0.16f) * 4.5f;
                float ox = Mathf.Sin(Time.unscaledTime * 75f) * strength;
                shakeTarget.anchoredPosition = baseAnchoredPos + new Vector2(ox, 0f);
            } else if (shakeTarget.anchoredPosition != baseAnchoredPos) {
                shakeTarget.anchoredPosition = baseAnchoredPos;
            }
        }
    }
}

