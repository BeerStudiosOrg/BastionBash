using System.Collections.Generic;
using MyLib.Cameras;
using MyLib.Events;
using UnityEngine;

public class CombatVFXManager : MonoBehaviour {
    [SerializeField] private CameraShake cameraShake;

    private Texture2D softCircleTexture;
    private Material particleMaterial;
    private readonly Queue<ParticleSystem> hitBurstPool = new Queue<ParticleSystem>(16);
    private readonly Queue<ParticleSystem> deathPuffPool = new Queue<ParticleSystem>(12);
    private readonly Queue<ParticleSystem> shockwavePool = new Queue<ParticleSystem>(6);

    // Visual-only ranged projectiles (damage is still resolved instantly by TroopCombat).
    private const float ProjectileSpeed = 16f;
    private const float ProjectileArcHeight = 0.55f;
    private Texture2D projectileTexture;
    private Sprite projectileSprite;
    private readonly List<ProjectileFx> activeProjectiles = new List<ProjectileFx>(24);
    private readonly Stack<SpriteRenderer> projectilePool = new Stack<SpriteRenderer>(24);

    private struct ProjectileFx {
        public SpriteRenderer renderer;
        public Vector3 from;
        public Vector3 to;
        public float elapsed;
        public float duration;
    }

    private void Awake() {
        CreateSharedResources();
        PrewarmPools();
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
        if (projectileSprite != null) Destroy(projectileSprite);
        if (projectileTexture != null) Destroy(projectileTexture);
    }

    private void CreateSharedResources() {
        const int size = 32;
        softCircleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        softCircleTexture.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[size * size];
        float half = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++) {
            for (int x = 0; x < size; x++) {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(1f - dist);
                alpha *= alpha;
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        softCircleTexture.SetPixels(pixels);
        softCircleTexture.Apply();

        CreateProjectileSprite();

        Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader != null) {
            particleMaterial = new Material(shader) {
                mainTexture = softCircleTexture
            };
        }
    }

    private void CreateProjectileSprite() {
        // 32x6 streak: transparent tail fading into a bright arrowhead on the right (+X = travel direction).
        const int w = 32;
        const int h = 6;
        projectileTexture = new Texture2D(w, h, TextureFormat.RGBA32, false) {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++) {
            float vy = 1f - Mathf.Abs((y - (h - 1) * 0.5f) / ((h - 1) * 0.5f));
            for (int x = 0; x < w; x++) {
                float t = x / (float)(w - 1);
                float alpha = Mathf.SmoothStep(0f, 1f, t) * Mathf.Clamp01(vy * 1.6f);
                float bright = Mathf.Lerp(0.75f, 1f, t);
                px[y * w + x] = new Color(bright, bright, bright, alpha);
            }
        }
        projectileTexture.SetPixels(px);
        projectileTexture.Apply();
        projectileSprite = Sprite.Create(projectileTexture, new Rect(0, 0, w, h), new Vector2(0.85f, 0.5f), 64f);
    }

    private SpriteRenderer AcquireProjectile() {
        SpriteRenderer sr = projectilePool.Count > 0 ? projectilePool.Pop() : null;
        if (sr == null) {
            var go = new GameObject("Projectile");
            go.transform.SetParent(transform, false);
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = projectileSprite;
            sr.sortingOrder = 440;
        }
        sr.gameObject.SetActive(true);
        return sr;
    }

    private void HandleUnitAttacked(UnitAttackedEvent evt) {
        if (!evt.isRanged || projectileSprite == null) return;
        Vector3 from = evt.worldPosition;
        Vector3 to = evt.targetPosition;
        float distance = Vector2.Distance(from, to);
        if (distance < 0.3f) return;

        SpriteRenderer sr = AcquireProjectile();
        sr.color = evt.damageType == DamageType.Piercing
            ? (evt.attackerFaction == Faction.Player ? new Color(1f, 0.95f, 0.75f, 1f) : new Color(0.85f, 1f, 0.7f, 1f))
            : new Color(1f, 0.8f, 0.55f, 1f);
        sr.transform.localScale = new Vector3(1.2f, 1.2f, 1f);
        sr.transform.position = from;

        activeProjectiles.Add(new ProjectileFx {
            renderer = sr,
            from = from,
            to = to,
            elapsed = 0f,
            duration = Mathf.Clamp(distance / ProjectileSpeed, 0.08f, 0.45f)
        });
    }

    private void Update() {
        for (int i = activeProjectiles.Count - 1; i >= 0; i--) {
            ProjectileFx fx = activeProjectiles[i];
            if (fx.renderer == null) {
                activeProjectiles.RemoveAt(i);
                continue;
            }

            fx.elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(fx.elapsed / fx.duration);
            float arc = ProjectileArcHeight * Mathf.Min(1f, Vector2.Distance(fx.from, fx.to) / 6f);
            Vector3 pos = Vector3.Lerp(fx.from, fx.to, t) + Vector3.up * (4f * arc * t * (1f - t));
            float nextT = Mathf.Clamp01(t + 0.05f);
            Vector3 ahead = Vector3.Lerp(fx.from, fx.to, nextT) +
                            Vector3.up * (4f * arc * nextT * (1f - nextT));
            Vector3 dir = ahead - pos;
            if (dir.sqrMagnitude > 0.000001f) {
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                fx.renderer.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
            fx.renderer.transform.position = pos;

            if (t >= 1f) {
                fx.renderer.gameObject.SetActive(false);
                projectilePool.Push(fx.renderer);
                activeProjectiles.RemoveAt(i);
            } else {
                activeProjectiles[i] = fx;
            }
        }
    }

    private void PrewarmPools() {
        for (int i = 0; i < 12; i++) hitBurstPool.Enqueue(CreateParticleSystem("HitBurst", 0.25f, 0.24f, 6, 3.2f));
        for (int i = 0; i < 10; i++) deathPuffPool.Enqueue(CreateParticleSystem("DeathPuff", 0.45f, 0.42f, 12, 2.4f));
        for (int i = 0; i < 4; i++) shockwavePool.Enqueue(CreateParticleSystem("Shockwave", 0.55f, 0.75f, 18, 5.5f));
    }

    private ParticleSystem CreateParticleSystem(string objName, float lifetime, float startSize, int burstCount, float speed) {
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
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.6f, startSize);
        main.gravityModifier = 0.25f;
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
        renderer.sortingOrder = 450;

        go.SetActive(false);
        return ps;
    }

    private ParticleSystem AcquireFromPool(Queue<ParticleSystem> queue, string fallbackName, float life, float size, int burst, float speed) {
        int count = queue.Count;
        for (int i = 0; i < count; i++) {
            var candidate = queue.Dequeue();
            queue.Enqueue(candidate);
            if (!candidate.gameObject.activeSelf) return candidate;
        }
        var extra = CreateParticleSystem(fallbackName, life, size, burst, speed);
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

    private void HandleUnitSpawned(UnitSpawnedEvent evt) {
        Color color = evt.faction == Faction.Player
            ? new Color(0.45f, 0.88f, 1f, 0.8f)
            : new Color(0.95f, 0.4f, 0.9f, 0.8f);
        PlayBurst(AcquireFromPool(hitBurstPool, "HitBurst", 0.25f, 0.24f, 6, 3.2f), evt.worldPosition + Vector3.up * 0.35f, color);
    }

    private void HandleUnitDamaged(UnitDamagedEvent evt) {
        Color sparkColor = evt.multiplier > 1.1f
            ? new Color(1f, 0.82f, 0.25f, 1f)
            : (evt.targetFaction == Faction.Enemy ? new Color(1f, 0.42f, 0.35f, 1f) : new Color(0.65f, 0.85f, 1f, 1f));
        PlayBurst(AcquireFromPool(hitBurstPool, "HitBurst", 0.25f, 0.24f, 6, 3.2f), evt.worldPosition, sparkColor);
    }

    private void HandleUnitDied(UnitDiedEvent evt) {
        Color puffColor = evt.isBoss
            ? new Color(1f, 0.55f, 0.2f, 1f)
            : (evt.faction == Faction.Enemy ? new Color(0.55f, 0.9f, 0.45f, 0.9f) : new Color(0.8f, 0.88f, 1f, 0.9f));
        PlayBurst(AcquireFromPool(deathPuffPool, "DeathPuff", 0.45f, 0.42f, 12, 2.4f), evt.worldPosition + Vector3.up * 0.4f, puffColor);
    }

    private void HandleSpecialAbility(SpecialAbilityTriggeredEvent evt) {
        Color color = evt.abilityKey switch {
            "boss_horn" => new Color(1f, 0.72f, 0.2f, 1f),
            "boss_summon" => new Color(0.65f, 0.35f, 1f, 1f),
            "cave_sacrifice" => new Color(0.95f, 0.22f, 0.72f, 1f),
            _ => new Color(1f, 0.48f, 0.22f, 1f)
        };

        PlayBurst(AcquireFromPool(shockwavePool, "Shockwave", 0.55f, 0.75f, 18, 5.5f), evt.worldPosition, color);
        if (evt.shakeCamera && cameraShake != null) {
            cameraShake.Shake(0.28f, evt.abilityKey == "cave_destroyed" || evt.abilityKey == "cave_sacrifice" ? 0.26f : 0.16f);
        }
    }
}

