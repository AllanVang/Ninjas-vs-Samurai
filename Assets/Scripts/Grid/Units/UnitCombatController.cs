using UnityEngine;

public class UnitCombatController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private UnitFaction unitFaction;
    [SerializeField] private UnitCombatStats combatStats;
    [SerializeField] private UnitGridController gridController;
    [SerializeField] private UnitMovement movement;
    [SerializeField] private UnitOccupancyManager occupancyManager;
    [SerializeField] private AttackPositionFinder attackPositionFinder;
    [SerializeField] private UnitAnimationController animationController;

    [Header("Combat Settings")]
    [SerializeField] private float targetCheckInterval = 0.25f;

    [Header("Retreating")]
    [Tooltip("After a move order finishes, how many seconds the unit refuses to chase enemies. It still fights anything already in attack range.")]
    [SerializeField] private float disengageSeconds = 4f;

    [Header("Defending")]
    [Tooltip("Max cells from the guard post this unit will chase an enemy. 0 = unlimited.")]
    [SerializeField] private int leashRange = 0;
    [SerializeField] private bool returnToPostAfterFight = true;

    private UnitFaction currentTarget;
    private float attackTimer;
    private float targetCheckTimer;

    private bool hasManualOrder;

    private float noChaseUntil;

    private bool isRetreating;

    private bool hasGuardPost;
    private Vector3Int guardPost;

    private bool hasChasePosition;
    private Vector3Int chasePosition;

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
    }

    public void IssueMoveOrder(Vector3Int cell)
    {
        Debug.Log(name + ": player move order to " + cell);

        isRetreating = false;
        noChaseUntil = 0f;

        if (currentTarget != null)
        {
            UnitGridController targetGrid =
                currentTarget.GetComponent<UnitGridController>();

            if (targetGrid != null)
            {
                int distanceNow = GetGridDistance(
                    gridController.CurrentCell,
                    targetGrid.CurrentCell
                );

                int distanceAfter = GetGridDistance(
                    cell,
                    targetGrid.CurrentCell
                );

                isRetreating = distanceAfter > distanceNow;
            }
        }

        hasManualOrder = true;
        ClearTarget();
        movement.MoveTo(cell);
    }

    private void Update()
    {
        if (!HasReferences())
            return;

        attackTimer -= Time.deltaTime;

        if (hasManualOrder)
        {
            if (movement.IsMoving)
                return;

            hasManualOrder = false;
            guardPost = gridController.CurrentCell;
            hasGuardPost = true;

            if (isRetreating)
                noChaseUntil = Time.time + disengageSeconds;

            isRetreating = false;
        }

        targetCheckTimer -= Time.deltaTime;

        if (targetCheckTimer <= 0f)
        {
            targetCheckTimer = targetCheckInterval;
            Think();
        }

        if (currentTarget != null &&
            IsTargetInRange(currentTarget) &&
            attackTimer <= 0f)
        {
            AttackTarget();
        }
    }

    private void Think()
    {
        FindTarget();

        if (currentTarget == null)
        {
            ReleaseChasePosition();
            ReturnToPost();
            return;
        }

        if (IsTargetInRange(currentTarget))
        {
            ReleaseChasePosition();

            movement.RequestStop();
            return;
        }

        if (Time.time < noChaseUntil)
        {
            ReleaseChasePosition();
            return;
        }

        ChaseTarget();
    }

    private void FindTarget()
    {
        UnitFaction[] allUnits = FindObjectsByType<UnitFaction>();

        int closestDistance = int.MaxValue;
        UnitFaction closestTarget = null;

        foreach (UnitFaction unit in allUnits)
        {
            if (unit == null || unit == unitFaction)
                continue;

            if (!unitFaction.IsEnemy(unit))
                continue;

            UnitCombatStats otherStats = unit.GetComponent<UnitCombatStats>();

            if (otherStats == null || otherStats.IsDead)
                continue;

            UnitGridController targetGrid =
                unit.GetComponent<UnitGridController>();

            if (targetGrid == null)
                continue;

            int distance = GetGridDistance(
                gridController.CurrentCell,
                targetGrid.CurrentCell
            );

            if (distance > combatStats.DetectionRange)
                continue;

            if (hasGuardPost && leashRange > 0 &&
                GetGridDistance(guardPost, targetGrid.CurrentCell) > leashRange)
                continue;

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestTarget = unit;
            }
        }

        currentTarget = closestTarget;
    }

    private void ChaseTarget()
    {
        UnitGridController targetGrid =
            currentTarget.GetComponent<UnitGridController>();

        if (targetGrid == null)
            return;

        Vector3Int enemyCell = targetGrid.CurrentCell;

        if (movement.IsMoving &&
            hasChasePosition &&
            GetGridDistance(chasePosition, enemyCell) <= combatStats.AttackRange)
            return;

        ReleaseChasePosition();

        if (!attackPositionFinder.FindAndReserveAttackPosition(
            gridController.CurrentCell,
            enemyCell,
            combatStats.AttackRange,
            gameObject,
            out Vector3Int position))
            return;

        chasePosition = position;
        hasChasePosition = true;

        movement.MoveTo(position);

        occupancyManager.ReserveAttackPosition(gameObject, position);
    }

    private void ReturnToPost()
    {
        if (!returnToPostAfterFight || !hasGuardPost)
            return;

        if (movement.IsMoving)
            return;

        if (gridController.CurrentCell == guardPost)
            return;

        movement.MoveTo(guardPost);
    }

    private void ClearTarget()
    {
        currentTarget = null;
        ReleaseChasePosition();
    }

    private void ReleaseChasePosition()
    {
        if (!hasChasePosition)
            return;

        if (attackPositionFinder != null)
            attackPositionFinder.ReleaseAttackPosition(chasePosition, gameObject);

        hasChasePosition = false;
    }

    private bool IsTargetInRange(UnitFaction target)
    {
        if (target == null)
            return false;

        UnitGridController targetGrid =
            target.GetComponent<UnitGridController>();

        if (targetGrid == null)
            return false;

        int distance = GetGridDistance(
            gridController.CurrentCell,
            targetGrid.CurrentCell
        );

        return distance <= combatStats.AttackRange;
    }

    private int GetGridDistance(Vector3Int a, Vector3Int b)
    {
        return Mathf.Abs(a.x - b.x) +
               Mathf.Abs(a.y - b.y);
    }

    private void AttackTarget()
    {
        if (currentTarget == null)
            return;

        UnitCombatStats targetStats =
            currentTarget.GetComponent<UnitCombatStats>();

        if (targetStats == null || targetStats.IsDead)
            return;

        FaceTarget();

        if (animationController != null)
            animationController.PlayAttack();

        targetStats.TakeDamage(combatStats.AttackDamage, gameObject);

        attackTimer = combatStats.AttackCooldown;

        Debug.Log(name + " attacked " + currentTarget.name);
    }

    private void FaceTarget()
    {
        if (animationController == null || currentTarget == null)
            return;

        UnitGridController targetGrid =
            currentTarget.GetComponent<UnitGridController>();

        if (targetGrid == null)
            return;

        Vector3Int difference =
            targetGrid.CurrentCell - gridController.CurrentCell;

        int x = 0;
        int y = 0;

        if (Mathf.Abs(difference.x) >= Mathf.Abs(difference.y))
            x = difference.x >= 0 ? 1 : -1;
        else
            y = difference.y >= 0 ? 1 : -1;

        animationController.SetDirection(x, y);
    }

    private bool HasReferences()
    {
        return unitFaction != null &&
               combatStats != null &&
               gridController != null &&
               movement != null &&
               occupancyManager != null &&
               attackPositionFinder != null;
    }
}