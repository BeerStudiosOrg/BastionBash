using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public class UIPanelAnimator : MonoBehaviour {
    public enum EntranceStyle {
        PopScale,
        SlideDown,
        SlideUp
    }

    [SerializeField] private EntranceStyle style = EntranceStyle.PopScale;
    [SerializeField] private float duration = 0.18f;
    [SerializeField] private float startScale = 0.92f;
    [SerializeField] private float slideDistance = 38f;

    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;
    private Vector3 restScale = Vector3.one;
    private Vector2 restAnchoredPos;
    private bool baseCaptured;
    private float elapsed;
    private bool animating;

    private void Awake() {
        CaptureRestPose();
    }

    private void OnEnable() {
        CaptureRestPose();
        PlayEntrance();
    }

    private void OnDisable() {
        animating = false;
        if (baseCaptured) {
            if (rectTransform != null) {
                rectTransform.localScale = restScale;
                rectTransform.anchoredPosition = restAnchoredPos;
            }
            if (canvasGroup != null) {
                canvasGroup.alpha = 1f;
            }
        }
    }

    public void PlayEntrance() {
        CaptureRestPose();
        elapsed = 0f;
        animating = true;
        ApplyProgress(0f);
    }

    private void CaptureRestPose() {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (canvasGroup == null) {
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }
        if (!baseCaptured && rectTransform != null) {
            restScale = rectTransform.localScale == Vector3.zero ? Vector3.one : rectTransform.localScale;
            restAnchoredPos = rectTransform.anchoredPosition;
            baseCaptured = true;
        }
    }

    private void Update() {
        if (!animating) return;

        elapsed += Time.unscaledDeltaTime;
        float t = duration > 0.001f ? Mathf.Clamp01(elapsed / duration) : 1f;
        ApplyProgress(t);
        if (t >= 1f) {
            animating = false;
        }
    }

    private void ApplyProgress(float t) {
        if (canvasGroup != null) {
            canvasGroup.alpha = Mathf.Lerp(0.12f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.4f)));
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        if (rectTransform == null) return;

        if (style == EntranceStyle.PopScale) {
            float overshoot = EaseOutBack(t);
            float scale = Mathf.LerpUnclamped(startScale, 1f, overshoot);
            rectTransform.localScale = restScale * scale;
            rectTransform.anchoredPosition = restAnchoredPos;
        } else {
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float dir = style == EntranceStyle.SlideDown ? 1f : -1f;
            rectTransform.anchoredPosition = restAnchoredPos + new Vector2(0f, slideDistance * dir * (1f - eased));
            rectTransform.localScale = restScale;
        }
    }

    private static float EaseOutBack(float t) {
        const float c1 = 1.35f;
        const float c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }
}

