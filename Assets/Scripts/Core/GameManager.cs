using MyLib.Events;
using UnityEngine;

public enum GameState {
    MainMenu,
    WavePlaying,
    WavePaused,
    WaveWin,
    WaveLost,
}

public struct GameStateChangedEvent : IEvent {
    public GameState state;
}

public class GameManager : MonoBehaviour {
    [Header("Core Managers")]
    [SerializeField] private BattleManager battleManager;
    [SerializeField] private DeploymentManager deploymentManager;
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private PlayerProfileManager profileManager;
    [SerializeField] private MonetizationManager monetizationManager;

    private GameState currentState = GameState.MainMenu;
    private float battleSpeedMultiplier = 1f;
    private bool lastOutcomeWasDefeat;

    public GameState CurrentState => currentState;
    public float BattleSpeedMultiplier => battleSpeedMultiplier;
    public int CurrentWaveNumber => waveManager != null ? waveManager.CurrentWaveNumber : 1;
    public WaveRewardResult LastWaveReward { get; private set; }
    public string LastDefeatObjectiveName { get; private set; } = string.Empty;
    public float LastDefeatObjectiveHpRatio { get; private set; }
    public bool LastDefeatShieldActive { get; private set; }
    public DamageType LastDefeatShieldType { get; private set; }
    public float LastWaveClearSeconds { get; private set; }
    public float LastWaveParSeconds { get; private set; }

    private void Awake() {
        Application.targetFrameRate = 60;
    }

    private void Start() {
        EnterMainMenu();
    }

    private void OnEnable() {
        EventBus.Subscribe<OnCaveDestroyedEvent>(HandleCaveDestroyed);
        EventBus.Subscribe<WaveObjectiveClearedEvent>(HandleWaveObjectiveCleared);
        EventBus.Subscribe<BossShieldStalemateDefeatEvent>(HandleBossShieldStalemateDefeat);
    }

    private void OnDisable() {
        EventBus.Unsubscribe<OnCaveDestroyedEvent>(HandleCaveDestroyed);
        EventBus.Unsubscribe<WaveObjectiveClearedEvent>(HandleWaveObjectiveCleared);
        EventBus.Unsubscribe<BossShieldStalemateDefeatEvent>(HandleBossShieldStalemateDefeat);
    }

    private void HandleBossShieldStalemateDefeat(BossShieldStalemateDefeatEvent evt) {
        if (currentState != GameState.WavePlaying) return;
        CompleteWaveLoss(true, evt.requiredType);
    }

    private void HandleCaveDestroyed(OnCaveDestroyedEvent caveDestroyedEvent) {
        if (currentState != GameState.WavePlaying || caveDestroyedEvent.cave == null) return;

        Faction losingFaction = caveDestroyedEvent.cave.CaveFaction;
        if (losingFaction == Faction.Enemy) {
            CompleteWaveWin();
        } else if (losingFaction == Faction.Player) {
            CompleteWaveLoss();
        }
    }

    private void HandleWaveObjectiveCleared(WaveObjectiveClearedEvent evt) {
        if (currentState != GameState.WavePlaying) return;
        CompleteWaveWin();
    }

    public void EnterMainMenu() {
        Time.timeScale = 1f;
        lastOutcomeWasDefeat = false;
        deploymentManager?.ClearActiveTroops();
        waveManager?.AbortWave();
        currentState = GameState.MainMenu;
        if (!SplashIntroController.IsAnySplashPlaying) {
            monetizationManager?.ShowBanner();
        }
        EventBus.Publish(new GameStateChangedEvent { state = currentState });
    }

    public void StartSelectedWave() {
        int waveToPlay = profileManager != null ? profileManager.SelectedWave : 1;
        StartWave(waveToPlay);
    }

    public void StartWave(int waveNumber) {
        if (waveManager != null && waveManager.TotalWaveCount > 0 &&
            (waveNumber < 1 || waveNumber > waveManager.TotalWaveCount)) {
            Debug.LogError($"[GameManager] Cannot start invalid wave {waveNumber} (valid: 1..{waveManager.TotalWaveCount}).");
            return;
        }

        Time.timeScale = battleSpeedMultiplier;
        profileManager?.SetSelectedWave(waveNumber);
        monetizationManager?.ResetWaveAdLimits();
        monetizationManager?.HideBanner();

        deploymentManager?.ClearActiveTroops();
        battleManager?.ResetEnergy();

        currentState = GameState.WavePlaying;
        waveManager?.StartWave(waveNumber);
        EventBus.Publish(new GameStateChangedEvent { state = currentState });
    }

    public void PauseWave() {
        if (currentState != GameState.WavePlaying) return;
        currentState = GameState.WavePaused;
        Time.timeScale = 0f;
        EventBus.Publish(new GameStateChangedEvent { state = currentState });
    }

    public void ResumeWave() {
        if (currentState != GameState.WavePaused) return;
        currentState = GameState.WavePlaying;
        Time.timeScale = battleSpeedMultiplier;
        EventBus.Publish(new GameStateChangedEvent { state = currentState });
    }

    public void ToggleBattleSpeed() {
        battleSpeedMultiplier = Mathf.Approximately(battleSpeedMultiplier, 1f) ? 2f : 1f;
        if (currentState == GameState.WavePlaying) {
            Time.timeScale = battleSpeedMultiplier;
        }
    }

    public void RestartWave() {
        int wave = CurrentWaveNumber;
        bool wasDefeat = lastOutcomeWasDefeat;
        lastOutcomeWasDefeat = false;
        if (monetizationManager != null && monetizationManager.ShouldShowInterstitialAfterWave(wave, wave, wasDefeat)) {
            monetizationManager.ShowInterstitial(() => StartWave(wave));
        } else {
            StartWave(wave);
        }
    }

    public void StartNextWave() {
        int completedWave = CurrentWaveNumber;
        int nextWave = Mathf.Min(PlayerProfileManager.TotalCampaignWaves, completedWave + 1);
        lastOutcomeWasDefeat = false;
        if (monetizationManager != null && monetizationManager.ShouldShowInterstitialAfterWave(completedWave, nextWave, false)) {
            monetizationManager.ShowInterstitial(() => StartWave(nextWave));
        } else {
            StartWave(nextWave);
        }
    }

    private void CompleteWaveWin() {
        if (currentState != GameState.WavePlaying) return;
        lastOutcomeWasDefeat = false;
        ProcessWinProgression();
        EventBus.Publish(new GameStateChangedEvent { state = GameState.WaveWin });
    }

    private void ProcessWinProgression() {
        currentState = GameState.WaveWin;
        Time.timeScale = 1f;
        monetizationManager?.ShowBanner();

        if (profileManager != null) {
            bool isBoss = waveManager != null && waveManager.IsCurrentWaveBoss;
            LastWaveClearSeconds = waveManager != null ? waveManager.WaveElapsedTime : 0f;
            LastWaveParSeconds = CampaignBalance.GetParSeconds(CurrentWaveNumber);
            LastWaveReward = profileManager.RecordWaveVictory(CurrentWaveNumber, isBoss, CalculateCurrentStars());
        }
    }

    /// <summary>Star rating for the wave in progress, using Citadel HP AND clear time vs per-wave par.</summary>
    public int CalculateCurrentStars() {
        CaveBase citadel = waveManager != null ? waveManager.PlayerCave : null;
        if (citadel == null || citadel.HealthComponent == null || citadel.HealthComponent.MaxHealth <= 0) {
            return CampaignBalance.MaxStars;
        }
        float ratio = (float)citadel.HealthComponent.CurrentHealth / citadel.HealthComponent.MaxHealth;
        float elapsed = waveManager != null ? waveManager.WaveElapsedTime : 0f;
        return CampaignBalance.CalculateStars(ratio, elapsed, CurrentWaveNumber);
    }

    private void CompleteWaveLoss(bool forceShieldHeld = false, DamageType forcedShieldType = DamageType.Piercing) {
        if (currentState != GameState.WavePlaying) return;
        lastOutcomeWasDefeat = true;
        LastDefeatShieldActive = forceShieldHeld;
        LastDefeatShieldType = forcedShieldType;
        LastWaveClearSeconds = waveManager != null ? waveManager.WaveElapsedTime : 0f;
        LastWaveParSeconds = CampaignBalance.GetParSeconds(CurrentWaveNumber);
        if (waveManager != null) {
            waveManager.GetCurrentObjectiveStatus(out string objName, out float objRatio);
            LastDefeatObjectiveName = objName;
            LastDefeatObjectiveHpRatio = objRatio;
            if (!forceShieldHeld && waveManager.ActiveBossShield != null && waveManager.ActiveBossShield.IsShieldActive) {
                LastDefeatShieldActive = true;
                LastDefeatShieldType = waveManager.ActiveBossShield.CurrentShieldType;
            }
        } else {
            LastDefeatObjectiveName = "Enemy Stronghold";
            LastDefeatObjectiveHpRatio = 0f;
        }
        currentState = GameState.WaveLost;
        Time.timeScale = 1f;
        monetizationManager?.ShowBanner();

        if (profileManager != null) {
            LastWaveReward = profileManager.RecordWaveDefeat(CurrentWaveNumber);
        }
        EventBus.Publish(new GameStateChangedEvent { state = GameState.WaveLost });
    }

    private void OnApplicationPause(bool paused) {
        if (paused && !Application.isEditor && currentState == GameState.WavePlaying) {
            // Fullscreen ads own pausing/auto-resuming via MonetizationManager.
            if (monetizationManager != null && monetizationManager.IsFullscreenAdActive) {
                return;
            }
            PauseWave();
        }
    }
}
