using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public class UIButtonJuice : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, IPointerClickHandler {

    [SerializeField] private float hoverScale = 1.045f;
    [SerializeField] private float pressScale = 0.93f;
    [SerializeField] private float speed = 18f;

    private Selectable selectable;
    private Vector3 baseScale = Vector3.one;
    private bool baseCaptured;
    private bool isHovered;
    private bool isPressed;
    private float punchTimer;

    private void Awake() {
        CaptureBaseScale();
        selectable = GetComponent<Selectable>();
    }

    private void OnEnable() {
        CaptureBaseScale();
        isHovered = false;
        isPressed = false;
        punchTimer = 0f;
        transform.localScale = baseScale;
    }

    private void OnDisable() {
        isHovered = false;
        isPressed = false;
        punchTimer = 0f;
        if (baseCaptured) {
            transform.localScale = baseScale;
        }
    }

    private void CaptureBaseScale() {
        if (baseCaptured) return;
        baseScale = transform.localScale;
        if (baseScale == Vector3.zero) baseScale = Vector3.one;
        baseCaptured = true;
    }

    private bool IsInteractable => selectable == null || selectable.IsInteractable();

    public void TriggerPulse() {
        punchTimer = 0.14f;
    }

    private void Update() {
        if (!baseCaptured) return;

        float targetMul = 1f;
        if (IsInteractable) {
            if (isPressed) {
                targetMul = pressScale;
            } else if (punchTimer > 0f) {
                punchTimer = Mathf.Max(0f, punchTimer - Time.unscaledDeltaTime);
                float wave = Mathf.Sin((punchTimer / 0.14f) * Mathf.PI);
                targetMul = 1f + wave * 0.08f;
            } else if (isHovered) {
                targetMul = hoverScale;
            }
        }

        Vector3 targetScale = baseScale * targetMul;
        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));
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

