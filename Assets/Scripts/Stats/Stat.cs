using System.Collections.Generic;
using UnityEngine;

public abstract class Stat<T> : IModifiableStat {
    protected T baseValue;
    protected List<StatModifier> modifiers;
    protected bool isDirty = true;
    protected T lastCalculatedValue;

    public Stat(T baseValue) {
        this.baseValue = baseValue;
        modifiers = new List<StatModifier>();
    }

    public T Value {
        get {
            if (isDirty) {
                lastCalculatedValue = CalculateFinalValue();
                isDirty = false;
            }
            return lastCalculatedValue;
        }
    }

    public void AddModifier(StatModifier modifier) {
        modifiers.Add(modifier);
        isDirty = true;
    }

    public void RemoveModifier(StatModifier modifier) {
        if (modifiers.Remove(modifier)) {
            isDirty = true;
        }
    }

    protected abstract T CalculateFinalValue();
}

public class IntStat : Stat<int> {
    public IntStat(int baseValue) : base(baseValue) { }

    protected override int CalculateFinalValue() {
        int finalValue = baseValue;
        float percentMultiplier = 0f;

        foreach (StatModifier mod in modifiers) {
            if (mod.modifierType == ModifierType.FlatAddition) {
                finalValue += (int)mod.value; // Assuming StatModifier value is a float
            } else if (mod.modifierType == ModifierType.PercentageMultiplier) {
                percentMultiplier += (mod.value / 100f);
            }
        }

        finalValue += Mathf.RoundToInt(baseValue * percentMultiplier);
        return Mathf.Max(0, finalValue);
    }
}

public class FloatStat : Stat<float> {
    public FloatStat(float baseValue) : base(baseValue) { }

    protected override float CalculateFinalValue() {
        float finalValue = baseValue;
        float percentMultiplier = 0f;

        foreach (StatModifier mod in modifiers) {
            if (mod.modifierType == ModifierType.FlatAddition) {
                finalValue += mod.value;
            } else if (mod.modifierType == ModifierType.PercentageMultiplier) {
                percentMultiplier += (mod.value / 100f);
            }
        }

        finalValue += (baseValue * percentMultiplier);
        return Mathf.Max(0f, finalValue);
    }
}

//using System.Collections.Generic;
//using UnityEngine;

//[System.Serializable]
//public class Stat {
//    [SerializeField] private int baseValue;
//    private List<StatModifier> modifiers;
//    private bool isDirty = true;
//    private int lastCalculatedValue;

//    public Stat(int baseValue) {
//        this.baseValue = baseValue;
//        modifiers = new List<StatModifier>();
//    }

//    public int Value {
//        get {
//            if (isDirty) {
//                lastCalculatedValue = CalculateFinalValue();
//                isDirty = false;
//            }
//            return lastCalculatedValue;
//        }
//    }

//    public void AddModifier(StatModifier modifier) {
//        modifiers.Add(modifier);
//        isDirty = true;
//    }

//    public void RemoveModifier(StatModifier modifier) {
//        if (modifiers.Remove(modifier)) {
//            isDirty = true;
//        }
//    }

//    private int CalculateFinalValue() {
//        int finalValue = baseValue;
//        float percentMultiplier = 0f;

//        // Process all modifiers in a single pass
//        foreach (StatModifier mod in modifiers) {
//            if (mod.modifierType == ModifierType.FlatAddition) {
//                finalValue += mod.value;
//            } else if (mod.modifierType == ModifierType.PercentageMultiplier) {
//                percentMultiplier += (mod.value / 100f);
//            }
//        }

//        finalValue += Mathf.RoundToInt(baseValue * percentMultiplier);
//        return Mathf.Max(0, finalValue); // Stats shouldn't drop below 0
//    }
//}