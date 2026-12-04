
using UnityEngine;
using UnityEngine.InputSystem;

public class UnitSelectionManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera mainCamera;

    [Header("Selection")]
    [SerializeField] private LayerMask unitLayer;

    private GameObject selectedUnit;
    private SpriteRenderer selectedRenderer;
    private Color originalColor;

    public GameObject SelectedUnit => selectedUnit;

    private void Awake()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;
    }

    private void Update()
    {
        if (Mouse.current == null || mainCamera == null)
            return;

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            SelectUnitUnderMouse();
        }
    }

    private void SelectUnitUnderMouse()
    {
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
            Vector2.zero,
            0f,
            unitLayer
        );

        if (hit.collider == null)
            return;

        GameObject clickedUnit = hit.collider.gameObject;

        if (clickedUnit.GetComponent<UnitGridController>() == null)
            return;

        SelectUnit(clickedUnit);
    }

    private void SelectUnit(GameObject unit)
    {
        DeselectUnit();

        selectedUnit = unit;

        selectedRenderer = unit.GetComponent<SpriteRenderer>();

        if (selectedRenderer != null)
        {
            originalColor = selectedRenderer.color;
            selectedRenderer.color = Color.green;
        }

        Debug.Log("Selected unit: " + unit.name);
    }

    private void DeselectUnit()
    {
        if (selectedRenderer != null)
        {
            selectedRenderer.color = originalColor;
        }

        selectedUnit = null;
        selectedRenderer = null;
    }
}
