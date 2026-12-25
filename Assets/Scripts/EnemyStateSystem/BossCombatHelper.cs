using MyLib.Combat;
using MyLib.Events;
using UnityEngine;

public static class BossCombatHelper {
    public static Transform ResolveFacingTransform(Transform bossRoot, Transform fallbackVisual) {
        if (bossRoot != null) {
            Transform visualRoot = bossRoot.Find("VisualRoot");
            if (visualRoot != null) return visualRoot;
        }
        return fallbackVisual;
    }

    /// <summary>Returns VisualRoot when present so Animator clips targeting VisualRoot/AnimPivot do not overwrite boss ability motion.</summary>
    public static Transform ResolveAbilityVisualTransform(Transform bossRoot, Transform configuredVisual) {
        return ResolveFacingTransform(bossRoot, configuredVisual);
    }

    public static Vector3 CaptureAbsScale(Transform facingTransform) {
        if (facingTransform == null) return Vector3.one;
        return new Vector3(
            Mathf.Max(0.01f, Mathf.Abs(facingTransform.localScale.x)),
            Mathf.Max(0.01f, Mathf.Abs(facingTransform.localScale.y)),
            Mathf.Max(0.01f, Mathf.Abs(facingTransform.localScale.z))
        );
    }

    public static void ApplyFacing(Transform facingTransform, Vector3 absScale, float facingSign, bool nativeFacesLeft = false) {
        if (facingTransform == null) return;
        float sign = facingSign >= 0f ? 1f : -1f;
        if (nativeFacesLeft) sign = -sign;
        facingTransform.localScale = new Vector3(absScale.x * sign, absScale.y, absScale.z);
    }

    public static bool FindBestCombatTarget(
        Vector2 origin,
        float engageRange,
        ContactFilter2D enemyFilter,
        Collider2D[] buffer,
        out Collider2D bestCollider,
        out IDamageable bestDamageable,
        out bool bestIsCave) {

        int count = Physics2D.OverlapCircle(origin, engageRange, enemyFilter, buffer);

        Collider2D bestTroopCol = null;
        IDamageable bestTroopDmg = null;
        float minTroopDist = float.MaxValue;

        Collider2D bestCaveCol = null;
        IDamageable bestCaveDmg = null;
        float minCaveDist = float.MaxValue;

        for (int i = 0; i < count; i++) {
            Collider2D col = buffer[i];
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
            if (!col.TryGetComponent(out IDamageable damageable) ||
                (damageable is UnityEngine.Object unityObj && unityObj == null) ||
                !damageable.IsTargetable) {
                continue;
            }

            float dist = Vector2.Distance(origin, col.ClosestPoint(origin));
            bool isCave = col.TryGetComponent<CaveBase>(out _);

            if (!isCave) {
                if (dist < minTroopDist) {
                    minTroopDist = dist;
                    bestTroopCol = col;
                    bestTroopDmg = damageable;
                }
            } else {
                if (dist < minCaveDist) {
                    minCaveDist = dist;
                    bestCaveCol = col;
                    bestCaveDmg = damageable;
                }
            }
        }

        if (bestTroopCol != null) {
            bestCollider = bestTroopCol;
            bestDamageable = bestTroopDmg;
            bestIsCave = false;
            return true;
        }

        if (bestCaveCol != null) {
            bestCollider = bestCaveCol;
            bestDamageable = bestCaveDmg;
            bestIsCave = true;
            return true;
        }

        bestCollider = null;
        bestDamageable = null;
        bestIsCave = false;
        return false;
    }

    public static bool HasTroopTargetInRange(
        Vector2 origin,
        float engageRange,
        ContactFilter2D enemyFilter,
        Collider2D[] buffer,
        out Collider2D troopCollider) {

        bool found = FindBestCombatTarget(origin, engageRange, enemyFilter, buffer, out Collider2D col, out _, out bool isCave);
        if (found && !isCave) {
            troopCollider = col;
            return true;
        }
        troopCollider = null;
        return false;
    }

    public static float ComputeFacingSignTowards(Vector2 origin, Collider2D targetCollider, float defaultFacing = -1f) {
        if (targetCollider == null) return defaultFacing;
        float dx = targetCollider.ClosestPoint(origin).x - origin.x;
        if (Mathf.Abs(dx) < 0.08f) {
            dx = targetCollider.transform.position.x - origin.x;
        }
        if (Mathf.Abs(dx) < 0.04f) return defaultFacing;
        return dx >= 0f ? 1f : -1f;
    }

    public static void ExecuteDirectionalCleave(
        Vector2 origin,
        Collider2D primaryTarget,
        float cleaveOffsetForward,
        float cleaveRadius,
        float facingSign,
        ContactFilter2D enemyFilter,
        Collider2D[] buffer,
        int rawDamage,
        DamageType damageType) {

        Vector2 sweepCenter = origin + new Vector2(facingSign * cleaveOffsetForward, 0f);
        int count = Physics2D.OverlapCircle(sweepCenter, cleaveRadius, enemyFilter, buffer);

        bool hitPrimary = false;
        for (int i = 0; i < count; i++) {
            Collider2D col = buffer[i];
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
            if (col == primaryTarget) hitPrimary = true;
            ApplyCalculatedDamageToCollider(origin, col, rawDamage, damageType);
        }

        if (!hitPrimary && primaryTarget != null && primaryTarget.enabled && primaryTarget.gameObject.activeInHierarchy) {
            ApplyCalculatedDamageToCollider(origin, primaryTarget, rawDamage, damageType);
        }
    }

    public static void ApplyCalculatedDamageToCollider(Vector2 origin, Collider2D col, int rawDamage, DamageType damageType) {
        if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) return;
        if (!col.TryGetComponent(out IDamageable damageable) ||
            (damageable is UnityEngine.Object unityObj && unityObj == null) ||
            !damageable.IsTargetable) {
            return;
        }

        int finalDamage = rawDamage;
        float multiplier = 1f;
        if (damageable is IArmored armoredTarget &&
            (!(armoredTarget is UnityEngine.Object armoredObj) || armoredObj != null)) {
            finalDamage = CombatCalculator.CalculateDamage(rawDamage, damageType, armoredTarget.Armor, out multiplier);
        }

        Vector3 hitPos = (Vector3)col.ClosestPoint(origin);
        bool isCave = col.TryGetComponent<CaveBase>(out _);
        SpriteHitFlash targetFlash = col.GetComponent<SpriteHitFlash>();

        damageable.DamageTaken(finalDamage);
        EventBus.Publish(new UnitDamagedEvent {
            targetFaction = Faction.Player,
            worldPosition = hitPos + Vector3.up * 0.7f,
            damage = finalDamage,
            multiplier = multiplier,
            damageType = damageType,
            isCave = isCave,
            targetHitFlash = targetFlash
        });
    }
}

