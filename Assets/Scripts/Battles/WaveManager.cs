using System.Collections;
using System.Collections.Generic;
using MyLib.Events;
using UnityEngine;

public class WaveManager : MonoBehaviour {
    [Header("Wave Settings")]
    [SerializeField] private List<WaveData> wavesList = new List<WaveData>();
    [SerializeField] private TroopPoolMapping[] poolMappings;
    [SerializeField] private Transform enemySpawnPoint;
    [SerializeField] private LayerMask targetLayer;
    [SerializeField] private float moveDirection = -1f;

    [Header("Caves & Chapter Visuals")]
    [SerializeField] private CaveBase playerCave;
    [SerializeField] private CaveBase enemyCave;
    [SerializeField] private Sprite slimeFortressSprite;
    [SerializeField] private Sprite goblinFortressSprite;
    [SerializeField] private Sprite skullFortressSprite;

    [Header("Lane Jitter Tuning")]
    [SerializeField] private float spawnYJitter = 0.28f;
    [SerializeField] private float minLaneY = BattlefieldBounds.DefaultMinLaneY;
    [SerializeField] private float maxLaneY = BattlefieldBounds.DefaultMaxLaneY;

    [Header("Dependencies")]
    [SerializeField] private PlayerProfileManager profileManager;
    private BattleManager cachedBattleManager;

    [Header("Boss Minion Dependencies")]
    [Tooltip("Assign the TroopData for the boss's summons so the WaveManager can pass the correct pool to them.")]
    [SerializeField] private TroopData smallSlimeData;
    [SerializeField] private TroopData goblinRunnerData;
    [SerializeField] private TroopData skeletonData;

    private Dictionary<TroopData, TroopPool> activePools;
    private Queue<TroopSpawnData> activeWaveQueue;
    private List<WaveData> runtimeWaves;
    private readonly List<TroopBrain> activeEnemyTroops = new List<TroopBrain>(48);
    private IBossController activeBoss;
    private UnitHealth activeBossHealth;
    private string activeBossName = string.Empty;

    private float waveTimer;
    private float totalSpawnDuration;
    private bool isWaveActive = false;
    private int activeEnemyCount = 0;

    private bool isBossWave = false;
    private int currentWaveIndex = 0;
    private bool bossSacrificeTriggered = false;
    private bool bossHasSpawned = false;
    private float enemyHealthMultiplier = 1f;
    private float enemyDamageMultiplier = 1f;
    private int totalScheduledSpawns;
    private int waveRunId;

    public int CurrentWaveNumber => currentWaveIndex + 1;
    public bool IsCurrentWaveBoss => isBossWave;
    public bool BossHasSpawned => bossHasSpawned;
    public float WaveElapsedTime => waveTimer;
    public float WaveTotalDuration => totalSpawnDuration;
    public int TotalWaveCount => runtimeWaves != null ? runtimeWaves.Count : 0;
    public int ActiveEnemyCount => activeEnemyCount;
    public int PendingSpawnCount => activeWaveQueue != null ? activeWaveQueue.Count : 0;
    public int TotalScheduledSpawns => totalScheduledSpawns;
    public float EnemyHealthMultiplier => enemyHealthMultiplier;
    public float EnemyDamageMultiplier => enemyDamageMultiplier;
    public IBossController ActiveBoss => activeBoss;
    public BossColorShield ActiveBossShield => activeBoss?.ColorShield;
    public CaveBase PlayerCave => playerCave;
    public CaveBase EnemyCave => enemyCave;

    public void GetCurrentObjectiveStatus(out string objectiveName, out float healthRatio) {
        if (isBossWave && bossHasSpawned && activeBossHealth != null && activeBossHealth.MaxHealth > 0 && !activeBossHealth.IsDead) {
            objectiveName = string.IsNullOrEmpty(activeBossName) ? "Boss" : activeBossName;
            healthRatio = Mathf.Clamp01((float)activeBossHealth.CurrentHealth / activeBossHealth.MaxHealth);
            return;
        }
        if (isBossWave && bossHasSpawned) {
            // Boss already defeated, remaining summons killed the citadel (Stronghold was already sacrificed).
            int remaining = Mathf.Max(1, activeEnemyCount);
            objectiveName = remaining == 1 ? "1 enemy left" : $"{remaining} enemies left";
            healthRatio = -1f;
            return;
        }
        if (isBossWave && bossSacrificeTriggered) {
            objectiveName = "Boss incoming";
            healthRatio = -1f;
            return;
        }
        if (enemyCave != null && enemyCave.HealthComponent != null && enemyCave.HealthComponent.MaxHealth > 0) {
            objectiveName = "Enemy Stronghold";
            healthRatio = Mathf.Clamp01((float)enemyCave.HealthComponent.CurrentHealth / enemyCave.HealthComponent.MaxHealth);
            return;
        }
        objectiveName = "Enemy Stronghold";
        healthRatio = 0f;
    }

    public WaveData GetWaveData(int waveNumber) {
        if (runtimeWaves == null || waveNumber < 1 || waveNumber > runtimeWaves.Count) return null;
        return runtimeWaves[waveNumber - 1];
    }

    private void OnEnable() {
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChange);
        EventBus.Subscribe<UnitSpawnedEvent>(HandleUnitSpawned);
        EventBus.Subscribe<UnitDiedEvent>(HandleUnitDied);
        EventBus.Subscribe<EnemyCaveBreachedEvent>(HandleEnemyCaveBreached);
        EventBus.Subscribe<BossSpawnedEvent>(HandleBossSpawned);
    }

    private void HandleBossSpawned(BossSpawnedEvent evt) {
        activeBossName = evt.bossName;
        activeBossHealth = evt.health;
    }

    private void HandleEnemyCaveBreached(EnemyCaveBreachedEvent evt) {
        if (!isWaveActive || !isBossWave || bossSacrificeTriggered || bossHasSpawned) return;
        // The stronghold has fallen early: skip the remaining minion schedule and summon the boss immediately.
        activeWaveQueue.Clear();
    }

    private void HandleUnitSpawned(UnitSpawnedEvent spawnEvent) {
        if (spawnEvent.faction == Faction.Enemy) {
            activeEnemyCount++;
            if (spawnEvent.troop != null && !activeEnemyTroops.Contains(spawnEvent.troop)) {
                activeEnemyTroops.Add(spawnEvent.troop);
            }
        }
    }

    private void HandleUnitDied(UnitDiedEvent deathEvent) {
        if (deathEvent.faction == Faction.Enemy) {
            activeEnemyCount = Mathf.Max(0, activeEnemyCount - 1);
            if (deathEvent.isBoss) {
                activeBoss = null;
                activeBossHealth = null;
            }
        }
    }

    private void HandleGameStateChange(GameStateChangedEvent stateChangedEvent) {
        isWaveActive = (stateChangedEvent.state == GameState.WavePlaying);
        if (stateChangedEvent.state == GameState.WaveWin) {
            RoutRemainingEnemies();
        } else if (stateChangedEvent.state == GameState.MainMenu) {
            TroopCombat.ClearTargetCache();
        }
    }

    /// <summary>On victory every surviving enemy unit collapses, giving the win a satisfying "rout" moment.</summary>
    public void RoutRemainingEnemies() {
        if (routRoutine != null) StopCoroutine(routRoutine);
        if (gameObject.activeInHierarchy) routRoutine = StartCoroutine(RoutRoutine());
    }

    private Coroutine routRoutine;
    private readonly List<TroopBrain> routBuffer = new List<TroopBrain>(48);

    private IEnumerator RoutRoutine() {
        // Staggered collapse (one unit every ~60ms) reads as a rout instead of a single pop.
        yield return new WaitForSeconds(0.25f);
        routBuffer.Clear();
        routBuffer.AddRange(activeEnemyTroops);
        for (int i = 0; i < routBuffer.Count; i++) {
            TroopBrain unit = routBuffer[i];
            if (unit != null && unit.TroopFaction == Faction.Enemy && unit.IsAlive) {
                unit.Kill();
                yield return new WaitForSeconds(0.06f);
            }
        }
        routBuffer.Clear();
        routRoutine = null;
    }

    private void OnDisable() {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChange);
        EventBus.Unsubscribe<UnitSpawnedEvent>(HandleUnitSpawned);
        EventBus.Unsubscribe<UnitDiedEvent>(HandleUnitDied);
        EventBus.Unsubscribe<EnemyCaveBreachedEvent>(HandleEnemyCaveBreached);
        EventBus.Unsubscribe<BossSpawnedEvent>(HandleBossSpawned);
    }

    private void Awake() {
        if (profileManager == null) {
            profileManager = FindAnyObjectByType<PlayerProfileManager>();
        }
        cachedBattleManager = FindAnyObjectByType<BattleManager>();
        activeWaveQueue = new Queue<TroopSpawnData>();

        runtimeWaves = new List<WaveData>();
        if (wavesList != null) {
            for (int i = 0; i < wavesList.Count; i++) {
                if (wavesList[i] != null) runtimeWaves.Add(wavesList[i]);
            }
        }
        runtimeWaves.Sort((a, b) => a.WaveNumber.CompareTo(b.WaveNumber));

        activePools = new Dictionary<TroopData, TroopPool>();
        if (poolMappings != null) {
            foreach (var mapping in poolMappings) {
                if (mapping.data != null && mapping.pool != null && !activePools.ContainsKey(mapping.data)) {
                    activePools.Add(mapping.data, mapping.pool);
                }
            }
        }
    }

    private void Update() {
        if (!isWaveActive || runtimeWaves.Count == 0) return;

        waveTimer += Time.deltaTime;
        while (activeWaveQueue.Count > 0 && activeWaveQueue.Peek().spawnTime <= waveTimer) {
            TroopSpawnData nextTroopData = activeWaveQueue.Dequeue();
            SpawnEnemy(nextTroopData.Data);
        }

        if (activeWaveQueue.Count == 0 && isBossWave) {
            if (!bossSacrificeTriggered && !bossHasSpawned) {
                bossSacrificeTriggered = true;
                GameObject bossPrefab = runtimeWaves[currentWaveIndex].BossPrefab;
                int expectedRunId = waveRunId;

                if (enemyCave != null && enemyCave.gameObject.activeInHierarchy) {
                    enemyCave.TriggerBossSacrifice(() => {
                        if (waveRunId != expectedRunId || !isWaveActive || !isBossWave) return;
                        SpawnBoss(bossPrefab);
                        bossHasSpawned = true;
                    });
                } else {
                    SpawnBoss(bossPrefab);
                    bossHasSpawned = true;
                }
            }

            if (bossHasSpawned && activeEnemyCount <= 0) {
                isWaveActive = false;
                EventBus.Publish(new WaveObjectiveClearedEvent { waveNumber = CurrentWaveNumber });
            }
        }
    }

    /// <summary>Aborts the active wave (e.g. returning to MainMenu), cancelling pending spawns and any in-flight boss sacrifice.</summary>
    public void AbortWave() {
        waveRunId++;
        isWaveActive = false;
        isBossWave = false;
        bossSacrificeTriggered = false;
        bossHasSpawned = false;
        activeWaveQueue?.Clear();
        if (enemyCave != null) {
            enemyCave.CancelBossSacrifice();
        }
        ClearActiveEnemies();
    }

    public void ClearActiveEnemies() {
        if (!bossHasSpawned && enemyCave != null) {
            enemyCave.CancelBossSacrifice();
        }
        if (routRoutine != null) {
            StopCoroutine(routRoutine);
            routRoutine = null;
        }
        for (int i = activeEnemyTroops.Count - 1; i >= 0; i--) {
            TroopBrain enemy = activeEnemyTroops[i];
            if (enemy != null && enemy.gameObject.activeInHierarchy) {
                enemy.ForceDespawn();
            }
        }
        activeEnemyTroops.Clear();

        if (activeBoss != null) {
            if (activeBoss is UnityEngine.Object bossObj && bossObj != null) {
                activeBoss.ForceDespawn();
            }
            activeBoss = null;
        }
        activeBossHealth = null;
        activeBossName = string.Empty;
        activeEnemyCount = 0;
    }

    private void SpawnEnemy(TroopData data) {
        if (data == null) return;

        if (activePools.TryGetValue(data, out TroopPool correctPool)) {
            TroopBrain enemy = correctPool.Get();
            if (enemy != null) {
                Vector3 basePos = enemySpawnPoint != null ? enemySpawnPoint.position : new Vector3(6.85f, BattlefieldBounds.DefaultLaneCenterY, 0f);
                float y = Mathf.Clamp(basePos.y + Random.Range(-spawnYJitter, spawnYJitter), minLaneY, maxLaneY);
                enemy.transform.position = new Vector3(basePos.x, y, 0f);
                enemy.gameObject.SetActive(true);
                enemy.Initialize(correctPool, targetLayer, moveDirection, Faction.Enemy, 1, enemyHealthMultiplier, enemyDamageMultiplier);

                if (!activeEnemyTroops.Contains(enemy)) {
                    activeEnemyTroops.Add(enemy);
                }
            }
        } else {
            Debug.LogError($"[WaveManager] No pool found for enemy: {data.TroopName}");
        }
    }

    private void SpawnBoss(GameObject bossPrefab) {
        if (bossPrefab == null) {
            Debug.LogError("[WaveManager] Boss Prefab is missing in WaveData!");
            bossHasSpawned = true;
            return;
        }

        Vector3 spawnPos = enemySpawnPoint != null ? enemySpawnPoint.position : new Vector3(6.85f, BattlefieldBounds.DefaultLaneCenterY, 0f);
        spawnPos.y = Mathf.Clamp(spawnPos.y, minLaneY, maxLaneY);
        GameObject bossObj = Instantiate(bossPrefab, spawnPos, Quaternion.identity);

        if (bossObj.TryGetComponent(out SlimeQueen slimeQueen)) {
            activeBoss = slimeQueen;
            if (smallSlimeData != null && activePools.TryGetValue(smallSlimeData, out TroopPool pool)) {
                slimeQueen.InitializeBoss(pool);
            } else {
                Debug.LogError("[WaveManager] Small Slime pool missing for Slime Queen!");
                slimeQueen.InitializeBoss(null);
            }
        } else if (bossObj.TryGetComponent(out GoblinKing goblinKing)) {
            activeBoss = goblinKing;
            if (goblinRunnerData != null && activePools.TryGetValue(goblinRunnerData, out TroopPool pool)) {
                goblinKing.InitializeBoss(pool);
            } else {
                Debug.LogError("[WaveManager] Goblin Runner pool missing for Goblin King!");
                goblinKing.InitializeBoss(null);
            }
        } else if (bossObj.TryGetComponent(out Necromancer necromancer)) {
            activeBoss = necromancer;
            if (skeletonData != null && activePools.TryGetValue(skeletonData, out TroopPool pool)) {
                necromancer.InitializeBoss(pool);
            } else {
                Debug.LogError("[WaveManager] Skeleton pool missing for Necromancer!");
                necromancer.InitializeBoss(null);
            }
        } else if (bossObj.TryGetComponent(out BoneTitan titan)) {
            activeBoss = titan;
            titan.InitializeBoss();
        }

        if (activeBoss != null) {
            var shield = bossObj.GetComponent<BossColorShield>();
            if (shield == null) shield = bossObj.AddComponent<BossColorShield>();
            var hpComp = bossObj.GetComponent<UnitHealth>();
            string bName = CurrentWaveNumber switch {
                10 => "Slime Queen",
                20 => "Goblin King",
                30 => "Necromancer",
                40 => "Bone Titan",
                _ => bossPrefab.name
            };
            int maxHp = hpComp != null ? hpComp.MaxHealth : 1000;
            shield.InitializeForBoss(CurrentWaveNumber, bName, maxHp);
        }
    }

    public void StartWave(int waveNumber) {
        if (runtimeWaves == null || runtimeWaves.Count == 0) {
            Debug.LogError("[WaveManager] No WaveData assets configured!");
            return;
        }
        if (waveNumber < 1 || waveNumber > runtimeWaves.Count) {
            Debug.LogError($"[WaveManager] Invalid Wave number, value: {waveNumber}");
            return;
        }

        waveRunId++;
        ClearActiveEnemies();

        currentWaveIndex = waveNumber - 1;
        WaveData currentWave = runtimeWaves[currentWaveIndex];

        var sortedSpawns = currentWave.SpawnList != null
            ? new List<TroopSpawnData>(currentWave.SpawnList)
            : new List<TroopSpawnData>();
        sortedSpawns.Sort((a, b) => a.spawnTime.CompareTo(b.spawnTime));

        activeWaveQueue.Clear();
        totalSpawnDuration = 0f;
        totalScheduledSpawns = 0;
        enemyHealthMultiplier = CampaignBalance.GetEnemyHealthMultiplier(waveNumber);
        enemyDamageMultiplier = CampaignBalance.GetEnemyDamageMultiplier(waveNumber);

        // Wave 1 keeps its fixed tutorial timing; later waves apply softened localWavePressure to lead gaps
        // while preserving tight 0.85s paired support escort offsets.
        float intervalRatio = 1f;
        if (waveNumber > 1) {
            float baseInterval = CampaignBalance.GetBaseSpawnInterval(waveNumber);
            float effectiveInterval = CampaignBalance.GetEffectiveSpawnInterval(waveNumber);
            intervalRatio = baseInterval > 0.001f ? effectiveInterval / baseInterval : 1f;
        }

        float prevAuthoredLeadTime = 0f;
        float prevScaledLeadTime = 0f;
        bool hasLead = false;
        foreach (var rawSpawn in sortedSpawns) {
            if (rawSpawn.Data == null) continue;
            TroopSpawnData spawn = rawSpawn;
            if (waveNumber > 1) {
                if (!hasLead) {
                    prevAuthoredLeadTime = rawSpawn.spawnTime;
                    prevScaledLeadTime = rawSpawn.spawnTime;
                    hasLead = true;
                } else {
                    float offsetFromLead = rawSpawn.spawnTime - prevAuthoredLeadTime;
                    if (offsetFromLead <= 1.0f) {
                        spawn.spawnTime = prevScaledLeadTime + offsetFromLead;
                    } else {
                        float scaledGap = Mathf.Clamp(
                            offsetFromLead * intervalRatio,
                            CampaignBalance.MinEffectiveSpawnInterval,
                            CampaignBalance.MaxEffectiveSpawnInterval
                        );
                        prevAuthoredLeadTime = rawSpawn.spawnTime;
                        prevScaledLeadTime += scaledGap;
                        spawn.spawnTime = prevScaledLeadTime;
                    }
                }
            }
            totalScheduledSpawns++;
            activeWaveQueue.Enqueue(spawn);
            if (spawn.spawnTime > totalSpawnDuration) totalSpawnDuration = spawn.spawnTime;
        }

        int chapterIndex = (waveNumber - 1) / 10;
        ConfigureCavesForWave(waveNumber, chapterIndex);
        if (cachedBattleManager == null) cachedBattleManager = FindAnyObjectByType<BattleManager>();
        cachedBattleManager?.SetWaveEnergyRegenMultiplier(CampaignBalance.GetWaveEnergyRegenMultiplier(waveNumber));

        isBossWave = currentWave.IsBossWave;
        if (enemyCave != null) enemyCave.SetBossWaveMode(isBossWave);
        bossSacrificeTriggered = false;
        bossHasSpawned = false;
        waveTimer = 0f;
        isWaveActive = true;

        string chapterLabel = chapterIndex switch {
            0 => "Slime Mire",
            1 => "Goblin Stronghold",
            2 => "Necropolis Crypt",
            _ => "Obsidian Citadel"
        };

        EventBus.Publish(new WaveStartedEvent {
            waveNumber = waveNumber,
            isBossWave = isBossWave,
            chapterIndex = chapterIndex,
            waveTitle = isBossWave ? $"BOSS WAVE {waveNumber}" : $"{chapterLabel} - Wave {waveNumber}"
        });
    }

    private void ConfigureCavesForWave(int waveNumber, int chapterIndex) {
        if (playerCave != null) {
            if (profileManager == null) profileManager = FindAnyObjectByType<PlayerProfileManager>();
            int stars = profileManager != null ? profileManager.TotalStars : 0;
            int basePlayerCaveHp = 460 + waveNumber * 20;
            int playerCaveHp = Mathf.RoundToInt(basePlayerCaveHp * StarMilestoneManager.GetCitadelHpMultiplier(stars));
            playerCave.ResetCave(playerCaveHp);
        }

        if (enemyCave != null) {
            int enemyCaveHp = CampaignBalance.GetEnemyStrongholdHp(waveNumber);
            Sprite themeSprite = chapterIndex switch {
                0 => slimeFortressSprite != null ? slimeFortressSprite : goblinFortressSprite,
                1 => goblinFortressSprite,
                _ => skullFortressSprite != null ? skullFortressSprite : goblinFortressSprite
            };
            Color themeTint = chapterIndex == 3 ? new Color(0.85f, 0.55f, 0.65f, 1f) : Color.white;
            enemyCave.SetThemeVisual(themeSprite, themeTint);
            enemyCave.ResetCave(enemyCaveHp);
        }

        EventBus.Publish(new ChapterThemeChangedEvent { chapterIndex = chapterIndex });
    }
}
