
using UnityEngine;
using UnityEngine.Tilemaps;

public class GridManager : MonoBehaviour
{
    [Header("Tilemap References")]
    [SerializeField] private Tilemap groundTilemap;
    [SerializeField] private Tilemap collisionTilemap;

    // Convert world position into grid coordinates
    public Vector3Int WorldToCell(Vector3 worldPosition)
    {
        return groundTilemap.WorldToCell(worldPosition);
    }

    // Convert grid coordinates into world position
    public Vector3 CellToWorld(Vector3Int cellPosition)
    {
        return groundTilemap.GetCellCenterWorld(cellPosition);
    }

    // Check whether a tile can be walked on
    public bool IsWalkable(Vector3Int cellPosition)
    {
        if (!groundTilemap.HasTile(cellPosition))
            return false;

        Vector3 worldPosition = groundTilemap.GetCellCenterWorld(cellPosition);
        Vector3Int collisionCell = collisionTilemap.WorldToCell(worldPosition);

        if (collisionTilemap.HasTile(collisionCell))
            return false;

        return true;
    }

    // Check whether a tile exists on the ground.
    public bool HasGround(Vector3Int cellPosition)
    {
        return groundTilemap.HasTile(cellPosition);
    }
}


