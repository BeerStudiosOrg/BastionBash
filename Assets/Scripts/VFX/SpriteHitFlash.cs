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

    private void Awake() {
        CacheRenderers();
    }

    public void CacheRenderers() {
        renderers.Clear();
        baseColors.Clear();
        GetComponentsInChildren(true, renderers);
        for (int i = 0; i < renderers.Count; i++) {
            baseColors.Add(renderers[i] != null ? renderers[i].color : Color.white);
        }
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

        yield return new WaitForSeconds(flashDuration);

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

