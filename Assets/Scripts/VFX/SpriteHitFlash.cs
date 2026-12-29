using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Multi-tint zero-allocation hit-flash controller driving SiegeFront/SpriteFlash via MaterialPropertyBlock
/// across all modular child SpriteRenderers (with graceful color-tint fallback).
/// Supports Neutral, Super Effective (gold-white + horizontal knock-jiggle), Resisted/Overpenetration
/// (cool dim grey @ 50%), Boss Special Windup pulse, and Slime Queen death inflate flash.
/// </summary>
public class SpriteHitFlash : MonoBehaviour {
    private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
    private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");

    public static readonly Color NeutralFlashColor = Color.white;
    public static readonly Color SuperEffectiveFlashColor = new Color32(0xFF, 0xF2, 0xA6, 0xFF);
    public static readonly Color ResistedFlashColor = new Color32(0xC7, 0xD0, 0xD9, 0xFF);
    public static readonly Color BossWindupRedColor = new Color32(0xFF, 0x4D, 0x42, 0xFF);
    public static readonly Color NecroWindupCyanColor = new Color32(0x42, 0xF5, 0xE6, 0xFF);

    [SerializeField] private Color flashColor = Color.white;
    [SerializeField] private float flashDuration = 0.06f;
    [SerializeField] private Material flashMaterial;

    private readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>(12);
    private readonly List<Color> baseColors = new List<Color>(12);
    private MaterialPropertyBlock propBlock;
    private bool flashActive;
    private bool flashIsWindup;
    private float flashElapsed;
    private float flashTotal;
    private Color activeFlashColor;
    private float activePeakAmount;
    private bool jiggleActive;
    private float jiggleElapsed;
    private Transform jiggleTarget;
    private Vector3 jiggleBaseLocalPos;
    private bool hasShaderFlash;

    private void Awake() {
        propBlock = new MaterialPropertyBlock();
        if (flashMaterial == null) {
            flashMaterial = Resources.Load<Material>("SiegeFront_SpriteFlash");
        }
        CacheRenderers();
        enabled = false;
    }

    public void SetFlashMaterial(Material mat) {
        flashMaterial = mat;
        CacheRenderers();
    }

    public void CacheRenderers() {
        renderers.Clear();
        baseColors.Clear();
        hasShaderFlash = false;
        GetComponentsInChildren(true, renderers);
        for (int i = renderers.Count - 1; i >= 0; i--) {
            if (IsExcludedRenderer(renderers[i])) {
                renderers.RemoveAt(i);
            }
        }
        for (int i = 0; i < renderers.Count; i++) {
            var sr = renderers[i];
            if (flashMaterial != null) {
                sr.sharedMaterial = flashMaterial;
            }
            if (sr.sharedMaterial != null && sr.sharedMaterial.HasProperty(FlashAmountId)) {
                hasShaderFlash = true;
            }
            baseColors.Add(sr.color);
        }

        if (jiggleTarget == null) {
            Transform vr = transform.Find("VisualRoot");
            jiggleTarget = vr != null ? vr : null;
        }
    }

    private bool IsExcludedRenderer(SpriteRenderer sr) {
        if (sr == null) return true;
        Transform t = sr.transform;
        while (t != null) {
            if (t.name.Equals("Shadow", System.StringComparison.OrdinalIgnoreCase) ||
                t.name.IndexOf("HealthBar", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                t.name.IndexOf("Telegraph", System.StringComparison.OrdinalIgnoreCase) >= 0) {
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

    /// <summary>Default neutral hit flash (#FFFFFF, 0.06s).</summary>
    public void PlayFlash() {
        PlayCustomFlash(flashColor, flashDuration, 1f, false);
    }

    /// <summary>Drives exact Damage Matrix feedback tier per production spec §3.3 &amp; §5.4.</summary>
    public void PlayTierFlash(float multiplier) {
        if (multiplier > 1.1f) {
            PlayCustomFlash(SuperEffectiveFlashColor, 0.09f, 1f, true);
        } else if (multiplier < 0.9f) {
            PlayCustomFlash(ResistedFlashColor, 0.04f, 0.50f, false);
        } else {
            PlayCustomFlash(NeutralFlashColor, 0.06f, 1f, false);
        }
    }

    public void PlayCustomFlash(Color color, float duration, float peakAmount, bool knockJiggle) {
        if (!gameObject.activeInHierarchy || renderers.Count == 0) return;

        flashActive = true;
        flashIsWindup = false;
        flashElapsed = 0f;
        flashTotal = Mathf.Max(0.02f, duration);
        activeFlashColor = color;
        activePeakAmount = Mathf.Clamp01(peakAmount);
        ApplyFlashState(activeFlashColor, activePeakAmount);

        if (knockJiggle && jiggleTarget != null) {
            if (!jiggleActive) {
                jiggleBaseLocalPos = jiggleTarget.localPosition;
            } else {
                jiggleTarget.localPosition = jiggleBaseLocalPos;
            }
            jiggleActive = true;
            jiggleElapsed = 0f;
        }
        enabled = true;
    }

    /// <summary>Boss anticipation cue: 2 rapid pulses between accentColor and white across windup window.</summary>
    public void PlayWindupFlash(float duration, Color accentColor) {
        if (!gameObject.activeInHierarchy || renderers.Count == 0) return;
        flashActive = true;
        flashIsWindup = true;
        flashElapsed = 0f;
        flashTotal = Mathf.Max(0.1f, duration);
        activeFlashColor = accentColor;
        enabled = true;
    }

    public void PlayInflateFlash(float duration) {
        PlayCustomFlash(Color.white, Mathf.Max(0.08f, duration), 1f, false);
    }

    public void RestoreColors() {
        flashActive = false;
        flashIsWindup = false;
        if (jiggleActive) {
            jiggleActive = false;
            if (jiggleTarget != null) jiggleTarget.localPosition = jiggleBaseLocalPos;
        }
        enabled = false;
        ApplyFlashState(Color.white, 0f);
        for (int i = 0; i < renderers.Count && i < baseColors.Count; i++) {
            if (renderers[i] != null) {
                renderers[i].color = baseColors[i];
            }
        }
    }

    private void Update() {
        float dt = Time.deltaTime;
        if (flashActive) {
            flashElapsed += dt;
            if (flashElapsed >= flashTotal) {
                flashActive = false;
                flashIsWindup = false;
                ApplyFlashState(Color.white, 0f);
            } else if (flashIsWindup) {
                float t = Mathf.Clamp01(flashElapsed / flashTotal);
                float wave = Mathf.PingPong(t * 4f, 1f);
                Color c = Color.Lerp(activeFlashColor, Color.white, wave);
                float amt = 0.45f + 0.50f * Mathf.Sin(t * Mathf.PI * 4f) * 0.5f + 0.25f;
                ApplyFlashState(c, Mathf.Clamp01(amt));
            }
        }

        if (jiggleActive) {
            if (jiggleTarget == null) {
                jiggleActive = false;
            } else {
                const float jiggleDur = 0.08f;
                jiggleElapsed += dt;
                if (jiggleElapsed >= jiggleDur) {
                    jiggleTarget.localPosition = jiggleBaseLocalPos;
                    jiggleActive = false;
                } else {
                    float u = Mathf.Clamp01(jiggleElapsed / jiggleDur);
                    float offset = Mathf.Sin(u * Mathf.PI * 3f) * 0.04f * (1f - u);
                    jiggleTarget.localPosition = jiggleBaseLocalPos + new Vector3(offset, 0f, 0f);
                }
            }
        }

        if (!flashActive && !jiggleActive) {
            enabled = false;
        }
    }

    private void ApplyFlashState(Color color, float amount) {
        if (propBlock == null) propBlock = new MaterialPropertyBlock();
        for (int i = 0; i < renderers.Count; i++) {
            var sr = renderers[i];
            if (sr == null) continue;
            if (hasShaderFlash) {
                if (amount <= 0.001f) {
                    sr.SetPropertyBlock(null);
                } else {
                    sr.GetPropertyBlock(propBlock);
                    propBlock.SetColor(FlashColorId, color);
                    propBlock.SetFloat(FlashAmountId, amount);
                    sr.SetPropertyBlock(propBlock);
                }
            } else {
                sr.color = amount > 0.001f ? Color.Lerp(baseColors[i], color, amount) : baseColors[i];
            }
        }
    }

    private void OnDisable() {
        RestoreColors();
    }
}
