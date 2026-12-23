using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public class UIButtonJuice : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, IPointerClickHandler {

    [SerializeField] private float hoverScale = 1.04f;
    [SerializeField] private float pressScaleX = 0.95f;
    [SerializeField] private float pressScaleY = 0.92f;
    [SerializeField] private float pressDropY = 3f;
    [SerializeField] private float speed = 22f;

    private Selectable selectable;
    private RectTransform rectTransform;
    private Vector3 baseScale = Vector3.one;
    private Vector2 baseAnchoredPos;
    private bool baseCaptured;
    private bool isHovered;
    private bool isPressed;
    private float punchTimer;

    private void Awake() {
        rectTransform = GetComponent<RectTransform>();
        CaptureBaseScale();
        selectable = GetComponent<Selectable>();
    }

    private void OnEnable() {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        CaptureBaseScale();
        isHovered = false;
        isPressed = false;
        punchTimer = 0f;
        transform.localScale = baseScale;
        if (rectTransform != null) rectTransform.anchoredPosition = baseAnchoredPos;
    }

    private void OnDisable() {
        isHovered = false;
        isPressed = false;
        punchTimer = 0f;
        if (baseCaptured) {
            transform.localScale = baseScale;
            if (rectTransform != null) rectTransform.anchoredPosition = baseAnchoredPos;
        }
    }

    private void CaptureBaseScale() {
        if (baseCaptured) return;
        baseScale = transform.localScale;
        if (baseScale == Vector3.zero) baseScale = Vector3.one;
        if (rectTransform != null) baseAnchoredPos = rectTransform.anchoredPosition;
        baseCaptured = true;
    }

    private bool IsInteractable => selectable == null || selectable.IsInteractable();

    public void TriggerPulse() {
        punchTimer = 0.14f;
    }

    private void Update() {
        if (!baseCaptured) return;

        Vector3 targetScale = baseScale;
        float targetDrop = 0f;
        if (IsInteractable) {
            if (isPressed) {
                targetScale = new Vector3(baseScale.x * pressScaleX, baseScale.y * pressScaleY, baseScale.z);
                targetDrop = -pressDropY;
            } else if (punchTimer > 0f) {
                punchTimer = Mathf.Max(0f, punchTimer - Time.unscaledDeltaTime);
                float wave = Mathf.Sin((punchTimer / 0.14f) * Mathf.PI);
                targetScale = baseScale * (1f + wave * 0.045f);
            } else if (isHovered) {
                targetScale = baseScale * hoverScale;
            }
        }

        float k = 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime);
        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, k);
        if (rectTransform != null && pressDropY > 0.01f && IsLayoutDriven() == false) {
            Vector2 desired = baseAnchoredPos + new Vector2(0f, targetDrop);
            rectTransform.anchoredPosition = Vector2.Lerp(rectTransform.anchoredPosition, desired, k);
        }
    }

    private bool IsLayoutDriven() {
        if (transform.parent == null) return false;
        return transform.parent.GetComponent<UnityEngine.UI.LayoutGroup>() != null;
    }

    public void OnPointerEnter(PointerEventData eventData) => isHovered = true;
    public void OnPointerExit(PointerEventData eventData) {
        isHovered = false;
        isPressed = false;
    }
    public void OnPointerDown(PointerEventData eventData) {
        if (IsInteractable) isPressed = true;
    }
    public void OnPointerUp(PointerEventData eventData) => isPressed = false;
    public void OnPointerClick(PointerEventData eventData) {
        if (IsInteractable) punchTimer = 0.12f;
    }
}

