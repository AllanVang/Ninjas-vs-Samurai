using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class DestinationClickManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private GridManager gridManager;
    [SerializeField] private UnitSelectionManager selectionManager;
    [SerializeField] private AStarPathfinder pathfinder;
    [SerializeField] private UnitOccupancyManager occupancyManager;

    private void Awake()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;
    }

    private void Update()
    {
        if (Mouse.current == null || mainCamera == null)
            return;

        if (!Mouse.current.leftButton.wasPressedThisFrame)
            return;

        if (selectionManager == null)
        {
            Debug.LogError("SelectionManager is missing!");
            return;
        }

        if (selectionManager.SelectedUnit == null)
            return;

        HandleDestinationClick();
    }

    private void IssueMove(GameObject unit, UnitMovement movement, Vector3Int cell)
    {
        UnitCombatController combat = unit.GetComponent<UnitCombatController>();

        if (combat != null)
            combat.IssueMoveOrder(cell);
        else
            movement.MoveTo(cell);
    }

    private void HandleDestinationClick()
    {
        if (gridManager == null ||
            pathfinder == null ||
            occupancyManager == null)
        {
            Debug.LogError("A Grid, Pathfinding or Occupancy reference is missing!");
            return;
        }

        Vector2 mousePosition = Mouse.current.position.ReadValue();

        Vector3 worldPosition = mainCamera.ScreenToWorldPoint(
            new Vector3(
                mousePosition.x,
                mousePosition.y,
                -mainCamera.transform.position.z
            )
        );

        RaycastHit2D hit = Physics2D.Raycast(
            worldPosition,
            Vector2.zero
        );

        GameObject selectedUnit = selectionManager.SelectedUnit;

        UnitGridController gridController =
            selectedUnit.GetComponent<UnitGridController>();

        UnitMovement movement =
            selectedUnit.GetComponent<UnitMovement>();

        if (gridController == null || movement == null)
        {
            Debug.LogError("Selected unit is missing UnitGridController or UnitMovement!");
            return;
        }

        if (hit.collider != null)
        {
            UnitGridController clickedUnit =
                hit.collider.GetComponentInParent<UnitGridController>();

            if (clickedUnit != null)
            {
                if (clickedUnit.gameObject == selectedUnit)
                    return;

                MoveAdjacentToUnit(
                    gridController,
                    movement,
                    clickedUnit
                );

                return;
            }
        }

        Vector3Int targetCell =
            gridManager.WorldToCell(worldPosition);

        if (!gridManager.IsWalkable(targetCell))
            return;

        if (occupancyManager.IsOccupied(targetCell, selectedUnit))
            return;

        List<Vector3Int> path = pathfinder.FindPath(
            gridController.CurrentCell,
            targetCell,
            selectedUnit
        );

        if (path != null && path.Count > 1)
            IssueMove(selectedUnit, movement, targetCell);
        else
            Debug.Log("Move order ignored: no path to " + targetCell);
    }

    private void MoveAdjacentToUnit(
        UnitGridController gridController,
        UnitMovement movement,
        UnitGridController targetUnit)
    {
        if (targetUnit == null)
            return;

        Vector3Int enemyCell = targetUnit.CurrentCell;

        Vector3Int[] directions =
        {
            Vector3Int.up,
            Vector3Int.down,
            Vector3Int.left,
            Vector3Int.right
        };

        Vector3Int bestCell = Vector3Int.zero;
        int shortestDistance = int.MaxValue;
        bool foundPath = false;

        foreach (Vector3Int direction in directions)
        {
            Vector3Int candidate = enemyCell + direction;

            if (!gridManager.IsWalkable(candidate))
                continue;

            if (occupancyManager.IsOccupied(
                candidate,
                gridController.gameObject))
                continue;

            List<Vector3Int> path = pathfinder.FindPath(
                gridController.CurrentCell,
                candidate,
                gridController.gameObject
            );

            if (path == null || path.Count <= 1)
                continue;

            if (path.Count < shortestDistance)
            {
                shortestDistance = path.Count;
                bestCell = candidate;
                foundPath = true;
            }
        }

        if (foundPath)
        {
            IssueMove(gridController.gameObject, movement, bestCell);
            Debug.Log("Moving into attack position near " + targetUnit.name);
        }
        else
        {
            Debug.Log("Cannot reach an attack position.");
        }
    }
}