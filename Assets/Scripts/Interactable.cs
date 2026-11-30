using UnityEngine;

public abstract class Interactable : MonoBehaviour
{
    public string interactionMessage = "Press E to interact";

    public virtual void Interact()
    {
        Debug.Log("Interacted with " + gameObject.name);
    }
}