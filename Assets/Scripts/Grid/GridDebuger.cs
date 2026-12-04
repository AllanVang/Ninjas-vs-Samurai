
using UnityEngine;
using UnityEngine.InputSystem;

public class GridDebugger : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private Camera mainCamera;

    private Vector3Int lastCell;

    void Awake()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;
    }

    void Update()
    {
        if (gridManager == null || mainCamera == null)
            return;

        if (Mouse.current == null)
            return;

        Vector2 mousePosition = Mouse.current.position.ReadValue();

        Vector3 worldPosition = mainCamera.ScreenToWorldPoint(
            new Vector3(
                mousePosition.x,
                mousePosition.y,
                -mainCamera.transform.position.z
            )
        );

        Vector3Int cell = gridManager.WorldToCell(worldPosition);

        if (cell != lastCell)
        {
            lastCell = cell;

            Debug.Log(
                "Tile: " + cell +
                " | Walkable: " + gridManager.IsWalkable(cell)
            );
        }
    }
}
