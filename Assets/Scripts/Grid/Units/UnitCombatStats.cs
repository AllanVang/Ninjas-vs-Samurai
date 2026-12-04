using UnityEngine;

public class UnitCombatStats : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] private float maxHealth = 100f;

    [Header("Attack")]
    [SerializeField] private float attackDamage = 10f;
    [SerializeField] private int attackRange = 1;
    [SerializeField] private float attackCooldown = 1f;

    [Header("Detection")]
    [SerializeField] private int detectionRange = 6;

    [Header("Death")]
    [Tooltip("Seconds to wait before removing the unit, so the death animation can play.")]
    [SerializeField] private float deathDelay = 1f;

    private float currentHealth;

    public event System.Action<GameObject> Damaged;
    public event System.Action Died;

    public float MaxHealth => maxHealth;
    public float CurrentHealth => currentHealth;
    public float AttackDamage => attackDamage;
    public int AttackRange => attackRange;
    public float AttackCooldown => attackCooldown;
    public int DetectionRange => detectionRange;
    public bool IsDead => currentHealth <= 0;

    private void Awake()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(float damage, GameObject attacker = null)
    {
        if (IsDead)
            return;

        currentHealth -= damage;
        currentHealth = Mathf.Max(0, currentHealth);

        Debug.Log(name + " received " + damage +
                  " damage. Health: " + currentHealth);

        Damaged?.Invoke(attacker);

        if (IsDead)
        {
            Die();
        }
    }

    private void Die()
    {
        Debug.Log(name + " has been defeated!");

        Died?.Invoke();

        UnitMovement movement = GetComponent<UnitMovement>();

        if (movement != null)
            movement.StopMovement();

        UnitCombatController combat = GetComponent<UnitCombatController>();

        if (combat != null)
            combat.enabled = false;

        UnitAnimationController animationController =
            GetComponent<UnitAnimationController>();

        if (animationController != null)
            animationController.PlayDeath();

        Destroy(gameObject, deathDelay);
    }
}