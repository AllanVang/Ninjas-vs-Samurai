using UnityEngine;

[ExecuteAlways]
public class SnapToGrid : MonoBehaviour
{
    [SerializeField] private Vector2 cellSize = Vector2.one;

    private void Update()
    {
        if (Application.isPlaying)
            return;

        if (cellSize.x <= 0f || cellSize.y <= 0f)
            return;

        Vector3 position = transform.position;

        Vector3 snapped = new Vector3(
            Mathf.Round(position.x / cellSize.x) * cellSize.x,
            Mathf.Round(position.y / cellSize.y) * cellSize.y,
            position.z
        );

        if (snapped != position)
            transform.position = snapped;
    }
}
