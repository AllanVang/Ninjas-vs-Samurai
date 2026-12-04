
using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class MoveByClick : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 3f;

    [Header("References")]
    public GridPathfinder pathfinder;
    public GameObject selectionHighlight;

    private Rigidbody2D rb;
    private Coroutine movementCoroutine;

    public bool IsMoving { get; private set; }

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();

        if (selectionHighlight != null)
            selectionHighlight.SetActive(false);
    }

    public void Select(bool selected)
    {
        if (selectionHighlight != null)
            selectionHighlight.SetActive(selected);
    }

    public void MoveTo(Vector3 destination)
    {
        // Don't interrupt movement.
        if (IsMoving)
            return;

        List<Vector3> path = pathfinder.FindPath(
            transform.position,
            destination,
            transform
        );

        if (path == null || path.Count == 0)
        {
            Debug.Log("No valid path!");
            return;
        }

        movementCoroutine = StartCoroutine(FollowPath(path));
    }

    IEnumerator FollowPath(List<Vector3> path)
    {
        IsMoving = true;

        foreach (Vector3 waypoint in path)
        {
            Vector2 target = new Vector2(
                waypoint.x,
                waypoint.y
            );

            while (Vector2.Distance(rb.position, target) > 0.02f)
            {
                Vector2 nextPosition = Vector2.MoveTowards(
                    rb.position,
                    target,
                    moveSpeed * Time.fixedDeltaTime
                );

                rb.MovePosition(nextPosition);

                yield return new WaitForFixedUpdate();
            }

            rb.MovePosition(target);

            yield return new WaitForFixedUpdate();
        }

        IsMoving = false;
        movementCoroutine = null;
    }
}
