using MyLib.Events;
using UnityEngine;

public struct BattleStats {
    public int enemiesSlain;
    public int troopsDeployed;
    public int troopsLost;
    public float battleSeconds;

    public string FormattedTime {
        get {
            int total = Mathf.Max(0, Mathf.RoundToInt(battleSeconds));
            return $"{total / 60}:{total % 60:00}";
        }
    }
}

/// <summary>
/// Listens to combat events and records per-wave statistics shown on the Victory/Defeat screens.
/// Purely observational: it never changes gameplay state.
/// </summary>
public class BattleStatsTracker : MonoBehaviour {
    private BattleStats current;
    private bool tracking;

    public BattleStats Current => current;

    private void OnEnable() {
        EventBus.Subscribe<WaveStartedEvent>(HandleWaveStarted);
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
        EventBus.Subscribe<UnitSpawnedEvent>(HandleUnitSpawned);
        EventBus.Subscribe<UnitDiedEvent>(HandleUnitDied);
    }

    private void OnDisable() {
        EventBus.Unsubscribe<WaveStartedEvent>(HandleWaveStarted);
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
        EventBus.Unsubscribe<UnitSpawnedEvent>(HandleUnitSpawned);
        EventBus.Unsubscribe<UnitDiedEvent>(HandleUnitDied);
    }

    private void Update() {
        if (tracking) current.battleSeconds += Time.deltaTime;
    }

    private void HandleWaveStarted(WaveStartedEvent _) {
        current = default;
        tracking = true;
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        tracking = evt.state == GameState.WavePlaying;
    }

    private void HandleUnitSpawned(UnitSpawnedEvent evt) {
        if (tracking && evt.faction == Faction.Player) current.troopsDeployed++;
    }

    private void HandleUnitDied(UnitDiedEvent evt) {
        if (!tracking) return;
        if (evt.faction == Faction.Enemy) current.enemiesSlain++;
        else current.troopsLost++;
    }
}
