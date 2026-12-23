using System.Collections;
using MyLib.Settings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Plays the BeerStudios custom animated intro once per app launch full-screen above the main menu.
/// Supports tap-to-skip, Back-button skip, audio mute setting, and safe fallback timeout.
/// </summary>
public class SplashIntroController : MonoBehaviour, IPointerClickHandler {
    private static bool hasPlayedThisSession;
    public static bool IsAnySplashPlaying { get; private set; }

    /// <summary>Set by automated PlayMode tests so scenes boot straight into MainMenu without waiting on video playback.</summary>
    public static bool SuppressForTests { get; set; }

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
    [SerializeField] private float fadeOutDuration = 0.25f;
    [SerializeField] private float prepareTimeoutSeconds = 5.5f;
    [SerializeField] private float maxWaitSeconds = 8.0f;

    private RenderTexture renderTexture;
    private bool isPlaying;
    private bool isClosing;
    private bool videoCompletedOrErrored;
    private bool videoPrepared;

    public bool IsPlaying => isPlaying;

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
            if (overlayRoot != null) overlayRoot.SetActive(false);
            return;
        }

        hasPlayedThisSession = true;
        isPlaying = true;
        IsAnySplashPlaying = true;
        isClosing = false;
        monetizationManager?.HideBanner();
        overlayRoot.SetActive(true);
        overlayRoot.transform.SetAsLastSibling();
        if (canvasGroup != null) {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
        }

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

        videoPlayer.prepareCompleted += HandlePrepareCompleted;
        videoPlayer.loopPointReached += HandleLoopPointReached;
        videoPlayer.errorReceived += HandleErrorReceived;

        videoPlayer.Prepare();
        StartCoroutine(PlaybackGuardRoutine());
    }

    private void HandlePrepareCompleted(VideoPlayer source) {
        videoPrepared = true;
        if (isClosing) return;
        if (videoSurface != null) videoSurface.enabled = true;
        source.Play();
        if (splashAudioClip != null && audioSource != null && !SettingsManager.IsAudioMuted) {
            audioSource.Play();
        }
    }

    private void HandleLoopPointReached(VideoPlayer source) {
        videoCompletedOrErrored = true;
    }

    private void HandleErrorReceived(VideoPlayer source, string message) {
        Debug.LogWarning($"[SplashIntroController] Video error, skipping intro: {message}");
        videoCompletedOrErrored = true;
    }

    public void OnPointerClick(PointerEventData eventData) {
        Skip();
    }

    public void Skip() {
        if (!isPlaying || isClosing) return;
        videoCompletedOrErrored = true;
    }

    private IEnumerator PlaybackGuardRoutine() {
        float elapsed = 0f;
        float hardLimit = Mathf.Max(maxWaitSeconds, splashClip != null ? (float)splashClip.length + 2.5f : maxWaitSeconds);

        while (!videoCompletedOrErrored && elapsed < hardLimit) {
            // If prepare stalls on an exotic codec, bail out cleanly after prepareTimeoutSeconds.
            if (!videoPrepared && elapsed > prepareTimeoutSeconds) {
                Debug.LogWarning("[SplashIntroController] Video prepare timed out, skipping intro.");
                break;
            }
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        isClosing = true;
        float fade = 0f;
        while (fade < fadeOutDuration && canvasGroup != null) {
            fade += Time.unscaledDeltaTime;
            canvasGroup.alpha = 1f - Mathf.Clamp01(fade / Mathf.Max(0.01f, fadeOutDuration));
            yield return null;
        }

        CleanupAndHide();
    }

    private void CleanupAndHide() {
        isPlaying = false;
        IsAnySplashPlaying = false;
        isClosing = true;

        if (videoPlayer != null) {
            videoPlayer.prepareCompleted -= HandlePrepareCompleted;
            videoPlayer.loopPointReached -= HandleLoopPointReached;
            videoPlayer.errorReceived -= HandleErrorReceived;
            if (videoPlayer.isPlaying) videoPlayer.Stop();
            videoPlayer.targetTexture = null;
        }

        if (audioSource != null && audioSource.isPlaying) {
            audioSource.Stop();
        }

        if (videoSurface != null) {
            videoSurface.texture = null;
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
        if (gameManager == null || gameManager.CurrentState == GameState.MainMenu) {
            monetizationManager?.ShowBanner();
        }
    }

    private void OnDestroy() {
        if (isPlaying) IsAnySplashPlaying = false;
        if (videoPlayer != null) {
            videoPlayer.prepareCompleted -= HandlePrepareCompleted;
            videoPlayer.loopPointReached -= HandleLoopPointReached;
            videoPlayer.errorReceived -= HandleErrorReceived;
            videoPlayer.targetTexture = null;
        }
        if (renderTexture != null) {
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }
    }
}
