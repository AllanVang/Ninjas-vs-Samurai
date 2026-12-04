using UnityEngine;
using System.Collections.Generic;

public class AStarPathfinder : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private UnitOccupancyManager occupancyManager;

    private readonly Vector3Int[] directions =
    {
        Vector3Int.up,
        Vector3Int.down,
        Vector3Int.left,
        Vector3Int.right
    };

    private int GetDistance(Vector3Int a, Vector3Int b)
    {
        return Mathf.Abs(a.x - b.x) +
               Mathf.Abs(a.y - b.y);
    }

    public List<Vector3Int> FindPath(
        Vector3Int start,
        Vector3Int target,
        GameObject requestingUnit = null)
    {
        if (gridManager == null)
        {
            Debug.LogError("GridManager is not assigned!");
            return new List<Vector3Int>();
        }

        if (!gridManager.IsWalkable(start) ||
            !gridManager.IsWalkable(target))
        {
            Debug.LogWarning("Start or destination is not walkable!");
            return new List<Vector3Int>();
        }

        if (occupancyManager != null &&
            occupancyManager.IsOccupied(target, requestingUnit))
        {
            return new List<Vector3Int>();
        }

        List<Vector3Int> openSet = new List<Vector3Int>();
        HashSet<Vector3Int> closedSet = new HashSet<Vector3Int>();

        Dictionary<Vector3Int, Vector3Int> cameFrom =
            new Dictionary<Vector3Int, Vector3Int>();

        Dictionary<Vector3Int, int> gScore =
            new Dictionary<Vector3Int, int>();

        openSet.Add(start);
        gScore[start] = 0;

        while (openSet.Count > 0)
        {
            Vector3Int current = openSet[0];

            foreach (Vector3Int cell in openSet)
            {
                int currentF = gScore[current] +
                               GetDistance(current, target);

                int cellF = gScore[cell] +
                            GetDistance(cell, target);

                if (cellF < currentF)
                    current = cell;
            }

            if (current == target)
                return ReconstructPath(cameFrom, current);

            openSet.Remove(current);
            closedSet.Add(current);

            foreach (Vector3Int direction in directions)
            {
                Vector3Int neighbor = current + direction;

                if (!gridManager.IsWalkable(neighbor))
                    continue;

                if (occupancyManager != null)
                {
                    if (occupancyManager.IsOccupied(neighbor, requestingUnit))
                        continue;

                    if (occupancyManager.IsReserved(neighbor, requestingUnit))
                        continue;
                }

                if (closedSet.Contains(neighbor))
                    continue;

                int tentativeGScore = gScore[current] + 1;

                if (!gScore.ContainsKey(neighbor) ||
                    tentativeGScore < gScore[neighbor])
                {
                    cameFrom[neighbor] = current;
                    gScore[neighbor] = tentativeGScore;

                    if (!openSet.Contains(neighbor))
                        openSet.Add(neighbor);
                }
            }
        }

        return new List<Vector3Int>();
    }

    private List<Vector3Int> ReconstructPath(
        Dictionary<Vector3Int, Vector3Int> cameFrom,
        Vector3Int current)
    {
        List<Vector3Int> path = new List<Vector3Int>();

        path.Add(current);

        while (cameFrom.ContainsKey(current))
        {
            current = cameFrom[current];
            path.Add(current);
        }

        path.Reverse();

        return path;
    }
}