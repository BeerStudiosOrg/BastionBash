public interface IModifiableStat {
    void AddModifier(StatModifier modifier);
    void RemoveModifier(StatModifier modifier);
}