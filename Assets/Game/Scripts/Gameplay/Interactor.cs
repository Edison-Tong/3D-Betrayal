using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Player-side interaction driver. Raycasts from the camera and routes a single button (E)
/// to whatever is aimed at:
///   - tap E to open/close (OpenableInteractable), flip a switch (ToggleInteractable),
///     or pick up a small object (GrabbableInteractable);
///   - HOLD E to push a large object (PushableInteractable).
/// While carrying a grabbed object, E drops it and F stows it into the inventory.
/// The action is chosen by what the ray hits, so aiming at a cabinet's door opens it while
/// aiming at its body pushes it (put the Openable on a child collider, Pushable on the root).
/// </summary>
public class Interactor : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float interactDistance = 3f;
    [SerializeField] private InteractionPromptUI promptUI;

    [Header("Carry")]
    [Tooltip("Where carried objects float. Auto-created in front of the camera if left empty.")]
    [SerializeField] private Transform holdPoint;
    [SerializeField] private float holdDistance = 1.5f;
    [SerializeField] private float holdHeightOffset = -0.2f;

    private IInteractable currentTap;
    private IPushable currentPush;

    private GrabbableInteractable held;   // object currently carried
    private IPushable activePush;         // object currently being pushed

    private void Awake()
    {
        if (playerCamera == null) playerCamera = Camera.main;

        if (holdPoint == null && playerCamera != null)
        {
            GameObject hp = new GameObject("HoldPoint");
            hp.transform.SetParent(playerCamera.transform, false);
            hp.transform.localPosition = new Vector3(0f, holdHeightOffset, holdDistance);
            holdPoint = hp.transform;
        }
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        bool ePressed = kb != null && kb.eKey.wasPressedThisFrame;
        bool eHeld = kb != null && kb.eKey.isPressed;
        bool stowPressed = kb != null && kb.fKey.wasPressedThisFrame;

        // 1) Carrying something: E drops, F stows to inventory.
        if (held != null)
        {
            if (ePressed)
            {
                held.Drop();
                held = null;
            }
            else if (stowPressed && held.Storable)
            {
                if (held.TryStore(FindFirstObjectByType<Inventory>()))
                    held = null;
            }
            ShowCarryPrompt();
            return;
        }

        // 2) Pushing something: keep going until E is released.
        if (activePush != null)
        {
            if (!eHeld)
            {
                activePush.EndPush();
                activePush = null;
            }
            else
            {
                activePush.UpdatePush();
                Show("Pushing...  (release E to stop)");
                return;
            }
        }

        // 3) Normal targeting.
        ResolveTarget();

        if (ePressed)
        {
            if (currentPush != null)
            {
                activePush = currentPush;
                activePush.BeginPush(transform);
            }
            else if (currentTap is GrabbableInteractable grabbable)
            {
                held = grabbable;
                grabbable.Grab(holdPoint);
            }
            else if (currentTap != null)
            {
                currentTap.Interact();
            }
        }

        UpdatePrompt();
    }

    // Walks up from the hit collider and returns the nearest interactable of either kind.
    // Nearest wins, so a child door (Openable) is chosen over its parent body (Pushable).
    private void ResolveTarget()
    {
        currentTap = null;
        currentPush = null;

        if (playerCamera == null) return;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        if (!Physics.Raycast(ray, out RaycastHit hit, interactDistance)) return;

        Transform t = hit.collider.transform;
        while (t != null)
        {
            IInteractable tap = t.GetComponent<IInteractable>();
            IPushable push = t.GetComponent<IPushable>();
            if (tap != null || push != null)
            {
                currentTap = tap;
                currentPush = push;
                return;
            }
            t = t.parent;
        }
    }

    private void UpdatePrompt()
    {
        if (currentPush != null) Show(currentPush.GetInteractionPrompt());
        else if (currentTap != null) Show(currentTap.GetInteractionPrompt());
        else Show(null);
    }

    private void ShowCarryPrompt()
    {
        Show(held.Storable ? "Press E to Drop   |   Press F to Stow" : "Press E to Drop");
    }

    private void Show(string prompt)
    {
        if (promptUI == null) return;
        if (string.IsNullOrEmpty(prompt)) promptUI.Hide();
        else promptUI.Show(prompt);
    }
}
