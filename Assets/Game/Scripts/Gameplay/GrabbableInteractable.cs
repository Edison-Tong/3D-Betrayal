using UnityEngine;

/// <summary>
/// A small object the player can pick up and carry in front of the camera.
/// Tap E to grab; while held, E drops it and F (stow key, handled by the Interactor)
/// puts it into the inventory — but only if <see cref="inventoryItemName"/> is set.
/// </summary>
public class GrabbableInteractable : MonoBehaviour, IInteractable
{
    [Tooltip("Name shown in the pickup prompt. Falls back to the GameObject name if empty.")]
    [SerializeField] private string displayName = "";
    [Tooltip("If set, the player can stow this into the inventory while holding it. Leave empty for carry-only props.")]
    [SerializeField] private string inventoryItemName = "";
    [Tooltip("How snappily the held object follows the hold point.")]
    [SerializeField] private float followLerp = 15f;

    private Rigidbody rb;
    private Collider[] cols;
    private Transform holdAnchor;
    private bool held;
    private bool prevGravity;
    private bool prevKinematic;

    public bool IsHeld => held;
    public bool Storable => !string.IsNullOrEmpty(inventoryItemName);
    private string Label => string.IsNullOrEmpty(displayName) ? name : displayName;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        cols = GetComponentsInChildren<Collider>();
    }

    // Grab is initiated by the Interactor (it owns the "am I already carrying something" state).
    public void Interact() { }

    public string GetInteractionPrompt() => $"Press E to Pick Up {Label}";

    public void Grab(Transform anchor)
    {
        holdAnchor = anchor;
        held = true;
        if (rb != null)
        {
            prevGravity = rb.useGravity;
            prevKinematic = rb.isKinematic;
            rb.useGravity = false;
            rb.isKinematic = true;
        }
        SetColliders(false); // so it can't hit the player or block the interact ray while carried
    }

    public void Drop()
    {
        held = false;
        holdAnchor = null;
        SetColliders(true);
        if (rb != null)
        {
            rb.useGravity = prevGravity;
            rb.isKinematic = prevKinematic;
        }
    }

    /// <summary>Stow into inventory. Returns true if it was consumed (object deactivated).</summary>
    public bool TryStore(Inventory inventory)
    {
        if (!Storable || inventory == null) return false;

        inventory.AddItem(inventoryItemName);
        if (GameManager.Instance != null)
            GameManager.Instance.RegisterItemCollected(inventoryItemName);

        held = false;
        gameObject.SetActive(false);
        return true;
    }

    private void SetColliders(bool enabled)
    {
        if (cols == null) return;
        foreach (Collider c in cols)
            if (c != null) c.enabled = enabled;
    }

    private void Update()
    {
        if (!held || holdAnchor == null) return;
        transform.position = Vector3.Lerp(transform.position, holdAnchor.position, followLerp * Time.deltaTime);
        transform.rotation = Quaternion.Slerp(transform.rotation, holdAnchor.rotation, followLerp * Time.deltaTime);
    }
}
