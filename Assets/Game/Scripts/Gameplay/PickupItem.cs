using UnityEngine;

public class PickupItem : MonoBehaviour, IInteractable
{
    [SerializeField] private string itemName = "Test Item";

    public void Interact()
    {
        Debug.Log("Picked up: " + itemName);

        Inventory inventory = FindFirstObjectByType<Inventory>();
        if (inventory != null)
        {
            inventory.AddItem(itemName);
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.RegisterItemCollected(itemName);
        }

        gameObject.SetActive(false);
    }

    public string GetInteractionPrompt()
    {
        return $"Press E to Pick Up {itemName}";
    }
}