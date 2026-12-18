using UnityEngine;

[CreateAssetMenu(fileName = "BossData", menuName = "Scriptable Objects/BossData")]
public class BossData : ScriptableObject {
    [Header("Identity & Core Attributes")]
    [SerializeField] private string bossName;
    [SerializeField] private ArmorType armorType;
    [SerializeField] private int maxHealth;
    [SerializeField] private float moveSpeed = 1.5f;

    [Header("Primary Special Ability Settings")]
    [SerializeField] private float abilityCooldown = 12f;
    [SerializeField] private int abilityDamage = 25;
    [SerializeField] private float abilityRadius = 3f;

    // Public Properties
    public string BossName => bossName;
    public ArmorType ArmorType => armorType;
    public int MaxHealth => maxHealth;
    public float MoveSpeed => moveSpeed;
    public float AbilityCooldown => abilityCooldown;
    public int AbilityDamage => abilityDamage;
    public float AbilityRadius => abilityRadius;
}