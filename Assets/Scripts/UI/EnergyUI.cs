using System.Collections;
using System.Collections.Generic;
using MyLib.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class EnergyUI : MonoBehaviour {
    [SerializeField] private GameObject containerObject;
    [SerializeField] private Image fillBar;
    [SerializeField] private TextMeshProUGUI energyText;
    [SerializeField] private BattleManager battleManager;
    [SerializeField] private GameManager gameManager;

    [Header("Opt-in Rewarded Ad Boost")]
    [SerializeField] private Button energyBoostButton;
    [SerializeField] private UIButtonJuice energyBoostJuice;
    [SerializeField] private TextMeshProUGUI energyBoostLabel;
    [SerializeField] private UIBreathingPulse energyBoostPulse;
    [SerializeField] private MonetizationManager monetizationManager;
    [SerializeField] private float rewardedEnergyAmount = 30f;

    private int lastDisplayedWhole = -1;
    private bool isBattleActive;
    private bool hasReceivedStateEvent;
    private float smoothFill;
    private float lastWrittenFill = -1f;
    private bool lastBoostVisible;
    private float lastBoostAlpha = -1f;
    private CanvasGroup containerCanvasGroup;
    private CanvasGroup boostCanvasGroup;
    private Vector3 baseContainerScale = Vector3.one;
    private Vector3 baseTextScale = Vector3.one;
    private Color baseFillColor = Color.white;
    private bool baseVisualsCaptured;
    private bool isCountingSurge;
    private Coroutine surgeRoutine;
    private readonly List<GameObject> activeSurgeObjects = new List<GameObject>(12);

    private void Awake() {
        if (containerObject != null) {
            containerCanvasGroup = containerObject.GetComponent<CanvasGroup>();
            if (containerCanvasGroup == null) containerCanvasGroup = containerObject.AddComponent<CanvasGroup>();
            baseContainerScale = containerObject.transform.localScale;
            containerObject.SetActive(false);
        }
        if (energyText != null) baseTextScale = energyText.transform.localScale;
        if (fillBar != null) baseFillColor = fillBar.color;
        baseVisualsCaptured = true;
        SetInteractable(false);
        if (energyBoostJuice == null && energyBoostButton != null) {
            energyBoostJuice = energyBoostButton.GetComponent<UIButtonJuice>();
        }
        if (energyBoostButton != null) {
            boostCanvasGroup = energyBoostButton.GetComponent<CanvasGroup>();
            energyBoostButton.onClick.AddListener(OnEnergyBoostClicked);
        }
    }

    private void OnEnable() {
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
    }

    private void OnDisable() {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
        StopSurgeVFXImmediate();
    }

    private void Start() {
        if (!hasReceivedStateEvent && gameManager != null) {
            isBattleActive = gameManager.CurrentState == GameState.WavePlaying || gameManager.CurrentState == GameState.WavePaused;
            if (containerObject != null) containerObject.SetActive(isBattleActive);
        }
        SetInteractable(gameManager != null && gameManager.CurrentState == GameState.WavePlaying);
        RefreshBoostButton();
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        hasReceivedStateEvent = true;
        isBattleActive = evt.state == GameState.WavePlaying || evt.state == GameState.WavePaused;
        if (containerObject != null) containerObject.SetActive(isBattleActive);
        SetInteractable(evt.state == GameState.WavePlaying);
        if (evt.state == GameState.WavePlaying) {
            lastDisplayedWhole = -1;
            if (battleManager != null && battleManager.MaxEnergy > 0) {
                smoothFill = battleManager.currentEnergy / battleManager.MaxEnergy;
                lastWrittenFill = smoothFill;
                if (fillBar != null) fillBar.fillAmount = smoothFill;
            }
            RefreshBoostButton();
        }
    }

    private void Update() {
        if (!isBattleActive || battleManager == null) return;

        if (fillBar != null && battleManager.MaxEnergy > 0) {
            float target = Mathf.Clamp01(battleManager.currentEnergy / battleManager.MaxEnergy);
            if (Mathf.Abs(smoothFill - target) > 0.0005f) {
                smoothFill = Mathf.Lerp(smoothFill, target, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
                if (Mathf.Abs(smoothFill - target) <= 0.0005f) smoothFill = target;
            }
            if (Mathf.Abs(smoothFill - lastWrittenFill) > 0.0005f) {
                lastWrittenFill = smoothFill;
                fillBar.fillAmount = smoothFill;
            }
        }

        if (energyBoostButton != null && battleManager.MaxEnergy > 0) {
            bool available = monetizationManager != null && monetizationManager.CanUseRewardedEnergy;
            bool lowEnergy = (battleManager.currentEnergy / battleManager.MaxEnergy) < 0.30f;
            bool showBoost = available;
            if (energyBoostButton.gameObject.activeSelf != showBoost || showBoost != lastBoostVisible) {
                lastBoostVisible = showBoost;
                energyBoostButton.gameObject.SetActive(showBoost);
            }
            bool wantPulse = showBoost && lowEnergy;
            if (energyBoostPulse != null && energyBoostPulse.enabled != wantPulse) {
                energyBoostPulse.enabled = wantPulse;
            }
            float wantAlpha = lowEnergy ? 1f : 0.82f;
            if (boostCanvasGroup != null && Mathf.Abs(wantAlpha - lastBoostAlpha) > 0.001f) {
                lastBoostAlpha = wantAlpha;
                boostCanvasGroup.alpha = wantAlpha;
            }
        }

        int whole = Mathf.FloorToInt(battleManager.currentEnergy);
        if (!isCountingSurge && whole != lastDisplayedWhole) {
            lastDisplayedWhole = whole;
            if (energyText != null) {
                energyText.text = $"{whole} / {battleManager.MaxEnergy}";
            }
        }
    }

    private void OnEnergyBoostClicked() {
        if (monetizationManager == null || battleManager == null || !monetizationManager.CanUseRewardedEnergy) return;
        HapticsHelper.LightImpact();
        energyBoostJuice?.TriggerPulse();
        EventBus.Publish(new UIClickEvent());

        if (energyBoostButton != null) energyBoostButton.interactable = false;
        monetizationManager.ShowRewardedAd("energy_surge", success => {
            if (success) {
                float beforeEnergy = battleManager.currentEnergy;
                battleManager.EnergyBurst(rewardedEnergyAmount);
                TriggerEnergySurgeVFX(rewardedEnergyAmount, beforeEnergy, battleManager.currentEnergy);
            }
            RefreshBoostButton();
        });
    }

    /// <summary>Plays a juicy cyan-gold bar punch, fill flash, count-up, spark burst, and floating +N popup.</summary>
    public void TriggerEnergySurgeVFX(float amount, float startEnergy, float endEnergy) {
        if (!isActiveAndEnabled || containerObject == null || !containerObject.activeInHierarchy) return;
        if (!baseVisualsCaptured) {
            baseContainerScale = containerObject.transform.localScale;
            if (energyText != null) baseTextScale = energyText.transform.localScale;
            if (fillBar != null) baseFillColor = fillBar.color;
            baseVisualsCaptured = true;
        }
        StopSurgeVFXImmediate();
        HapticsHelper.MediumImpact();
        surgeRoutine = StartCoroutine(EnergySurgeRoutine(amount, startEnergy, endEnergy));
    }

    private void StopSurgeVFXImmediate() {
        if (surgeRoutine != null) {
            StopCoroutine(surgeRoutine);
            surgeRoutine = null;
        }
        isCountingSurge = false;
        if (baseVisualsCaptured) {
            if (containerObject != null) containerObject.transform.localScale = baseContainerScale;
            if (energyText != null) energyText.transform.localScale = baseTextScale;
            if (fillBar != null) fillBar.color = baseFillColor;
        }
        for (int i = activeSurgeObjects.Count - 1; i >= 0; i--) {
            if (activeSurgeObjects[i] != null) Destroy(activeSurgeObjects[i]);
        }
        activeSurgeObjects.Clear();
    }

    private IEnumerator EnergySurgeRoutine(float amount, float startEnergy, float endEnergy) {
        Transform vfxParent = containerObject.transform;
        RectTransform barRt = fillBar != null ? fillBar.rectTransform : containerObject.GetComponent<RectTransform>();
        Vector2 originLocal = Vector2.zero;
        if (barRt != null) {
            Rect r = barRt.rect;
            float fillRatio = battleManager != null && battleManager.MaxEnergy > 0
                ? Mathf.Clamp01(endEnergy / battleManager.MaxEnergy)
                : 0.7f;
            Vector3 tipWorld = barRt.TransformPoint(new Vector3(Mathf.Lerp(r.xMin, r.xMax, fillRatio), r.center.y, 0f));
            originLocal = (Vector2)vfxParent.InverseTransformPoint(tipWorld);
        }

        // 1. Floating "+30" surge popup text (matching Hearthwood font & outline material).
        GameObject popupGo = new GameObject("EnergySurgePopup", typeof(RectTransform), typeof(TextMeshProUGUI));
        popupGo.transform.SetParent(vfxParent, false);
        popupGo.transform.SetAsLastSibling();
        activeSurgeObjects.Add(popupGo);
        var popupRt = popupGo.GetComponent<RectTransform>();
        popupRt.anchorMin = new Vector2(0.5f, 0.5f);
        popupRt.anchorMax = new Vector2(0.5f, 0.5f);
        popupRt.sizeDelta = new Vector2(180f, 54f);
        popupRt.anchoredPosition = originLocal + new Vector2(0f, 18f);
        var popupTmp = popupGo.GetComponent<TextMeshProUGUI>();
        if (energyText != null) {
            popupTmp.font = energyText.font;
            popupTmp.fontSharedMaterial = energyText.fontSharedMaterial;
        }
        popupTmp.text = $"+{Mathf.RoundToInt(amount)}";
        popupTmp.fontSize = 46f;
        popupTmp.fontStyle = FontStyles.Bold;
        popupTmp.alignment = TextAlignmentOptions.Center;
        popupTmp.color = new Color(1f, 0.92f, 0.30f, 1f);
        popupTmp.outlineWidth = 0.26f;
        popupTmp.outlineColor = new Color32(0x1E, 0x14, 0x0E, 0xFF);
        popupTmp.raycastTarget = false;

        // 2. Expanding flash ring centered on the fill tip.
        GameObject ringGo = new GameObject("EnergySurgeGlow", typeof(RectTransform), typeof(Image));
        ringGo.transform.SetParent(vfxParent, false);
        ringGo.transform.SetAsLastSibling();
        activeSurgeObjects.Add(ringGo);
        var ringRt = ringGo.GetComponent<RectTransform>();
        ringRt.sizeDelta = new Vector2(64f, 64f);
        ringRt.anchoredPosition = originLocal;
        ringRt.localRotation = Quaternion.Euler(0f, 0f, 45f);
        var ringImg = ringGo.GetComponent<Image>();
        ringImg.color = new Color(0.38f, 0.95f, 1f, 0.85f);
        ringImg.raycastTarget = false;

        // 3. Eight radial cyan/gold energy sparks.
        const int sparkCount = 8;
        var sparkRts = new RectTransform[sparkCount];
        var sparkImgs = new Image[sparkCount];
        var sparkDirs = new Vector2[sparkCount];
        var sparkSpeeds = new float[sparkCount];
        Color cyanSpark = new Color(0.38f, 0.96f, 1f, 1f);
        Color goldSpark = new Color(1f, 0.89f, 0.34f, 1f);

        for (int i = 0; i < sparkCount; i++) {
            float angle = (i * (360f / sparkCount) + 22.5f) * Mathf.Deg2Rad;
            sparkDirs[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            sparkSpeeds[i] = i % 2 == 0 ? 115f : 86f;

            var sGo = new GameObject($"EnergySpark_{i}", typeof(RectTransform), typeof(Image));
            sGo.transform.SetParent(vfxParent, false);
            sGo.transform.SetAsLastSibling();
            activeSurgeObjects.Add(sGo);
            var srt = sGo.GetComponent<RectTransform>();
            srt.sizeDelta = i % 2 == 0 ? new Vector2(14f, 14f) : new Vector2(10f, 10f);
            srt.anchoredPosition = originLocal;
            srt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var simg = sGo.GetComponent<Image>();
            simg.color = i % 2 == 0 ? cyanSpark : goldSpark;
            simg.raycastTarget = false;
            sparkRts[i] = srt;
            sparkImgs[i] = simg;
        }
        popupGo.transform.SetAsLastSibling();

        const float totalDuration = 1.15f;
        const float punchDuration = 0.45f;
        const float flashDuration = 0.65f;
        const float countDuration = 0.36f;
        isCountingSurge = true;
        Color flashCyan = new Color(0.42f, 0.96f, 1f, 1f);
        Color flashGold = new Color(1f, 0.91f, 0.42f, 1f);
        float elapsed = 0f;

        while (elapsed < totalDuration) {
            elapsed += Time.unscaledDeltaTime;

            // Bar & text scale punch (overshoot -> slight tuck -> settle).
            if (elapsed <= punchDuration) {
                float u = Mathf.Clamp01(elapsed / punchDuration);
                float scaleMul = u < 0.30f
                    ? Mathf.Lerp(1f, 1.18f, u / 0.30f)
                    : u < 0.65f
                        ? Mathf.Lerp(1.18f, 0.96f, (u - 0.30f) / 0.35f)
                        : Mathf.Lerp(0.96f, 1f, (u - 0.65f) / 0.35f);
                containerObject.transform.localScale = baseContainerScale * scaleMul;
                if (energyText != null) {
                    float tMul = 1f + (scaleMul - 1f) * 1.45f;
                    energyText.transform.localScale = baseTextScale * tMul;
                }
            } else {
                containerObject.transform.localScale = baseContainerScale;
                if (energyText != null) energyText.transform.localScale = baseTextScale;
            }

            // Fill bar electric flash: white -> cyan -> gold -> original.
            if (fillBar != null) {
                if (elapsed <= flashDuration) {
                    float fu = Mathf.Clamp01(elapsed / flashDuration);
                    fillBar.color = fu < 0.25f
                        ? Color.Lerp(Color.white, flashCyan, fu / 0.25f)
                        : fu < 0.55f
                            ? Color.Lerp(flashCyan, flashGold, (fu - 0.25f) / 0.30f)
                            : Color.Lerp(flashGold, baseFillColor, (fu - 0.55f) / 0.45f);
                } else {
                    fillBar.color = baseFillColor;
                }
            }

            // Smooth whole-number count-up.
            if (energyText != null && battleManager != null) {
                if (elapsed <= countDuration) {
                    float cu = Mathf.Clamp01(elapsed / countDuration);
                    int shown = Mathf.RoundToInt(Mathf.Lerp(startEnergy, endEnergy, 1f - Mathf.Pow(1f - cu, 2f)));
                    energyText.text = $"{shown} / {battleManager.MaxEnergy}";
                    lastDisplayedWhole = shown;
                } else if (isCountingSurge) {
                    isCountingSurge = false;
                    int finalWhole = Mathf.FloorToInt(battleManager.currentEnergy);
                    energyText.text = $"{finalWhole} / {battleManager.MaxEnergy}";
                    lastDisplayedWhole = finalWhole;
                }
            }

            // Glow diamond expand & fade.
            if (ringRt != null && ringImg != null) {
                float ru = Mathf.Clamp01(elapsed / 0.58f);
                float re = 1f - Mathf.Pow(1f - ru, 3f);
                ringRt.localScale = Vector3.one * Mathf.Lerp(0.45f, 2.0f, re);
                ringImg.color = new Color(0.38f, 0.95f, 1f, (1f - ru) * 0.78f);
            }

            // Sparks radiate & shrink.
            float su = Mathf.Clamp01(elapsed / 0.72f);
            float se = 1f - Mathf.Pow(1f - su, 2.5f);
            for (int i = 0; i < sparkCount; i++) {
                sparkRts[i].anchoredPosition = originLocal + sparkDirs[i] * (sparkSpeeds[i] * se);
                sparkRts[i].localScale = Vector3.one * Mathf.Lerp(1.2f, 0.12f, su);
                Color sc = sparkImgs[i].color;
                sc.a = 1f - su;
                sparkImgs[i].color = sc;
            }

            // Floating "+30" popup rise, bounce, and fade.
            float pu = Mathf.Clamp01(elapsed / totalDuration);
            float pe = 1f - Mathf.Pow(1f - pu, 3f);
            popupRt.anchoredPosition = originLocal + new Vector2(0f, 18f + 78f * pe);
            float pScale = pu < 0.16f
                ? Mathf.Lerp(0.45f, 1.35f, pu / 0.16f)
                : pu < 0.30f
                    ? Mathf.Lerp(1.35f, 1.0f, (pu - 0.16f) / 0.14f)
                    : 1.0f;
            popupRt.localScale = Vector3.one * pScale;
            Color pc = popupTmp.color;
            pc.a = pu < 0.72f ? 1f : 1f - (pu - 0.72f) / 0.28f;
            popupTmp.color = pc;

            yield return null;
        }

        surgeRoutine = null;
        StopSurgeVFXImmediate();
    }

    private void SetInteractable(bool interactable) {
        if (containerCanvasGroup == null) return;
        containerCanvasGroup.interactable = interactable;
        containerCanvasGroup.blocksRaycasts = interactable;
    }

    private void RefreshBoostButton() {
        if (energyBoostButton == null) return;
        bool available = monetizationManager != null && monetizationManager.CanUseRewardedEnergy;
        energyBoostButton.gameObject.SetActive(available);
        energyBoostButton.interactable = available;
        if (energyBoostLabel != null) {
            energyBoostLabel.text = available ? "+30" : "USED";
        }
    }
}
