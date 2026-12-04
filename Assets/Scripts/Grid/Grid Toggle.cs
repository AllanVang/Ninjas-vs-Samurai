
using UnityEngine;
using UnityEngine.InputSystem;

public class GridToggle : MonoBehaviour
{
    public GameObject gridOverlay;

    void Update()//hide/unhide grid if "g" is pressed on keygboard
    {
        if (Keyboard.current != null &&
            Keyboard.current.gKey.wasPressedThisFrame)
        {
            gridOverlay.SetActive(!gridOverlay.activeSelf);
        }
    }
}
