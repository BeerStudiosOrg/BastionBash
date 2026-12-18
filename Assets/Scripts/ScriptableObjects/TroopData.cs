using UnityEngine;

[CreateAssetMenu(fileName = "TroopData", menuName = "Scriptable Objects/TroopData")]
public class TroopData : ScriptableObject {
    [SerializeField] private string troopName;
    [SerializeField] private Sprite troopIcon;
    [SerializeField] private int maxHealth;
    [SerializeField] private int cost;
    [SerializeField] private float attackCooldown;
    [SerializeField] private int attackDamage;
    [SerializeField] private float attackRange;
    [SerializeField] private float moveSpeed;
    [SerializeField] private DamageType damageType;
    [SerializeField] private ArmorType armorType;
    [SerializeField] private GameObject prefab;

    public string TroopName => troopName;
    public Sprite TroopIcon => troopIcon;
    public int MaxHealth => maxHealth; // This is a read-only property returning the private field
    public int Cost => cost;
    public float AttackCooldown => attackCooldown;
    public int AttackDamage => attackDamage;
    public float AttackRange => attackRange;
    public float MoveSpeed => moveSpeed;
    public DamageType DamageType => damageType;
    public ArmorType ArmorType => armorType;
    public GameObject Prefab => prefab;
}
