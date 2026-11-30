using UnityEngine;

public class HouseDoorController : Interactable
{
    public bool isEntrance = true;

    [Header("Optional teleport")]
    public Transform teleportTarget;   // spot just inside/outside the door
    public CharacterController santa;  // only needed if using teleportTarget

    public override void Interact()
    {
        GameManager.GameStage stage = GameManager.Instance.currentStage;

        if (isEntrance)
        {
            if (stage != GameManager.GameStage.AtGrinchHouse)
                return;

            GameManager.Instance.StartChoosingPath();
            Debug.Log("Santa entered the Grinch's house!");
        }
        else
        {
            // Stage stays LeavingHouse so Santa can board the sled
            if (stage != GameManager.GameStage.LeavingHouse)
                return;

            Debug.Log("Santa left the Grinch's house!");
        }

        if (teleportTarget != null && santa != null)
        {
            santa.enabled = false;
            santa.transform.position = teleportTarget.position;
            santa.enabled = true;
        }
    }
}