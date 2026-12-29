using System;
using MyLib.Events;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Interactive visual How To Play carousel designed for mobile screens with swipe support.
/// Auto-opens on first launch (see <see cref="MainMenuUI"/>) and can be reopened from the '?' icon button.
/// </summary>
public class HowToPlayUI : MonoBehaviour, IBeginDragHandler, IEndDragHandler {
    [SerializeField] private GameObject panel;
    [SerializeField] private PlayerProfileManager profileManager;
    [SerializeField] private Button closeButton;

    [Header("Interactive Carousel Controls")]
    [SerializeField] private GameObject[] slides = new GameObject[0];
    [SerializeField] private Image[] stepDots = new Image[0];
    [SerializeField] private Button[] stepDotButtons = new Button[0];
    [SerializeField] private Button prevButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private TextMeshProUGUI nextButtonText;
    [SerializeField] private TextMeshProUGUI headerTitleText;
    [SerializeField] private TextMeshProUGUI stepCounterText;

    private static readonly string[] SlideTitles = {
        "DEPLOY TROOPS",
        "COUNTER ARMOR",
        "CRUSH BOSSES",
        "BOSS SHIELDS",
        "EARN & UPGRADE"
    };

    private static readonly Color ActiveDotColor = new Color(0.88f, 0.56f, 0.12f, 1f);
    private static readonly Color InactiveDotColor = new Color(0.72f, 0.63f, 0.49f, 0.95f);

    private int currentSlide;
    private Vector2 dragStartPos;
    private bool dragging;

    public void OnBeginDrag(PointerEventData eventData) {
        dragStartPos = eventData.position;
        dragging = true;
    }

    public void OnEndDrag(PointerEventData eventData) {
        if (!dragging) return;
        dragging = false;
        float dx = eventData.position.x - dragStartPos.x;
        const float swipeThreshold = 55f;
        if (dx <= -swipeThreshold) {
            NextOrFinish();
        } else if (dx >= swipeThreshold) {
            PreviousSlide();
        }
    }

    public bool IsOpen => panel != null && panel.activeInHierarchy;
    public int CurrentSlide => currentSlide;
    public int SlideCount => slides != null ? slides.Length : 0;
    public event Action Opened;
    public event Action Closed;

    private void Awake() {
        if (panel != null) panel.SetActive(false);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (prevButton != null) prevButton.onClick.AddListener(PreviousSlide);
        if (nextButton != null) nextButton.onClick.AddListener(NextOrFinish);

        if (stepDotButtons != null) {
            for (int i = 0; i < stepDotButtons.Length; i++) {
                int idx = i;
                if (stepDotButtons[i] != null) {
                    stepDotButtons[i].onClick.AddListener(() => {
                        EventBus.Publish(new UIClickEvent());
                        ShowSlide(idx);
                    });
                }
            }
        }
    }

    public void Open() {
        if (panel == null) return;
        ShowSlide(0);
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        Opened?.Invoke();
    }

    public void ShowSlide(int index) {
        if (slides == null || slides.Length == 0) return;
        currentSlide = Mathf.Clamp(index, 0, slides.Length - 1);

        for (int i = 0; i < slides.Length; i++) {
            if (slides[i] != null) slides[i].SetActive(i == currentSlide);
        }

        if (stepDots != null) {
            for (int i = 0; i < stepDots.Length; i++) {
                if (stepDots[i] != null) {
                    stepDots[i].color = i == currentSlide ? ActiveDotColor : InactiveDotColor;
                    stepDots[i].rectTransform.localScale = i == currentSlide ? Vector3.one * 1.25f : Vector3.one;
                }
            }
        }

        if (headerTitleText != null) {
            headerTitleText.text = currentSlide < SlideTitles.Length ? SlideTitles[currentSlide] : "HOW TO PLAY";
        }
        if (stepCounterText != null) {
            stepCounterText.text = $"{currentSlide + 1} / {slides.Length}";
        }
        if (prevButton != null) {
            bool canPrev = currentSlide > 0;
            prevButton.interactable = canPrev;
            var prevLbl = prevButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (prevLbl != null) {
                Color c = prevLbl.color;
                c.a = canPrev ? 1f : 0.52f;
                prevLbl.color = c;
            }
            var prevArr = prevButton.transform.Find("ArrowIcon")?.GetComponent<Image>();
            if (prevArr != null) {
                Color ac = prevArr.color;
                ac.a = canPrev ? 1f : 0.45f;
                prevArr.color = ac;
            }
        }
        if (nextButtonText != null) {
            bool isLast = currentSlide >= slides.Length - 1;
            var nextArr = nextButton != null ? nextButton.transform.Find("ArrowIcon") : null;
            nextButtonText.text = isLast ? "PLAY!" : (nextArr != null ? "NEXT" : "NEXT >");
            if (nextArr != null) nextArr.gameObject.SetActive(!isLast);
        }
    }

    public void PreviousSlide() {
        if (currentSlide <= 0) return;
        EventBus.Publish(new UIClickEvent());
        ShowSlide(currentSlide - 1);
    }

    public void NextOrFinish() {
        if (slides == null || slides.Length == 0 || currentSlide >= slides.Length - 1) {
            Close();
            return;
        }
        EventBus.Publish(new UIClickEvent());
        ShowSlide(currentSlide + 1);
    }

    public void Close() {
        if (panel == null || !panel.activeSelf) return;
        EventBus.Publish(new UIClickEvent());
        CloseSilently();
    }

    /// <summary>Dismisses the guide without a click sound (used when another menu action supersedes it).</summary>
    public void CloseSilently() {
        if (panel == null || !panel.activeSelf) return;
        panel.SetActive(false);
        profileManager?.MarkTutorialSeen();
        Closed?.Invoke();
    }

    private void OnEnable() {
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
    }

    private void OnDisable() {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        if (evt.state != GameState.MainMenu) CloseSilently();
    }

    public static string BuildBodyText() {
        return
            "<color=#FFD54F>1. DEPLOY</color>  Energy refills over time. Tap a troop card to send it marching.\n" +
            "<color=#FFD54F>2. COUNTER</color>  Every unit has a damage type and an armor type. Match them well!\n" +
            "<color=#FFD54F>3. CONQUER</color>  Destroy the enemy stronghold. Every 10th wave a <color=#FF7A7A>BOSS</color> emerges.\n" +
            "<color=#FFD54F>4. EARN</color>  Each kill refunds <color=#7FD8FF>+" + CampaignBalance.KillBountyEnergy.ToString("0") + " energy</color>. " +
            "Keep your citadel healthy for up to <color=#FFD54F>3 stars</color> and bonus gold.\n" +
            "<color=#FFD54F>5. UPGRADE</color>  Spend gold in the Armory to unlock and level up troops.";
    }

    public static string BuildMatrixText() {
        string Cell(DamageType d, ArmorType a) {
            float m = CombatCalculator.GetMultiplier(d, a);
            string color = m > 1.05f ? "#8CFFB0" : (m < 0.95f ? "#FF8A8A" : "#E6E9F2");
            return $"<color={color}>{m:0.##}x</color>";
        }

        string Row(DamageType d) {
            string label = $"<color={CampaignBalance.DamageTypeHexColor(d)}>{CampaignBalance.DamageTypeLabel(d).ToUpperInvariant()}</color>";
            return $"{label}<pos=38%>{Cell(d, ArmorType.Unarmored)}<pos=60%>{Cell(d, ArmorType.Light)}<pos=81%>{Cell(d, ArmorType.Heavy)}";
        }

        return "<color=#9FB3D1>ATTACK<pos=38%>NONE<pos=60%>LIGHT<pos=81%>HEAVY</color>\n" +
               Row(DamageType.Blunt) + "\n" +
               Row(DamageType.Slashing) + "\n" +
               Row(DamageType.Piercing);
    }
}
