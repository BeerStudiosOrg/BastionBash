using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shared Damage-Type Badge component backed by Assets/Prefabs/UI/DamageTypeBadge.prefab.
/// Exact colours: Blunt #A8550A (Hammer head), Slashing #AE2A22 (Curved blade), Piercing #1D608C (Arrowhead).
/// Supports full pill (icon + white type name) and icon-only corner badge (>= 28px at 1920x1080).
/// </summary>
public class DamageTypeBadgeUI : MonoBehaviour {
    [SerializeField] private Image pillBackground;
    [SerializeField] private Image iconImage;
    [SerializeField] private TextMeshProUGUI labelText;
    [SerializeField] private Sprite bluntIcon;
    [SerializeField] private Sprite slashIcon;
    [SerializeField] private Sprite pierceIcon;

    public DamageType CurrentType { get; private set; }
    public bool IsIconOnly { get; private set; }

    public void ConfigureSprites(Sprite blunt, Sprite slash, Sprite pierce) {
        bluntIcon = blunt;
        slashIcon = slash;
        pierceIcon = pierce;
    }

    public void SetDamageType(DamageType type, bool iconOnly = false) {
        CurrentType = type;
        IsIconOnly = iconOnly;

        if (pillBackground != null) {
            pillBackground.color = UIStyleTokens.BadgeColor(type);
        }

        if (iconImage != null) {
            Sprite s = type switch {
                DamageType.Blunt => bluntIcon,
                DamageType.Slashing => slashIcon,
                _ => pierceIcon
            };
            iconImage.sprite = s;
            iconImage.color = Color.white;
            iconImage.preserveAspect = true;
            iconImage.enabled = s != null;

            RectTransform iconRt = iconImage.rectTransform;
            if (iconOnly) {
                iconRt.anchorMin = new Vector2(0.10f, 0.10f);
                iconRt.anchorMax = new Vector2(0.90f, 0.90f);
                iconRt.offsetMin = Vector2.zero;
                iconRt.offsetMax = Vector2.zero;
            } else {
                iconRt.anchorMin = new Vector2(0f, 0.12f);
                iconRt.anchorMax = new Vector2(0f, 0.88f);
                iconRt.pivot = new Vector2(0f, 0.5f);
                iconRt.anchoredPosition = new Vector2(7f, 0f);
                iconRt.sizeDelta = new Vector2(26f, 0f);
            }
        }

        if (labelText != null) {
            labelText.gameObject.SetActive(!iconOnly);
            if (!iconOnly) {
                labelText.text = FullBadgeLabel(type);
                labelText.color = Color.white;
            }
        }
    }

    public static string FullBadgeLabel(DamageType type) => type switch {
        DamageType.Blunt => "BLUNT",
        DamageType.Slashing => "SLASHING",
        _ => "PIERCING"
    };
}
