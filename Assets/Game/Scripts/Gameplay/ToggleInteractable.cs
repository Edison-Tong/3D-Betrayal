using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A simple on/off switch, lever, or button. Tap E to flip it. Fires UnityEvents on each
/// state change so it can drive other objects in the scene (open a door, enable a light,
/// activate a trap...). Optionally animates a lever/knob visual.
/// </summary>
public class ToggleInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private bool isOn = false;
    [SerializeField] private string displayName = "Switch";

    [Header("Optional visual (lever/knob)")]
    [Tooltip("Part that rotates between the off and on positions. Optional.")]
    [SerializeField] private Transform movingPart;
    [Tooltip("Local euler rotation added when ON.")]
    [SerializeField] private Vector3 onRotation = new Vector3(35f, 0f, 0f);
    [SerializeField] private float speed = 8f;

    [Header("Events")]
    [SerializeField] private UnityEvent onTurnedOn;
    [SerializeField] private UnityEvent onTurnedOff;

    private float t;
    private Quaternion offRot, onRot;

    public bool IsOn => isOn;

    private void Awake()
    {
        if (movingPart != null)
        {
            offRot = movingPart.localRotation;
            onRot = offRot * Quaternion.Euler(onRotation);
        }
        t = isOn ? 1f : 0f;
    }

    public void Interact()
    {
        isOn = !isOn;
        if (isOn) onTurnedOn?.Invoke();
        else onTurnedOff?.Invoke();
    }

    public string GetInteractionPrompt()
        => isOn ? $"Press E to turn off {displayName}" : $"Press E to turn on {displayName}";

    private void Update()
    {
        if (movingPart == null) return;
        float target = isOn ? 1f : 0f;
        if (Mathf.Approximately(t, target)) return;

        t = Mathf.MoveTowards(t, target, speed * Time.deltaTime);
        movingPart.localRotation = Quaternion.Slerp(offRot, onRot, t);
    }
}
