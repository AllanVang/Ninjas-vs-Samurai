using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class UnitMovement : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private AStarPathfinder pathfinder;
    [SerializeField] private UnitGridController gridController;
    [SerializeField] private UnitOccupancyManager occupancyManager;
    [SerializeField] private UnitAnimationController animationController;

    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float arrivalThreshold = 0.01f;
    [SerializeField] private int maxRepathAttempts = 10;
    [Tooltip("Seconds to wait before looking for a new path after being blocked.")]
    [SerializeField] private float repathDelay = 0.3f;

    private bool isMoving;
    private bool stopRequested;
    private Coroutine movementCoroutine;
    private Vector3Int currentDestination;

    public bool IsMoving => isMoving;
    public float MoveSpeed => moveSpeed;
    public Vector3Int CurrentDestination => currentDestination;

    private void Awake()
    {
        if (animationController == null)
            animationController = GetComponent<UnitAnimationController>();

        if (gridManager == null)
            gridManager = FindAnyObjectByType<GridManager>();

        if (pathfinder == null)
            pathfinder = FindAnyObjectByType<AStarPathfinder>();

        if (gridController == null)
            gridController = GetComponent<UnitGridController>();

        if (occupancyManager == null)
            occupancyManager = FindAnyObjectByType<UnitOccupancyManager>();

        if (gridManager == null)
            Debug.LogError(name + ": GridManager missing!");

        if (pathfinder == null)
            Debug.LogError(name + ": Pathfinder missing!");

        if (gridController == null)
            Debug.LogError(name + ": GridController missing!");

        if (occupancyManager == null)
            Debug.LogError(name + ": OccupancyManager missing!");

        if (animationController == null)
            Debug.LogError(name + ": UnitAnimationController missing!");
    }

    public void MoveTo(Vector3Int targetCell)
    {
        if (gridManager == null ||
            pathfinder == null ||
            gridController == null ||
            occupancyManager == null)
            return;

        if (!gridManager.IsWalkable(targetCell))
            return;

        if (occupancyManager.IsOccupied(targetCell, gameObject))
            return;

        StopMovement();

        stopRequested = false;
        currentDestination = targetCell;

        movementCoroutine = StartCoroutine(
            FollowPath(targetCell)
        );
    }

    public void StopMovement()
    {
        if (movementCoroutine != null)
        {
            StopCoroutine(movementCoroutine);
            movementCoroutine = null;
        }

        if (occupancyManager != null)
            occupancyManager.ReleaseAllReservations(gameObject);

        isMoving = false;
        stopRequested = false;

        if (animationController != null)
            animationController.SetMoving(false);
    }

    public void RequestStop()
    {
        if (isMoving)
            stopRequested = true;
    }

    private IEnumerator FollowPath(Vector3Int destination)
    {
        isMoving = true;

        if (animationController != null)
            animationController.SetMoving(true);

        int attempts = 0;

        while (attempts < maxRepathAttempts)
        {
            Vector3Int currentCell = gridController.CurrentCell;

            if (currentCell == destination)
                break;

            List<Vector3Int> path = pathfinder.FindPath(
                currentCell,
                destination,
                gameObject
            );

            if (path == null || path.Count <= 1)
            {
                attempts++;
                yield return new WaitForSeconds(repathDelay);
                continue;
            }

            bool pathBlocked = false;

            for (int i = 1; i < path.Count; i++)
            {
                Vector3Int nextCell = path[i];

                if (!gridManager.IsWalkable(nextCell))
                {
                    pathBlocked = true;
                    break;
                }

                if (!gridController.TryReserveCell(nextCell))
                {
                    pathBlocked = true;
                    break;
                }

                Vector3Int direction = nextCell - gridController.CurrentCell;

                if (animationController != null)
                {
                    animationController.SetDirection(
                        direction.x,
                        direction.y
                    );
                }

                Vector3 targetPosition =
                    gridManager.CellToWorld(nextCell);

                while (Vector3.Distance(
                    transform.position,
                    targetPosition) > arrivalThreshold)
                {
                    if (occupancyManager.IsOccupied(nextCell, gameObject))
                    {
                        gridController.CancelReservation(nextCell);
                        pathBlocked = true;
                        break;
                    }

                    transform.position = Vector3.MoveTowards(
                        transform.position,
                        targetPosition,
                        moveSpeed * Time.deltaTime
                    );

                    yield return null;
                }

                if (pathBlocked)
                    break;

                transform.position = targetPosition;

                if (!gridController.CompleteMove(nextCell))
                {
                    gridController.CancelReservation(nextCell);
                    pathBlocked = true;
                    break;
                }

                if (stopRequested)
                    break;
            }

            if (gridController.CurrentCell == destination)
                break;

            if (pathBlocked)
            {
                attempts++;
                yield return new WaitForSeconds(repathDelay);
            }
            else
            {
                break;
            }
        }

        if (!stopRequested && gridController.CurrentCell != destination)
        {
            Debug.Log(name + ": Could not reach destination.");
        }

        stopRequested = false;
        isMoving = false;
        movementCoroutine = null;

        if (animationController != null)
            animationController.SetMoving(false);
    }
}