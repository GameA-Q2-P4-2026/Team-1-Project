using UnityEngine;

public class IntroInteractable : Interactable
{
    public System.Action onInteract;

    public override void Interact()
    {
        if (onInteract != null) onInteract();
    }
}