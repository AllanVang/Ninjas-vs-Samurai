using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(UnitCombatStats))]
public class EnemyAI : MonoBehaviour
{
    [Header("References (found automatically if left empty)")]
    [SerializeField] private UnitFaction unitFaction;
    [SerializeField] private UnitCombatStats combatStats;
    [SerializeField] private UnitGridController gridController;
    [SerializeField] private UnitMovement movement;
    [SerializeField] private UnitAnimationController animationController;
    [SerializeField] private UnitOccupancyManager occupancyManager;
    [SerializeField] private AStarPathfinder pathfinder;
    [SerializeField] private GridManager gridManager;

    [Header("Behavior")]
    [SerializeField] private float thinkInterval = 0.25f;

    [Tooltip("After the player unit that attacked us stops fighting, we keep chasing it while it stays within this many tiles.")]
    [SerializeField] private int giveUpDistance = 6;

    [Tooltip("Seconds without any hit between us and the player unit before we start considering giving up.")]
    [SerializeField] private float provokeMemorySeconds = 3f;

    [Tooltip("Seconds without any hit after which we give up the chase even if the player unit is close. 0 = never.")]
    [SerializeField] private float chaseTimeoutSeconds = 6f;

    [Tooltip("How many candidate tiles are tested with the pathfinder per decision.")]
    [SerializeField] private int maxPathTests = 3;

    [Tooltip("If every attack tile is taken, units wait up to this many tiles further back.")]
    [SerializeField] private int maxQueueDistance = 3;

    [Tooltip("How often a waiting unit checks whether an attack tile has opened up.")]
    [SerializeField] private float queueRecheckSeconds = 1.5f;

    private BaseBuilding assignedBase;
    private UnitCombatStats provoker;
    private float lastEngagedTime;

    private BaseBuilding targetBase;
    private UnitCombatStats targetUnit;
    private UnitGridController targetUnitGrid;

    private bool hasDestination;
    private Vector3Int destination;
    private bool destinationIsAttackPosition;
    private float recheckQueueAt;

    private float attackTimer;
    private float thinkTimer;

    private readonly List<Vector3Int> targetCells = new List<Vector3Int>();

    private void Awake()
    {
        if (unitFaction == null)
            unitFaction = GetComponent<UnitFaction>();

        if (combatStats == null)
            combatStats = GetComponent<UnitCombatStats>();

        if (gridController == null)
            gridController = GetComponent<UnitGridController>();

        if (movement == null)
            movement = GetComponent<UnitMovement>();

        if (animationController == null)
            animationController = GetComponent<UnitAnimationController>();

        if (occupancyManager == null)
            occupancyManager = FindAnyObjectByType<UnitOccupancyManager>();

        if (pathfinder == null)
            pathfinder = FindAnyObjectByType<AStarPathfinder>();

        if (gridManager == null)
            gridManager = FindAnyObjectByType<GridManager>();

        thinkTimer = Random.Range(0f, thinkInterval);
    }

    private void Start()
    {
        if (!HasReferences())
            Debug.LogError(name + ": EnemyAI is missing a reference!");
    }

    private void OnEnable()
    {
        if (combatStats != null)
        {
            combatStats.Damaged += OnDamaged;
            combatStats.Died += OnDied;
        }
    }

    private void OnDisable()
    {
        if (combatStats != null)
        {
            combatStats.Damaged -= OnDamaged;
            combatStats.Died -= OnDied;
        }
    }

    public void SetAssignedBase(BaseBuilding building)
    {
        assignedBase = building;
    }

    private void OnDamaged(GameObject attacker)
    {
        if (attacker == null || unitFaction == null)
            return;

        UnitFaction attackerFaction = attacker.GetComponent<UnitFaction>();

        if (attackerFaction == null || !unitFaction.IsEnemy(attackerFaction))
            return;

        UnitCombatStats attackerStats = attacker.GetComponent<UnitCombatStats>();

        if (attackerStats == null || attackerStats.IsDead)
            return;

        if (provoker == null || provoker.IsDead || attackerStats == provoker)
        {
            provoker = attackerStats;
            lastEngagedTime = Time.time;
            return;
        }

        if (!IsUnitInRange(provoker))
        {
            provoker = attackerStats;
            lastEngagedTime = Time.time;
        }
    }

    private void OnDied()
    {
        ReleaseDestination();
        enabled = false;
    }

    private void Update()
    {
        if (!HasReferences())
            return;

        attackTimer -= Time.deltaTime;
        thinkTimer -= Time.deltaTime;

        if (thinkTimer <= 0f)
        {
            thinkTimer = thinkInterval;
            Think();
        }

        if (HasTarget() &&
            !movement.IsMoving &&
            attackTimer <= 0f &&
            IsInRange(gridController.CurrentCell))
        {
            Attack();
        }
    }

    private void Think()
    {
        ChooseTarget();

        if (!HasTarget())
        {
            ReleaseDestination();
            return;
        }

        if (IsInRange(gridController.CurrentCell))
        {
            ReleaseDestination();
            movement.RequestStop();
            return;
        }

        MoveTowardTarget();
    }

    private void ChooseTarget()
    {
        if (provoker != null && !provoker.IsDead)
        {
            UnitGridController provokerGrid = provoker.GetComponent<UnitGridController>();

            if (provokerGrid != null && ShouldKeepChasing(provokerGrid.CurrentCell))
            {
                SetTarget(null, provoker);
                return;
            }
        }

        provoker = null;

        Vector3Int myCell = gridController.CurrentCell;
        int reach = combatStats.AttackRange;

        if (targetUnit == null &&
            targetBase != null &&
            !targetBase.IsDead &&
            targetBase.DistanceFrom(myCell) <= reach)
            return;

        BaseBuilding inReach = BaseBuilding.FindInRange(myCell, reach);

        if (inReach != null)
        {
            SetTarget(inReach, null);
            return;
        }

        if (assignedBase == null || assignedBase.IsDead)
            assignedBase = BaseBuilding.FindNearest(myCell);

        SetTarget(assignedBase, null);
    }

    private bool ShouldKeepChasing(Vector3Int provokerCell)
    {
        float quiet = Time.time - lastEngagedTime;

        if (chaseTimeoutSeconds > 0f && quiet > chaseTimeoutSeconds)
            return false;

        if (quiet <= provokeMemorySeconds)
            return true;

        return GridDistance(gridController.CurrentCell, provokerCell) <= giveUpDistance;
    }

    private bool IsUnitInRange(UnitCombatStats unit)
    {
        if (unit == null)
            return false;

        UnitGridController unitGrid = unit.GetComponent<UnitGridController>();

        return unitGrid != null &&
               GridDistance(gridController.CurrentCell, unitGrid.CurrentCell) <= combatStats.AttackRange;
    }

    private void SetTarget(BaseBuilding building, UnitCombatStats unit)
    {
        if (building == targetBase && unit == targetUnit)
            return;

        ReleaseDestination();

        targetBase = building;
        targetUnit = unit;
        targetUnitGrid = unit != null ? unit.GetComponent<UnitGridController>() : null;
    }

    private bool HasTarget()
    {
        if (targetUnit != null)
            return !targetUnit.IsDead && targetUnitGrid != null;

        return targetBase != null && !targetBase.IsDead;
    }

    private int DistanceToTarget(Vector3Int cell)
    {
        if (targetUnit != null && targetUnitGrid != null)
            return GridDistance(cell, targetUnitGrid.CurrentCell);

        if (targetBase != null)
            return targetBase.DistanceFrom(cell);

        return int.MaxValue;
    }

    private bool IsInRange(Vector3Int cell)
    {
        return DistanceToTarget(cell) <= combatStats.AttackRange;
    }

    private void RefreshTargetCells()
    {
        targetCells.Clear();

        if (targetUnit != null && targetUnitGrid != null)
            targetCells.Add(targetUnitGrid.CurrentCell);
        else if (targetBase != null)
            targetCells.AddRange(targetBase.Cells);
    }

    private void MoveTowardTarget()
    {
        if (movement.IsMoving && hasDestination)
        {
            if (destinationIsAttackPosition)
            {
                if (IsInRange(destination))
                    return;
            }
            else if (Time.time < recheckQueueAt)
            {
                return;
            }
        }

        if (!TryPickDestination(out Vector3Int newDestination, out bool isAttackPosition))
            return;

        if (!isAttackPosition)
            recheckQueueAt = Time.time + queueRecheckSeconds;

        if (movement.IsMoving && hasDestination && newDestination == destination)
            return;

        ReleaseDestination();

        destination = newDestination;
        destinationIsAttackPosition = isAttackPosition;
        hasDestination = true;

        movement.MoveTo(destination);

        if (isAttackPosition)
            occupancyManager.ReserveAttackPosition(gameObject, destination);
    }

    private bool TryPickDestination(out Vector3Int result, out bool isAttackPosition)
    {
        Vector3Int myCell = gridController.CurrentCell;

        result = myCell;
        isAttackPosition = true;

        for (int extra = 0; extra <= maxQueueDistance; extra++)
        {
            List<Vector3Int> candidates = GatherCandidates(combatStats.AttackRange + extra);

            if (extra == 0)
            {
                candidates.Sort((x, y) =>
                    GridDistance(x, myCell).CompareTo(GridDistance(y, myCell)));
            }
            else
            {
                candidates.Sort((x, y) =>
                {
                    int byTarget = DistanceToTarget(x).CompareTo(DistanceToTarget(y));

                    return byTarget != 0
                        ? byTarget
                        : GridDistance(x, myCell).CompareTo(GridDistance(y, myCell));
                });
            }

            int tests = Mathf.Min(maxPathTests, candidates.Count);

            for (int i = 0; i < tests; i++)
            {
                List<Vector3Int> path = pathfinder.FindPath(myCell, candidates[i], gameObject);

                if (path != null && path.Count > 1)
                {
                    result = candidates[i];
                    isAttackPosition = extra == 0;
                    return true;
                }
            }
        }

        return false;
    }

    private List<Vector3Int> GatherCandidates(int range)
    {
        List<Vector3Int> found = new List<Vector3Int>();
        HashSet<Vector3Int> seen = new HashSet<Vector3Int>();

        RefreshTargetCells();

        foreach (Vector3Int targetCell in targetCells)
        {
            for (int dx = -range; dx <= range; dx++)
            {
                for (int dy = -range; dy <= range; dy++)
                {
                    if (Mathf.Abs(dx) + Mathf.Abs(dy) > range)
                        continue;

                    Vector3Int cell = targetCell + new Vector3Int(dx, dy, 0);

                    if (!seen.Add(cell))
                        continue;

                    if (!gridManager.IsWalkable(cell))
                        continue;

                    if (occupancyManager.IsOccupied(cell, gameObject))
                        continue;

                    if (occupancyManager.IsReserved(cell, gameObject))
                        continue;

                    if (occupancyManager.IsAttackPositionReserved(cell, gameObject))
                        continue;

                    found.Add(cell);
                }
            }
        }

        return found;
    }

    private void ReleaseDestination()
    {
        if (hasDestination && destinationIsAttackPosition && occupancyManager != null)
            occupancyManager.ReleaseAttackPosition(gameObject, destination);

        hasDestination = false;
    }

    private void Attack()
    {
        attackTimer = combatStats.AttackCooldown;

        FaceTarget();

        if (animationController != null)
            animationController.PlayAttack();

        if (targetUnit != null)
        {
            lastEngagedTime = Time.time;
            targetUnit.TakeDamage(combatStats.AttackDamage, gameObject);
        }
        else if (targetBase != null)
        {
            targetBase.TakeDamage(combatStats.AttackDamage, gameObject);
        }
    }

    private void FaceTarget()
    {
        if (animationController == null)
            return;

        RefreshTargetCells();

        if (targetCells.Count == 0)
            return;

        Vector3Int myCell = gridController.CurrentCell;
        Vector3Int nearest = targetCells[0];
        int best = GridDistance(myCell, nearest);

        for (int i = 1; i < targetCells.Count; i++)
        {
            int d = GridDistance(myCell, targetCells[i]);

            if (d < best)
            {
                best = d;
                nearest = targetCells[i];
            }
        }

        Vector3Int difference = nearest - myCell;

        int dirX = 0;
        int dirY = 0;

        if (Mathf.Abs(difference.x) >= Mathf.Abs(difference.y))
            dirX = difference.x >= 0 ? 1 : -1;
        else
            dirY = difference.y >= 0 ? 1 : -1;

        animationController.SetDirection(dirX, dirY);
    }

    private int GridDistance(Vector3Int a, Vector3Int b)
    {
        return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }

    private bool HasReferences()
    {
        return unitFaction != null &&
               combatStats != null &&
               gridController != null &&
               movement != null &&
               occupancyManager != null &&
               pathfinder != null &&
               gridManager != null;
    }
}