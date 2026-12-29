using System;
using MyLib.Events;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class QuitUI : MonoBehaviour {
    [Header("Containers")]
    [SerializeField] private GameObject quitOverlay;
    [SerializeField] private GameObject quitPanel;

    [Header("Dependencies")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private UpgradeShopUI upgradeShopUI;
    [SerializeField] private MonetizationManager monetizationManager;
    [SerializeField] private BattleHUDUI battleHudUI;
    [SerializeField] private HowToPlayUI howToPlayUI;
    [SerializeField] private MainMenuUI mainMenuUI;
    [SerializeField] private PauseUI pauseUI;
    [SerializeField] private SplashIntroController splashIntro;

    [Header("Controls")]
    [SerializeField] private Button confirmQuitButton;
    [SerializeField] private Button cancelQuitButton;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI messageText;

    public bool IsOpen => quitOverlay != null && quitOverlay.activeSelf;
    public bool HasQuitRequested { get; private set; }
    public bool SuppressRuntimeQuitForTests { get; set; }

    public event Action QuitRequested;

    private void Awake() {
        if (quitOverlay != null) quitOverlay.SetActive(false);
        if (confirmQuitButton != null) confirmQuitButton.onClick.AddListener(ConfirmQuit);
        if (cancelQuitButton != null) cancelQuitButton.onClick.AddListener(CloseQuitDialog);
    }

    private void OnEnable() {
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
    }

    private void OnDisable() {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
    }

    private void Update() {
        bool cancelPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        if (!cancelPressed && Gamepad.current != null) {
            cancelPressed = Gamepad.current.buttonEast.wasPressedThisFrame;
        }
        if (cancelPressed) {
            HandleBackNavigation();
        }
    }

    public void HandleBackNavigation() {
        if (splashIntro != null && splashIntro.IsPlaying) {
            if (splashIntro.CanSkip) splashIntro.Skip();
            return;
        }

        if (monetizationManager != null && monetizationManager.IsAdOverlayActive) {
            return;
        }

        if (IsOpen) {
            CloseQuitDialog();
            return;
        }

        if (mainMenuUI != null && mainMenuUI.IsRemoveAdsPopupOpen) {
            mainMenuUI.CloseRemoveAdsPopup();
            return;
        }

        if (mainMenuUI != null && mainMenuUI.IsStarMilestonesPopupOpen) {
            mainMenuUI.CloseStarMilestonesPopup();
            return;
        }

        if (battleHudUI != null && battleHudUI.IsShieldTutorialOpen) {
            battleHudUI.DismissShieldTutorial();
            return;
        }

        if (howToPlayUI != null && howToPlayUI.IsOpen) {
            howToPlayUI.Close();
            return;
        }

        if (upgradeShopUI != null && upgradeShopUI.IsOpen) {
            upgradeShopUI.CloseShop();
            return;
        }

        if (gameManager != null && gameManager.CurrentState == GameState.WavePlaying) {
            EventBus.Publish(new UIClickEvent());
            gameManager.PauseWave();
            return;
        }

        if (gameManager == null ||
            gameManager.CurrentState == GameState.MainMenu ||
            gameManager.CurrentState == GameState.WavePaused ||
            gameManager.CurrentState == GameState.WaveWin ||
            gameManager.CurrentState == GameState.WaveLost) {
            EventBus.Publish(new UIClickEvent());
            OpenQuitDialog();
        }
    }

    private GameObject hiddenPausePanel;

    public void OpenQuitDialog() {
        if (quitOverlay == null) return;

        bool inPausedWave = gameManager != null && gameManager.CurrentState == GameState.WavePaused;
        if (inPausedWave) {
            // Temporarily hide PausePanel so RESUME / EXIT GAME don't peek behind QuitPanel (UI-22).
            var pauseGo = pauseUI != null ? pauseUI.transform.Find("SafeArea/PausePanel")?.gameObject : GameObject.Find("PausePanel");
            if (pauseGo != null && pauseGo.activeSelf) {
                hiddenPausePanel = pauseGo;
                hiddenPausePanel.SetActive(false);
            }
        }
        if (titleText != null) {
            titleText.text = inPausedWave ? "LEAVE BATTLEFIELD?" : "EXIT GAME?";
        }
        if (messageText != null) {
            messageText.text = inPausedWave
                ? "Current wave progress will be abandoned, while campaign unlocks and gold remain saved."
                : "Your campaign progress and upgrades are saved automatically.";
        }

        quitOverlay.SetActive(true);
        if (quitPanel != null && !quitPanel.activeSelf) {
            quitPanel.SetActive(true);
        }

        var safeFitter = quitOverlay.GetComponentInChildren<SafeAreaFitter>(true);
        if (safeFitter != null) {
            safeFitter.ForceRefresh();
        }
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es != null && cancelQuitButton != null) {
            es.SetSelectedGameObject(cancelQuitButton.gameObject);
        }
    }

    public void CloseQuitDialog() {
        EventBus.Publish(new UIClickEvent());
        HideQuitDialogSilently();
    }

    public void ConfirmQuit() {
        EventBus.Publish(new UIClickEvent());
        SaveManager.FlushPendingSaves();
        HasQuitRequested = true;
        HideQuitDialogSilently();
        QuitRequested?.Invoke();

        if (SuppressRuntimeQuitForTests) return;

#if UNITY_EDITOR
        if (Application.isEditor) {
            UnityEditor.EditorApplication.isPlaying = false;
            return;
        }
#endif
        Application.Quit();
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        if (evt.state == GameState.WavePlaying ||
            evt.state == GameState.WaveWin ||
            evt.state == GameState.WaveLost) {
            HideQuitDialogSilently();
        }
    }

    private void HideQuitDialogSilently() {
        if (quitOverlay != null) quitOverlay.SetActive(false);
        if (hiddenPausePanel != null && gameManager != null && gameManager.CurrentState == GameState.WavePaused) {
            hiddenPausePanel.SetActive(true);
        }
        hiddenPausePanel = null;
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es != null) es.SetSelectedGameObject(null);
    }
}

