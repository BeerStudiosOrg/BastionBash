using System.Collections;
using System.Collections.Generic;
using MyLib.Events;
using UnityEngine;

public class DeploymentManager : MonoBehaviour {
    [SerializeField] private TroopPoolMapping[] poolMappings;
    [SerializeField] private BattleManager battleManager;
    [SerializeField] private PlayerProfileManager profileManager;
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private LayerMask targetLayer;
    [SerializeField] private float moveDirection = 1f;

    [Header("Lane Jitter Tuning")]
    [SerializeField] private float spawnXJitter = 0.14f;
    [SerializeField] private float spawnYJitter = 0.28f;
    [SerializeField] private float minLaneY = BattlefieldBounds.DefaultMinLaneY;
    [SerializeField] private float maxLaneY = BattlefieldBounds.DefaultMaxLaneY;

    private Dictionary<TroopData, TroopPool> activePools;
    private readonly List<TroopBrain> activePlayerTroops = new List<TroopBrain>(32);
    private bool canDeploy;

    private void Awake() {
        activePools = new Dictionary<TroopData, TroopPool>();
        if (poolMappings != null) {
            foreach (var poolMapping in poolMappings) {
                if (poolMapping.data != null && poolMapping.pool != null && !activePools.ContainsKey(poolMapping.data)) {
                    activePools.Add(poolMapping.data, poolMapping.pool);
                }
            }
        }
    }

    private void OnEnable() {
        EventBus.Subscribe<SpawnTroopEvent>(SpawnTroop);
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
    }

    private void OnDisable() {
        EventBus.Unsubscribe<SpawnTroopEvent>(SpawnTroop);
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        canDeploy = (evt.state == GameState.WavePlaying);
        if (evt.state == GameState.WaveLost) {
            RoutRemainingTroops();
        }
    }

    public int ActiveTroopCount {
        get {
            int count = 0;
            for (int i = 0; i < activePlayerTroops.Count; i++) {
                if (activePlayerTroops[i] != null && activePlayerTroops[i].IsAlive) count++;
            }
            return count;
        }
    }

    /// <summary>When the citadel falls, the remaining defenders collapse instead of idling on the field.</summary>
    public void RoutRemainingTroops() {
        if (routRoutine != null) StopCoroutine(routRoutine);
        if (gameObject.activeInHierarchy) routRoutine = StartCoroutine(RoutRoutine());
    }

    private Coroutine routRoutine;
    private readonly List<TroopBrain> routBuffer = new List<TroopBrain>(48);

    private IEnumerator RoutRoutine() {
        // Staggered collapse (one unit every ~60ms) reads as a rout instead of a single pop.
        yield return new WaitForSeconds(0.25f);
        routBuffer.Clear();
        routBuffer.AddRange(activePlayerTroops);
        for (int i = 0; i < routBuffer.Count; i++) {
            TroopBrain unit = routBuffer[i];
            if (unit != null && unit.TroopFaction == Faction.Player && unit.IsAlive) {
                unit.Kill();
                yield return new WaitForSeconds(0.06f);
            }
        }
        routBuffer.Clear();
        routRoutine = null;
    }

    public void ClearActiveTroops() {
        if (routRoutine != null) {
            StopCoroutine(routRoutine);
            routRoutine = null;
        }
        for (int i = activePlayerTroops.Count - 1; i >= 0; i--) {
            TroopBrain troop = activePlayerTroops[i];
            if (troop != null && troop.gameObject.activeInHierarchy) {
                troop.ForceDespawn();
            }
        }
        activePlayerTroops.Clear();
    }

    private void SpawnTroop(SpawnTroopEvent spawnEvent) {
        if (!canDeploy || spawnEvent.Data == null) return;

        if (activePools.TryGetValue(spawnEvent.Data, out TroopPool correctPool)) {
            if (battleManager.TrySpendEnergy(spawnEvent.Data.Cost)) {
                TroopBrain troop = correctPool.Get();

                if (troop != null) {
                    Vector3 basePos = spawnPoint != null ? spawnPoint.position : new Vector3(-6.85f, BattlefieldBounds.DefaultLaneCenterY, 0f);
                    float y = Mathf.Clamp(basePos.y + Random.Range(-spawnYJitter, spawnYJitter), minLaneY, maxLaneY);
                    float x = basePos.x + Random.Range(-spawnXJitter, spawnXJitter);

                    troop.transform.position = new Vector3(x, y, 0f);
                    troop.gameObject.SetActive(true);

                    int upgradeLevel = profileManager != null
                        ? profileManager.GetTroopLevel(spawnEvent.Data.TroopName)
                        : 1;
                    troop.Initialize(correctPool, targetLayer, moveDirection, Faction.Player, upgradeLevel);

                    if (!activePlayerTroops.Contains(troop)) {
                        activePlayerTroops.Add(troop);
                    }
                } else {
                    battleManager.EnergyBurst(spawnEvent.Data.Cost);
                    Debug.LogWarning($"[DeploymentManager] Pool for {spawnEvent.Data.TroopName} is empty!");
                }
            } else {
                EventBus.Publish(new EnergyDeniedEvent());
            }
        } else {
            Debug.LogError($"[DeploymentManager] No pool found for {spawnEvent.Data.TroopName}!");
        }
    }
}
