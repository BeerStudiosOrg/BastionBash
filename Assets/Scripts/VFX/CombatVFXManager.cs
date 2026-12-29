using System.Collections;
using System.Collections.Generic;
using MyLib.Cameras;
using MyLib.Events;
using UnityEngine;
using UnityEngine.Pool;

/// <summary>
/// Fully pooled, zero-GC, event-driven 2D flat-vector cartoon Combat VFX Manager implementing
/// the Siege Front Boss Sprites &amp; Combat VFX Production Spec (§3, §4, §5.2–5.3).
/// </summary>
public class CombatVFXManager : MonoBehaviour {
    public static CombatVFXManager Instance { get; private set; }

    [SerializeField] private CameraShake cameraShake;

    [Header("4-Frame Horizontal Flipbook Strips (§4.1)")]
    [SerializeField] private Sprite[] slashArcFrames = new Sprite[0];
    [SerializeField] private Sprite[] bluntImpactFrames = new Sprite[0];
    [SerializeField] private Sprite[] pierceThrustFrames = new Sprite[0];
    [SerializeField] private Sprite[] spearLanceFrames = new Sprite[0];

    [Header("Single-Sprite Overlays, Particles, Projectiles & Telegraphs (§4.2)")]
    [SerializeField] private Sprite critStarburstSprite;
    [SerializeField] private Sprite resistClinkSprite;
    [SerializeField] private Sprite overpenStreakSprite;
    [SerializeField] private Sprite hornWaveRingSprite;
    [SerializeField] private Sprite speedBuffChevronSprite;
    [SerializeField] private Sprite necroPortalSprite;
    [SerializeField] private Sprite crackedEarthSprite;
    [SerializeField] private Sprite dustPuffSprite;
    [SerializeField] private Sprite smokePuffSprite;
    [SerializeField] private Sprite slimeDropSprite;
    [SerializeField] private Sprite woodSplinterSprite;
    [SerializeField] private Sprite rockChipSprite;
    [SerializeField] private Sprite sparkNeedleSprite;
    [SerializeField] private Sprite arrowAllySprite;
    [SerializeField] private Sprite arrowEnemySprite;
    [SerializeField] private Sprite boltCrossbowSprite;
    [SerializeField] private Sprite necroOrbSprite;
    [SerializeField] private Sprite telegraphCircleBorderSprite;
    [SerializeField] private Sprite telegraphCircleFillSprite;
    [SerializeField] private Sprite telegraphBoxBorderSprite;
    [SerializeField] private Sprite telegraphBoxFillSprite;
    [SerializeField] private Sprite bossShieldShardSprite;

    // 5-Layer Sorting Stack mapped onto numeric bands inside Default sorting layer (or dedicated layers)
    private const int GroundDecalsOrder = -12;
    private const int CombatVfxBaseOrder = 440;

    // Pre-warmed pools (§5.3): 15 Slash, 15 Blunt, 15 Pierce, 10 Spear Lance, 20 Projectiles, 12 Overlays, 30 Particles
    private ObjectPool<SpriteRenderer> spritePool;
    private ObjectPool<ProjectileNode> projectilePool;
    private Material trailMaterial;

    private readonly List<FlipbookFx> activeFlipbooks = new List<FlipbookFx>(64);
    private readonly List<SpriteFx> activeSprites = new List<SpriteFx>(64);
    private readonly List<ParticleFx> activeParticles = new List<ParticleFx>(64);
    private readonly List<ProjectileFx> activeProjectiles = new List<ProjectileFx>(32);
    private readonly List<TelegraphFx> activeTelegraphs = new List<TelegraphFx>(8);
    private readonly List<BuffFollowFx> activeBuffIcons = new List<BuffFollowFx>(24);

    // Spatial clutter budget (§5.3): max 4 identical flipbooks within 0.8 wu radius in past 0.06s
    private struct RecentFlipbookStamp {
        public int kind; // 0=slash, 1=blunt, 2=pierce, 3=spear
        public Vector2 pos;
        public float time;
    }
    private readonly List<RecentFlipbookStamp> recentStamps = new List<RecentFlipbookStamp>(32);

    private bool knifeSlashToggle;
    private int createdSpriteCount;
    private int createdProjectileCount;
    private readonly Gradient trailGradient = new Gradient();
    private readonly GradientColorKey[] trailColorKeys = new GradientColorKey[2];
    private readonly GradientAlphaKey[] trailAlphaKeys = new GradientAlphaKey[2];

    private static bool ContainsCI(string source, string token) {
        return !string.IsNullOrEmpty(source) && source.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public int ActiveProjectileCount => activeProjectiles.Count;
    public int ActiveSpriteFxCount => activeSprites.Count + activeFlipbooks.Count + activeParticles.Count;
    public int TotalCreatedParticleSystems => createdSpriteCount + createdProjectileCount;

    private class ProjectileNode {
        public GameObject go;
        public SpriteRenderer sr;
        public TrailRenderer trail;
    }

    private struct FlipbookFx {
        public SpriteRenderer renderer;
        public Sprite[] frames;
        public float elapsed;
        public float duration;
        public Vector3 baseScale;
        public Color tint;
        public bool flipX;
        public bool fadeOut;
    }

    private struct SpriteFx {
        public SpriteRenderer renderer;
        public Vector3 startPos;
        public Vector3 endPos;
        public Vector3 startScale;
        public Vector3 endScale;
        public Color startColor;
        public Color endColor;
        public float startRot;
        public float spinSpeed;
        public float elapsed;
        public float duration;
        public bool easeOut;
    }

    private struct ParticleFx {
        public SpriteRenderer renderer;
        public Vector3 pos;
        public Vector3 vel;
        public float gravity;
        public float spin;
        public float startScale;
        public float endScale;
        public Color color;
        public float elapsed;
        public float duration;
        public bool bounceGround;
        public float groundY;
    }

    private struct ProjectileFx {
        public ProjectileNode node;
        public Vector3 from;
        public Vector3 to;
        public float arcHeight;
        public float elapsed;
        public float duration;
    }

    private struct TelegraphFx {
        public SpriteRenderer border;
        public SpriteRenderer fill;
        public float elapsed;
        public float duration;
        public bool isBox;
        public Vector3 fullFillScale;
        public Vector3 boxBasePos;
        public float boxDir;
    }

    private struct BuffFollowFx {
        public SpriteRenderer renderer;
        public Transform target;
        public float elapsed;
        public float duration;
        public float phase;
    }

    private void Awake() {
        Instance = this;
        Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader != null) {
            trailMaterial = new Material(shader);
        }

        spritePool = new ObjectPool<SpriteRenderer>(
            createFunc: () => {
                createdSpriteCount++;
                var go = new GameObject($"VfxSprite_{createdSpriteCount}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = CombatVfxBaseOrder;
                return sr;
            },
            actionOnGet: sr => {
                sr.flipX = false;
                sr.flipY = false;
                sr.transform.rotation = Quaternion.identity;
                sr.transform.localScale = Vector3.one;
                sr.gameObject.SetActive(true);
            },
            actionOnRelease: sr => {
                if (sr != null) {
                    sr.sprite = null;
                    sr.gameObject.SetActive(false);
                }
            },
            actionOnDestroy: sr => {
                if (sr != null) Destroy(sr.gameObject);
            },
            collectionCheck: false,
            defaultCapacity: 96,
            maxSize: 220
        );

        projectilePool = new ObjectPool<ProjectileNode>(
            createFunc: () => {
                createdProjectileCount++;
                var go = new GameObject($"VfxProj_{createdProjectileCount}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = CombatVfxBaseOrder + 5;
                var tr = go.AddComponent<TrailRenderer>();
                if (trailMaterial != null) tr.sharedMaterial = trailMaterial;
                tr.sortingOrder = CombatVfxBaseOrder + 4;
                tr.numCornerVertices = 2;
                tr.numCapVertices = 2;
                tr.minVertexDistance = 0.05f;
                tr.emitting = false;
                return new ProjectileNode { go = go, sr = sr, trail = tr };
            },
            actionOnGet: n => {
                n.trail.Clear();
                n.trail.emitting = false;
                n.sr.flipX = false;
                n.sr.flipY = false;
                n.go.SetActive(true);
            },
            actionOnRelease: n => {
                if (n != null && n.go != null) {
                    n.trail.emitting = false;
                    n.trail.Clear();
                    n.go.SetActive(false);
                }
            },
            actionOnDestroy: n => {
                if (n != null && n.go != null) Destroy(n.go);
            },
            collectionCheck: false,
            defaultCapacity: 24,
            maxSize: 64
        );

        PrewarmPools();
    }

    private void PrewarmPools() {
        // Pre-warm total 15+15+15+10+12+30 = 97 sprite instances & 20 projectiles per §5.3
        var tempSprites = new List<SpriteRenderer>(97);
        for (int i = 0; i < 97; i++) tempSprites.Add(spritePool.Get());
        for (int i = 0; i < tempSprites.Count; i++) spritePool.Release(tempSprites[i]);

        var tempProjs = new List<ProjectileNode>(20);
        for (int i = 0; i < 20; i++) tempProjs.Add(projectilePool.Get());
        for (int i = 0; i < tempProjs.Count; i++) projectilePool.Release(tempProjs[i]);
    }

    private void OnEnable() {
        EventBus.Subscribe<UnitDamagedEvent>(HandleUnitDamaged);
        EventBus.Subscribe<BossShieldHitBlockedEvent>(HandleShieldHitBlocked);
        EventBus.Subscribe<BossShieldChangedEvent>(HandleBossShieldChanged);
        EventBus.Subscribe<UnitDiedEvent>(HandleUnitDied);
        EventBus.Subscribe<SpecialAbilityTriggeredEvent>(HandleSpecialAbility);
        EventBus.Subscribe<UnitSpawnedEvent>(HandleUnitSpawned);
        EventBus.Subscribe<UnitAttackedEvent>(HandleUnitAttacked);
    }

    private void OnDisable() {
        EventBus.Unsubscribe<UnitDamagedEvent>(HandleUnitDamaged);
        EventBus.Unsubscribe<BossShieldHitBlockedEvent>(HandleShieldHitBlocked);
        EventBus.Unsubscribe<BossShieldChangedEvent>(HandleBossShieldChanged);
        EventBus.Unsubscribe<UnitDiedEvent>(HandleUnitDied);
        EventBus.Unsubscribe<SpecialAbilityTriggeredEvent>(HandleSpecialAbility);
        EventBus.Unsubscribe<UnitSpawnedEvent>(HandleUnitSpawned);
        EventBus.Unsubscribe<UnitAttackedEvent>(HandleUnitAttacked);
    }

    private void OnDestroy() {
        if (Instance == this) Instance = null;
        if (trailMaterial != null) Destroy(trailMaterial);
    }

    // -----------------------------------------------------------------------
    // Clutter Budget & Helpers
    // -----------------------------------------------------------------------
    private bool CanSpawnFlipbook(int kind, Vector3 pos) {
        float now = Time.unscaledTime;
        for (int i = recentStamps.Count - 1; i >= 0; i--) {
            if (now - recentStamps[i].time > 0.06f) {
                recentStamps.RemoveAt(i);
            }
        }
        int nearby = 0;
        Vector2 p2 = pos;
        for (int i = 0; i < recentStamps.Count; i++) {
            if (recentStamps[i].kind == kind && (recentStamps[i].pos - p2).sqrMagnitude <= 0.64f) {
                nearby++;
                if (nearby >= 4) return false;
            }
        }
        recentStamps.Add(new RecentFlipbookStamp { kind = kind, pos = p2, time = now });
        return true;
    }

    private void SpawnFlipbook(Sprite[] frames, int kind, Vector3 pos, float rotDeg, float scale, Color tint,
        float duration, int sortingOrder, bool flipX = false, bool fadeOut = false, bool bypassCap = false) {
        if (frames == null || frames.Length == 0 || frames[0] == null) return;
        if (!bypassCap && !CanSpawnFlipbook(kind, pos)) return;

        SpriteRenderer sr = spritePool.Get();
        sr.sprite = frames[0];
        sr.color = tint;
        sr.flipX = flipX;
        sr.sortingOrder = sortingOrder;
        sr.transform.position = pos;
        sr.transform.rotation = Quaternion.Euler(0f, 0f, rotDeg);
        sr.transform.localScale = Vector3.one * scale;

        activeFlipbooks.Add(new FlipbookFx {
            renderer = sr,
            frames = frames,
            elapsed = 0f,
            duration = Mathf.Max(0.06f, duration),
            baseScale = Vector3.one * scale,
            tint = tint,
            flipX = flipX,
            fadeOut = fadeOut
        });
    }

    private void SpawnSpriteTween(Sprite sprite, Vector3 from, Vector3 to, Vector3 startScale, Vector3 endScale,
        Color startColor, Color endColor, float rotDeg, float spinDeg, float duration, int sortingOrder, bool easeOut = true) {
        if (sprite == null) return;
        SpriteRenderer sr = spritePool.Get();
        sr.sprite = sprite;
        sr.color = startColor;
        sr.sortingOrder = sortingOrder;
        sr.transform.position = from;
        sr.transform.localScale = startScale;
        sr.transform.rotation = Quaternion.Euler(0f, 0f, rotDeg);

        activeSprites.Add(new SpriteFx {
            renderer = sr,
            startPos = from,
            endPos = to,
            startScale = startScale,
            endScale = endScale,
            startColor = startColor,
            endColor = endColor,
            startRot = rotDeg,
            spinSpeed = spinDeg,
            elapsed = 0f,
            duration = Mathf.Max(0.04f, duration),
            easeOut = easeOut
        });
    }

    private void SpawnCartoonParticle(Sprite sprite, Vector3 pos, Vector3 vel, float gravity, float spin,
        float startScale, float endScale, Color color, float duration, int sortingOrder, bool bounceGround = false, float groundY = -1.5f) {
        if (sprite == null) return;
        SpriteRenderer sr = spritePool.Get();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = sortingOrder;
        sr.transform.position = pos;
        sr.transform.localScale = Vector3.one * startScale;
        sr.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

        activeParticles.Add(new ParticleFx {
            renderer = sr,
            pos = pos,
            vel = vel,
            gravity = gravity,
            spin = spin,
            startScale = startScale,
            endScale = endScale,
            color = color,
            elapsed = 0f,
            duration = Mathf.Max(0.08f, duration),
            bounceGround = bounceGround,
            groundY = groundY
        });
    }

    private void ConfigureTrail(TrailRenderer tr, Color startCol, Color endCol, float time, float width) {
        tr.time = time;
        tr.startWidth = width;
        tr.endWidth = width * 0.15f;
        trailColorKeys[0].color = startCol;
        trailColorKeys[0].time = 0f;
        trailColorKeys[1].color = endCol;
        trailColorKeys[1].time = 1f;
        trailAlphaKeys[0].alpha = startCol.a;
        trailAlphaKeys[0].time = 0f;
        trailAlphaKeys[1].alpha = 0f;
        trailAlphaKeys[1].time = 1f;
        trailGradient.SetKeys(trailColorKeys, trailAlphaKeys);
        tr.colorGradient = trailGradient;
        tr.emitting = true;
    }

    // -----------------------------------------------------------------------
    // Public Helpers (called by Bosses / FortressDamageVisuals)
    // -----------------------------------------------------------------------
    public void SpawnDustBurst(Vector3 pos, int count, float speed = 1.6f, float scale = 0.42f) {
        for (int i = 0; i < count; i++) {
            float ang = Random.Range(0f, Mathf.PI * 2f);
            Vector3 vel = new Vector3(Mathf.Cos(ang) * speed, Mathf.Abs(Mathf.Sin(ang)) * speed * 0.7f + 0.35f, 0f);
            SpawnCartoonParticle(dustPuffSprite, pos + new Vector3(Random.Range(-0.14f, 0.14f), 0.05f, 0f),
                vel, 1.4f, Random.Range(-90f, 90f), scale, scale * 1.45f, Color.white, 0.42f, CombatVfxBaseOrder + 1);
        }
    }

    public void SpawnSlimeBurst(Vector3 pos, int count, float speed = 2.6f) {
        for (int i = 0; i < count; i++) {
            float ang = (i / Mathf.Max(1f, count)) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
            Vector3 vel = new Vector3(Mathf.Cos(ang) * speed * Random.Range(0.7f, 1.2f), Random.Range(1.8f, 3.6f), 0f);
            SpawnCartoonParticle(slimeDropSprite, pos + Vector3.up * 0.2f,
                vel, 8.5f, Random.Range(-220f, 220f), Random.Range(0.36f, 0.55f), 0.16f, Color.white, 0.52f, CombatVfxBaseOrder + 6, true, pos.y - 0.15f);
        }
    }

    public void SpawnRockBurst(Vector3 pos, int count, float speed = 2.8f) {
        for (int i = 0; i < count; i++) {
            float ang = Random.Range(0f, Mathf.PI * 2f);
            Vector3 vel = new Vector3(Mathf.Cos(ang) * speed * Random.Range(0.6f, 1.3f), Random.Range(2.0f, 4.0f), 0f);
            SpawnCartoonParticle(rockChipSprite, pos + new Vector3(Random.Range(-0.2f, 0.2f), 0.15f, 0f),
                vel, 9.8f, Random.Range(-320f, 320f), Random.Range(0.38f, 0.58f), 0.22f, Color.white, 0.58f, CombatVfxBaseOrder + 6, true, pos.y - 0.15f);
        }
    }

    public void SpawnWoodSplinterBurst(Vector3 pos, int count) {
        for (int i = 0; i < count; i++) {
            Vector3 vel = new Vector3(Random.Range(-2.4f, 2.4f), Random.Range(1.8f, 3.4f), 0f);
            SpawnCartoonParticle(woodSplinterSprite, pos + new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0f, 0.4f), 0f),
                vel, 9.5f, Random.Range(-420f, 420f), Random.Range(0.45f, 0.65f), 0.26f, Color.white, 0.55f, CombatVfxBaseOrder + 6, true, pos.y - 0.45f);
        }
    }

    public void SpawnSparkNeedles(Vector3 pos, int count, Color color, float baseAngleDeg = 0f, float spreadDeg = 48f, float speed = 4.2f) {
        for (int i = 0; i < count; i++) {
            float ang = (baseAngleDeg + Random.Range(-spreadDeg, spreadDeg)) * Mathf.Deg2Rad;
            Vector3 vel = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f) * speed * Random.Range(0.75f, 1.25f);
            SpawnCartoonParticle(sparkNeedleSprite, pos, vel, 0.4f, 0f, 0.45f, 0.10f, color, 0.22f, CombatVfxBaseOrder + 8);
        }
    }

    public void SpawnDamageSmoke(Vector3 pos, Color tint) {
        SpawnCartoonParticle(smokePuffSprite, pos,
            new Vector3(Random.Range(-0.18f, 0.18f), Random.Range(0.55f, 0.90f), 0f),
            -0.12f, Random.Range(-28f, 28f), 0.40f, 0.92f, tint, 1.35f, CombatVfxBaseOrder + 1);
    }

    public void SpawnTelegraphCircle(Vector3 center, float radius, float duration) {
        if (telegraphCircleBorderSprite == null || telegraphCircleFillSprite == null) return;
        float dia = Mathf.Max(0.8f, radius * 2f) / 2.56f; // Telegraph_Circle PNG is 256px @ 100PPU = 2.56 wu
        Vector3 fullScale = new Vector3(dia, dia * 0.42f, 1f); // Ground perspective oval

        SpriteRenderer border = spritePool.Get();
        border.sprite = telegraphCircleBorderSprite;
        border.color = Color.white;
        border.sortingOrder = GroundDecalsOrder + 2;
        border.transform.position = center;
        border.transform.localScale = fullScale;

        SpriteRenderer fill = spritePool.Get();
        fill.sprite = telegraphCircleFillSprite;
        fill.color = Color.white;
        fill.sortingOrder = GroundDecalsOrder + 1;
        fill.transform.position = center;
        fill.transform.localScale = new Vector3(0.01f, 0.01f, 1f);

        activeTelegraphs.Add(new TelegraphFx {
            border = border,
            fill = fill,
            elapsed = 0f,
            duration = Mathf.Max(0.15f, duration),
            isBox = false,
            fullFillScale = fullScale
        });
    }

    public void SpawnTelegraphBox(Vector3 center, Vector2 boxSize, float facingSign, float duration) {
        if (telegraphBoxBorderSprite == null || telegraphBoxFillSprite == null) return;
        // Telegraph_Box PNG is 256x128 @ 100PPU = 2.56 x 1.28 wu
        float sx = Mathf.Max(0.8f, boxSize.x) / 2.56f;
        float sy = Mathf.Max(0.6f, boxSize.y * 0.52f) / 1.28f;
        Vector3 fullScale = new Vector3(sx, sy, 1f);

        SpriteRenderer border = spritePool.Get();
        border.sprite = telegraphBoxBorderSprite;
        border.color = Color.white;
        border.sortingOrder = GroundDecalsOrder + 2;
        border.transform.position = center;
        border.transform.localScale = fullScale;

        SpriteRenderer fill = spritePool.Get();
        fill.sprite = telegraphBoxFillSprite;
        fill.color = Color.white;
        fill.sortingOrder = GroundDecalsOrder + 1;
        fill.transform.position = center;
        fill.transform.localScale = new Vector3(0.01f, sy, 1f);

        activeTelegraphs.Add(new TelegraphFx {
            border = border,
            fill = fill,
            elapsed = 0f,
            duration = Mathf.Max(0.15f, duration),
            isBox = true,
            fullFillScale = fullScale,
            boxBasePos = center,
            boxDir = facingSign >= 0f ? 1f : -1f
        });
    }

    public void SpawnBuffChevrons(Transform target, float duration) {
        if (target == null || speedBuffChevronSprite == null) return;
        for (int i = 0; i < 2; i++) {
            SpriteRenderer sr = spritePool.Get();
            sr.sprite = speedBuffChevronSprite;
            sr.color = Color.white;
            sr.sortingOrder = CombatVfxBaseOrder + 7;
            sr.transform.localScale = Vector3.one * 0.42f;
            activeBuffIcons.Add(new BuffFollowFx {
                renderer = sr,
                target = target,
                elapsed = 0f,
                duration = duration,
                phase = i * 0.5f
            });
        }
    }

    public void SpawnNecroPortal(Vector3 pos, float openDur = 0.35f, float holdDur = 0.35f, float closeDur = 0.25f) {
        if (necroPortalSprite == null) return;
        StartCoroutine(NecroPortalRoutine(pos, openDur, holdDur, closeDur));
    }

    private IEnumerator NecroPortalRoutine(Vector3 pos, float openDur, float holdDur, float closeDur) {
        SpriteRenderer sr = spritePool.Get();
        sr.sprite = necroPortalSprite;
        sr.color = Color.white;
        sr.sortingOrder = GroundDecalsOrder + 3;
        sr.transform.position = pos;
        sr.transform.rotation = Quaternion.identity;
        sr.transform.localScale = Vector3.zero;

        float total = openDur + holdDur + closeDur;
        float t = 0f;
        while (t < total) {
            t += Time.deltaTime;
            float s;
            if (t < openDur) s = Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.01f, openDur));
            else if (t < openDur + holdDur) s = 1f;
            else s = Mathf.SmoothStep(1f, 0f, (t - openDur - holdDur) / Mathf.Max(0.01f, closeDur));
            if (sr != null) {
                float pulse = Mathf.Sin(t * 14f) * 0.05f;
                // Keep ground portal flat on the dirt plane instead of rotating an oval vertically!
                sr.transform.rotation = Quaternion.identity;
                sr.transform.localScale = new Vector3(s * (0.90f + pulse), s * (0.64f - pulse * 0.5f), 1f);
            }
            yield return null;
        }
        if (sr != null) spritePool.Release(sr);
    }

    public void SpawnHornWaveBlast(Vector3 hornPos, float buffRadius, float facingSign) {
        float dir = facingSign >= 0f ? 1f : -1f;
        for (int i = 0; i < 3; i++) {
            StartCoroutine(DelayedHornWave(hornPos, dir, i * 0.09f));
        }
        // Golden-orange ground ring matching buffRadius
        if (telegraphCircleBorderSprite != null) {
            float fullScale = Mathf.Max(1.0f, buffRadius * 2f) / 2.56f;
            SpawnSpriteTween(telegraphCircleBorderSprite, hornPos + Vector3.down * 0.65f, hornPos + Vector3.down * 0.65f,
                new Vector3(0.4f, 0.18f, 1f), new Vector3(fullScale, fullScale * 0.42f, 1f),
                new Color32(0xFF, 0xD4, 0x3B, 0xEE), new Color32(0xFF, 0xA4, 0x2E, 0x00),
                0f, 0f, 0.55f, GroundDecalsOrder + 2);
        }
    }

    private IEnumerator DelayedHornWave(Vector3 origin, float dir, float delay) {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (hornWaveRingSprite == null) yield break;
        Vector3 start = origin + new Vector3(dir * 0.25f, 0f, 0f);
        Vector3 end = origin + new Vector3(dir * 1.45f, 0f, 0f);
        SpawnSpriteTween(hornWaveRingSprite, start, end,
            new Vector3(0.4f * -dir, 0.4f, 1f), new Vector3(2.2f * -dir, 2.2f, 1f),
            new Color(1f, 1f, 1f, 0.96f), new Color(1f, 0.85f, 0.4f, 0f),
            0f, 0f, 0.45f, CombatVfxBaseOrder + 7);
    }

    public void SpawnCrackedEarthDecal(Vector3 pos, float scale = 1.2f) {
        SpawnSpriteTween(crackedEarthSprite, pos, pos,
            Vector3.one * scale, Vector3.one * scale,
            new Color(1f, 1f, 1f, 0.95f), new Color(1f, 1f, 1f, 0f),
            0f, 0f, 1.50f, GroundDecalsOrder, easeOut: false);
    }

    // -----------------------------------------------------------------------
    // Event Handlers (§5.2)
    // -----------------------------------------------------------------------
    private void HandleUnitSpawned(UnitSpawnedEvent evt) {
        if (evt.isBoss) {
            SpawnDustBurst(evt.worldPosition + Vector3.down * 0.1f, 8, 2.4f, 0.65f);
            SpawnRockBurst(evt.worldPosition, 5, 3.0f);
            return;
        }
        SpawnCartoonParticle(dustPuffSprite, evt.worldPosition + Vector3.up * 0.15f,
            new Vector3(evt.faction == Faction.Player ? 0.55f : -0.55f, 0.45f, 0f),
            0.5f, Random.Range(-60f, 60f), 0.32f, 0.72f, Color.white, 0.32f, CombatVfxBaseOrder - 1);
    }

    private void HandleUnitAttacked(UnitAttackedEvent evt) {
        string id = evt.unitName;
        Vector3 from = evt.worldPosition;
        Vector3 to = evt.targetPosition;
        Vector3 delta = to - from;
        float dist = delta.magnitude;
        if (dist < 0.05f) {
            float d = evt.attackerFaction == Faction.Player ? 1f : -1f;
            to = from + Vector3.right * (d * 0.9f);
            delta = to - from;
            dist = delta.magnitude;
        }
        float aimAngle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        float facingSign = delta.x >= 0f ? 1f : -1f;
        bool isEnemy = evt.attackerFaction == Faction.Enemy;

        // 1. Ranged Projectiles (§3.2)
        if (evt.isRanged) {
            Sprite projSprite;
            float speed;
            float arc;
            float scale = 0.62f;
            Color trailStart;
            float trailTime;
            float trailWidth;

            if (evt.isBoss || ContainsCI(id, "necromancer")) {
                projSprite = necroOrbSprite != null ? necroOrbSprite : arrowEnemySprite;
                speed = 11.5f; arc = 0.18f; scale = 0.85f;
                trailStart = new Color32(0x42, 0xF5, 0xE6, 0xB8); trailTime = 0.18f; trailWidth = 0.24f;
            } else if (ContainsCI(id, "crossbow")) {
                // Blue-white muzzle kick-puff
                SpawnSpriteTween(dustPuffSprite, from, from + delta.normalized * 0.2f,
                    Vector3.one * 0.16f, Vector3.one * 0.42f,
                    new Color32(0xD8, 0xF4, 0xFF, 0xE0), new Color32(0x4A, 0xC2, 0xFF, 0x00), 0f, 0f, 0.12f, CombatVfxBaseOrder + 6);
                projSprite = boltCrossbowSprite != null ? boltCrossbowSprite : arrowAllySprite;
                speed = 24f; arc = 0.0f; scale = 0.64f;
                trailStart = new Color32(0xFF, 0xFF, 0xFF, 0xD8); trailTime = 0.10f; trailWidth = 0.12f;
            } else if (isEnemy) {
                projSprite = arrowEnemySprite != null ? arrowEnemySprite : arrowAllySprite;
                speed = 16.5f; arc = 0.52f; scale = 0.58f;
                trailStart = new Color(1f, 0.90f, 0.78f, 0.55f); trailTime = 0.14f; trailWidth = 0.09f;
            } else {
                // Bowstring air-puff
                SpawnSpriteTween(dustPuffSprite, from, from,
                    Vector3.one * 0.12f, Vector3.one * 0.30f,
                    new Color(1f, 1f, 1f, 0.85f), new Color(1f, 1f, 1f, 0f), 0f, 0f, 0.08f, CombatVfxBaseOrder + 6);
                projSprite = arrowAllySprite;
                speed = 17.5f; arc = 0.62f; scale = 0.62f;
                trailStart = new Color32(0x4A, 0xC2, 0xFF, 0xB2); trailTime = 0.15f; trailWidth = 0.11f;
            }

            if (projSprite != null) {
                ProjectileNode node = projectilePool.Get();
                node.sr.sprite = projSprite;
                node.sr.color = Color.white;
                node.go.transform.position = from;
                node.go.transform.localScale = Vector3.one * scale;
                node.go.transform.rotation = Quaternion.Euler(0f, 0f, aimAngle);
                ConfigureTrail(node.trail, trailStart, new Color(trailStart.r, trailStart.g, trailStart.b, 0f), trailTime, trailWidth);
                activeProjectiles.Add(new ProjectileFx {
                    node = node,
                    from = from,
                    to = to,
                    arcHeight = arc,
                    elapsed = 0f,
                    duration = Mathf.Clamp(dist / speed, 0.08f, 0.50f)
                });
            }
            return;
        }

        // 2. Boss Regular Melee Attacks
        if (evt.isBoss) {
            if (ContainsCI(id, "slime")) {
                SpawnFlipbook(bluntImpactFrames, 1, to, Random.Range(-12f, 12f), 1.05f, Color.white, 0.24f, CombatVfxBaseOrder + 4, bypassCap: true);
                SpawnSlimeBurst(to, 3, 2.0f);
            } else if (ContainsCI(id, "goblin")) {
                SpawnFlipbook(slashArcFrames, 0, Vector3.Lerp(from, to, 0.6f), aimAngle, 1.35f, new Color32(0xFF, 0xD8, 0xD8, 0xFF), 0.22f, CombatVfxBaseOrder + 5, flipX: false, bypassCap: true);
            } else if (ContainsCI(id, "titan") || ContainsCI(id, "bone")) {
                SpawnFlipbook(slashArcFrames, 0, Vector3.Lerp(from, to, 0.6f), aimAngle, 1.6f, new Color32(0xFF, 0x7A, 0x7A, 0xFF), 0.26f, CombatVfxBaseOrder + 5, flipX: false, bypassCap: true);
            }
            return;
        }

        // 3. Per-Troop Signatures (§3.2)
        Vector3 mid = Vector3.Lerp(from, to, 0.70f);
        Vector3 jitter = new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(-0.12f, 0.12f), 0f);
        float rotJitter = Random.Range(-12f, 12f);

        if (ContainsCI(id, "spear")) {
            // Elongated horizontal gleaming lance-streak directly bridging tip through target
            float stretch = Mathf.Clamp(dist / 3.2f, 0.65f, 1.35f);
            SpawnFlipbook(spearLanceFrames, 3, Vector3.Lerp(from, to, 0.55f), aimAngle, stretch, Color.white, 0.18f, CombatVfxBaseOrder + 3, bypassCap: true);
            SpawnFlipbook(pierceThrustFrames, 2, to + jitter, aimAngle + rotJitter, 0.85f, Color.white, 0.18f, CombatVfxBaseOrder + 4);
        } else if (ContainsCI(id, "knife")) {
            knifeSlashToggle = !knifeSlashToggle;
            float altRot = aimAngle + (knifeSlashToggle ? 45f : -45f);
            SpawnFlipbook(slashArcFrames, 0, mid + jitter, altRot, 0.75f, Color.white, 0.14f, CombatVfxBaseOrder + 3);
        } else if (ContainsCI(id, "sword")) {
            SpawnFlipbook(slashArcFrames, 0, mid + jitter, aimAngle + rotJitter, 1.0f, Color.white, 0.20f, CombatVfxBaseOrder + 3);
            SpawnSparkNeedles(to, 3, new Color32(0xFF, 0x4D, 0x42, 0xFF), aimAngle, 35f, 3.8f);
        } else if (ContainsCI(id, "shield")) {
            // Forward-moving vertical curved push wave
            Vector3 start = mid + Vector3.right * (facingSign * 0.05f);
            Vector3 end = start + Vector3.right * (facingSign * 0.20f);
            SpawnSpriteTween(bluntImpactFrames.Length > 1 ? bluntImpactFrames[1] : dustPuffSprite,
                start, end, new Vector3(0.45f, 0.85f, 1f), new Vector3(0.75f, 1.25f, 1f),
                new Color32(0xFF, 0xF6, 0xD6, 0xE8), new Color32(0xFF, 0xA4, 0x2E, 0x00), 0f, 0f, 0.18f, CombatVfxBaseOrder + 3);
            SpawnDustBurst(to + Vector3.down * 0.28f, 2, 1.1f, 0.34f);
        } else if (ContainsCI(id, "hammer")) {
            SpawnFlipbook(bluntImpactFrames, 1, to + jitter, rotJitter, 1.25f, Color.white, 0.26f, CombatVfxBaseOrder + 4);
            if (telegraphCircleBorderSprite != null) {
                SpawnSpriteTween(telegraphCircleBorderSprite, to + Vector3.down * 0.35f, to + Vector3.down * 0.35f,
                    new Vector3(0.25f, 0.12f, 1f), new Vector3(0.82f, 0.35f, 1f),
                    new Color32(0xFF, 0xA4, 0x2E, 0xEE), new Color32(0xA8, 0x55, 0x0A, 0x00), 0f, 0f, 0.30f, GroundDecalsOrder + 2);
            }
            SpawnRockBurst(to + Vector3.down * 0.15f, 4, 2.4f);
        } else if (isEnemy && evt.damageType == DamageType.Slashing) {
            // Mirror + deeper crimson tint (#D93025) so player and enemy slashes separate clearly!
            SpawnFlipbook(slashArcFrames, 0, mid + jitter, aimAngle + rotJitter, 0.92f, new Color32(0xD9, 0x30, 0x25, 0xFF), 0.20f, CombatVfxBaseOrder + 3);
        } else if (ContainsCI(id, "slime")) {
            SpawnFlipbook(bluntImpactFrames, 1, to + jitter, rotJitter, 0.85f, Color.white, 0.22f, CombatVfxBaseOrder + 2);
            SpawnDustBurst(to + Vector3.down * 0.2f, 2, 1.1f, 0.30f);
            SpawnSlimeBurst(to, 2, 1.9f);
        } else if (evt.damageType == DamageType.Blunt) {
            SpawnFlipbook(bluntImpactFrames, 1, to + jitter, rotJitter, 0.95f, Color.white, 0.22f, CombatVfxBaseOrder + 2);
            SpawnDustBurst(to + Vector3.down * 0.2f, 2, 1.1f, 0.30f);
        }
    }

    private void HandleShieldHitBlocked(BossShieldHitBlockedEvent evt) {
        if (resistClinkSprite != null) {
            SpawnSpriteTween(resistClinkSprite, evt.worldPosition, evt.worldPosition,
                Vector3.one * 0.55f, Vector3.one * 1.15f,
                new Color(1f, 1f, 1f, 0.96f), new Color(0.85f, 0.90f, 0.95f, 0f), Random.Range(-18f, 18f), 0f, 0.18f, CombatVfxBaseOrder + 8);
        }
    }

    private void HandleBossShieldChanged(BossShieldChangedEvent evt) {
        if (!evt.justBroken) return;
        Color shardColor = UIStyleTokens.ShieldVfxColor(evt.requiredType);
        Vector3 origin = evt.worldPosition;
        if (hornWaveRingSprite != null) {
            SpawnSpriteTween(hornWaveRingSprite, origin, origin,
                Vector3.one * 0.85f, Vector3.one * 2.85f,
                new Color(shardColor.r, shardColor.g, shardColor.b, 0.95f),
                new Color(shardColor.r, shardColor.g, shardColor.b, 0f),
                0f, 0f, 0.34f, CombatVfxBaseOrder + 10);
        }
        if (critStarburstSprite != null) {
            SpawnSpriteTween(critStarburstSprite, origin, origin,
                Vector3.one * 0.45f, Vector3.one * 1.9f,
                Color.white, new Color(shardColor.r, shardColor.g, shardColor.b, 0f),
                Random.Range(-15f, 15f), 120f, 0.24f, CombatVfxBaseOrder + 11);
        }
        Sprite shard = bossShieldShardSprite != null ? bossShieldShardSprite : rockChipSprite;
        if (shard != null) {
            const int shardCount = 8;
            for (int i = 0; i < shardCount; i++) {
                float angle = (i * (360f / shardCount) + Random.Range(-14f, 14f)) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                Vector3 startPos = origin + dir * 0.85f;
                Vector3 endPos = origin + dir * Random.Range(2.2f, 3.0f) + Vector3.down * 0.65f;
                float rot = angle * Mathf.Rad2Deg - 90f;
                SpawnSpriteTween(shard, startPos, endPos,
                    Vector3.one * Random.Range(0.45f, 0.68f), Vector3.one * 0.16f,
                    Color.Lerp(shardColor, Color.white, 0.25f),
                    new Color(shardColor.r, shardColor.g, shardColor.b, 0f),
                    rot, Random.Range(-260f, 260f), Random.Range(0.36f, 0.52f), CombatVfxBaseOrder + 12);
            }
        }
        if (cameraShake != null) {
            cameraShake.Shake(0.16f, 0.16f);
        }
    }

    private void HandleUnitDamaged(UnitDamagedEvent evt) {
        if (evt.isBlockedByShield) return;
        bool isSuper = evt.multiplier > 1.1f;
        bool isOverpen = evt.multiplier > 0.78f && evt.multiplier < 0.85f && evt.damageType == DamageType.Piercing;
        bool isResisted = !isOverpen && evt.multiplier < 0.9f;

        // Multi-tier SpriteHitFlash (§3.3)
        if (evt.targetHitFlash != null) {
            evt.targetHitFlash.PlayTierFlash(evt.multiplier);
        }

        // Stronghold siege impacts (§3.4)
        if (evt.isCave) {
            if (evt.targetFaction == Faction.Player) {
                SpawnWoodSplinterBurst(evt.worldPosition + Vector3.down * 0.2f, 4);
                SpawnDustBurst(evt.worldPosition + Vector3.down * 0.3f, 2, 1.4f, 0.42f);
            } else {
                SpawnRockBurst(evt.worldPosition + Vector3.down * 0.2f, 4, 2.5f);
                SpawnDustBurst(evt.worldPosition + Vector3.down * 0.3f, 2, 1.4f, 0.42f);
            }
        }

        // Scaled damage-type impact + effectiveness overlay (§3.3)
        Vector3 pos = evt.worldPosition + new Vector3(Random.Range(-0.10f, 0.10f), Random.Range(-0.08f, 0.08f), 0f);
        if (isSuper) {
            // Super Effective: 1.35x scale + VFX_Crit_Starburst (0.2 -> 1.2 -> 0, rot 45 deg, 0.20s) + 2 extra sparks
            SpawnSpriteTween(critStarburstSprite, pos, pos,
                Vector3.one * 0.2f, Vector3.one * 1.18f,
                Color.white, new Color(1f, 0.95f, 0.5f, 0f), Random.Range(-15f, 15f), 225f, 0.20f, CombatVfxBaseOrder + 9);
            Color sparkTint = evt.damageType == DamageType.Slashing ? new Color32(0xFF, 0x4D, 0x42, 0xFF)
                            : evt.damageType == DamageType.Blunt ? new Color32(0xFF, 0xA4, 0x2E, 0xFF)
                            : new Color32(0x4A, 0xC2, 0xFF, 0xFF);
            SpawnSparkNeedles(pos, 2, sparkTint, 0f, 180f, 4.4f);

            if (evt.damageType == DamageType.Blunt && evt.multiplier >= 1.45f && cameraShake != null) {
                cameraShake.Shake(0.08f, 0.015f); // Subtle micro shake per §3.2
            }
        } else if (isOverpen) {
            float dir = evt.targetFaction == Faction.Enemy ? 1f : -1f;
            SpawnSpriteTween(overpenStreakSprite, pos, pos + Vector3.right * (dir * 0.35f),
                new Vector3(0.75f * dir, 0.75f, 1f), new Vector3(0.95f * dir, 0.60f, 1f),
                Color.white, new Color(0.5f, 0.85f, 1f, 0f), 0f, 0f, 0.14f, CombatVfxBaseOrder + 8);
        } else if (isResisted) {
            SpawnSpriteTween(resistClinkSprite, pos, pos,
                Vector3.one * 0.50f, Vector3.one * 1.05f,
                new Color(1f, 1f, 1f, 0.92f), new Color(0.85f, 0.90f, 0.95f, 0f), Random.Range(-20f, 20f), 0f, 0.15f, CombatVfxBaseOrder + 8);
        } else if (evt.damageType == DamageType.Piercing) {
            SpawnFlipbook(pierceThrustFrames, 2, pos, Random.Range(-10f, 10f), 0.72f, Color.white, 0.18f, CombatVfxBaseOrder + 3);
            SpawnSparkNeedles(pos, 2, new Color32(0x4A, 0xC2, 0xFF, 0xFF), evt.targetFaction == Faction.Enemy ? 0f : 180f, 38f, 3.8f);
        }
    }

    private void HandleUnitDied(UnitDiedEvent evt) {
        if (ContainsCI(evt.unitName, "slime") && evt.isBoss) {
            // Slime Queen death pop: 12 radial slime droplets + puff!
            SpawnSlimeBurst(evt.worldPosition + Vector3.up * 0.5f, 12, 3.6f);
            SpawnDustBurst(evt.worldPosition + Vector3.up * 0.3f, 5, 2.2f, 0.55f);
            return;
        }
        if (evt.isBoss) {
            SpawnRockBurst(evt.worldPosition + Vector3.up * 0.6f, 8, 3.5f);
            SpawnDustBurst(evt.worldPosition + Vector3.up * 0.4f, 8, 2.6f, 0.72f);
            return;
        }
        SpawnDustBurst(evt.worldPosition + Vector3.up * 0.25f, 2, 1.0f, 0.42f);
    }

    private void HandleSpecialAbility(SpecialAbilityTriggeredEvent evt) {
        if (evt.audioOnly) return;
        float dur = evt.duration > 0.05f ? evt.duration : 0.55f;

        switch (evt.abilityKey) {
            case "boss_slam_telegraph":
            case "boss_stomp_telegraph":
                SpawnTelegraphCircle(evt.worldPosition + Vector3.down * 0.12f, evt.radius > 0.1f ? evt.radius : 3.0f, dur);
                break;

            case "boss_cleave_telegraph":
                SpawnTelegraphBox(evt.worldPosition + Vector3.down * 0.12f, new Vector2(Mathf.Max(2.2f, evt.radius), 2.0f), -1f, dur);
                break;

            case "boss_slime_slam":
                SpawnFlipbook(bluntImpactFrames, 1, evt.worldPosition + Vector3.up * 0.35f, 0f, 1.25f, Color.white, 0.28f, CombatVfxBaseOrder + 6, bypassCap: true);
                SpawnDustBurst(evt.worldPosition, 6, 2.4f, 0.52f);
                SpawnSlimeBurst(evt.worldPosition + Vector3.up * 0.15f, 10, 3.2f);
                break;

            case "boss_slam":
                SpawnFlipbook(bluntImpactFrames, 1, evt.worldPosition + Vector3.up * 0.35f, 0f, 1.45f, Color.white, 0.30f, CombatVfxBaseOrder + 6, bypassCap: true);
                SpawnCrackedEarthDecal(evt.worldPosition + Vector3.down * 0.1f, 1.15f);
                SpawnDustBurst(evt.worldPosition, 6, 2.6f, 0.56f);
                SpawnRockBurst(evt.worldPosition, 8, 3.4f);
                break;

            case "boss_cleave":
                SpawnFlipbook(slashArcFrames, 0, evt.worldPosition + Vector3.up * 0.65f, 180f, 1.55f, new Color32(0xFF, 0x7A, 0x7A, 0xFF), 0.30f, CombatVfxBaseOrder + 7, bypassCap: true);
                SpawnRockBurst(evt.worldPosition, 5, 2.8f);
                break;

            case "boss_horn":
                SpawnHornWaveBlast(evt.worldPosition, evt.radius > 0.1f ? evt.radius : 5.0f, -1f);
                break;

            case "boss_horn_buff":
                SpawnSpriteTween(speedBuffChevronSprite, evt.worldPosition, evt.worldPosition + Vector3.up * 0.65f,
                    Vector3.one * 0.42f, Vector3.one * 0.56f,
                    Color.white, new Color(1f, 1f, 1f, 0f), 0f, 0f, dur, CombatVfxBaseOrder + 7);
                break;

            case "boss_summon":
                // Main summon aura glow + sparkles around caster
                SpawnSparkNeedles(evt.worldPosition, 6, new Color32(0x42, 0xF5, 0xE6, 0xFF), 90f, 180f, 2.6f);
                break;

            case "boss_summon_portal":
                SpawnNecroPortal(evt.worldPosition + Vector3.down * 0.08f, 0.35f, 0.35f, 0.25f);
                SpawnSparkNeedles(evt.worldPosition, 4, new Color32(0x42, 0xF5, 0xE6, 0xFF), 90f, 70f, 3.2f);
                SpawnSparkNeedles(evt.worldPosition, 3, Color.white, 90f, 60f, 2.8f);
                break;

            case "cave_sacrifice":
                // Spec §5.4: 10 Part_DustPuff + 8 Part_RockChip over cave mouth
                SpawnDustBurst(evt.worldPosition + Vector3.up * 0.3f, 10, 2.8f, 0.72f);
                SpawnRockBurst(evt.worldPosition + Vector3.up * 0.4f, 8, 3.6f);
                break;

            case "cave_destroyed":
                SpawnDustBurst(evt.worldPosition + Vector3.up * 0.3f, 10, 2.8f, 0.75f);
                SpawnRockBurst(evt.worldPosition + Vector3.up * 0.4f, 8, 3.8f);
                break;

            default:
                SpawnFlipbook(bluntImpactFrames, 1, evt.worldPosition, 0f, 1.3f, Color.white, 0.26f, CombatVfxBaseOrder + 5, bypassCap: true);
                break;
        }

        if (evt.shakeCamera && cameraShake != null) {
            float intensity = (evt.abilityKey == "cave_destroyed" || evt.abilityKey == "cave_sacrifice" || evt.abilityKey == "boss_slam") ? 0.20f : 0.14f;
            cameraShake.Shake(0.24f, intensity);
        }
    }

    // -----------------------------------------------------------------------
    // Frame Update
    // -----------------------------------------------------------------------
    private void Update() {
        float dt = Time.deltaTime;

        // 1. 4-Frame Flipbooks
        for (int i = activeFlipbooks.Count - 1; i >= 0; i--) {
            FlipbookFx fx = activeFlipbooks[i];
            if (fx.renderer == null) { activeFlipbooks.RemoveAt(i); continue; }
            fx.elapsed += dt;
            float t = Mathf.Clamp01(fx.elapsed / fx.duration);
            if (t >= 1f) {
                spritePool.Release(fx.renderer);
                activeFlipbooks.RemoveAt(i);
                continue;
            }
            int idx = Mathf.Clamp(Mathf.FloorToInt(t * fx.frames.Length), 0, fx.frames.Length - 1);
            if (fx.frames[idx] != null) fx.renderer.sprite = fx.frames[idx];
            if (fx.fadeOut) {
                Color c = fx.tint;
                c.a = fx.tint.a * (1f - t * t);
                fx.renderer.color = c;
            }
            activeFlipbooks[i] = fx;
        }

        // 2. Projectiles with TrailRenderer
        for (int i = activeProjectiles.Count - 1; i >= 0; i--) {
            ProjectileFx fx = activeProjectiles[i];
            if (fx.node == null || fx.node.go == null) { activeProjectiles.RemoveAt(i); continue; }
            fx.elapsed += dt;
            float t = Mathf.Clamp01(fx.elapsed / fx.duration);
            float arc = fx.arcHeight * Mathf.Min(1f, Vector2.Distance(fx.from, fx.to) / 5.5f);
            Vector3 pos = Vector3.Lerp(fx.from, fx.to, t) + Vector3.up * (4f * arc * t * (1f - t));
            float nextT = Mathf.Clamp01(t + 0.05f);
            Vector3 ahead = Vector3.Lerp(fx.from, fx.to, nextT) + Vector3.up * (4f * arc * nextT * (1f - nextT));
            Vector3 dir = ahead - pos;
            if (dir.sqrMagnitude > 0.000001f) {
                fx.node.go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            }
            fx.node.go.transform.position = pos;

            if (t >= 1f) {
                projectilePool.Release(fx.node);
                activeProjectiles.RemoveAt(i);
            } else {
                activeProjectiles[i] = fx;
            }
        }

        // 3. Transient Sprite Tweens
        for (int i = activeSprites.Count - 1; i >= 0; i--) {
            SpriteFx fx = activeSprites[i];
            if (fx.renderer == null) { activeSprites.RemoveAt(i); continue; }
            fx.elapsed += dt;
            float t = Mathf.Clamp01(fx.elapsed / fx.duration);
            float e = fx.easeOut ? (1f - (1f - t) * (1f - t)) : t;
            fx.renderer.transform.position = Vector3.Lerp(fx.startPos, fx.endPos, e);
            fx.renderer.transform.localScale = Vector3.Lerp(fx.startScale, fx.endScale, e);
            if (Mathf.Abs(fx.spinSpeed) > 0.01f) {
                fx.renderer.transform.rotation = Quaternion.Euler(0f, 0f, fx.startRot + fx.spinSpeed * fx.elapsed);
            }
            fx.renderer.color = Color.Lerp(fx.startColor, fx.endColor, t);

            if (t >= 1f) {
                spritePool.Release(fx.renderer);
                activeSprites.RemoveAt(i);
            } else {
                activeSprites[i] = fx;
            }
        }

        // 4. Cartoon Debris / Dust / Droplet Physics Particles
        for (int i = activeParticles.Count - 1; i >= 0; i--) {
            ParticleFx fx = activeParticles[i];
            if (fx.renderer == null) { activeParticles.RemoveAt(i); continue; }
            fx.elapsed += dt;
            float t = Mathf.Clamp01(fx.elapsed / fx.duration);
            if (t >= 1f) {
                spritePool.Release(fx.renderer);
                activeParticles.RemoveAt(i);
                continue;
            }
            fx.vel.y -= fx.gravity * dt;
            fx.pos += fx.vel * dt;
            if (fx.bounceGround && fx.pos.y < fx.groundY) {
                fx.pos.y = fx.groundY;
                fx.vel.y = Mathf.Abs(fx.vel.y) * 0.42f;
                fx.vel.x *= 0.68f;
            }
            fx.renderer.transform.position = fx.pos;
            float s = Mathf.Lerp(fx.startScale, fx.endScale, t);
            fx.renderer.transform.localScale = Vector3.one * s;
            if (Mathf.Abs(fx.spin) > 0.01f) {
                fx.renderer.transform.Rotate(0f, 0f, fx.spin * dt);
            }
            Color c = fx.color;
            c.a = fx.color.a * (t > 0.6f ? Mathf.Lerp(1f, 0f, (t - 0.6f) / 0.4f) : 1f);
            fx.renderer.color = c;
            activeParticles[i] = fx;
        }

        // 5. Synchronized Filling Ground Telegraphs (Circle & Box)
        for (int i = activeTelegraphs.Count - 1; i >= 0; i--) {
            TelegraphFx fx = activeTelegraphs[i];
            if (fx.border == null || fx.fill == null) { activeTelegraphs.RemoveAt(i); continue; }
            fx.elapsed += dt;
            float t = Mathf.Clamp01(fx.elapsed / fx.duration);
            if (fx.isBox) {
                float sx = fx.fullFillScale.x * t;
                fx.fill.transform.localScale = new Vector3(sx, fx.fullFillScale.y, 1f);
                // Anchor fill growth from the boss side outward across box width
                float fullW = fx.fullFillScale.x * 2.56f;
                fx.fill.transform.position = fx.boxBasePos + Vector3.right * (-fx.boxDir * fullW * 0.5f * (1f - t));
            } else {
                fx.fill.transform.localScale = fx.fullFillScale * t;
            }
            if (t >= 1f) {
                spritePool.Release(fx.border);
                spritePool.Release(fx.fill);
                activeTelegraphs.RemoveAt(i);
            } else {
                activeTelegraphs[i] = fx;
            }
        }

        // 6. Goblin King Buff Follow Chevrons (4.0s duration)
        for (int i = activeBuffIcons.Count - 1; i >= 0; i--) {
            BuffFollowFx fx = activeBuffIcons[i];
            if (fx.renderer == null) { activeBuffIcons.RemoveAt(i); continue; }
            fx.elapsed += dt;
            if (fx.elapsed >= fx.duration || fx.target == null || !fx.target.gameObject.activeInHierarchy) {
                spritePool.Release(fx.renderer);
                activeBuffIcons.RemoveAt(i);
                continue;
            }
            float cycle = Mathf.Repeat(fx.elapsed * 1.4f + fx.phase, 1f);
            fx.renderer.transform.position = fx.target.position + new Vector3((fx.phase > 0.25f ? 0.22f : -0.22f), 0.72f + cycle * 0.55f, 0f);
            Color c = Color.white;
            c.a = Mathf.Sin(cycle * Mathf.PI);
            fx.renderer.color = c;
            activeBuffIcons[i] = fx;
        }
    }
}
