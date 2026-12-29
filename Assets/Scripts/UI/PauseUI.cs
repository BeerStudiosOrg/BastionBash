using MyLib.Events;
using MyLib.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PauseUI : MonoBehaviour {
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private PlayerProfileManager profileManager;
    [SerializeField] private GameAudioController audioController;
    [SerializeField] private QuitUI quitUI;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button soundButton;
    [SerializeField] private Image soundButtonIcon;
    [SerializeField] private Sprite soundOnSprite;
    [SerializeField] private Sprite soundOffSprite;
    [SerializeField] private TextMeshProUGUI soundButtonLabel;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private TextMeshProUGUI musicValueLabel;
    [SerializeField] private Slider sfxSlider;
    [SerializeField] private TextMeshProUGUI sfxValueLabel;
    [SerializeField] private CanvasGroup musicRowGroup;
    [SerializeField] private CanvasGroup sfxRowGroup;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button quitButton;

    private bool suppressSliderEvents;

    private void Awake() {
        if (pausePanel != null) pausePanel.SetActive(false);
        if (resumeButton != null) resumeButton.onClick.AddListener(OnResumeClicked);
        if (restartButton != null) restartButton.onClick.AddListener(OnRestartClicked);
        if (soundButton != null) soundButton.onClick.AddListener(OnSoundClicked);
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(OnMainMenuClicked);
        if (quitButton != null) quitButton.onClick.AddListener(OnQuitClicked);
        if (musicSlider != null) musicSlider.onValueChanged.AddListener(OnMusicSliderChanged);
        if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(OnSfxSliderChanged);
    }

    private void OnEnable() {
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
        SettingsManager.OnAudioMuteChanged += HandleAudioMuteChanged;
    }

    private void OnDisable() {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
        SettingsManager.OnAudioMuteChanged -= HandleAudioMuteChanged;
    }

    private void HandleAudioMuteChanged(bool _) {
        RefreshSoundControls();
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        bool show = evt.state == GameState.WavePaused;
        if (pausePanel != null) pausePanel.SetActive(show);
        if (show) RefreshSoundControls();
    }

    private void RefreshSoundControls() {
        bool muted = audioController != null && audioController.IsMuted;
        if (soundButtonLabel != null && audioController != null) {
            soundButtonLabel.text = muted ? "SOUND: OFF" : "SOUND: ON";
        }
        if (soundButtonIcon != null && soundOnSprite != null && soundOffSprite != null) {
            soundButtonIcon.sprite = muted ? soundOffSprite : soundOnSprite;
        }
        float dimAlpha = muted ? 0.48f : 1f;
        if (musicRowGroup != null) musicRowGroup.alpha = dimAlpha;
        if (sfxRowGroup != null) sfxRowGroup.alpha = dimAlpha;

        suppressSliderEvents = true;
        float mVol = profileManager != null ? profileManager.MusicVolume : 1f;
        float sVol = profileManager != null ? profileManager.SfxVolume : 1f;
        if (musicSlider != null) musicSlider.value = mVol;
        if (sfxSlider != null) sfxSlider.value = sVol;
        if (musicValueLabel != null) musicValueLabel.text = $"{Mathf.RoundToInt(mVol * 100f)}%";
        if (sfxValueLabel != null) sfxValueLabel.text = $"{Mathf.RoundToInt(sVol * 100f)}%";
        suppressSliderEvents = false;
    }

    private void OnMusicSliderChanged(float value) {
        if (suppressSliderEvents) return;
        float clamped = Mathf.Clamp01(value);
        profileManager?.SetMusicVolume(clamped);
        if (musicValueLabel != null) musicValueLabel.text = $"{Mathf.RoundToInt(clamped * 100f)}%";
        audioController?.RefreshMixVolumes();
    }

    private void OnSfxSliderChanged(float value) {
        if (suppressSliderEvents) return;
        float clamped = Mathf.Clamp01(value);
        profileManager?.SetSfxVolume(clamped);
        if (sfxValueLabel != null) sfxValueLabel.text = $"{Mathf.RoundToInt(clamped * 100f)}%";
        audioController?.RefreshMixVolumes();
    }

    private void OnResumeClicked() {
        EventBus.Publish(new UIClickEvent());
        gameManager?.ResumeWave();
    }

    private void OnRestartClicked() {
        EventBus.Publish(new UIClickEvent());
        gameManager?.RestartWave();
    }

    private void OnSoundClicked() {
        audioController?.ToggleMute();
        EventBus.Publish(new UIClickEvent());
        RefreshSoundControls();
    }

    private void OnMainMenuClicked() {
        EventBus.Publish(new UIClickEvent());
        gameManager?.EnterMainMenu();
    }

    private void OnQuitClicked() {
        EventBus.Publish(new UIClickEvent());
        quitUI?.OpenQuitDialog();
    }
}
