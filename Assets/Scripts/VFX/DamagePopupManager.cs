using System.Collections.Generic;
using MyLib.Events;
using TMPro;
using UnityEngine;

public class DamagePopupManager : MonoBehaviour {
    [SerializeField] private int initialPoolSize = 40;
    [SerializeField] private int maxActivePopups = 48;
    [SerializeField] private TMP_FontAsset fontAsset;

    private static readonly string[] CachedNumbers = BuildNumberCache();
    private readonly Queue<DamagePopup> pool = new Queue<DamagePopup>(48);
    private int activeCount;

    private static string[] BuildNumberCache() {
        var arr = new string[1000];
        for (int i = 0; i < arr.Length; i++) {
            arr[i] = i.ToString();
        }
        return arr;
    }

    private void Awake() {
        for (int i = 0; i < initialPoolSize; i++) {
            pool.Enqueue(CreatePopup());
        }
    }

    private void OnEnable() {
        EventBus.Subscribe<UnitDamagedEvent>(HandleUnitDamaged);
    }

    private void OnDisable() {
        EventBus.Unsubscribe<UnitDamagedEvent>(HandleUnitDamaged);
    }

    private void HandleUnitDamaged(UnitDamagedEvent evt) {
        if (activeCount >= maxActivePopups) return;

        DamagePopup popup = pool.Count > 0 ? pool.Dequeue() : CreatePopup();
        activeCount++;

        Color color;
        float scale;
        if (evt.multiplier > 1.1f) {
            color = new Color(1f, 0.85f, 0.22f, 1f); // Super-effective Gold
            scale = 1.28f;
        } else if (evt.multiplier < 0.9f) {
            color = new Color(0.68f, 0.74f, 0.84f, 1f); // Resisted Slate
            scale = 0.88f;
        } else {
            color = Color.white;
            scale = 1.05f;
        }

        string text = evt.damage >= 0 && evt.damage < CachedNumbers.Length
            ? CachedNumbers[evt.damage]
            : evt.damage.ToString();

        Vector3 jitteredPos = evt.worldPosition + new Vector3(Random.Range(-0.22f, 0.22f), Random.Range(0f, 0.16f), 0f);
        popup.Setup(text, jitteredPos, color, scale, ReturnPopup);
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
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = 3.6f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.sortingOrder = 500;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;

        var rect = tmp.rectTransform;
        rect.sizeDelta = new Vector2(3f, 1.2f);

        var popup = go.AddComponent<DamagePopup>();
        go.SetActive(false);
        return popup;
    }
}

