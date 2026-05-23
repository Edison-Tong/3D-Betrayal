using UnityEngine;
using UnityEngine.InputSystem;

public class Interactor : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float interactDistance = 3f;
    [SerializeField] private InteractionPromptUI promptUI;

    private IInteractable currentInteractable;

    private void Update()
    {
        UpdateCurrentTarget();
        UpdatePrompt();

        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            if (currentInteractable != null)
            {
                currentInteractable.Interact();
                UpdatePrompt();
            }
        }
    }

    private void UpdateCurrentTarget()
    {
        currentInteractable = null;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance))
        {
            currentInteractable = hit.collider.GetComponentInParent<IInteractable>();
        }
    }

    private void UpdatePrompt()
    {
        if (promptUI == null)
            return;

        if (currentInteractable != null)
        {
            string prompt = currentInteractable.GetInteractionPrompt();

            if (string.IsNullOrEmpty(prompt))
                promptUI.Hide();
            else
                promptUI.Show(prompt);
        }
        else
        {
            promptUI.Hide();
        }
    }
}