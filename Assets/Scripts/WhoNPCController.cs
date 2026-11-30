using UnityEngine;

public class WhoNPCController : Interactable
{
    public int presentsToGive = 2;

    private bool received = false;

    public override void Interact()
    {
        if (received)
        {
            return;
        }

        if (GameManager.Instance.currentStage != GameManager.GameStage.DeliveringPresents)
        {
            return;
        }

        received = true;

        for (int i = 0; i < presentsToGive; i++)
        {
            GiantGrinchGrab.OnDelivered();
        }

        Debug.Log(gameObject.name + " received presents!");
    }
}