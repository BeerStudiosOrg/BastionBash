using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Provides zero-allocation hit-flash visual feedback across all modular child SpriteRenderers.
/// Caches renderer references and base colors once on Awake.
/// </summary>
public class SpriteHitFlash : MonoBehaviour {
    [SerializeField] private Color flashColor = new Color(1f, 0.38f, 0.38f, 1f);
    [SerializeField] private float flashDuration = 0.12f;

    private readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>(12);
    private readonly List<Color> baseColors = new List<Color>(12);
    private Coroutine flashRoutine;
    private WaitForSeconds cachedWait;
    private float cachedWaitDuration = -1f;

    private void Awake() {
        CacheRenderers();
    }

    public void CacheRenderers() {
        renderers.Clear();
        baseColors.Clear();
        GetComponentsInChildren(true, renderers);
        for (int i = renderers.Count - 1; i >= 0; i--) {
            if (IsExcludedRenderer(renderers[i])) {
                renderers.RemoveAt(i);
            }
        }
        for (int i = 0; i < renderers.Count; i++) {
            baseColors.Add(renderers[i].color);
        }
    }

    private bool IsExcludedRenderer(SpriteRenderer sr) {
        if (sr == null) return true;
        Transform t = sr.transform;
        while (t != null) {
            if (t.name.Equals("Shadow", System.StringComparison.OrdinalIgnoreCase) ||
                t.name.IndexOf("HealthBar", System.StringComparison.OrdinalIgnoreCase) >= 0) {
                return true;
            }
            if (t == transform) break;
            t = t.parent;
        }
        return false;
    }

    public void SetBaseColor(Color color) {
        if (renderers.Count == 0) CacheRenderers();
        for (int i = 0; i < renderers.Count; i++) {
            if (renderers[i] != null) {
                baseColors[i] = color;
                renderers[i].color = color;
            }
        }
    }

    public void PlayFlash() {
        if (!gameObject.activeInHierarchy || renderers.Count == 0) return;

        if (flashRoutine != null) {
            StopCoroutine(flashRoutine);
        }
        flashRoutine = StartCoroutine(FlashCoroutine());
    }

    public void RestoreColors() {
        if (flashRoutine != null) {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
        }
        for (int i = 0; i < renderers.Count && i < baseColors.Count; i++) {
            if (renderers[i] != null) {
                renderers[i].color = baseColors[i];
            }
        }
    }

    private IEnumerator FlashCoroutine() {
        for (int i = 0; i < renderers.Count; i++) {
            if (renderers[i] != null) {
                renderers[i].color = flashColor;
            }
        }

        if (cachedWait == null || !Mathf.Approximately(cachedWaitDuration, flashDuration)) {
            cachedWaitDuration = flashDuration;
            cachedWait = new WaitForSeconds(flashDuration);
        }

        yield return cachedWait;

        for (int i = 0; i < renderers.Count && i < baseColors.Count; i++) {
            if (renderers[i] != null) {
                renderers[i].color = baseColors[i];
            }
        }
        flashRoutine = null;
    }

    private void OnDisable() {
        RestoreColors();
    }
}

