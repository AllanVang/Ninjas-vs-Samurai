using System.Collections;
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
    [Tooltip("Seconds to wait before the fade starts, so the death animation can play. Set this to the length of the death clip.")]
    [SerializeField] private float deathDelay = 1f;

    [Tooltip("Seconds the unit takes to fade away before it is removed.")]
    [SerializeField] private float fadeDuration = 1f;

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

        UnitGridController grid = GetComponent<UnitGridController>();

        if (grid != null)
            grid.ReleaseGridPosition();

        foreach (Collider2D area in GetComponentsInChildren<Collider2D>())
            area.enabled = false;

        UnitAnimationController animationController =
            GetComponent<UnitAnimationController>();

        if (animationController != null)
            animationController.PlayDeath();

        StartCoroutine(FadeAndRemove());
    }

    private IEnumerator FadeAndRemove()
    {
        if (deathDelay > 0f)
            yield return new WaitForSeconds(deathDelay);

        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;

            float alpha = 1f - Mathf.Clamp01(elapsed / fadeDuration);

            foreach (SpriteRenderer sprite in renderers)
            {
                if (sprite == null)
                    continue;

                Color color = sprite.color;
                color.a = alpha;
                sprite.color = color;
            }

            yield return null;
        }

        Destroy(gameObject);
    }
}