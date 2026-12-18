public enum ModifierType {
    FlatAddition,
    PercentageMultiplier,
}

public class StatModifier {
    public float value { get; private set; }
    public ModifierType modifierType { get; private set; }

    public StatModifier(float value, ModifierType modifierType) {
        this.value = value;
        this.modifierType = modifierType;
    }
}
