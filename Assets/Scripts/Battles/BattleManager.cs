using MyLib.Events;
using UnityEngine;

public class BattleManager : MonoBehaviour {
    [field: SerializeField] public int MaxEnergy { get; private set; } = 100;
    [field: SerializeField] public float currentEnergy { get; private set; } = 25f;
    [field: SerializeField] public float energyRegenRate { get; private set; } = 2.5f;
    [SerializeField] private float startingEnergy = 25f;
    [Tooltip("Energy refunded to the player for every enemy unit slain during an active wave.")]
    [SerializeField] private float killBountyEnergy = CampaignBalance.KillBountyEnergy;
    [SerializeField] private PlayerProfileManager profileManager;

    public float KillBountyEnergy => killBountyEnergy;

    private int baseMaxEnergy;
    private float baseEnergyRegenRate;
    private float baseStartingEnergy;
    private float waveEnergyRegenMultiplier = 1f;
    private bool baseCaptured;
    private bool canGenerateEnergy = false;
    private int lastWholeEnergy = -1;

    private void Awake() {
        CaptureBaseValues();
        ApplyStarPerks();
        currentEnergy = Mathf.Clamp(GetEffectiveStartingEnergy(), 0f, MaxEnergy);
    }

    private void CaptureBaseValues() {
        if (baseCaptured) return;
        baseMaxEnergy = MaxEnergy;
        baseEnergyRegenRate = energyRegenRate;
        baseStartingEnergy = startingEnergy;
        baseCaptured = true;
    }

    private void ApplyStarPerks() {
        CaptureBaseValues();
        if (profileManager == null) {
            profileManager = FindAnyObjectByType<PlayerProfileManager>();
        }
        int stars = profileManager != null ? profileManager.TotalStars : 0;
        MaxEnergy = baseMaxEnergy + StarMilestoneManager.GetMaxEnergyBonus(stars);
        energyRegenRate = baseEnergyRegenRate * StarMilestoneManager.GetEnergyRegenMultiplier(stars) * waveEnergyRegenMultiplier;
    }

    public void SetWaveEnergyRegenMultiplier(float multiplier) {
        waveEnergyRegenMultiplier = Mathf.Max(0.5f, multiplier);
        ApplyStarPerks();
    }

    private float GetEffectiveStartingEnergy() {
        int stars = profileManager != null ? profileManager.TotalStars : 0;
        return baseStartingEnergy + StarMilestoneManager.GetStartingEnergyBonus(stars);
    }

    private void OnEnable() {
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChange);
        EventBus.Subscribe<UnitDiedEvent>(HandleUnitDied);
    }

    private void HandleUnitDied(UnitDiedEvent evt) {
        if (!canGenerateEnergy || evt.faction != Faction.Enemy || evt.isBoss || killBountyEnergy <= 0f) return;
        EnergyBurst(killBountyEnergy);
    }

    private void HandleGameStateChange(GameStateChangedEvent stateChangedEvent) {
        canGenerateEnergy = (stateChangedEvent.state == GameState.WavePlaying);
    }

    private void Update() {
        if (!canGenerateEnergy) return;

        currentEnergy = Mathf.Clamp(currentEnergy + energyRegenRate * Time.deltaTime, 0f, MaxEnergy);
        NotifyIfWholeEnergyChanged();
    }

    private void OnDisable() {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChange);
        EventBus.Unsubscribe<UnitDiedEvent>(HandleUnitDied);
    }

    public void ResetEnergy() {
        ApplyStarPerks();
        currentEnergy = Mathf.Clamp(GetEffectiveStartingEnergy(), 0f, MaxEnergy);
        lastWholeEnergy = -1;
        NotifyIfWholeEnergyChanged();
    }

    public bool TrySpendEnergy(int cost) {
        if (currentEnergy < cost) return false;
        currentEnergy -= cost;
        NotifyIfWholeEnergyChanged();
        return true;
    }

    public void EnergyBurst(float energy) {
        currentEnergy = Mathf.Clamp(currentEnergy + energy, 0f, MaxEnergy);
        NotifyIfWholeEnergyChanged();
    }

    private void NotifyIfWholeEnergyChanged() {
        int whole = Mathf.FloorToInt(currentEnergy);
        if (whole != lastWholeEnergy) {
            lastWholeEnergy = whole;
            EventBus.Publish(new EnergyWholeChangedEvent {
                currentWholeEnergy = whole,
                maxEnergy = MaxEnergy
            });
        }
    }
}
