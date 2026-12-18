using UnityEngine;

public static class BattlefieldBounds {
    public const float DefaultPlayerCaveX = -8.75f;
    public const float DefaultEnemyCaveX = 8.75f;
    public const float DefaultLaneCenterY = -1.15f;
    public const float DefaultMinLaneY = -1.52f;
    public const float DefaultMaxLaneY = -0.78f;
    public const float DefaultMinLaneX = -7.85f;
    public const float DefaultMaxLaneX = 7.85f;
    public const float DefaultBossStopX = -7.20f;

    private const float CaveUnitMargin = 0.90f;
    private const float BossCaveMargin = 1.55f;

    private static CaveBase playerCaveRef;
    private static CaveBase enemyCaveRef;

    public static void RegisterCave(CaveBase cave) {
        if (cave == null) return;
        if (cave.CaveFaction == Faction.Player) {
            playerCaveRef = cave;
        } else {
            enemyCaveRef = cave;
        }
    }

    public static void UnregisterCave(CaveBase cave) {
        if (cave == null) return;
        if (playerCaveRef == cave) playerCaveRef = null;
        if (enemyCaveRef == cave) enemyCaveRef = null;
    }

    public static void GetLaneXBounds(out float minX, out float maxX) {
        minX = playerCaveRef != null ? playerCaveRef.transform.position.x + CaveUnitMargin : DefaultMinLaneX;
        maxX = enemyCaveRef != null ? enemyCaveRef.transform.position.x - CaveUnitMargin : DefaultMaxLaneX;
        if (minX > maxX) {
            minX = DefaultMinLaneX;
            maxX = DefaultMaxLaneX;
        }
    }

    public static void GetLaneYBounds(out float minY, out float maxY) {
        minY = DefaultMinLaneY;
        maxY = DefaultMaxLaneY;
    }

    public static float GetLaneCenterY() {
        return DefaultLaneCenterY;
    }

    public static float GetBossStopPositionX(float fallbackStopX = DefaultBossStopX) {
        if (playerCaveRef != null) {
            return playerCaveRef.transform.position.x + BossCaveMargin;
        }
        return fallbackStopX;
    }

    public static float GetForwardRallyX(float moveDirection) {
        GetLaneXBounds(out float minX, out float maxX);
        float center = (minX + maxX) * 0.5f;
        float span = (maxX - minX) * 0.14f;
        return moveDirection >= 0f ? center + span : center - span;
    }
}

