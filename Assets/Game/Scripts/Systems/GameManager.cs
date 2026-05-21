using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    [SerializeField] private int totalItemsToCollect = 3;

    private int collectedItems = 0;

    private void Awake()
    {

        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void RegisterItemCollected(string itemName)
    {
        collectedItems++;
        Debug.Log($"Collected: {itemName} | Total Items: {collectedItems}/{totalItemsToCollect}");

        if (collectedItems >= totalItemsToCollect)
        {
            Debug.Log("All items collected!");
        }
    }
}