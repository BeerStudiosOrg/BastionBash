using System.Collections.Generic;
using MyLib.Events;
using TMPro;
using UnityEngine;

public class DamagePopupManager : MonoBehaviour {
    [SerializeField] private int initialPoolSize = 40;
    [SerializeField] private int maxActivePopups = 52;
    [SerializeField] private TMP_FontAsset fontAsset;
    [SerializeField] private Material outlinedMaterial;

    private static readonly string[] CachedNumbers = BuildNumberCache();
    private string[] cachedCrits;
    private readonly Queue<DamagePopup> pool = new Queue<DamagePopup>(52);
    private int activeCount;

    private static string[] BuildNumberCache() {
        var arr = new string[1000];
        for (int i = 0; i < arr.Length; i++) arr[i] = i.ToString();
        return arr;
    }

    private static string[] BuildCritCache(string suffix) {
        var arr = new string[1000];
        for (int i = 0; i < arr.Length; i++) arr[i] = i + suffix;
        return arr;
    }

    private void Awake() {
        bool canUseTriangle = fontAsset != null && fontAsset.HasCharacter('▲', false, false);
        cachedCrits = BuildCritCache(canUseTriangle ? "▲" : "!");
        for (int i = 0; i < initialPoolSize; i++) pool.Enqueue(CreatePopup());
    }

    private void OnEnable() {
        EventBus.Subscribe<UnitDamagedEvent>(HandleUnitDamaged);
        EventBus.Subscribe<BossShieldHitBlockedEvent>(HandleShieldHitBlocked);
    }
    private void OnDisable() {
        EventBus.Unsubscribe<UnitDamagedEvent>(HandleUnitDamaged);
        EventBus.Unsubscribe<BossShieldHitBlockedEvent>(HandleShieldHitBlocked);
    }

    private void HandleShieldHitBlocked(BossShieldHitBlockedEvent evt) {
        if (activeCount >= maxActivePopups) return;
        DamagePopup popup = pool.Count > 0 ? pool.Dequeue() : CreatePopup();
        activeCount++;
        popup.Setup("BLOCKED", evt.worldPosition, new Color32(0xE8, 0xEE, 0xF5, 0xFF), 1.06f, 0.95f, Random.Range(-0.18f, 0.18f), ReturnPopup);
    }

    private void HandleUnitDamaged(UnitDamagedEvent evt) {
        if (evt.isBlockedByShield || evt.damage <= 0) return;
        if (activeCount >= maxActivePopups) return;

        DamagePopup popup = pool.Count > 0 ? pool.Dequeue() : CreatePopup();
        activeCount++;

        bool isPlayerHit = evt.targetFaction == Faction.Player;
        bool isCounter = evt.multiplier > 1.1f;
        bool isOverpen = evt.damageType == DamageType.Piercing && evt.multiplier > 0.78f && evt.multiplier < 0.85f;
        bool isResisted = !isOverpen && evt.multiplier < 0.9f;

        Color color;
        float scale;
        float speedY;
        float driftX = Random.Range(-0.18f, 0.18f);
        string text;

        if (isCounter) {
            color = isPlayerHit ? new Color32(0xFF, 0x7A, 0x45, 0xFF) : new Color32(0xFF, 0xD2, 0x3F, 0xFF);
            scale = 1.30f;
            speedY = 1.55f;
            text = (cachedCrits != null && evt.damage >= 0 && evt.damage < cachedCrits.Length)
                ? cachedCrits[evt.damage]
                : (evt.damage + "!");
        } else if (isOverpen) {
            color = new Color32(0xC6, 0xD4, 0xE3, 0xFF); // Crisp muted steel-blue for readability over dusk/night skies
            scale = 0.88f;
            speedY = 0.88f;
            driftX = (isPlayerHit ? -0.65f : 0.65f);
            text = evt.damage >= 0 && evt.damage < CachedNumbers.Length ? CachedNumbers[evt.damage] : evt.damage.ToString();
        } else if (isResisted) {
            color = new Color32(0xD0, 0xD8, 0xE2, 0xFF); // Crisp muted light-grey for readability over all 4 chapters
            scale = 0.88f;
            speedY = 0.82f;
            driftX = Random.Range(0.45f, 0.78f) * (Random.value > 0.5f ? 1f : -1f);
            text = evt.damage >= 0 && evt.damage < CachedNumbers.Length ? CachedNumbers[evt.damage] : evt.damage.ToString();
        } else if (isPlayerHit) {
            color = new Color32(0xFF, 0x7A, 0x72, 0xFF);
            scale = 1.00f;
            speedY = -0.78f;
            text = evt.damage >= 0 && evt.damage < CachedNumbers.Length ? CachedNumbers[evt.damage] : evt.damage.ToString();
        } else {
            color = Color.white;
            scale = 1.00f;
            speedY = 1.25f;
            text = evt.damage >= 0 && evt.damage < CachedNumbers.Length ? CachedNumbers[evt.damage] : evt.damage.ToString();
        }

        Vector3 jitteredPos = evt.worldPosition + new Vector3(Random.Range(-0.22f, 0.22f), Random.Range(0f, 0.16f), 0f);
        popup.Setup(text, jitteredPos, color, scale, speedY, driftX, ReturnPopup);
    }

    private void ReturnPopup(DamagePopup popup) {
        activeCount = Mathf.Max(0, activeCount - 1);
        pool.Enqueue(popup);
    }

    private DamagePopup CreatePopup() {
        var go = new GameObject("DamagePopup");
        go.transform.SetParent(transform, false);

        var tmp = go.AddComponent<TextMeshPro>();
        if (fontAsset != null) tmp.font = fontAsset;
        if (outlinedMaterial != null) tmp.fontSharedMaterial = outlinedMaterial;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = 3.8f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.sortingOrder = 500;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;

        var rect = tmp.rectTransform;
        rect.sizeDelta = new Vector2(3.4f, 1.3f);

        var popup = go.AddComponent<DamagePopup>();
        go.SetActive(false);
        return popup;
    }
}
