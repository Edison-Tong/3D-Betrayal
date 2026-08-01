// Interaction contracts shared by the Interactor and all interactable objects.

/// <summary>
/// A tap interaction: the player looks at it and taps the interact key once.
/// (Doors, chests, switches, picking up a grabbable, etc.)
/// </summary>
public interface IInteractable
{
    void Interact();
    string GetInteractionPrompt();
}

/// <summary>
/// A press-and-hold interaction: the player looks at it, holds the interact key,
/// and the object is driven for as long as the key is held (large pushable furniture).
/// </summary>
public interface IPushable
{
    void BeginPush(UnityEngine.Transform pusher);
    void UpdatePush();
    void EndPush();
    string GetInteractionPrompt();
}
