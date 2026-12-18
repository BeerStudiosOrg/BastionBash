using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public class SafeAreaFitter : MonoBehaviour {
    [SerializeField] private bool conformLeft = true;
    [SerializeField] private bool conformRight = true;
    [SerializeField] private bool conformTop = true;
    [SerializeField] private bool conformBottom = true;

    private RectTransform rectTransform;
    private Rect lastSafeArea = Rect.zero;
    private Vector2Int lastScreenSize = Vector2Int.zero;
    private ScreenOrientation lastOrientation = ScreenOrientation.LandscapeLeft;
    private bool hasAppliedSafeArea;
    private bool isApplying;

    private bool hasOverrideForTesting;
    private Rect overrideSafeArea;
    private int overrideScreenWidth;
    private int overrideScreenHeight;
    private ScreenOrientation overrideOrientation;

    public Rect LastAppliedSafeArea => lastSafeArea;
    public ScreenOrientation LastOrientation => lastOrientation;

    private void Awake() {
        rectTransform = GetComponent<RectTransform>();
        ApplySafeArea();
    }

    private void OnEnable() {
        ApplySafeArea();
    }

    private void OnRectTransformDimensionsChange() {
        if (!isApplying && gameObject.activeInHierarchy) {
            ForceRefresh();
        }
    }

    private void Update() {
        if (hasOverrideForTesting) {
            if (!hasAppliedSafeArea ||
                overrideSafeArea != lastSafeArea ||
                overrideScreenWidth != lastScreenSize.x ||
                overrideScreenHeight != lastScreenSize.y ||
                overrideOrientation != lastOrientation) {
                ApplySafeArea(overrideSafeArea, overrideScreenWidth, overrideScreenHeight, overrideOrientation);
            }
            return;
        }

        if (!hasAppliedSafeArea ||
            Screen.safeArea != lastSafeArea ||
            Screen.width != lastScreenSize.x ||
            Screen.height != lastScreenSize.y ||
            Screen.orientation != lastOrientation) {
            ApplySafeArea();
        }
    }

    public void ForceRefresh() {
        if (hasOverrideForTesting) {
            ApplySafeArea(overrideSafeArea, overrideScreenWidth, overrideScreenHeight, overrideOrientation);
        } else {
            ApplySafeArea(Screen.safeArea, Screen.width, Screen.height, Screen.orientation);
        }
    }

    public void SetSafeAreaOverrideForTesting(Rect safeArea, int screenWidth, int screenHeight, ScreenOrientation orientation) {
        hasOverrideForTesting = true;
        overrideSafeArea = safeArea;
        overrideScreenWidth = screenWidth;
        overrideScreenHeight = screenHeight;
        overrideOrientation = orientation;
        ApplySafeArea(safeArea, screenWidth, screenHeight, orientation);
    }

    public void ClearSafeAreaOverrideForTesting() {
        hasOverrideForTesting = false;
        ApplySafeArea();
    }

    public void ApplySafeArea() {
        if (hasOverrideForTesting) {
            ApplySafeArea(overrideSafeArea, overrideScreenWidth, overrideScreenHeight, overrideOrientation);
        } else {
            ApplySafeArea(Screen.safeArea, Screen.width, Screen.height, Screen.orientation);
        }
    }

    public void ApplySafeArea(Rect safeArea, int screenWidth, int screenHeight) {
        ApplySafeArea(safeArea, screenWidth, screenHeight, Screen.orientation);
    }

    public void ApplySafeArea(Rect safeArea, int screenWidth, int screenHeight, ScreenOrientation orientation) {
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (rectTransform == null || screenWidth <= 0 || screenHeight <= 0) return;
        if (safeArea.width <= 0f || safeArea.height <= 0f) {
            safeArea = new Rect(0f, 0f, screenWidth, screenHeight);
        }

        lastSafeArea = safeArea;
        lastScreenSize = new Vector2Int(screenWidth, screenHeight);
        lastOrientation = orientation;
        hasAppliedSafeArea = true;

        Vector2 anchorMin = new Vector2(
            conformLeft ? Mathf.Clamp01(safeArea.xMin / screenWidth) : 0f,
            conformBottom ? Mathf.Clamp01(safeArea.yMin / screenHeight) : 0f
        );
        Vector2 anchorMax = new Vector2(
            conformRight ? Mathf.Clamp01(safeArea.xMax / screenWidth) : 1f,
            conformTop ? Mathf.Clamp01(safeArea.yMax / screenHeight) : 1f
        );

        if (anchorMax.x <= anchorMin.x || anchorMax.y <= anchorMin.y) {
            anchorMin = Vector2.zero;
            anchorMax = Vector2.one;
        }

        isApplying = true;
        try {
            rectTransform.anchorMin = anchorMin;
            rectTransform.anchorMax = anchorMax;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
        } finally {
            isApplying = false;
        }
    }
}
