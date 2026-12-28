using System.Collections.Generic;
using MyLib.Events;
using UnityEngine;

public class DeploymentUI : MonoBehaviour {
    [Header("Dependencies")]
    [SerializeField] private TroopButton troopButtonPrefab;
    [SerializeField] private Transform horizontalLayoutGroup;
    [SerializeField] private PlayerProfileManager playerProfileManager;
    [SerializeField] private BattleManager battleManager;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private GameObject menuContainer;

    private readonly List<TroopButton> activeButtons = new List<TroopButton>(8);
    private bool dirtyButtons = true;
    private bool hasReceivedStateEvent;
    private CanvasGroup menuCanvasGroup;

    private void Awake() {
        GameObject target = menuContainer != null ? menuContainer : (horizontalLayoutGroup != null ? horizontalLayoutGroup.gameObject : null);
        if (target != null) {
            menuCanvasGroup = target.GetComponent<CanvasGroup>();
            if (menuCanvasGroup == null) menuCanvasGroup = target.AddComponent<CanvasGroup>();
        }
        if (horizontalLayoutGroup != null) {
            var hlg = horizontalLayoutGroup.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            if (hlg != null) {
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
            }
        }
        SetVisible(false);
        SetInteractable(false);
    }

    private void OnEnable() {
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
        EventBus.Subscribe<CampaignUpdatedEvent>(HandleCampaignUpdated);
    }

    private void OnDisable() {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
        EventBus.Unsubscribe<CampaignUpdatedEvent>(HandleCampaignUpdated);
    }

    private void Start() {
        if (activeButtons.Count == 0) {
            GenerateButtons();
        }
        if (!hasReceivedStateEvent) {
            bool visible = gameManager != null &&
                (gameManager.CurrentState == GameState.WavePlaying || gameManager.CurrentState == GameState.WavePaused);
            isShowing = visible;
            SetVisible(visible);
        }
        SetInteractable(gameManager != null && gameManager.CurrentState == GameState.WavePlaying);
        RefreshButtonEnergies();
    }

    private void HandleCampaignUpdated(CampaignUpdatedEvent _) {
        dirtyButtons = true;
    }

    private bool isShowing;

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        hasReceivedStateEvent = true;
        bool show = evt.state == GameState.WavePlaying || evt.state == GameState.WavePaused;
        isShowing = show;
        SetVisible(show);
        SetInteractable(evt.state == GameState.WavePlaying);

        if (show) {
            if (dirtyButtons) {
                GenerateButtons();
            } else {
                RefreshButtonEnergies();
            }
        }
    }

    private void Update() {
        if (!isShowing || battleManager == null) return;
        float exact = battleManager.currentEnergy;
        for (int i = 0; i < activeButtons.Count; i++) {
            if (activeButtons[i] != null) {
                activeButtons[i].SetExactEnergy(exact);
            }
        }
    }

    private void RefreshButtonEnergies() {
        int currentEnergy = battleManager != null ? Mathf.FloorToInt(battleManager.currentEnergy) : 0;
        for (int i = 0; i < activeButtons.Count; i++) {
            if (activeButtons[i] != null) {
                activeButtons[i].SetEnergy(currentEnergy);
            }
        }
    }

    private void SetInteractable(bool interactable) {
        if (menuCanvasGroup == null) return;
        menuCanvasGroup.interactable = interactable;
        menuCanvasGroup.blocksRaycasts = interactable;
    }

    private void SetVisible(bool visible) {
        if (menuContainer != null) {
            menuContainer.SetActive(visible);
        } else if (horizontalLayoutGroup != null) {
            horizontalLayoutGroup.gameObject.SetActive(visible);
        }
    }

    public void GenerateButtons() {
        if (horizontalLayoutGroup == null || troopButtonPrefab == null || playerProfileManager == null) return;

        for (int i = horizontalLayoutGroup.childCount - 1; i >= 0; i--) {
            Destroy(horizontalLayoutGroup.GetChild(i).gameObject);
        }
        activeButtons.Clear();

        List<TroopData> unlockedTroops = playerProfileManager.GetUnlockedTroops();
        unlockedTroops.Sort((a, b) => {
            if (a == null && b == null) return 0;
            if (a == null) return 1;
            if (b == null) return -1;
            int cmp = a.Cost.CompareTo(b.Cost);
            if (cmp != 0) return cmp;
            return string.Compare(a.TroopName, b.TroopName, System.StringComparison.Ordinal);
        });
        int currentEnergy = battleManager != null ? Mathf.FloorToInt(battleManager.currentEnergy) : 0;

        foreach (TroopData data in unlockedTroops) {
            if (data == null) continue;
            TroopButton newButton = Instantiate(troopButtonPrefab, horizontalLayoutGroup);
            int level = playerProfileManager.GetTroopLevel(data.TroopName);
            newButton.Initialize(data, level, currentEnergy);
            activeButtons.Add(newButton);
        }

        dirtyButtons = false;
    }
}
