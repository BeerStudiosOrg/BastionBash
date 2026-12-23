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
    private static readonly string[] CachedCrits = BuildCritCache();
    private readonly Queue<DamagePopup> pool = new Queue<DamagePopup>(52);
    private int activeCount;

    private static string[] BuildNumberCache() {
        var arr = new string[1000];
        for (int i = 0; i < arr.Length; i++) arr[i] = i.ToString();
        return arr;
    }

    private static string[] BuildCritCache() {
        var arr = new string[1000];
        for (int i = 0; i < arr.Length; i++) arr[i] = i + "!";
        return arr;
    }

    private void Awake() {
        for (int i = 0; i < initialPoolSize; i++) pool.Enqueue(CreatePopup());
    }

    private void OnEnable() => EventBus.Subscribe<UnitDamagedEvent>(HandleUnitDamaged);
    private void OnDisable() => EventBus.Unsubscribe<UnitDamagedEvent>(HandleUnitDamaged);

    private void HandleUnitDamaged(UnitDamagedEvent evt) {
        if (activeCount >= maxActivePopups) return;

        DamagePopup popup = pool.Count > 0 ? pool.Dequeue() : CreatePopup();
        activeCount++;

        bool isPlayerHit = evt.targetFaction == Faction.Player;
        bool isCounter = evt.multiplier > 1.1f;
        bool isResisted = evt.multiplier < 0.9f;

        Color color;
        float scale;
        float speedY;
        string text;

        if (isCounter) {
            color = isPlayerHit ? new Color32(0xFF, 0x7A, 0x45, 0xFF) : new Color32(0xFF, 0xD2, 0x3F, 0xFF);
            scale = 1.38f;
            speedY = 1.55f;
            text = evt.damage >= 0 && evt.damage < CachedCrits.Length ? CachedCrits[evt.damage] : evt.damage + "!";
        } else if (isPlayerHit) {
            // Damage taken by player troops: soft coral-red drifting gently downward!
            color = new Color32(0xFF, 0x7A, 0x72, 0xFF);
            scale = isResisted ? 0.84f : 0.98f;
            speedY = -0.78f;
            text = evt.damage >= 0 && evt.damage < CachedNumbers.Length ? CachedNumbers[evt.damage] : evt.damage.ToString();
        } else if (isResisted) {
            color = new Color32(0xA4, 0xB4, 0xC6, 0xFF);
            scale = 0.86f;
            speedY = 0.95f;
            text = evt.damage >= 0 && evt.damage < CachedNumbers.Length ? CachedNumbers[evt.damage] : evt.damage.ToString();
        } else {
            color = Color.white;
            scale = 1.06f;
            speedY = 1.25f;
            text = evt.damage >= 0 && evt.damage < CachedNumbers.Length ? CachedNumbers[evt.damage] : evt.damage.ToString();
        }

        Vector3 jitteredPos = evt.worldPosition + new Vector3(Random.Range(-0.22f, 0.22f), Random.Range(0f, 0.16f), 0f);
        popup.Setup(text, jitteredPos, color, scale, speedY, Random.Range(-0.22f, 0.22f), ReturnPopup);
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

        var rect = tmp.rectTransform;
        rect.sizeDelta = new Vector2(3.4f, 1.3f);

        var popup = go.AddComponent<DamagePopup>();
        go.SetActive(false);
        return popup;
    }
}
