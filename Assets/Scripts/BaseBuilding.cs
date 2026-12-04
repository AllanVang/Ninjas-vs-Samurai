using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public class BaseBuilding : MonoBehaviour
{
    public static readonly List<BaseBuilding> All = new List<BaseBuilding>();

    public static event System.Action<BaseBuilding> BaseDestroyed;

    [Header("References (found automatically if left empty)")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private UnitOccupancyManager occupancyManager;

    [Header("Identity")]
    [SerializeField] private string displayName = "Building";

    [Tooltip("Objectives are what the enemy general sends waves to attack, and the game is lost when every objective is destroyed. Turn this off for walls, towers and other extras. Enemies still attack non-objectives that are within their attack range.")]
    [SerializeField] private bool isObjective = true;

    [Tooltip("Extra appeal to the enemy general. Higher = attacked sooner. Can be negative.")]
    [SerializeField] private float targetPriority = 0f;

    [Header("Health")]
    [SerializeField] private float maxHealth = 500f;

    [Header("Destroyed Look (use either or both)")]
    [Tooltip("The sprite to swap when destroyed. Leave empty to skip.")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite destroyedSprite;

    [Tooltip("Objects to switch off when the building is destroyed.")]
    [SerializeField] private GameObject[] hideWhenDestroyed;

    private readonly List<Vector3Int> cells = new List<Vector3Int>();
    private float currentHealth;

    public string DisplayName => displayName;
    public bool IsObjective => isObjective;
    public float TargetPriority => targetPriority;
    public float MaxHealth => maxHealth;
    public float CurrentHealth => currentHealth;
    public float HealthPercent => maxHealth > 0f ? currentHealth / maxHealth : 0f;
    public bool IsDead => currentHealth <= 0f;
    public IReadOnlyList<Vector3Int> Cells => cells;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        All.Clear();
        BaseDestroyed = null;
    }

    private void Awake()
    {
        currentHealth = maxHealth;

        if (gridManager == null)
            gridManager = FindAnyObjectByType<GridManager>();

        if (occupancyManager == null)
            occupancyManager = FindAnyObjectByType<UnitOccupancyManager>();

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
    }

    private void OnEnable()
    {
        if (!All.Contains(this))
            All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private void Start()
    {
        if (gridManager == null || occupancyManager == null)
        {
            Debug.LogError(name + ": GridManager or UnitOccupancyManager not found!");
            return;
        }

        RefreshFootprint();

        Debug.Log(name + " covers " + cells.Count + " tiles.");
    }

    public void RefreshFootprint()
    {
        if (IsDead || gridManager == null || occupancyManager == null)
            return;

        foreach (Vector3Int oldCell in cells)
            occupancyManager.UnregisterUnit(gameObject, oldCell);

        ComputeCells(gridManager, cells);

        foreach (Vector3Int cell in cells)
        {
            if (!occupancyManager.RegisterUnit(gameObject, cell))
                Debug.LogWarning(name + ": tile " + cell + " was already taken.");
        }
    }

    private void ComputeCells(GridManager grid, List<Vector3Int> output)
    {
        output.Clear();

        BoxCollider2D box = GetComponent<BoxCollider2D>();

        if (box == null)
            return;

        Vector3 scale = transform.lossyScale;
        Vector3 center = transform.TransformPoint(box.offset);

        float halfWidth = Mathf.Abs(box.size.x * scale.x) * 0.5f;
        float halfHeight = Mathf.Abs(box.size.y * scale.y) * 0.5f;

        const float edge = 0.01f;

        Vector3Int min = grid.WorldToCell(new Vector3(
            center.x - halfWidth + edge, center.y - halfHeight + edge, transform.position.z));

        Vector3Int max = grid.WorldToCell(new Vector3(
            center.x + halfWidth - edge, center.y + halfHeight - edge, transform.position.z));

        for (int x = min.x; x <= max.x; x++)
        {
            for (int y = min.y; y <= max.y; y++)
                output.Add(new Vector3Int(x, y, 0));
        }
    }

    public void TakeDamage(float damage, GameObject attacker = null)
    {
        if (IsDead)
            return;

        currentHealth = Mathf.Max(0f, currentHealth - damage);

        Debug.Log(displayName + " (" + name + ") took " + damage +
                  " damage. Health: " + currentHealth);

        if (IsDead)
            OnDestroyed();
    }

    private void OnDestroyed()
    {
        Debug.Log(displayName + " (" + name + ") has been destroyed!");

        All.Remove(this);

        if (occupancyManager != null)
        {
            foreach (Vector3Int cell in cells)
                occupancyManager.UnregisterUnit(gameObject, cell);
        }

        BoxCollider2D box = GetComponent<BoxCollider2D>();

        if (box != null)
            box.enabled = false;

        if (spriteRenderer != null && destroyedSprite != null)
            spriteRenderer.sprite = destroyedSprite;

        if (hideWhenDestroyed != null)
        {
            foreach (GameObject obj in hideWhenDestroyed)
            {
                if (obj != null)
                    obj.SetActive(false);
            }
        }

        BaseDestroyed?.Invoke(this);
    }

    public int DistanceFrom(Vector3Int cell)
    {
        int best = int.MaxValue;

        foreach (Vector3Int c in cells)
        {
            int d = Mathf.Abs(c.x - cell.x) + Mathf.Abs(c.y - cell.y);

            if (d < best)
                best = d;
        }

        return best;
    }

    public static BaseBuilding FindNearest(Vector3Int fromCell)
    {
        BaseBuilding nearest = null;
        int best = int.MaxValue;

        foreach (BaseBuilding candidate in All)
        {
            if (candidate == null || candidate.IsDead || !candidate.isObjective)
                continue;

            int d = candidate.DistanceFrom(fromCell);

            if (d < best)
            {
                best = d;
                nearest = candidate;
            }
        }

        return nearest;
    }

    public static BaseBuilding FindInRange(Vector3Int fromCell, int range)
    {
        BaseBuilding nearest = null;
        int best = int.MaxValue;

        foreach (BaseBuilding candidate in All)
        {
            if (candidate == null || candidate.IsDead)
                continue;

            int d = candidate.DistanceFrom(fromCell);

            if (d <= range && d < best)
            {
                best = d;
                nearest = candidate;
            }
        }

        return nearest;
    }

    public static bool AnyAlive()
    {
        foreach (BaseBuilding candidate in All)
        {
            if (candidate != null && !candidate.IsDead && candidate.isObjective)
                return true;
        }

        return false;
    }

    public static float TotalHealth()
    {
        float total = 0f;

        foreach (BaseBuilding candidate in All)
        {
            if (candidate != null && !candidate.IsDead && candidate.isObjective)
                total += candidate.CurrentHealth;
        }

        return total;
    }

    private void OnDrawGizmosSelected()
    {
        GridManager grid = gridManager != null ? gridManager : FindAnyObjectByType<GridManager>();

        if (grid == null)
            return;

        List<Vector3Int> preview = new List<Vector3Int>();
        ComputeCells(grid, preview);

        Gizmos.color = new Color(1f, 0.9f, 0f, 1f);

        foreach (Vector3Int cell in preview)
            Gizmos.DrawWireCube(grid.CellToWorld(cell), new Vector3(0.9f, 0.9f, 0.1f));
    }
}