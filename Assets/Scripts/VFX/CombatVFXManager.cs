using System.Collections.Generic;
using MyLib.Cameras;
using MyLib.Events;
using UnityEngine;

/// <summary>
/// Fully pooled, zero-GC 2D cartoon-medieval combat VFX engine.
/// Renders distinct attack visuals for every player troop, enemy troop, and all 4 bosses
/// (slashes, twin dagger flurries, spear thrusts, hammer shockwaves, arrows, steel bolts,
/// goblin darts, cursed skull orbs, slime splats, arcane rune circles, horn buff auras,
/// ground warning telegraphs, crater fissures, spawn dust puffs, and ambient dust motes).
/// </summary>
public class CombatVFXManager : MonoBehaviour {
    [SerializeField] private CameraShake cameraShake;

    [Header("Custom Combat VFX Sprites")]
    [SerializeField] private Sprite slashArcSprite;
    [SerializeField] private Sprite doubleSlashSprite;
    [SerializeField] private Sprite pierceThrustSprite;
    [SerializeField] private Sprite impactStarSprite;
    [SerializeField] private Sprite shockwaveRingSprite;
    [SerializeField] private Sprite telegraphRingSprite;
    [SerializeField] private Sprite arrowSprite;
    [SerializeField] private Sprite boltSprite;
    [SerializeField] private Sprite goblinDartSprite;
    [SerializeField] private Sprite skullOrbSprite;
    [SerializeField] private Sprite slimeSplatSprite;
    [SerializeField] private Sprite runeCircleSprite;
    [SerializeField] private Sprite dustPuffSprite;
    [SerializeField] private Sprite buffAuraSprite;
    [SerializeField] private Sprite craterCrackSprite;

    private Texture2D softCircleTexture;
    private Material particleMaterial;
    private readonly Queue<ParticleSystem> hitBurstPool = new Queue<ParticleSystem>(16);
    private readonly Queue<ParticleSystem> deathPuffPool = new Queue<ParticleSystem>(12);
    private readonly Queue<ParticleSystem> shockwaveParticlePool = new Queue<ParticleSystem>(8);
    private ParticleSystem ambientMotes;

    private readonly List<ProjectileFx> activeProjectiles = new List<ProjectileFx>(24);
    private readonly Stack<SpriteRenderer> projectilePool = new Stack<SpriteRenderer>(24);

    private readonly List<SpriteFx> activeSprites = new List<SpriteFx>(48);
    private readonly Stack<SpriteRenderer> spriteFxPool = new Stack<SpriteRenderer>(48);

    private struct ProjectileFx {
        public SpriteRenderer renderer;
        public Vector3 from;
        public Vector3 to;
        public float arcHeight;
        public float elapsed;
        public float duration;
        public Color trailColor;
        public float trailTimer;
        public bool leaveTrail;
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
        public bool pulseAlpha;
    }

    public int ActiveProjectileCount => activeProjectiles.Count;
    public int ActiveSpriteFxCount => activeSprites.Count;
    public int TotalCreatedParticleSystems => hitBurstPool.Count + deathPuffPool.Count + shockwaveParticlePool.Count + (ambientMotes != null ? 1 : 0);

    private void Awake() {
        CreateSharedResources();
        PrewarmPools();
        CreateAmbientMotes();
    }

    private void OnEnable() {
        EventBus.Subscribe<UnitDamagedEvent>(HandleUnitDamaged);
        EventBus.Subscribe<UnitDiedEvent>(HandleUnitDied);
        EventBus.Subscribe<SpecialAbilityTriggeredEvent>(HandleSpecialAbility);
        EventBus.Subscribe<UnitSpawnedEvent>(HandleUnitSpawned);
        EventBus.Subscribe<UnitAttackedEvent>(HandleUnitAttacked);
    }

    private void OnDisable() {
        EventBus.Unsubscribe<UnitDamagedEvent>(HandleUnitDamaged);
        EventBus.Unsubscribe<UnitDiedEvent>(HandleUnitDied);
        EventBus.Unsubscribe<SpecialAbilityTriggeredEvent>(HandleSpecialAbility);
        EventBus.Unsubscribe<UnitSpawnedEvent>(HandleUnitSpawned);
        EventBus.Unsubscribe<UnitAttackedEvent>(HandleUnitAttacked);
    }

    private void OnDestroy() {
        if (softCircleTexture != null) Destroy(softCircleTexture);
        if (particleMaterial != null) Destroy(particleMaterial);
    }

    private void CreateSharedResources() {
        const int size = 32;
        softCircleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Color[] pixels = new Color[size * size];
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++) {
            for (int x = 0; x < size; x++) {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float alpha = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha * alpha);
            }
        }
        softCircleTexture.SetPixels(pixels);
        softCircleTexture.Apply();

        Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader != null) {
            particleMaterial = new Material(shader) { mainTexture = softCircleTexture };
        }
    }

    private void PrewarmPools() {
        for (int i = 0; i < 14; i++) hitBurstPool.Enqueue(CreateParticleSystem("HitBurst", 0.28f, 0.24f, 7, 3.4f, 0.35f));
        for (int i = 0; i < 10; i++) deathPuffPool.Enqueue(CreateParticleSystem("DeathPuff", 0.48f, 0.44f, 12, 2.5f, 0.15f));
        for (int i = 0; i < 6; i++) shockwaveParticlePool.Enqueue(CreateParticleSystem("Shockwave", 0.58f, 0.70f, 18, 5.8f, 0.4f));

        for (int i = 0; i < 16; i++) {
            var sr = CreatePooledSpriteRenderer("ProjectileFx", 445);
            sr.gameObject.SetActive(false);
            projectilePool.Push(sr);
        }
        for (int i = 0; i < 32; i++) {
            var sr = CreatePooledSpriteRenderer("SpriteFx", 440);
            sr.gameObject.SetActive(false);
            spriteFxPool.Push(sr);
        }
    }

    private void CreateAmbientMotes() {
        var go = new GameObject("AmbientDustMotes");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(0f, 0.8f, 0f);
        ambientMotes = go.AddComponent<ParticleSystem>();
        var main = ambientMotes.main;
        main.playOnAwake = true;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        main.startColor = new Color(1f, 0.96f, 0.82f, 0.32f);
        main.gravityModifier = -0.02f;
        main.maxParticles = 16;
        var emission = ambientMotes.emission;
        emission.rateOverTime = 2.6f;
        var shape = ambientMotes.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(17f, 6f, 0.2f);
        var vel = ambientMotes.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.08f, 0.10f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var col = ambientMotes.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.45f, 0.3f), new GradientAlphaKey(0.45f, 0.7f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = grad;
        var r = ambientMotes.GetComponent<ParticleSystemRenderer>();
        if (particleMaterial != null) r.sharedMaterial = particleMaterial;
        r.sortingOrder = 10;
        ambientMotes.Play();
    }

    private SpriteRenderer CreatePooledSpriteRenderer(string objName, int sortingOrder) {
        var go = new GameObject(objName);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = sortingOrder;
        return sr;
    }

    private SpriteRenderer AcquireSpriteFx(int sortingOrder) {
        SpriteRenderer sr = spriteFxPool.Count > 0 ? spriteFxPool.Pop() : CreatePooledSpriteRenderer("SpriteFx", sortingOrder);
        sr.sortingOrder = sortingOrder;
        sr.gameObject.SetActive(true);
        return sr;
    }

    private SpriteRenderer AcquireProjectile() {
        SpriteRenderer sr = projectilePool.Count > 0 ? projectilePool.Pop() : CreatePooledSpriteRenderer("ProjectileFx", 445);
        sr.gameObject.SetActive(true);
        return sr;
    }

    private ParticleSystem CreateParticleSystem(string objName, float lifetime, float startSize, int burstCount, float speed, float gravity) {
        var go = new GameObject(objName);
        go.SetActive(false);
        go.transform.SetParent(transform, false);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = lifetime;
        main.startLifetime = lifetime;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.55f, startSize);
        main.gravityModifier = gravity;
        main.maxParticles = burstCount;
        main.stopAction = ParticleSystemStopAction.Disable;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.2f;

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(1f, 0f)
        ));

        var colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        if (particleMaterial != null) renderer.sharedMaterial = particleMaterial;
        renderer.sortingOrder = 452;
        return ps;
    }

    private ParticleSystem AcquireFromPool(Queue<ParticleSystem> queue, string fallbackName, float life, float size, int burst, float speed, float gravity) {
        int count = queue.Count;
        for (int i = 0; i < count; i++) {
            var candidate = queue.Dequeue();
            queue.Enqueue(candidate);
            if (candidate != null && !candidate.gameObject.activeSelf) return candidate;
        }
        var extra = CreateParticleSystem(fallbackName, life, size, burst, speed, gravity);
        queue.Enqueue(extra);
        return extra;
    }

    private void PlayBurst(ParticleSystem ps, Vector3 pos, Color color) {
        if (ps == null) return;
        ps.transform.position = pos;
        var main = ps.main;
        main.startColor = color;
        ps.gameObject.SetActive(true);
        ps.Clear();
        ps.Play();
    }

    private void SpawnSpriteFx(Sprite sprite, Vector3 from, Vector3 to, Vector3 startScale, Vector3 endScale,
        Color startColor, Color endColor, float rotDeg, float spinDeg, float duration, int sortingOrder, bool pulseAlpha = false) {
        if (sprite == null) return;
        SpriteRenderer sr = AcquireSpriteFx(sortingOrder);
        sr.sprite = sprite;
        sr.color = startColor;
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
            duration = Mathf.Max(0.05f, duration),
            pulseAlpha = pulseAlpha
        });
    }

    // -----------------------------------------------------------------------
    // Event Handlers
    // -----------------------------------------------------------------------
    private void HandleUnitSpawned(UnitSpawnedEvent evt) {
        if (evt.isBoss) {
            SpawnSpriteFx(shockwaveRingSprite, evt.worldPosition + Vector3.down * 0.25f, evt.worldPosition + Vector3.down * 0.25f,
                new Vector3(0.4f, 0.3f, 1f), new Vector3(2.8f, 1.9f, 1f),
                new Color(1f, 0.38f, 0.28f, 0.95f), new Color(1f, 0.2f, 0.15f, 0f), 0f, 0f, 0.65f, 4);
            PlayBurst(AcquireFromPool(shockwaveParticlePool, "Shockwave", 0.58f, 0.70f, 18, 5.8f, 0.4f),
                evt.worldPosition + Vector3.up * 0.45f, new Color(1f, 0.45f, 0.25f, 0.95f));
            return;
        }

        // Crisp spawn smoke puff at Citadel / Stronghold gate!
        Color dustColor = evt.faction == Faction.Player
            ? new Color(0.95f, 0.92f, 0.80f, 0.88f)
            : new Color(0.76f, 0.88f, 0.68f, 0.85f);
        SpawnSpriteFx(dustPuffSprite, evt.worldPosition + Vector3.up * 0.18f, evt.worldPosition + Vector3.up * 0.45f,
            Vector3.one * 0.35f, Vector3.one * 0.95f, dustColor, new Color(dustColor.r, dustColor.g, dustColor.b, 0f),
            Random.Range(-25f, 25f), 0f, 0.38f, 438);
    }

    private void HandleUnitAttacked(UnitAttackedEvent evt) {
        string id = (evt.unitName ?? string.Empty).ToLowerInvariant();
        Vector3 from = evt.worldPosition;
        Vector3 to = evt.targetPosition;
        Vector3 delta = to - from;
        float dist = delta.magnitude;
        if (dist < 0.05f) {
            float dir = evt.attackerFaction == Faction.Player ? 1f : -1f;
            to = from + Vector3.right * (dir * 0.9f);
            delta = to - from;
            dist = delta.magnitude;
        }
        float aimAngle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        float facingSign = delta.x >= 0f ? 1f : -1f;

        // 1. Ranged Projectiles (Player, Enemy & Necromancer Boss!)
        if (evt.isRanged) {
            Sprite projSprite;
            Color tint;
            float speed;
            float arc;
            float scale = 0.62f;
            bool trail = false;
            Color trailCol = Color.white;

            if (evt.isBoss || id.Contains("necromancer")) {
                projSprite = skullOrbSprite != null ? skullOrbSprite : arrowSprite;
                tint = new Color(0.78f, 0.36f, 1f, 1f);
                speed = 11.5f;
                arc = 0.25f;
                scale = 0.92f;
                trail = true;
                trailCol = new Color(0.68f, 0.32f, 1f, 0.72f);
            } else if (id.Contains("crossbow")) {
                projSprite = boltSprite != null ? boltSprite : arrowSprite;
                tint = Color.white;
                speed = 22f;
                arc = 0.14f;
                scale = 0.68f;
                trail = true;
                trailCol = new Color(0.85f, 0.94f, 1f, 0.65f);
            } else if (id.Contains("skull")) {
                projSprite = skullOrbSprite != null ? skullOrbSprite : arrowSprite;
                tint = new Color(0.45f, 1f, 0.48f, 1f);
                speed = 13f;
                arc = 0.35f;
                scale = 0.64f;
                trail = true;
                trailCol = new Color(0.45f, 1f, 0.42f, 0.65f);
            } else if (id.Contains("goblin")) {
                projSprite = goblinDartSprite != null ? goblinDartSprite : arrowSprite;
                tint = Color.white;
                speed = 16.5f;
                arc = 0.48f;
                scale = 0.60f;
            } else {
                projSprite = arrowSprite;
                tint = Color.white;
                speed = 17f;
                arc = 0.62f;
                scale = 0.65f;
            }

            if (projSprite != null) {
                SpriteRenderer sr = AcquireProjectile();
                sr.sprite = projSprite;
                sr.color = tint;
                sr.transform.localScale = Vector3.one * scale;
                sr.transform.position = from;
                activeProjectiles.Add(new ProjectileFx {
                    renderer = sr,
                    from = from,
                    to = to,
                    arcHeight = arc,
                    elapsed = 0f,
                    duration = Mathf.Clamp(dist / speed, 0.08f, 0.50f),
                    trailColor = trailCol,
                    trailTimer = 0f,
                    leaveTrail = trail
                });
            }
            return;
        }

        // 2. Boss Regular Melee Attacks
        if (evt.isBoss) {
            if (id.Contains("slime")) {
                SpawnSpriteFx(slimeSplatSprite, to, to + Vector3.down * 0.1f,
                    Vector3.one * 0.5f, Vector3.one * 1.45f,
                    new Color(0.42f, 0.96f, 0.46f, 0.95f), new Color(0.28f, 0.78f, 0.32f, 0f),
                    Random.Range(0f, 360f), 0f, 0.36f, 446);
                SpawnSpriteFx(shockwaveRingSprite, to + Vector3.down * 0.42f, to + Vector3.down * 0.42f,
                    new Vector3(0.4f, 0.25f, 1f), new Vector3(1.8f, 1.15f, 1f),
                    new Color(0.45f, 1f, 0.48f, 0.85f), new Color(0.3f, 0.8f, 0.3f, 0f), 0f, 0f, 0.38f, 4);
            } else if (id.Contains("goblin")) {
                SpawnSpriteFx(slashArcSprite, from + Vector3.right * (facingSign * 0.45f), to,
                    new Vector3(1.35f, 1.35f, 1f), new Vector3(1.85f, 1.85f, 1f),
                    new Color(1f, 0.32f, 0.26f, 0.98f), new Color(1f, 0.72f, 0.18f, 0f), aimAngle, 0f, 0.24f, 446);
            } else if (id.Contains("titan") || id.Contains("bone")) {
                SpawnSpriteFx(slashArcSprite, from + Vector3.right * (facingSign * 0.55f), to,
                    new Vector3(1.55f, 1.55f, 1f), new Vector3(2.25f, 2.25f, 1f),
                    new Color(1f, 0.92f, 0.78f, 0.98f), new Color(1f, 0.50f, 0.16f, 0f), aimAngle, 0f, 0.28f, 446);
                SpawnSpriteFx(shockwaveRingSprite, to + Vector3.down * 0.45f, to + Vector3.down * 0.45f,
                    new Vector3(0.5f, 0.3f, 1f), new Vector3(2.1f, 1.3f, 1f),
                    new Color(1f, 0.65f, 0.25f, 0.88f), new Color(1f, 0.4f, 0.15f, 0f), 0f, 0f, 0.36f, 4);
            }
            return;
        }

        // 3. Per-Troop Tailored Melee Attacks
        Vector3 mid = Vector3.Lerp(from, to, 0.68f);
        if (id.Contains("knife")) {
            SpawnSpriteFx(doubleSlashSprite, mid, to,
                Vector3.one * 0.42f, Vector3.one * 0.90f,
                new Color(1f, 0.98f, 0.92f, 0.98f), new Color(0.95f, 0.45f, 0.38f, 0f), aimAngle, 0f, 0.19f, 444);
        } else if (id.Contains("sword")) {
            SpawnSpriteFx(slashArcSprite, from + Vector3.right * (facingSign * 0.28f), mid,
                Vector3.one * 0.58f, Vector3.one * 1.05f,
                new Color(1f, 0.92f, 0.68f, 0.96f), new Color(1f, 0.46f, 0.34f, 0f), aimAngle, 0f, 0.22f, 444);
        } else if (id.Contains("spear")) {
            SpawnSpriteFx(pierceThrustSprite, from + Vector3.right * (facingSign * 0.35f), to,
                new Vector3(0.65f, 0.55f, 1f), new Vector3(1.18f, 0.80f, 1f),
                new Color(0.62f, 0.90f, 1f, 0.98f), new Color(0.24f, 0.62f, 0.96f, 0f), aimAngle, 0f, 0.18f, 444);
        } else if (id.Contains("hammer")) {
            SpawnSpriteFx(slashArcSprite, from + Vector3.up * 0.35f, to,
                Vector3.one * 0.72f, Vector3.one * 1.18f,
                new Color(1f, 0.74f, 0.26f, 0.95f), new Color(0.96f, 0.48f, 0.14f, 0f), aimAngle - 20f, 0f, 0.24f, 444);
            SpawnSpriteFx(shockwaveRingSprite, to + Vector3.down * 0.35f, to + Vector3.down * 0.35f,
                new Vector3(0.28f, 0.18f, 1f), new Vector3(1.45f, 0.90f, 1f),
                new Color(1f, 0.68f, 0.20f, 0.90f), new Color(1f, 0.48f, 0.12f, 0f), 0f, 0f, 0.32f, 3);
            SpawnSpriteFx(craterCrackSprite, to + Vector3.down * 0.38f, to + Vector3.down * 0.38f,
                Vector3.one * 0.65f, Vector3.one * 0.72f,
                new Color(1f, 1f, 1f, 0.65f), new Color(1f, 1f, 1f, 0f), 0f, 0f, 0.95f, -1);
            if (cameraShake != null) cameraShake.Shake(0.10f, 0.06f);
        } else if (id.Contains("shield")) {
            SpawnSpriteFx(shockwaveRingSprite, to + Vector3.down * 0.25f, to + Vector3.down * 0.25f,
                new Vector3(0.24f, 0.24f, 1f), new Vector3(0.95f, 0.85f, 1f),
                new Color(1f, 0.84f, 0.36f, 0.92f), new Color(1f, 0.62f, 0.18f, 0f), 0f, 0f, 0.26f, 443);
            SpawnSpriteFx(impactStarSprite, to, to,
                Vector3.one * 0.25f, Vector3.one * 0.62f,
                new Color(1f, 0.86f, 0.38f, 0.95f), new Color(1f, 0.60f, 0.18f, 0f), Random.Range(0f, 40f), 0f, 0.20f, 445);
        } else if (id.Contains("slime")) {
            bool isStone = id.Contains("stone");
            bool isKing = id.Contains("king");
            Color gelCol = isStone ? new Color(0.68f, 0.74f, 0.78f, 0.92f) : new Color(0.42f, 0.94f, 0.44f, 0.92f);
            SpawnSpriteFx(slimeSplatSprite, to, to,
                Vector3.one * (isKing ? 0.48f : 0.30f), Vector3.one * (isKing ? 1.15f : 0.72f),
                gelCol, new Color(gelCol.r, gelCol.g, gelCol.b, 0f), Random.Range(0f, 360f), 0f, 0.28f, 443);
            if (isKing) {
                SpawnSpriteFx(shockwaveRingSprite, to + Vector3.down * 0.36f, to + Vector3.down * 0.36f,
                    new Vector3(0.3f, 0.2f, 1f), new Vector3(1.5f, 0.95f, 1f),
                    gelCol, new Color(gelCol.r, gelCol.g, gelCol.b, 0f), 0f, 0f, 0.35f, 3);
            }
        } else if (id.Contains("goblin")) {
            Sprite s = id.Contains("warrior") ? doubleSlashSprite : slashArcSprite;
            SpawnSpriteFx(s, mid, to,
                Vector3.one * 0.42f, Vector3.one * (id.Contains("warrior") ? 0.95f : 0.78f),
                new Color(0.76f, 0.98f, 0.46f, 0.95f), new Color(0.95f, 0.36f, 0.28f, 0f), aimAngle, 0f, 0.21f, 443);
        } else if (id.Contains("skull")) {
            if (evt.damageType == DamageType.Piercing) {
                SpawnSpriteFx(pierceThrustSprite, from + Vector3.right * (facingSign * 0.25f), to,
                    new Vector3(0.55f, 0.48f, 1f), new Vector3(1.02f, 0.70f, 1f),
                    new Color(0.42f, 1f, 0.56f, 0.95f), new Color(0.58f, 0.30f, 0.88f, 0f), aimAngle, 0f, 0.20f, 443);
            } else {
                SpawnSpriteFx(dustPuffSprite, to, to + Vector3.up * 0.12f,
                    Vector3.one * 0.28f, Vector3.one * 0.68f,
                    new Color(0.92f, 0.90f, 0.82f, 0.90f), new Color(0.78f, 0.96f, 0.62f, 0f), Random.Range(0f, 360f), 0f, 0.24f, 443);
            }
        } else {
            // Generic fallback slash matching DamageType
            Color fallback = UIStyleTokens.DamageColor(evt.damageType);
            SpawnSpriteFx(evt.damageType == DamageType.Piercing ? pierceThrustSprite : slashArcSprite, mid, to,
                Vector3.one * 0.5f, Vector3.one * 0.9f, fallback, new Color(fallback.r, fallback.g, fallback.b, 0f), aimAngle, 0f, 0.22f, 443);
        }
    }

    private void HandleUnitDamaged(UnitDamagedEvent evt) {
        bool isCounter = evt.multiplier > 1.1f;
        Color sparkColor = isCounter
            ? new Color(1f, 0.84f, 0.24f, 1f)
            : (evt.targetFaction == Faction.Enemy ? new Color(1f, 0.46f, 0.36f, 1f) : new Color(0.82f, 0.90f, 1f, 1f));

        PlayBurst(AcquireFromPool(hitBurstPool, "HitBurst", 0.28f, 0.24f, 7, 3.4f, 0.35f), evt.worldPosition, sparkColor);

        // Counter-hit comic starburst!
        if (isCounter && impactStarSprite != null) {
            SpawnSpriteFx(impactStarSprite, evt.worldPosition, evt.worldPosition,
                Vector3.one * 0.28f, Vector3.one * 0.82f,
                new Color(1f, 0.86f, 0.22f, 0.98f), new Color(1f, 0.45f, 0.12f, 0f),
                Random.Range(-18f, 18f), 40f, 0.24f, 448);
        }
    }

    private void HandleUnitDied(UnitDiedEvent evt) {
        Color puffColor = evt.isBoss
            ? new Color(1f, 0.58f, 0.20f, 1f)
            : (evt.faction == Faction.Enemy ? new Color(0.55f, 0.92f, 0.46f, 0.92f) : new Color(0.84f, 0.90f, 1f, 0.92f));
        PlayBurst(AcquireFromPool(deathPuffPool, "DeathPuff", 0.48f, 0.44f, 12, 2.5f, 0.15f),
            evt.worldPosition + Vector3.up * 0.4f, puffColor);
        SpawnSpriteFx(dustPuffSprite, evt.worldPosition + Vector3.up * 0.32f, evt.worldPosition + Vector3.up * 0.72f,
            Vector3.one * (evt.isBoss ? 0.9f : 0.42f), Vector3.one * (evt.isBoss ? 2.6f : 1.05f),
            puffColor, new Color(puffColor.r, puffColor.g, puffColor.b, 0f), Random.Range(-30f, 30f), 0f, evt.isBoss ? 0.65f : 0.40f, 441);
    }

    private void HandleSpecialAbility(SpecialAbilityTriggeredEvent evt) {
        float dur = evt.duration > 0.05f ? evt.duration : 0.55f;
        float radScale = Mathf.Max(0.8f, evt.radius * 0.68f);

        switch (evt.abilityKey) {
            case "boss_slam_telegraph":
            case "boss_stomp_telegraph":
                SpawnSpriteFx(telegraphRingSprite, evt.worldPosition + Vector3.down * 0.32f, evt.worldPosition + Vector3.down * 0.32f,
                    new Vector3(radScale * 0.55f, radScale * 0.55f, 1f), new Vector3(radScale * 1.15f, radScale * 1.15f, 1f),
                    new Color(1f, 0.28f, 0.22f, 0.90f), new Color(1f, 0.58f, 0.18f, 0.15f), 0f, 0f, dur, 2, true);
                break;

            case "boss_cleave_telegraph":
                SpawnSpriteFx(telegraphRingSprite, evt.worldPosition + Vector3.down * 0.25f, evt.worldPosition + Vector3.down * 0.25f,
                    new Vector3(radScale * 0.6f, radScale * 0.45f, 1f), new Vector3(radScale * 1.05f, radScale * 0.75f, 1f),
                    new Color(1f, 0.52f, 0.16f, 0.88f), new Color(1f, 0.22f, 0.14f, 0.15f), 0f, 0f, dur, 2, true);
                break;

            case "boss_slam":
                SpawnSpriteFx(shockwaveRingSprite, evt.worldPosition + Vector3.down * 0.28f, evt.worldPosition + Vector3.down * 0.28f,
                    new Vector3(0.4f, 0.3f, 1f), new Vector3(radScale * 1.65f, radScale * 1.45f, 1f),
                    new Color(1f, 0.76f, 0.24f, 0.98f), new Color(1f, 0.34f, 0.16f, 0f), 0f, 0f, 0.52f, 5);
                SpawnSpriteFx(craterCrackSprite, evt.worldPosition + Vector3.down * 0.30f, evt.worldPosition + Vector3.down * 0.30f,
                    Vector3.one * radScale * 0.85f, Vector3.one * radScale * 0.92f,
                    new Color(1f, 1f, 1f, 0.82f), new Color(1f, 1f, 1f, 0f), 0f, 0f, 1.35f, -1);
                PlayBurst(AcquireFromPool(shockwaveParticlePool, "Shockwave", 0.58f, 0.70f, 18, 5.8f, 0.4f),
                    evt.worldPosition, new Color(1f, 0.54f, 0.22f, 1f));
                break;

            case "boss_cleave":
                SpawnSpriteFx(slashArcSprite, evt.worldPosition, evt.worldPosition,
                    new Vector3(1.4f, 1.4f, 1f), new Vector3(2.8f, 2.8f, 1f),
                    new Color(1f, 0.92f, 0.65f, 1f), new Color(1f, 0.35f, 0.14f, 0f), 180f, 0f, 0.32f, 449);
                SpawnSpriteFx(impactStarSprite, evt.worldPosition, evt.worldPosition,
                    Vector3.one * 0.4f, Vector3.one * 1.6f,
                    new Color(1f, 0.68f, 0.18f, 0.98f), new Color(1f, 0.28f, 0.10f, 0f), 0f, 45f, 0.30f, 450);
                PlayBurst(AcquireFromPool(shockwaveParticlePool, "Shockwave", 0.58f, 0.70f, 18, 5.8f, 0.4f),
                    evt.worldPosition, new Color(1f, 0.46f, 0.16f, 1f));
                break;

            case "boss_horn":
                for (int r = 0; r < 2; r++) {
                    SpawnSpriteFx(shockwaveRingSprite, evt.worldPosition + Vector3.down * 0.45f, evt.worldPosition + Vector3.down * 0.45f,
                        new Vector3(0.45f + r * 0.35f, 0.35f + r * 0.25f, 1f), new Vector3(radScale * 1.35f, radScale * 1.15f, 1f),
                        new Color(1f, 0.80f, 0.22f, 0.95f), new Color(1f, 0.52f, 0.10f, 0f), 0f, 0f, 0.58f + r * 0.14f, 4);
                }
                PlayBurst(AcquireFromPool(shockwaveParticlePool, "Shockwave", 0.58f, 0.70f, 18, 5.8f, 0.4f),
                    evt.worldPosition, new Color(1f, 0.76f, 0.22f, 1f));
                break;

            case "boss_horn_buff":
                SpawnSpriteFx(buffAuraSprite, evt.worldPosition, evt.worldPosition + Vector3.up * 0.65f,
                    Vector3.one * 0.42f, Vector3.one * 0.78f,
                    new Color(1f, 0.86f, 0.24f, 0.95f), new Color(1f, 0.65f, 0.12f, 0f), 0f, 0f, dur, 446);
                break;

            case "boss_summon":
                SpawnSpriteFx(runeCircleSprite, evt.worldPosition + Vector3.down * 0.75f, evt.worldPosition + Vector3.down * 0.75f,
                    Vector3.one * 0.45f, Vector3.one * 1.95f,
                    new Color(0.72f, 0.34f, 1f, 0.96f), new Color(0.45f, 0.96f, 0.58f, 0f), 0f, 32f, dur, 3);
                PlayBurst(AcquireFromPool(shockwaveParticlePool, "Shockwave", 0.58f, 0.70f, 18, 5.8f, 0.4f),
                    evt.worldPosition, new Color(0.68f, 0.36f, 1f, 1f));
                break;

            case "boss_summon_portal":
                SpawnSpriteFx(runeCircleSprite, evt.worldPosition + Vector3.down * 0.22f, evt.worldPosition + Vector3.down * 0.22f,
                    Vector3.one * 0.3f, Vector3.one * 0.9f,
                    new Color(0.55f, 1f, 0.55f, 0.95f), new Color(0.65f, 0.30f, 1f, 0f), 0f, 55f, dur, 3);
                break;

            case "cave_sacrifice":
                SpawnSpriteFx(runeCircleSprite, evt.worldPosition, evt.worldPosition,
                    Vector3.one * 0.6f, Vector3.one * 3.0f,
                    new Color(0.95f, 0.22f, 0.72f, 0.95f), new Color(0.75f, 0.12f, 0.95f, 0f), 0f, 40f, 1.4f, 4);
                PlayBurst(AcquireFromPool(shockwaveParticlePool, "Shockwave", 0.58f, 0.70f, 18, 5.8f, 0.4f),
                    evt.worldPosition, new Color(0.95f, 0.22f, 0.72f, 1f));
                break;

            default:
                SpawnSpriteFx(shockwaveRingSprite, evt.worldPosition, evt.worldPosition,
                    Vector3.one * 0.5f, Vector3.one * 2.6f,
                    new Color(1f, 0.56f, 0.22f, 0.95f), new Color(1f, 0.30f, 0.12f, 0f), 0f, 0f, 0.55f, 448);
                PlayBurst(AcquireFromPool(shockwaveParticlePool, "Shockwave", 0.58f, 0.70f, 18, 5.8f, 0.4f),
                    evt.worldPosition, new Color(1f, 0.48f, 0.22f, 1f));
                break;
        }

        if (evt.shakeCamera && cameraShake != null) {
            cameraShake.Shake(0.28f, evt.abilityKey == "cave_destroyed" || evt.abilityKey == "cave_sacrifice" ? 0.26f : 0.16f);
        }
    }

    private void Update() {
        float dt = Time.deltaTime;

        // Projectiles
        for (int i = activeProjectiles.Count - 1; i >= 0; i--) {
            ProjectileFx fx = activeProjectiles[i];
            if (fx.renderer == null) {
                activeProjectiles.RemoveAt(i);
                continue;
            }
            fx.elapsed += dt;
            float t = Mathf.Clamp01(fx.elapsed / fx.duration);
            float arc = fx.arcHeight * Mathf.Min(1f, Vector2.Distance(fx.from, fx.to) / 5.5f);
            Vector3 pos = Vector3.Lerp(fx.from, fx.to, t) + Vector3.up * (4f * arc * t * (1f - t));
            float nextT = Mathf.Clamp01(t + 0.05f);
            Vector3 ahead = Vector3.Lerp(fx.from, fx.to, nextT) + Vector3.up * (4f * arc * nextT * (1f - nextT));
            Vector3 dir = ahead - pos;
            if (dir.sqrMagnitude > 0.000001f) {
                fx.renderer.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            }
            fx.renderer.transform.position = pos;

            if (fx.leaveTrail && dustPuffSprite != null) {
                fx.trailTimer -= dt;
                if (fx.trailTimer <= 0f) {
                    fx.trailTimer = 0.045f;
                    SpawnSpriteFx(dustPuffSprite, pos, pos, Vector3.one * 0.18f, Vector3.one * 0.04f,
                        fx.trailColor, new Color(fx.trailColor.r, fx.trailColor.g, fx.trailColor.b, 0f), 0f, 0f, 0.22f, 443);
                }
            }

            if (t >= 1f) {
                fx.renderer.gameObject.SetActive(false);
                projectilePool.Push(fx.renderer);
                activeProjectiles.RemoveAt(i);
            } else {
                activeProjectiles[i] = fx;
            }
        }

        // Transient Sprite VFX (slashes, rings, splats, runes, telegraphs, craters)
        for (int i = activeSprites.Count - 1; i >= 0; i--) {
            SpriteFx fx = activeSprites[i];
            if (fx.renderer == null) {
                activeSprites.RemoveAt(i);
                continue;
            }
            fx.elapsed += dt;
            float t = Mathf.Clamp01(fx.elapsed / fx.duration);
            float ease = 1f - (1f - t) * (1f - t);
            fx.renderer.transform.position = Vector3.Lerp(fx.startPos, fx.endPos, ease);
            fx.renderer.transform.localScale = Vector3.Lerp(fx.startScale, fx.endScale, ease);
            if (Mathf.Abs(fx.spinSpeed) > 0.01f) {
                fx.renderer.transform.rotation = Quaternion.Euler(0f, 0f, fx.startRot + fx.spinSpeed * fx.elapsed);
            }
            Color c = Color.Lerp(fx.startColor, fx.endColor, t);
            if (fx.pulseAlpha) {
                c.a = Mathf.Lerp(fx.startColor.a, fx.endColor.a, t) * (0.65f + 0.35f * Mathf.Sin(fx.elapsed * 18f));
            }
            fx.renderer.color = c;

            if (t >= 1f) {
                fx.renderer.gameObject.SetActive(false);
                spriteFxPool.Push(fx.renderer);
                activeSprites.RemoveAt(i);
            } else {
                activeSprites[i] = fx;
            }
        }
    }
}
