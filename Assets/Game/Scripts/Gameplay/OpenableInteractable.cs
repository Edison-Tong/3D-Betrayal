using UnityEngine;

/// <summary>
/// An open/close toggle for doors, chest lids, cabinet doors, drawers, etc.
/// Tap E to toggle. Animates a moving part either by rotating (hinge) or sliding.
/// Can optionally be locked behind an inventory item (generalizes DoorInteractable).
/// Place this on the door/drawer sub-part of a larger object so aiming at that part
/// opens it, while aiming at the body pushes it.
/// </summary>
public class OpenableInteractable : MonoBehaviour, IInteractable
{
    private enum Mode { Rotate, Slide }

    [SerializeField] private Mode mode = Mode.Rotate;
    [Tooltip("The part that moves. Defaults to this transform if left empty.")]
    [SerializeField] private Transform movingPart;
    [Tooltip("Rotate mode: local euler rotation added when open (e.g. 90 on Y for a door).")]
    [SerializeField] private Vector3 openRotation = new Vector3(0f, 90f, 0f);
    [Tooltip("Slide mode: local position offset when open (e.g. a drawer pulling out).")]
    [SerializeField] private Vector3 slideOffset = new Vector3(0f, 0f, 1f);
    [SerializeField] private float speed = 4f;
    [SerializeField] private string displayName = "";

    [Header("Lock (optional)")]
    [SerializeField] private bool locked = false;
    [SerializeField] private string requiredItemName = "Key";
    [SerializeField] private bool consumeKey = true;

    private bool isOpen;
    private float t; // 0 = closed, 1 = open
    private Quaternion closedRot, openRot;
    private Vector3 closedPos, openPos;

    private string Label => string.IsNullOrEmpty(displayName) ? name : displayName;

    private void Awake()
    {
        if (movingPart == null) movingPart = transform;
        closedRot = movingPart.localRotation;
        openRot = closedRot * Quaternion.Euler(openRotation);
        closedPos = movingPart.localPosition;
        openPos = closedPos + slideOffset;
    }

    public void Interact()
    {
        if (locked)
        {
            Inventory inv = FindFirstObjectByType<Inventory>();
            if (inv != null && inv.HasItem(requiredItemName))
            {
                if (consumeKey) inv.RemoveItem(requiredItemName);
                locked = false;
                Debug.Log($"{Label} unlocked using {requiredItemName}");
            }
            else
            {
                Debug.Log($"{Label} is locked. Need: {requiredItemName}");
                return;
            }
        }

        isOpen = !isOpen;
    }

    public string GetInteractionPrompt()
    {
        if (locked)
        {
            Inventory inv = FindFirstObjectByType<Inventory>();
            if (inv != null && inv.HasItem(requiredItemName))
                return $"Press E to Unlock {Label} ({requiredItemName})";
            return $"{Label} locked - requires {requiredItemName}";
        }

        return isOpen ? $"Press E to Close {Label}" : $"Press E to Open {Label}";
    }

    private void Update()
    {
        float target = isOpen ? 1f : 0f;
        if (Mathf.Approximately(t, target)) return;

        t = Mathf.MoveTowards(t, target, speed * Time.deltaTime);
        if (mode == Mode.Rotate)
            movingPart.localRotation = Quaternion.Slerp(closedRot, openRot, t);
        else
            movingPart.localPosition = Vector3.Lerp(closedPos, openPos, t);
    }
}
