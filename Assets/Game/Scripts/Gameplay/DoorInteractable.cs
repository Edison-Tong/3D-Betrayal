using UnityEngine;

public class DoorInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private string requiredItemName = "Key";
    [SerializeField] private bool isLocked = true;
    [SerializeField] private Transform doorHinge;
    [SerializeField] private Vector3 openRotation = new Vector3(0f, 90f, 0f);

    private bool isOpen = false;

    public void Interact()
    {
        if (isOpen)
            return;

        Inventory inventory = FindFirstObjectByType<Inventory>();
        if (inventory == null)
            return;

        if (isLocked)
        {
            if (inventory.HasItem(requiredItemName))
            {
                inventory.RemoveItem(requiredItemName);
                isLocked = false;
                Debug.Log("Door unlocked using: " + requiredItemName);
                OpenDoor();
            }
            else
            {
                Debug.Log("Door is locked. Need: " + requiredItemName);
            }
        }
        else
        {
            OpenDoor();
        }
    }

    public string GetInteractionPrompt()
    {
        if (isOpen)
            return "";

        Inventory inventory = FindFirstObjectByType<Inventory>();

        if (isLocked)
        {
            if (inventory != null && inventory.HasItem(requiredItemName))
                return $"Press E to Unlock Door ({requiredItemName})";

            return $"Door locked - requires {requiredItemName}";
        }

        return "Press E to Open Door";
    }

    private void OpenDoor()
    {
        isOpen = true;

        if (doorHinge != null)
        {
            doorHinge.localRotation = Quaternion.Euler(openRotation);
        }

        Debug.Log("Door opened");
    }
}