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

    private void Awake() {
        SetVisible(false);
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
            SetVisible(visible);
        }
        RefreshButtonEnergies();
    }

    private void HandleCampaignUpdated(CampaignUpdatedEvent _) {
        dirtyButtons = true;
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        hasReceivedStateEvent = true;
        bool show = evt.state == GameState.WavePlaying || evt.state == GameState.WavePaused;
        SetVisible(show);

        if (show) {
            if (dirtyButtons) {
                GenerateButtons();
            } else {
                RefreshButtonEnergies();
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
