using UnityEngine;
using UnityEngine.InputSystem;

public class Interactor : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float interactDistance = 3f;
    [SerializeField] private InteractionPromptUI promptUI;

    private PickupItem currentPickup;

    private void Update()
    {
        UpdateCurrentTarget();
        UpdatePrompt();

        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            Debug.Log("Interact pressed");
            TryInteract();
        }
    }

    private void UpdateCurrentTarget()
    {
        currentPickup = null;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance))
        {
            currentPickup = hit.collider.GetComponent<PickupItem>();
        }
    }

    private void UpdatePrompt()
    {
        if (promptUI == null)
            return;

        if (currentPickup != null)
        {
            promptUI.Show($"Press {GetInteractBindingText()} to Pick Up");
        }
        else
        {
            promptUI.Hide();
        }
    }

    private void TryInteract()
    {
        if (currentPickup != null)
        {
            Debug.Log("PickupItem found");
            currentPickup.Interact();
        }
        else
        {
            Debug.Log("No interactable target");
        }
    }

    private string GetInteractBindingText()
    {
        if (Gamepad.current != null)
            return "A";

        return "E";
    }
}