using UnityEngine;

public class PickupItem : MonoBehaviour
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
}