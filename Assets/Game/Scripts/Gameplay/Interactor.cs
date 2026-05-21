using UnityEngine;
using UnityEngine.InputSystem;

public class Interactor : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float interactDistance = 3f;

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            Debug.Log("Interact pressed");
            TryInteract();
        }
    }

    private void TryInteract()
    {
        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance))
        {
            Debug.Log("Ray hit: " + hit.collider.gameObject.name);

            PickupItem pickup = hit.collider.GetComponent<PickupItem>();

            if (pickup != null)
            {
                Debug.Log("PickupItem found");
                pickup.Interact();
            }
            else
            {
                Debug.Log("Hit object has no PickupItem");
            }
        }
        else
        {
            Debug.Log("Ray hit nothing");
        }
    }
}