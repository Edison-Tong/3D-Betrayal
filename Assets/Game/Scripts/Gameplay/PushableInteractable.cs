using UnityEngine;

/// <summary>
/// A large object (couch, dresser...) that is too big to carry. Aim at its body and
/// HOLD E to push it: it slides along the floor following the player's movement, and
/// collides with walls because it is a real dynamic Rigidbody. Release E to stop.
/// Put an <see cref="OpenableInteractable"/> on a child part (e.g. a drawer) if it also opens.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class PushableInteractable : MonoBehaviour, IPushable
{
    [Tooltip("Name shown in the push prompt. Falls back to the GameObject name if empty.")]
    [SerializeField] private string displayName = "";
    [Tooltip("1 = the object tracks the player 1:1. Lower feels heavier.")]
    [Range(0.1f, 1f)]
    [SerializeField] private float pushResponse = 1f;

    private Rigidbody rb;
    private Transform pusher;
    private Vector3 lastPusherPos;
    private bool pushing;

    private string Label => string.IsNullOrEmpty(displayName) ? name : displayName;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        // Stay upright and stay on the floor; only slide horizontally.
        rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
        rb.linearDamping = 8f; // settles quickly when not being pushed
    }

    public string GetInteractionPrompt() => $"Hold E to Push {Label}";

    public void BeginPush(Transform who)
    {
        pusher = who;
        lastPusherPos = who.position;
        pushing = true;
    }

    public void UpdatePush() { /* actual movement happens in FixedUpdate for stable physics */ }

    public void EndPush()
    {
        pushing = false;
        pusher = null;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
    }

    private void FixedUpdate()
    {
        if (!pushing || pusher == null) return;

        Vector3 delta = pusher.position - lastPusherPos;
        delta.y = 0f;
        lastPusherPos = pusher.position;

        Vector3 vel = delta / Time.fixedDeltaTime * pushResponse;
        rb.linearVelocity = new Vector3(vel.x, rb.linearVelocity.y, vel.z);
    }
}
