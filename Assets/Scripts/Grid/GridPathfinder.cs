
using UnityEngine;
using System.Collections.Generic;

public class GridPathfinder : MonoBehaviour
{
    [Header("Grid Settings")]
    public Grid grid;

    public Vector2Int minCell = new Vector2Int(0, 0);
    public int width = 30;
    public int height = 30;

    [Header("Collision Settings")]
    public LayerMask blockingLayers;
    public float checkRadius = 0.2f;

    // Four directions only. No diagonal movement.
    private readonly Vector2Int[] directions =
    {
        Vector2Int.up,
        Vector2Int.down,
        Vector2Int.left,
        Vector2Int.right
    };

    public List<Vector3> FindPath(
        Vector3 startWorld,
        Vector3 targetWorld,
        Transform mover)
    {
        Vector3Int start3 = grid.WorldToCell(startWorld);
        Vector3Int target3 = grid.WorldToCell(targetWorld);

        Vector2Int start = new Vector2Int(start3.x, start3.y);
        Vector2Int target = new Vector2Int(target3.x, target3.y);

        if (!IsInsideGrid(target))
            return null;

        if (!IsWalkable(target, mover))
            return null;

        List<Vector2Int> open = new List<Vector2Int>();

        HashSet<Vector2Int> closed = new HashSet<Vector2Int>();

        Dictionary<Vector2Int, Vector2Int> cameFrom =
            new Dictionary<Vector2Int, Vector2Int>();

        Dictionary<Vector2Int, int> gCost =
            new Dictionary<Vector2Int, int>();

        open.Add(start);
        gCost[start] = 0;

        while (open.Count > 0)
        {
            Vector2Int current = open[0];

            // Find the node with the lowest estimated cost.
            foreach (Vector2Int node in open)
            {
                int nodeCost = gCost[node] + Heuristic(node, target);
                int currentCost = gCost[current] + Heuristic(current, target);

                if (nodeCost < currentCost)
                    current = node;
            }

            if (current == target)
            {
                return ReconstructPath(
                    cameFrom, current, start);
            }

            open.Remove(current);
            closed.Add(current);

            foreach (Vector2Int direction in directions)
            {
                Vector2Int neighbor = current + direction;

                if (!IsInsideGrid(neighbor))
                    continue;

                if (closed.Contains(neighbor))
                    continue;

                if (!IsWalkable(neighbor, mover))
                    continue;

                int newCost = gCost[current] + 1;

                if (!gCost.ContainsKey(neighbor) ||
                    newCost < gCost[neighbor])
                {
                    gCost[neighbor] = newCost;
                    cameFrom[neighbor] = current;

                    if (!open.Contains(neighbor))
                        open.Add(neighbor);
                }
            }
        }

        // No valid path exists.
        return null;
    }

    bool IsInsideGrid(Vector2Int cell)
    {
        return cell.x >= minCell.x &&
               cell.y >= minCell.y &&
               cell.x < minCell.x + width &&
               cell.y < minCell.y + height;
    }

    bool IsWalkable(Vector2Int cell, Transform mover)
    {
        Vector3Int cell3 = new Vector3Int(cell.x, cell.y, 0);

        Vector3 worldPosition = grid.GetCellCenterWorld(cell3);

        Collider2D[] hits = Physics2D.OverlapCircleAll(
            worldPosition,
            checkRadius,
            blockingLayers
        );

        foreach (Collider2D hit in hits)
        {
            // Ignore the character calculating its own path.
            if (hit.transform == mover ||
                hit.transform.IsChildOf(mover))
                continue;

            return false;
        }

        return true;
    }

    int Heuristic(Vector2Int a, Vector2Int b)
    {
        // Manhattan distance.
        return Mathf.Abs(a.x - b.x) +
               Mathf.Abs(a.y - b.y);
    }

    List<Vector3> ReconstructPath(
        Dictionary<Vector2Int, Vector2Int> cameFrom,
        Vector2Int current,
        Vector2Int start)
    {
        List<Vector3> path = new List<Vector3>();

        while (current != start)
        {
            Vector3Int cell3 =
                new Vector3Int(current.x, current.y, 0);

            path.Add(grid.GetCellCenterWorld(cell3));

            current = cameFrom[current];
        }

        path.Reverse();

        return path;
    }
}

