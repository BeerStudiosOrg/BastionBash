using MyLib.Combat;
using UnityEngine;

/// <summary>
/// Lightweight SpriteRenderer-based world health bar that avoids world-space Canvas GC overhead in pooled units.
/// Automatically hides at 100% HP or upon death, and shows briefly whenever damaged.
/// </summary>
public class WorldHealthBar : MonoBehaviour {
    [SerializeField] private UnitHealth healthTarget;
    [SerializeField] private Transform barRoot;
    [SerializeField] private Transform fillTransform;
    [SerializeField] private SpriteRenderer bgRenderer;
    [SerializeField] private SpriteRenderer fillRenderer;
    [SerializeField] private float baseWidth = 1.0f;
    [SerializeField] private float hideDelay = 2.5f;

    private float visibleTimer;
    private Vector3 baseFillScale = Vector3.one;
    private Quaternion initialRootRotation = Quaternion.identity;

    private void Awake() {
        if (healthTarget == null) healthTarget = GetComponentInParent<UnitHealth>();
        if (fillTransform != null) baseFillScale = fillTransform.localScale;
        if (barRoot != null) initialRootRotation = barRoot.rotation;
        SetVisible(false);
    }

    private void OnEnable() {
        if (healthTarget != null) {
            healthTarget.OnHealthChanged.AddListener(HandleHealthChanged);
            HandleHealthChanged(healthTarget.CurrentHealth, healthTarget.MaxHealth);
        }
    }

    private void OnDisable() {
        if (healthTarget != null) {
            healthTarget.OnHealthChanged.RemoveListener(HandleHealthChanged);
        }
    }

    private void LateUpdate() {
        // Keep health bar orientation unflipped even when VisualRoot flips -X for enemy facing!
        if (barRoot != null && barRoot.lossyScale.x < 0f) {
            Vector3 s = barRoot.localScale;
            s.x = -s.x;
            barRoot.localScale = s;
        }
        if (barRoot != null && barRoot.gameObject.activeSelf && visibleTimer > 0f) {
            visibleTimer -= Time.deltaTime;
            if (visibleTimer <= 0f) {
                SetVisible(false);
            }
        }
    }

    private void HandleHealthChanged(int current, int max) {
        float ratio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
        if (fillTransform != null) {
            fillTransform.localScale = new Vector3(baseFillScale.x * ratio, baseFillScale.y, baseFillScale.z);
            fillTransform.localPosition = new Vector3(-(1f - ratio) * baseWidth * 0.5f, 0f, -0.01f);
        }

        if (current <= 0 || current >= max) {
            visibleTimer = 0f;
            SetVisible(false);
        } else {
            visibleTimer = hideDelay;
            SetVisible(true);
        }
    }

    private void SetVisible(bool visible) {
        if (barRoot != null) {
            barRoot.gameObject.SetActive(visible);
        } else {
            if (bgRenderer != null) bgRenderer.enabled = visible;
            if (fillRenderer != null) fillRenderer.enabled = visible;
        }
    }
}

