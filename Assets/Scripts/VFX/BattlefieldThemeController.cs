using MyLib.Events;
using UnityEngine;

/// <summary>
/// Tints the layered battlefield backdrop (sky, glow, mountains, hills, field, clouds) per campaign chapter
/// and drifts the clouds. Each chapter gets a distinct mood so progression is visible at a glance:
/// Slime Mire (fresh day), Goblin Stronghold (sunset), Necropolis Crypt (violet night), Obsidian Citadel (ember dusk).
/// </summary>
public class BattlefieldThemeController : MonoBehaviour {
    [System.Serializable]
    public struct ChapterPalette {
        public Color skyTop;
        public Color horizonGlow;
        public Color mountains;
        public Color hills;
        public Color field;
        public Color clouds;
    }

    [Header("Backdrop Layers")]
    [SerializeField] private SpriteRenderer skyBase;
    [SerializeField] private SpriteRenderer skyGlow;
    [SerializeField] private SpriteRenderer mountains;
    [SerializeField] private SpriteRenderer hills;
    [SerializeField] private SpriteRenderer field;
    [SerializeField] private SpriteRenderer[] clouds = new SpriteRenderer[0];

    [Header("Animation")]
    [SerializeField] private float transitionSeconds = 0.9f;
    [SerializeField] private float cloudDriftSpeed = 0.18f;
    [SerializeField] private float cloudWrapHalfWidth = 15f;

    private ChapterPalette fromPalette;
    private ChapterPalette toPalette;
    private SpriteRenderer midHillsPines;
    private SpriteRenderer laneRoad;
    private SpriteRenderer laneRoadBorder;
    private SpriteRenderer laneRoadHighlight;
    private Color baseRoadColor = Color.white;
    private Color baseRoadBorderColor = Color.white;
    private Color baseRoadHighlightColor = Color.white;
    private Color fromRoadTint = Color.white;
    private Color toRoadTint = Color.white;
    private bool baseRoadColorsCaptured;
    private float transitionElapsed = 1f;
    private int currentChapter = -1;

    public int CurrentChapter => currentChapter;

    public static ChapterPalette GetPalette(int chapterIndex) {
        switch (Mathf.Clamp(chapterIndex, 0, 3)) {
            case 0: // Slime Mire — fresh daylight
                return new ChapterPalette {
                    skyTop = new Color(0.33f, 0.60f, 0.80f, 1f),
                    horizonGlow = new Color(0.86f, 0.96f, 0.90f, 1f),
                    mountains = new Color(0.47f, 0.64f, 0.72f, 1f),
                    hills = new Color(0.33f, 0.60f, 0.50f, 1f),
                    field = Color.white,
                    clouds = new Color(1f, 1f, 1f, 0.85f)
                };
            case 1: // Goblin Stronghold — warm sunset
                return new ChapterPalette {
                    skyTop = new Color(0.38f, 0.44f, 0.74f, 1f),
                    horizonGlow = new Color(1f, 0.78f, 0.52f, 1f),
                    mountains = new Color(0.58f, 0.46f, 0.52f, 1f),
                    hills = new Color(0.44f, 0.55f, 0.38f, 1f),
                    field = new Color(1f, 0.94f, 0.84f, 1f),
                    clouds = new Color(1f, 0.88f, 0.78f, 0.85f)
                };
            case 2: // Necropolis Crypt — violet night
                return new ChapterPalette {
                    skyTop = new Color(0.12f, 0.10f, 0.26f, 1f),
                    horizonGlow = new Color(0.50f, 0.36f, 0.64f, 1f),
                    mountains = new Color(0.24f, 0.22f, 0.37f, 1f),
                    hills = new Color(0.22f, 0.33f, 0.36f, 1f),
                    field = new Color(0.66f, 0.68f, 0.82f, 1f),
                    clouds = new Color(0.62f, 0.56f, 0.78f, 0.6f)
                };
            default: // Obsidian Citadel — ember dusk
                return new ChapterPalette {
                    skyTop = new Color(0.22f, 0.08f, 0.13f, 1f),
                    horizonGlow = new Color(0.96f, 0.47f, 0.30f, 1f),
                    mountains = new Color(0.32f, 0.17f, 0.19f, 1f),
                    hills = new Color(0.30f, 0.24f, 0.22f, 1f),
                    field = new Color(0.80f, 0.66f, 0.62f, 1f),
                    clouds = new Color(0.92f, 0.60f, 0.50f, 0.6f)
                };
        }
    }

    private void Awake() {
        var mp = GameObject.Find("MidHillsPines");
        if (mp != null) midHillsPines = mp.GetComponent<SpriteRenderer>();
        var r = GameObject.Find("BattleLaneRoad");
        if (r != null) laneRoad = r.GetComponent<SpriteRenderer>();
        var rb = GameObject.Find("RoadEdgeBorder");
        if (rb != null) laneRoadBorder = rb.GetComponent<SpriteRenderer>();
        var rh = GameObject.Find("RoadCenterPathHighlight");
        if (rh != null) laneRoadHighlight = rh.GetComponent<SpriteRenderer>();
        CaptureBaseRoadColors();
        ApplyImmediate(0);
    }

    private void CaptureBaseRoadColors() {
        if (baseRoadColorsCaptured) return;
        baseRoadColorsCaptured = true;
        if (laneRoad != null) baseRoadColor = laneRoad.color;
        if (laneRoadBorder != null) baseRoadBorderColor = laneRoadBorder.color;
        if (laneRoadHighlight != null) baseRoadHighlightColor = laneRoadHighlight.color;
    }

    private static Color GetRoadTint(int chapterIndex) => Mathf.Clamp(chapterIndex, 0, 3) switch {
        0 => Color.white,                               // Slime Mire: warm daylight sandy road
        1 => new Color(0.95f, 0.87f, 0.80f, 1f),        // Goblin Stronghold: warm sunset earth
        2 => new Color(0.56f, 0.54f, 0.72f, 1f),        // Necropolis Crypt: cool violet-slate night road
        _ => new Color(0.68f, 0.55f, 0.52f, 1f)         // Obsidian Citadel: muted ash-ember dusk road
    };

    private void OnEnable() {
        EventBus.Subscribe<ChapterThemeChangedEvent>(HandleChapterThemeChanged);
    }

    private void OnDisable() {
        EventBus.Unsubscribe<ChapterThemeChangedEvent>(HandleChapterThemeChanged);
    }

    private void HandleChapterThemeChanged(ChapterThemeChangedEvent evt) {
        SetChapter(evt.chapterIndex);
    }

    public void SetChapter(int chapterIndex) {
        chapterIndex = Mathf.Clamp(chapterIndex, 0, 3);
        if (chapterIndex == currentChapter) return;
        fromPalette = SampleCurrent();
        toPalette = GetPalette(chapterIndex);
        fromRoadTint = laneRoad != null && baseRoadColorsCaptured ? new Color(
            baseRoadColor.r > 0.001f ? laneRoad.color.r / baseRoadColor.r : 1f,
            baseRoadColor.g > 0.001f ? laneRoad.color.g / baseRoadColor.g : 1f,
            baseRoadColor.b > 0.001f ? laneRoad.color.b / baseRoadColor.b : 1f, 1f) : toRoadTint;
        toRoadTint = GetRoadTint(chapterIndex);
        currentChapter = chapterIndex;
        transitionElapsed = 0f;
    }

    public void ApplyImmediate(int chapterIndex) {
        currentChapter = Mathf.Clamp(chapterIndex, 0, 3);
        toPalette = GetPalette(currentChapter);
        fromPalette = toPalette;
        toRoadTint = GetRoadTint(currentChapter);
        fromRoadTint = toRoadTint;
        transitionElapsed = transitionSeconds;
        Apply(toPalette);
    }

    private void Update() {
        if (transitionElapsed < transitionSeconds) {
            transitionElapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(transitionElapsed / Mathf.Max(0.01f, transitionSeconds)));
            Apply(Lerp(fromPalette, toPalette, t));
        }

        if (clouds == null) return;
        float dx = cloudDriftSpeed * Time.unscaledDeltaTime;
        for (int i = 0; i < clouds.Length; i++) {
            if (clouds[i] == null) continue;
            Transform ct = clouds[i].transform;
            Vector3 p = ct.localPosition;
            p.x += dx * (0.7f + 0.15f * (i % 3));
            if (p.x > cloudWrapHalfWidth) p.x = -cloudWrapHalfWidth;
            ct.localPosition = p;
        }
    }

    private ChapterPalette SampleCurrent() {
        return new ChapterPalette {
            skyTop = skyBase != null ? skyBase.color : toPalette.skyTop,
            horizonGlow = skyGlow != null ? skyGlow.color : toPalette.horizonGlow,
            mountains = mountains != null ? mountains.color : toPalette.mountains,
            hills = hills != null ? hills.color : toPalette.hills,
            field = field != null ? field.color : toPalette.field,
            clouds = clouds != null && clouds.Length > 0 && clouds[0] != null ? clouds[0].color : toPalette.clouds
        };
    }

    private static ChapterPalette Lerp(ChapterPalette a, ChapterPalette b, float t) {
        return new ChapterPalette {
            skyTop = Color.Lerp(a.skyTop, b.skyTop, t),
            horizonGlow = Color.Lerp(a.horizonGlow, b.horizonGlow, t),
            mountains = Color.Lerp(a.mountains, b.mountains, t),
            hills = Color.Lerp(a.hills, b.hills, t),
            field = Color.Lerp(a.field, b.field, t),
            clouds = Color.Lerp(a.clouds, b.clouds, t)
        };
    }

    private void Apply(ChapterPalette p) {
        if (skyBase != null) skyBase.color = p.skyTop;
        if (skyGlow != null) skyGlow.color = p.horizonGlow;
        if (mountains != null) mountains.color = p.mountains;
        if (hills != null) hills.color = p.hills;
        if (midHillsPines != null) {
            Color c = Color.Lerp(p.mountains, p.hills, 0.55f);
            c.a = 0.72f;
            midHillsPines.color = c;
        }
        // Subtle chapter-appropriate tinting of BattleLaneRoad & edges so night/dusk roads match their skies (UI-31).
        if (laneRoad != null || laneRoadBorder != null || laneRoadHighlight != null) {
            float k = transitionSeconds > 0.01f ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(transitionElapsed / transitionSeconds)) : 1f;
            Color roadTint = Color.Lerp(fromRoadTint, toRoadTint, k);
            if (laneRoad != null) laneRoad.color = baseRoadColor * roadTint;
            if (laneRoadBorder != null) laneRoadBorder.color = baseRoadBorderColor * roadTint;
            if (laneRoadHighlight != null) laneRoadHighlight.color = baseRoadHighlightColor * roadTint;
        }
        if (field != null) field.color = p.field;
        if (clouds == null) return;
        for (int i = 0; i < clouds.Length; i++) {
            if (clouds[i] != null) clouds[i].color = p.clouds;
        }
    }
}
