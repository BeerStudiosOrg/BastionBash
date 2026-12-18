using System;
using MyLib.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Field Manual panel: explains the battle loop, the damage-vs-armor matrix and star ratings.
/// Auto-opens on first launch (see <see cref="MainMenuUI"/>) and can be reopened from the main menu.
/// </summary>
public class HowToPlayUI : MonoBehaviour {
    [SerializeField] private GameObject panel;
    [SerializeField] private PlayerProfileManager profileManager;
    [SerializeField] private TextMeshProUGUI bodyText;
    [SerializeField] private TextMeshProUGUI matrixText;
    [SerializeField] private Button closeButton;

    public bool IsOpen => panel != null && panel.activeInHierarchy;
    public event Action Closed;

    private void Awake() {
        if (panel != null) panel.SetActive(false);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (bodyText != null) bodyText.text = BuildBodyText();
        if (matrixText != null) matrixText.text = BuildMatrixText();
    }

    public void Open() {
        if (panel == null) return;
        if (bodyText != null) bodyText.text = BuildBodyText();
        if (matrixText != null) matrixText.text = BuildMatrixText();
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
    }

    public void Close() {
        if (panel == null || !panel.activeSelf) return;
        EventBus.Publish(new UIClickEvent());
        CloseSilently();
    }

    /// <summary>Dismisses the manual without a click sound (used when another menu action supersedes it).</summary>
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
