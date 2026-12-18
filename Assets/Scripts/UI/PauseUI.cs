using MyLib.Events;
using MyLib.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PauseUI : MonoBehaviour {
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private GameAudioController audioController;
    [SerializeField] private QuitUI quitUI;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button soundButton;
    [SerializeField] private TextMeshProUGUI soundButtonLabel;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button quitButton;

    private void Awake() {
        if (pausePanel != null) pausePanel.SetActive(false);
        if (resumeButton != null) resumeButton.onClick.AddListener(OnResumeClicked);
        if (restartButton != null) restartButton.onClick.AddListener(OnRestartClicked);
        if (soundButton != null) soundButton.onClick.AddListener(OnSoundClicked);
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(OnMainMenuClicked);
        if (quitButton != null) quitButton.onClick.AddListener(OnQuitClicked);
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
        RefreshSoundLabel();
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        bool show = evt.state == GameState.WavePaused;
        if (pausePanel != null) pausePanel.SetActive(show);
        if (show) RefreshSoundLabel();
    }

    private void RefreshSoundLabel() {
        if (soundButtonLabel != null && audioController != null) {
            soundButtonLabel.text = audioController.IsMuted ? "SOUND: OFF" : "SOUND: ON";
        }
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
        RefreshSoundLabel();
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

