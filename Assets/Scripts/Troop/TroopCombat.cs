using System;
using System.Collections.Generic;
using MyLib.Combat;
using MyLib.Events;
using UnityEngine;

public class TroopCombat : MonoBehaviour {
    public struct CachedTarget {
        public IDamageable damageable;
        public IArmored armored;
        public UnitHealth unitHealth;
        public SpriteHitFlash hitFlash;
        public bool isCave;
    }

    private static readonly Dictionary<Collider2D, CachedTarget> TargetCache = new Dictionary<Collider2D, CachedTarget>(128);

    public static void ClearTargetCache() {
        TargetCache.Clear();
    }

    public static bool TryResolveTarget(Collider2D col, out CachedTarget cached) {
        if (col == null) {
            cached = default;
            return false;
        }
        if (TargetCache.TryGetValue(col, out cached) && IsAliveUnityInterface(cached.damageable)) {
            return true;
        }
        if (!col.TryGetComponent(out IDamageable potentialTarget) || !IsAliveUnityInterface(potentialTarget)) {
            TargetCache.Remove(col);
            cached = default;
            return false;
        }
        cached = new CachedTarget {
            damageable = potentialTarget,
            armored = potentialTarget as IArmored,
            unitHealth = potentialTarget as UnitHealth,
            hitFlash = col.GetComponent<SpriteHitFlash>(),
            isCave = col.TryGetComponent<CaveBase>(out _)
        };
        if (TargetCache.Count > 256) {
            TargetCache.Clear();
        }
        TargetCache[col] = cached;
        return true;
    }

    private const float BattlefieldScanRadius = 28f;
    public const float RangedAttackThreshold = 3f;

    private ContactFilter2D enemyFilter;
    private Collider2D[] detectionResults;
    private IDamageable currentTarget;
    private Collider2D currentTargetCollider;
    private CachedTarget currentTargetCache;
    private bool currentTargetIsCave;
    private DamageType myDamageType;
    private Faction attackerFaction;
    private string unitName;

    private IntStat attackDamage;
    private FloatStat attackRange;
    private FloatStat attackCooldown;
    private float attackTimer;

    public event Action OnAttackExecuted;

    private void Awake() {
        detectionResults = new Collider2D[64];
        enemyFilter = new ContactFilter2D { useLayerMask = true, useTriggers = false };
    }

    public void Initialize(LayerMask enemyLayer, IntStat damage, FloatStat range, FloatStat cooldown, DamageType dType, Faction faction = Faction.Player, string ownerUnitName = "") {
        enemyFilter.SetLayerMask(enemyLayer);
        attackDamage = damage;
        attackRange = range;
        attackCooldown = cooldown;
        attackTimer = 0f;
        currentTarget = null;
        currentTargetCollider = null;
        currentTargetIsCave = false;
        myDamageType = dType;
        attackerFaction = faction;
        unitName = ownerUnitName;
    }

    private static bool IsAliveUnityInterface(object candidate) {
        if (candidate == null) return false;
        return !(candidate is UnityEngine.Object unityObj) || unityObj != null;
    }

    private void ClearCurrentTarget() {
        currentTarget = null;
        currentTargetCollider = null;
        currentTargetCache = default;
        currentTargetIsCave = false;
    }

    private bool HasLiveCurrentTarget() {
        if (!IsAliveUnityInterface(currentTarget) ||
            currentTargetCollider == null ||
            !currentTargetCollider.enabled ||
            !currentTargetCollider.gameObject.activeInHierarchy) {
            ClearCurrentTarget();
            return false;
        }

        if (!currentTarget.IsTargetable) {
            ClearCurrentTarget();
            return false;
        }

        return true;
    }

    public bool HasValidTarget() {
        if (HasLiveCurrentTarget()) {
            // Always allow enemy units or bosses entering range to take priority over attacking a cave
            if (currentTargetIsCave) {
                return DetectEnemies();
            }

            float dist = Vector2.Distance(transform.position, currentTargetCollider.ClosestPoint(transform.position));
            if (dist <= attackRange.Value + 0.15f) {
                return true;
            }
        }

        ClearCurrentTarget();
        return DetectEnemies();
    }

    public bool TryGetCurrentTargetPoint(out Vector3 point) {
        if (currentTargetCollider != null && currentTargetCollider.enabled && currentTargetCollider.gameObject.activeInHierarchy) {
            point = currentTargetCollider.ClosestPoint(transform.position);
            return true;
        }
        point = transform.position;
        return false;
    }

    public bool TryFindNearestThreatPoint(out Vector3 threatPoint, out bool isCaveThreat) {
        int count = Physics2D.OverlapCircle(transform.position, BattlefieldScanRadius, enemyFilter, detectionResults);

        Vector2 bestUnitPoint = Vector2.zero;
        float minUnitDistance = float.MaxValue;
        bool foundUnit = false;

        Vector2 bestCavePoint = Vector2.zero;
        float minCaveDistance = float.MaxValue;
        bool foundCave = false;

        for (int i = 0; i < count; i++) {
            Collider2D col = detectionResults[i];
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
            if (!TryResolveTarget(col, out CachedTarget target) ||
                !target.damageable.IsTargetable) {
                continue;
            }

            Vector2 closestPt = col.ClosestPoint(transform.position);
            float dist = Vector2.Distance(transform.position, closestPt);
            bool isCave = target.isCave;

            if (!isCave) {
                if (dist < minUnitDistance) {
                    minUnitDistance = dist;
                    bestUnitPoint = closestPt;
                    foundUnit = true;
                }
            } else {
                if (dist < minCaveDistance) {
                    minCaveDistance = dist;
                    bestCavePoint = closestPt;
                    foundCave = true;
                }
            }
        }

        if (foundCave && (!foundUnit || (minCaveDistance < minUnitDistance && (minUnitDistance - minCaveDistance > 1.5f || minCaveDistance <= attackRange.Value + 1.5f)))) {
            threatPoint = bestCavePoint;
            isCaveThreat = true;
            return true;
        }

        if (foundUnit) {
            threatPoint = bestUnitPoint;
            isCaveThreat = false;
            return true;
        }

        threatPoint = transform.position;
        isCaveThreat = false;
        return false;
    }

    public void TickCooldown(float deltaTime) {
        if (attackTimer > 0f) {
            attackTimer = Mathf.Max(0f, attackTimer - deltaTime);
        }
    }

    public void ProcessAttack(float deltaTime) {
        if (!HasLiveCurrentTarget()) return;

        attackTimer -= deltaTime;
        if (attackTimer <= 0f) {
            int rawDamage = attackDamage.Value;
            int finalDamage = rawDamage;
            float multiplier = 1f;

            if (currentTargetCache.armored != null && IsAliveUnityInterface(currentTargetCache.armored)) {
                finalDamage = CombatCalculator.CalculateDamage(rawDamage, myDamageType, currentTargetCache.armored.Armor, out multiplier);
            }

            Vector3 hitPos = currentTargetCollider != null
                ? (Vector3)currentTargetCollider.ClosestPoint(transform.position)
                : transform.position;
            bool targetIsCave = currentTargetCache.isCave;
            SpriteHitFlash targetFlash = currentTargetCache.hitFlash;
            Faction targetFaction = attackerFaction == Faction.Player ? Faction.Enemy : Faction.Player;

            bool blockedByShield = false;
            int reportedDamage = finalDamage;
            if (currentTargetCache.unitHealth != null) {
                UnitHealth unitHealth = currentTargetCache.unitHealth;
                bool hadShield = unitHealth.ShieldInterceptor != null && unitHealth.ShieldInterceptor.IsShieldActive;
                int applied = unitHealth.DamageTakenTyped(rawDamage, finalDamage, myDamageType, out blockedByShield, out bool broke);
                if (blockedByShield) {
                    reportedDamage = 0;
                } else if (hadShield || broke) {
                    reportedDamage = rawDamage; // Show shield hit damage (unmodified by armor).
                    multiplier = 1f;
                } else {
                    reportedDamage = applied;
                }
            } else {
                currentTarget.DamageTaken(finalDamage);
            }
            attackTimer = Mathf.Max(0f, attackTimer + attackCooldown.Value);

            OnAttackExecuted?.Invoke();
            EventBus.Publish(new UnitAttackedEvent {
                attackerFaction = attackerFaction,
                damageType = myDamageType,
                worldPosition = transform.position + Vector3.up * 0.5f,
                targetPosition = hitPos + Vector3.up * 0.35f,
                isRanged = attackRange.Value >= RangedAttackThreshold,
                isBoss = false,
                unitName = unitName
            });
            EventBus.Publish(new UnitDamagedEvent {
                targetFaction = targetFaction,
                worldPosition = hitPos + Vector3.up * 0.7f,
                damage = reportedDamage,
                multiplier = multiplier,
                damageType = myDamageType,
                isCave = targetIsCave,
                isBlockedByShield = blockedByShield,
                targetHitFlash = blockedByShield ? null : targetFlash
            });
        }
    }

    private bool DetectEnemies() {
        int count = Physics2D.OverlapCircle(transform.position, attackRange.Value, enemyFilter, detectionResults);

        CachedTarget closestUnitCache = default;
        IDamageable closestUnitTarget = null;
        Collider2D closestUnitCollider = null;
        float minUnitDistance = float.MaxValue;

        CachedTarget closestCaveCache = default;
        IDamageable closestCaveTarget = null;
        Collider2D closestCaveCollider = null;
        float minCaveDistance = float.MaxValue;

        for (int i = 0; i < count; i++) {
            Collider2D col = detectionResults[i];
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;

            if (TryResolveTarget(col, out CachedTarget target) &&
                target.damageable.IsTargetable) {
                Vector2 closestPt = col.ClosestPoint(transform.position);
                float currDistance = Vector2.Distance(transform.position, closestPt);
                bool isCave = target.isCave;

                if (!isCave) {
                    if (currDistance < minUnitDistance) {
                        minUnitDistance = currDistance;
                        closestUnitTarget = target.damageable;
                        closestUnitCollider = col;
                        closestUnitCache = target;
                    }
                } else {
                    if (currDistance < minCaveDistance) {
                        minCaveDistance = currDistance;
                        closestCaveTarget = target.damageable;
                        closestCaveCollider = col;
                        closestCaveCache = target;
                    }
                }
            }
        }

        if (closestUnitTarget != null) {
            currentTarget = closestUnitTarget;
            currentTargetCollider = closestUnitCollider;
            currentTargetCache = closestUnitCache;
            currentTargetIsCave = false;
            return true;
        }

        currentTarget = closestCaveTarget;
        currentTargetCollider = closestCaveCollider;
        currentTargetCache = closestCaveCache;
        currentTargetIsCave = closestCaveTarget != null;
        return currentTarget != null;
    }
}
