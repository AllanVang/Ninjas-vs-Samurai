
using UnityEngine;
using System.Collections.Generic;

public class AttackPositionFinder : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private AStarPathfinder pathfinder;
    [SerializeField] private UnitOccupancyManager occupancyManager;

    public bool FindAndReserveAttackPosition(
        Vector3Int startCell,
        Vector3Int enemyCell,
        int attackRange,
        GameObject requestingUnit,
        out Vector3Int selectedPosition)
    {
        selectedPosition = startCell;

        if (gridManager == null ||
            pathfinder == null ||
            occupancyManager == null)
        {
            Debug.LogError(
                "AttackPositionFinder: Missing references!"
            );

            return false;
        }

        List<Vector3Int> positions = new List<Vector3Int>();

        // Find all possible positions within attack range.
        for (int x = -attackRange; x <= attackRange; x++)
        {
            for (int y = -attackRange; y <= attackRange; y++)
            {
                int distance = Mathf.Abs(x) + Mathf.Abs(y);

                if (distance == 0 || distance > attackRange)
                    continue;

                Vector3Int cell = enemyCell +
                    new Vector3Int(x, y, 0);

                if (!gridManager.IsWalkable(cell))
                    continue;

                if (occupancyManager.IsOccupied(
                    cell, requestingUnit))
                    continue;

                if (occupancyManager.IsReserved(
                    cell, requestingUnit))
                    continue;

                if (occupancyManager.IsAttackPositionReserved(
                    cell, requestingUnit))
                    continue;

                positions.Add(cell);
            }
        }

        List<Vector3Int> bestPath = null;
        Vector3Int bestPosition = startCell;

        // Find the shortest reachable attack position.
        foreach (Vector3Int position in positions)
        {
            List<Vector3Int> path = pathfinder.FindPath(
                startCell,
                position,
                requestingUnit
            );

            if (path == null || path.Count <= 1)
                continue;

            if (bestPath == null ||
                path.Count < bestPath.Count)
            {
                bestPath = path;
                bestPosition = position;
            }
        }

        if (bestPath == null)
        {
            Debug.Log(
                requestingUnit.name +
                ": No available attack position!"
            );

            return false;
        }

        // Reserve the chosen attack position.
        if (!occupancyManager.ReserveAttackPosition(
            requestingUnit,
            bestPosition))
        {
            Debug.Log(
                requestingUnit.name +
                ": Attack position was already claimed!"
            );

            return false;
        }

        selectedPosition = bestPosition;

        Debug.Log(
            requestingUnit.name +
            " reserved attack position: " +
            selectedPosition
        );

        return true;
    }

    // Release an attack position when no longer needed.
    public void ReleaseAttackPosition(
        Vector3Int position,
        GameObject requestingUnit)
    {
        if (occupancyManager == null)
            return;

        occupancyManager.ReleaseAttackPosition(
            requestingUnit,
            position
        );
    }
}
