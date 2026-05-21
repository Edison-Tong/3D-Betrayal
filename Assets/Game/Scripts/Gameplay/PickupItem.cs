using UnityEngine;

public class PickupItem : MonoBehaviour
{
    [SerializeField] private string itemName = "Test Item";

    public void Interact()
    {
        Debug.Log("Picked up: " + itemName);
        gameObject.SetActive(false);
    }

}