using System.Collections.Generic;
using UnityEngine;

public class StatusEffectManager : MonoBehaviour {
    // Internal tracker class
    private class ActiveEffect {
        public IModifiableStat TargetStat;
        public StatModifier Modifier;
        public float TimeRemaining;
    }

    private List<ActiveEffect> activeEffects = new List<ActiveEffect>();

    public void ApplyEffect(IModifiableStat targetStat, StatModifier modifier, float duration) {
        // 1. Apply the math
        targetStat.AddModifier(modifier);

        // 2. Track the timer
        activeEffects.Add(new ActiveEffect {
            TargetStat = targetStat,
            Modifier = modifier,
            TimeRemaining = duration
        });

        // TODO: Fire an event here to trigger VFX (e.g., Poison Bubbles)
    }

    private void Update() {
        if (activeEffects.Count == 0) return;

        // Iterate backwards so we can safely remove items from the list while looping
        for (int i = activeEffects.Count - 1; i >= 0; i--) {
            ActiveEffect effect = activeEffects[i];
            effect.TimeRemaining -= Time.deltaTime;

            if (effect.TimeRemaining <= 0) {
                // Time's up! Remove the math and stop tracking
                effect.TargetStat.RemoveModifier(effect.Modifier);
                activeEffects.RemoveAt(i);
            }
        }
    }

    public void ClearAllEffects() {
        foreach (var effect in activeEffects) {
            effect.TargetStat.RemoveModifier(effect.Modifier);
        }
        activeEffects.Clear();
    }
}