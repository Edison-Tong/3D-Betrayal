using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class InventoryUI : MonoBehaviour
{
    [SerializeField] private Inventory playerInventory;
    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private TextMeshProUGUI inventoryText;

    private bool isOpen = false;

    private void Start()
    {
        inventoryPanel.SetActive(false);
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
        {
            ToggleInventory();
        }
    }

    public void ToggleInventory()
    {
        isOpen = !isOpen;
        inventoryPanel.SetActive(isOpen);

        if (isOpen)
        {
            RefreshDisplay();
        }
    }

    public void RefreshDisplay()
    {
        if (playerInventory == null || inventoryText == null)
            return;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("Inventory:");

        if (playerInventory.Items.Count == 0)
        {
            sb.AppendLine("- Empty");
        }
        else
        {
            foreach (string item in playerInventory.Items)
            {
                sb.AppendLine("- " + item);
            }
        }

        inventoryText.text = sb.ToString();
    }
}