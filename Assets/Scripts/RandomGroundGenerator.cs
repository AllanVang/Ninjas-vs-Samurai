
using UnityEngine;
using UnityEngine.Tilemaps;

public class RandomGroundGenerator : MonoBehaviour
{
    [Header("References")]
    public Tilemap groundTilemap;
    public TileBase[] groundTiles;

    [Header("Generation Settings")]
    public int width = 50;
    public int height = 50;
    public int seed = 0;

    [ContextMenu("Generate Ground")]
    public void GenerateGround()
    {
        groundTilemap.ClearAllTiles();

        Random.InitState(seed);

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                TileBase randomTile = groundTiles[
                    Random.Range(0, groundTiles.Length)
                ];

                groundTilemap.SetTile(
                    new Vector3Int(x, y, 0),
                    randomTile
                );
            }
        }
    }
}
