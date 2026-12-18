using UnityEngine;

[RequireComponent(typeof(Camera))]
public class ResponsiveCamera2D : MonoBehaviour {
    [SerializeField] private float targetHalfWorldWidth = 9.55f;
    [SerializeField] private float minOrthoSize = 4.10f;
    [SerializeField] private float maxOrthoSize = 9.80f;

    private Camera targetCamera;
    private int lastScreenWidth;
    private int lastScreenHeight;

    public float TargetHalfWorldWidth => targetHalfWorldWidth;
    public float VisibleHalfHeight => targetCamera != null ? targetCamera.orthographicSize : minOrthoSize;
    public float VisibleHalfWidth {
        get {
            float aspect = lastScreenHeight > 0
                ? Mathf.Max(0.5f, (float)lastScreenWidth / lastScreenHeight)
                : (targetCamera != null ? Mathf.Max(0.5f, targetCamera.aspect) : 16f / 9f);
            return VisibleHalfHeight * aspect;
        }
    }

    private void Awake() {
        targetCamera = GetComponent<Camera>();
        UpdateCameraProjection();
    }

    private void Update() {
        if (Screen.width != lastScreenWidth || Screen.height != lastScreenHeight) {
            UpdateCameraProjection();
        }
    }

    public void UpdateCameraProjection() {
        RecalculateForResolution(Screen.width, Screen.height);
    }

    public void RecalculateForResolution(int width, int height) {
        if (targetCamera == null) targetCamera = GetComponent<Camera>();
        if (targetCamera == null || !targetCamera.orthographic || height <= 0 || width <= 0) return;

        lastScreenWidth = width;
        lastScreenHeight = height;
        float aspect = Mathf.Max(0.5f, (float)width / height);
        float requiredOrtho = targetHalfWorldWidth / aspect;
        targetCamera.orthographicSize = Mathf.Clamp(requiredOrtho, minOrthoSize, maxOrthoSize);
    }
}
