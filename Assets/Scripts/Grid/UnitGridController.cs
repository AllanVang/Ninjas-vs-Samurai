using UnityEngine;

public class UnitGridController : MonoBehaviour
{
    [Header("References (found automatically if left empty)")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private UnitOccupancyManager occupancyManager;

    private Vector3Int currentCell;
    private bool isRegistered;

    public Vector3Int CurrentCell => currentCell;

    private void Awake()
    {
        if (gridManager == null)
            gridManager = FindAnyObjectByType<GridManager>();

        if (occupancyManager == null)
            occupancyManager = FindAnyObjectByType<UnitOccupancyManager>();
    }

    private void Start()
    {
        if (gridManager == null || occupancyManager == null)
        {
            Debug.LogError(name + ": Missing grid references!");
            enabled = false;
            return;
        }

        currentCell = gridManager.WorldToCell(transform.position);

        isRegistered = occupancyManager.RegisterUnit(
            gameObject,
            currentCell
        );

        if (!isRegistered)
        {
            Debug.LogError(name + ": Could not register grid position!");
            enabled = false;
            return;
        }

        Debug.Log(name + " registered at " + currentCell);
    }

    public bool TryReserveCell(Vector3Int cell)
    {
        if (!isRegistered)
            return false;

        if (!gridManager.IsWalkable(cell))
            return false;

        return occupancyManager.ReserveCell(gameObject, cell);
    }

    public bool CompleteMove(Vector3Int newCell)
    {
        if (!isRegistered)
            return false;

        Vector3Int previousCell = currentCell;

        if (!occupancyManager.MoveUnit(
            gameObject,
            previousCell,
            newCell))
        {
            return false;
        }

        currentCell = newCell;

        return true;
    }

    public void CancelReservation(Vector3Int cell)
    {
        if (occupancyManager != null)
        {
            occupancyManager.ReleaseReservation(
                gameObject,
                cell
            );
        }
    }

    public void ReleaseGridPosition()
    {
        if (!isRegistered || occupancyManager == null)
            return;

        occupancyManager.UnregisterUnit(gameObject, currentCell);
        isRegistered = false;
    }

    private void OnDestroy()
    {
        if (isRegistered && occupancyManager != null)
        {
            occupancyManager.UnregisterUnit(
                gameObject,
                currentCell
            );
        }
    }
}