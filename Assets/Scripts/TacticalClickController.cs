
using UnityEngine;
using UnityEngine.InputSystem;

public class TacticalClickController : MonoBehaviour
{
    public Camera mainCamera;

    private MoveByClick selectedCharacter;

    void Start()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;
    }

    void Update()
    {
        if (Mouse.current == null)
            return;

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            HandleClick();
        }
    }

    void HandleClick()
    {
        Vector2 mousePosition =
            Mouse.current.position.ReadValue();

        Vector3 worldPosition =
            mainCamera.ScreenToWorldPoint(
                new Vector3(
                    mousePosition.x,
                    mousePosition.y,
                    -mainCamera.transform.position.z
                )
            );

        Collider2D[] hits =
            Physics2D.OverlapPointAll(worldPosition);

        // Check whether we clicked a character.
        foreach (Collider2D hit in hits)
        {
            MoveByClick character =
                hit.GetComponentInParent<MoveByClick>();

            if (character != null)
            {
                SelectCharacter(character);
                return;
            }
        }

        // Otherwise, move the selected character.
        if (selectedCharacter != null &&
            !selectedCharacter.IsMoving)
        {
            selectedCharacter.MoveTo(worldPosition);
        }
    }

    void SelectCharacter(MoveByClick character)
    {
        if (selectedCharacter != null)
        {
            selectedCharacter.Select(false);
        }

        selectedCharacter = character;

        selectedCharacter.Select(true);
    }
}

