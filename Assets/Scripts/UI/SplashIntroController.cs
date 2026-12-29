using MyLib.Settings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Plays the BeerStudios custom animated intro immediately on app launch (from Awake, zero delay)
/// full-screen above the main menu. Uses a realtime Update() state machine with stall/timeout
/// fail-safes, focus-regain resume, and skip gated until 50% of the animation has played.
/// </summary>
public class SplashIntroController : MonoBehaviour, IPointerDownHandler, IPointerClickHandler {
    private static bool hasPlayedThisSession;
    public static bool IsAnySplashPlaying { get; private set; }

    /// <summary>Set by automated PlayMode tests so scenes boot straight into MainMenu without waiting on video playback.</summary>
    public static bool SuppressForTests { get; set; }

    private enum SplashPhase {
        Idle,
        Preparing,
        Playing,
        FadingOut,
        Done
    }

    [Header("Overlay & Video")]
    [SerializeField] private GameObject overlayRoot;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RawImage videoSurface;
    [SerializeField] private AspectRatioFitter videoAspectFitter;
    [SerializeField] private VideoPlayer videoPlayer;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private VideoClip splashClip;
    [SerializeField] private AudioClip splashAudioClip;
    [SerializeField] private MonetizationManager monetizationManager;
    [SerializeField] private GameManager gameManager;

    [Header("Timing")]
    [Range(0f, 1f)]
    [SerializeField] private float minSkipProgress = 0.50f;
    [SerializeField] private float fadeOutDuration = 0.25f;
    [SerializeField] private float prepareTimeoutSeconds = 5.5f;
    [SerializeField] private float frameStallTimeoutSeconds = 1.5f;
    [SerializeField] private float maxWaitSeconds = 8.0f;

    private RenderTexture renderTexture;
    private SplashPhase phase = SplashPhase.Idle;
    private bool isPlaying;
    private bool videoPrepared;
    private bool videoCompletedOrErrored;
    private bool appHasFocus = true;

    private float startRealtime;
    private float videoStartRealtime;
    private float fadeStartRealtime;
    private float lastFrameAdvanceRealtime;
    private long lastObservedFrame = -1;
    private TMPro.TextMeshProUGUI skipHintLabel;
    private float skipHintAlpha;

    public bool IsPlaying => isPlaying;
    public float MinSkipProgress => minSkipProgress;

    public float MinSkipSeconds {
        get {
            double len = splashClip != null && splashClip.length > 0.1 ? splashClip.length : 3.4d;
            return (float)(len * Mathf.Clamp01(minSkipProgress));
        }
    }

    public bool CanSkip {
        get {
            if (!isPlaying || phase != SplashPhase.Playing || !videoPrepared) return false;
            float threshold = MinSkipSeconds;
            float playedByClock = Time.realtimeSinceStartup - videoStartRealtime;
            double playedByVideo = videoPlayer != null ? videoPlayer.time : 0d;
            return playedByClock >= threshold || playedByVideo >= threshold;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSessionFlag() {
        hasPlayedThisSession = false;
        IsAnySplashPlaying = false;
        SuppressForTests = false;
    }

    private void Awake() {
        if (overlayRoot == null) overlayRoot = gameObject;

        if (SuppressForTests || Application.isBatchMode || hasPlayedThisSession || splashClip == null || videoPlayer == null) {
            isPlaying = false;
            IsAnySplashPlaying = false;
            phase = SplashPhase.Done;
            if (overlayRoot != null) overlayRoot.SetActive(false);
            return;
        }

        hasPlayedThisSession = true;
        isPlaying = true;
        IsAnySplashPlaying = true;
        phase = SplashPhase.Preparing;
        startRealtime = Time.realtimeSinceStartup;
        videoPrepared = false;
        videoCompletedOrErrored = false;
        lastObservedFrame = -1;
        EnsureSkipHintLabel();

        monetizationManager?.HideBanner();
        overlayRoot.SetActive(true);
        overlayRoot.transform.SetAsLastSibling();
        if (canvasGroup != null) {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
        }
        if (videoSurface != null) {
            videoSurface.enabled = false;
        }

        // Start playback immediately in Awake() with zero initial delay.
        StartPlayback();
    }

    private void StartPlayback() {
        int texW = splashClip.width > 0 ? (int)splashClip.width : 1920;
        int texH = splashClip.height > 0 ? (int)splashClip.height : 1080;
        renderTexture = new RenderTexture(texW, texH, 0, RenderTextureFormat.ARGB32) {
            name = "BeerStudiosSplashRT",
            useMipMap = false,
            autoGenerateMips = false
        };
        renderTexture.Create();

        if (audioSource != null && audioSource.isPlaying) {
            audioSource.Stop();
        }

        if (videoSurface != null) {
            videoSurface.texture = renderTexture;
            videoSurface.color = Color.white;
            videoSurface.enabled = false; // Revealed once prepared so first frame never flashes uninitialized memory
        }
        if (videoAspectFitter != null && texH > 0) {
            videoAspectFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            videoAspectFitter.aspectRatio = (float)texW / texH;
        }

        videoPlayer.playOnAwake = false;
        videoPlayer.isLooping = false;
        videoPlayer.source = VideoSource.VideoClip;
        videoPlayer.clip = splashClip;
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        videoPlayer.targetTexture = renderTexture;
        videoPlayer.skipOnDrop = true;
        videoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;

        bool muted = SettingsManager.IsAudioMuted;
        if (splashAudioClip != null && audioSource != null) {
            // Video-only MP4 + separate AudioClip avoids Android AAC negative priming sample stalls.
            videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.clip = splashAudioClip;
            audioSource.mute = muted;
        } else if (audioSource != null) {
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.mute = muted;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
            videoPlayer.EnableAudioTrack(0, true);
            videoPlayer.SetTargetAudioSource(0, audioSource);
        } else {
            videoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
            videoPlayer.EnableAudioTrack(0, !muted);
            videoPlayer.SetDirectAudioMute(0, muted);
        }

        UnsubscribeVideoCallbacks();
        videoPlayer.prepareCompleted += HandlePrepareCompleted;
        videoPlayer.loopPointReached += HandleLoopPointReached;
        videoPlayer.errorReceived += HandleErrorReceived;

        startRealtime = Time.realtimeSinceStartup;
        videoPlayer.Prepare();
    }

    private void BeginPlaying(VideoPlayer source) {
        if (phase != SplashPhase.Preparing || videoCompletedOrErrored) return;
        videoPrepared = true;
        phase = SplashPhase.Playing;
        videoStartRealtime = Time.realtimeSinceStartup;
        lastFrameAdvanceRealtime = videoStartRealtime;
        lastObservedFrame = source != null ? source.frame : -1;

        if (videoSurface != null) videoSurface.enabled = true;
        if (source != null) source.Play();
        if (splashAudioClip != null && audioSource != null && !SettingsManager.IsAudioMuted) {
            audioSource.Play();
        }
    }

    private void HandlePrepareCompleted(VideoPlayer source) {
        BeginPlaying(source);
    }

    private void HandleLoopPointReached(VideoPlayer source) {
        videoCompletedOrErrored = true;
    }

    private void HandleErrorReceived(VideoPlayer source, string message) {
        Debug.LogWarning($"[SplashIntroController] Video error, skipping intro: {message}");
        videoCompletedOrErrored = true;
    }

    private void OnApplicationFocus(bool hasFocus) {
        appHasFocus = hasFocus;
        if (!hasFocus || !isPlaying) return;

        lastFrameAdvanceRealtime = Time.realtimeSinceStartup;
        if (phase == SplashPhase.Playing && videoPlayer != null && videoPrepared && !videoPlayer.isPlaying) {
            videoPlayer.Play();
            if (splashAudioClip != null && audioSource != null && !SettingsManager.IsAudioMuted &&
                !audioSource.isPlaying && audioSource.clip != null && audioSource.time < audioSource.clip.length - 0.05f) {
                audioSource.UnPause();
            }
        }
    }

    public void OnPointerDown(PointerEventData eventData) {
        if (CanSkip) BeginFadeOut();
    }

    public void OnPointerClick(PointerEventData eventData) {
        if (CanSkip) BeginFadeOut();
    }

    public void Skip() {
        // Only allow skipping after 50% of the splash animation has played.
        if (!CanSkip) return;
        BeginFadeOut();
    }

    private void BeginFadeOut() {
        if (phase == SplashPhase.FadingOut || phase == SplashPhase.Done) return;
        phase = SplashPhase.FadingOut;
        fadeStartRealtime = Time.realtimeSinceStartup;
        videoCompletedOrErrored = true;

        if (audioSource != null && audioSource.isPlaying) {
            audioSource.Stop();
        }
        // Hold current decoded frame cleanly while fading instead of synchronous Stop() during fade.
        if (videoPlayer != null && videoPlayer.isPlaying) {
            videoPlayer.Pause();
        }
    }

    private void Update() {
        if (!isPlaying) return;

        float now = Time.realtimeSinceStartup;
        float totalElapsed = now - startRealtime;
        float hardLimit = Mathf.Max(maxWaitSeconds, splashClip != null ? (float)splashClip.length + 2.5f : maxWaitSeconds);

        switch (phase) {
            case SplashPhase.Preparing:
                // Fallback poll in case Android misses the prepareCompleted callback.
                if (videoPlayer != null && videoPlayer.isPrepared) {
                    BeginPlaying(videoPlayer);
                    break;
                }
                if (videoCompletedOrErrored || totalElapsed >= prepareTimeoutSeconds || totalElapsed >= hardLimit) {
                    if (!videoPrepared && totalElapsed >= prepareTimeoutSeconds) {
                        Debug.LogWarning("[SplashIntroController] Video prepare timed out, skipping intro.");
                    }
                    BeginFadeOut();
                }
                break;

            case SplashPhase.Playing:
                if (videoCompletedOrErrored || totalElapsed >= hardLimit) {
                    BeginFadeOut();
                    break;
                }
                if (videoPlayer != null) {
                    long f = videoPlayer.frame;
                    if (f != lastObservedFrame && f >= 0) {
                        lastObservedFrame = f;
                        lastFrameAdvanceRealtime = now;
                    }
                    float playedDur = now - videoStartRealtime;
                    if (splashClip != null && splashClip.length > 0.1 && playedDur >= (float)splashClip.length + 0.15f) {
                        BeginFadeOut();
                        break;
                    }
                    if (appHasFocus && playedDur > 0.5f && now - lastFrameAdvanceRealtime >= frameStallTimeoutSeconds) {
                        Debug.LogWarning("[SplashIntroController] Video frame stalled, fading out intro.");
                        BeginFadeOut();
                    }
                }
                UpdateSkipHint(now);
                break;

            case SplashPhase.FadingOut:
                float fadeDur = Mathf.Max(0.05f, fadeOutDuration);
                float t = Mathf.Clamp01((now - fadeStartRealtime) / fadeDur);
                if (canvasGroup != null) {
                    canvasGroup.alpha = 1f - t;
                }
                if (t >= 1f) {
                    CleanupAndHide();
                }
                break;
        }
    }

    private void EnsureSkipHintLabel() {
        if (skipHintLabel != null || overlayRoot == null) return;
        var go = new GameObject("SplashSkipHint", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
        go.layer = overlayRoot.layer;
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(overlayRoot.transform, false);
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-42f, 34f);
        rt.sizeDelta = new Vector2(240f, 38f);
        skipHintLabel = go.GetComponent<TMPro.TextMeshProUGUI>();
        var bodyFont = Resources.Load<TMPro.TMP_FontAsset>("Fonts & Materials/Nunito-ExtraBold SDF");
        if (bodyFont != null) skipHintLabel.font = bodyFont;
        skipHintLabel.text = "Tap to skip";
        skipHintLabel.fontSize = 20f;
        skipHintLabel.alignment = TMPro.TextAlignmentOptions.Right;
        skipHintLabel.color = new Color(1f, 0.98f, 0.95f, 0f);
        skipHintLabel.raycastTarget = false;
        skipHintAlpha = 0f;
    }

    private void UpdateSkipHint(float now) {
        if (skipHintLabel == null) return;
        float target = CanSkip ? 0.62f : 0f;
        skipHintAlpha = Mathf.MoveTowards(skipHintAlpha, target, Time.unscaledDeltaTime * 2.5f);
        skipHintLabel.color = new Color(1f, 0.98f, 0.95f, skipHintAlpha);
    }

    private void UnsubscribeVideoCallbacks() {
        if (videoPlayer == null) return;
        videoPlayer.prepareCompleted -= HandlePrepareCompleted;
        videoPlayer.loopPointReached -= HandleLoopPointReached;
        videoPlayer.errorReceived -= HandleErrorReceived;
    }

    private void CleanupAndHide() {
        if (phase == SplashPhase.Done) return;
        isPlaying = false;
        IsAnySplashPlaying = false;
        phase = SplashPhase.Done;

        UnsubscribeVideoCallbacks();
        if (videoPlayer != null) {
            if (videoPlayer.isPlaying || videoPlayer.isPaused) videoPlayer.Stop();
            videoPlayer.targetTexture = null;
        }

        if (audioSource != null && audioSource.isPlaying) {
            audioSource.Stop();
        }

        if (videoSurface != null) {
            videoSurface.texture = null;
            videoSurface.enabled = false;
        }

        if (renderTexture != null) {
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }

        if (canvasGroup != null) {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
        if (overlayRoot != null) overlayRoot.SetActive(false);

        // Start deferred AdMob/IAP SDK init now that splash playback is complete.
        monetizationManager?.StartDeferredSdks();
        if (gameManager == null || gameManager.CurrentState == GameState.MainMenu) {
            monetizationManager?.ShowBanner();
        }
    }

    private void OnDestroy() {
        if (isPlaying) IsAnySplashPlaying = false;
        UnsubscribeVideoCallbacks();
        if (videoPlayer != null) {
            videoPlayer.targetTexture = null;
        }
        if (renderTexture != null) {
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }
    }
}
