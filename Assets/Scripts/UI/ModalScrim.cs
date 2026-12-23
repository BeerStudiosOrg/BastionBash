using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Full-screen dimmer that fades in behind modal panels (menu, armory, pause, results, field manual)
/// so the active dialog reads clearly against the busy battlefield. Pure presentation; never blocks logic.
/// </summary>
[RequireComponent(typeof(Image))]
public class ModalScrim : MonoBehaviour {
    [SerializeField] private GameObject[] watchedPanels = new GameObject[0];
    [SerializeField] private float targetAlpha = 0.60f;
    [SerializeField] private float fadeSpeed = 12f;

    private Image image;
    private float currentAlpha;

    private void Awake() {
        image = GetComponent<Image>();
        image.raycastTarget = false;
        currentAlpha = 0f;
        ApplyAlpha();
    }

    private void Start() {
        if (watchedPanels.Length > 0 && transform.parent != null) {
            int minIdx = transform.parent.childCount;
            for (int i = 0; i < watchedPanels.Length; i++) {
                var p = watchedPanels[i];
                if (p != null && p.transform.parent == transform.parent) {
                    minIdx = Mathf.Min(minIdx, p.transform.GetSiblingIndex());
                }
            }
            transform.SetSiblingIndex(Mathf.Max(0, minIdx));
        }
    }

    public bool AnyPanelOpen {
        get {
            for (int i = 0; i < watchedPanels.Length; i++) {
                if (watchedPanels[i] != null && watchedPanels[i].activeInHierarchy) return true;
            }
            return false;
        }
    }

    private void LateUpdate() {
        bool open = AnyPanelOpen;
        if (image != null) {
            image.raycastTarget = open;
        }
        float goal = open ? targetAlpha : 0f;
        if (Mathf.Approximately(goal, currentAlpha)) return;
        currentAlpha = Mathf.MoveTowards(currentAlpha, goal, fadeSpeed * targetAlpha * Time.unscaledDeltaTime);
        ApplyAlpha();
    }

    private void ApplyAlpha() {
        if (image == null) return;
        Color c = image.color;
        c.a = currentAlpha;
        image.color = c;
        image.enabled = currentAlpha > 0.001f;
    }
}
