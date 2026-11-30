using UnityEngine;

public class SledInteraction : Interactable
{
    public Transform sittingPosition;
    public SantaMovement santaMovement;
    public SledController sledController;

    private SledFreeDrive freeDrive;
    private bool santaOnSled = false;
    private bool freeMode = false;

    private void Start()
    {
        freeDrive = GetComponent<SledFreeDrive>();

        if (freeDrive == null)
        {
            freeDrive = gameObject.AddComponent<SledFreeDrive>();
        }

        freeDrive.Setup(sledController.groundLayers, sledController.groundOffset);
        freeDrive.enabled = false;
    }

    private void Update()
    {
        // Automatically leave the sled when a route is finished
        if (santaOnSled && !freeMode && sledController.CanExit())
        {
            GetOffSled();
        }
    }

    public override void Interact()
    {
        if (!santaOnSled)
        {
            GetOnSled();
        }
        else if (freeMode)
        {
            GetOffFree();
        }
        else
        {
            GetOffSled();
        }
    }

    private void FaceRoute(Transform[] waypoints)
    {
        if (waypoints == null || waypoints.Length == 0 || waypoints[0] == null)
        {
            return;
        }

        Vector3 d = waypoints[0].position - transform.position;
        d.y = 0f;

        if (d.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }
    }

    private void SitDown()
    {
        santaOnSled = true;

        santaMovement.canMove = false;
        santaMovement.GetComponent<CharacterController>().enabled = false;

        santaMovement.transform.SetParent(transform);
        santaMovement.transform.position = sittingPosition.position;
        santaMovement.transform.rotation = sittingPosition.rotation;
    }

    private void StandUp(Vector3 where)
    {
        santaOnSled = false;

        santaMovement.transform.SetParent(null);
        santaMovement.transform.position = where;
        santaMovement.transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);

        santaMovement.GetComponent<CharacterController>().enabled = true;
        santaMovement.canMove = true;
    }

    private void GetOnSled()
    {
        GameManager.GameStage stage = GameManager.Instance.currentStage;

        // Free driving after the ride down: drive to the Whos yourself
        if (stage == GameManager.GameStage.DeliveringPresents)
        {
            freeMode = true;
            SitDown();

            freeDrive.enabled = true;

            GameHUD.Say("Drive with W A S D. Press E to get off.", Color.white, 4f);
            return;
        }

        if (stage != GameManager.GameStage.WalkingToSled &&
            stage != GameManager.GameStage.LeavingHouse &&
            stage != GameManager.GameStage.ReturningToSled)
        {
            return;
        }

        if (stage == GameManager.GameStage.WalkingToSled)
        {
            FaceRoute(sledController.mountainUpWaypoints);
        }
        else if (stage == GameManager.GameStage.LeavingHouse)
        {
            FaceRoute(sledController.mountainDownWaypoints);
        }

        SitDown();

        if (stage == GameManager.GameStage.WalkingToSled)
        {
            GameManager.Instance.StartDrivingUp();
            sledController.StartRoute(true);
        }
        else if (stage == GameManager.GameStage.LeavingHouse)
        {
            GameManager.Instance.StartDrivingDown();
            sledController.StartRoute(false);
        }
        else if (stage == GameManager.GameStage.ReturningToSled)
        {
            GameManager.Instance.CompleteGame();
        }

        Debug.Log("Santa got onto the sled!");
    }

    private void GetOffFree()
    {
        freeDrive.enabled = false;
        freeMode = false;

        // Beside the sled and a bit above, so Santa drops onto the ground
        StandUp(transform.position + transform.right * 3f + Vector3.up * 1.5f);

        Debug.Log("Santa stopped driving.");
    }

    private void GetOffSled()
    {
        if (!sledController.CanExit())
        {
            return;
        }

        StandUp(transform.position + transform.forward * 3f + Vector3.up * 1.5f);

        sledController.StopRoute();

        GameManager.GameStage stage = GameManager.Instance.currentStage;

        if (stage == GameManager.GameStage.DrivingUpMountain)
        {
            GameManager.Instance.ReachGrinchHouse();
        }
        else if (stage == GameManager.GameStage.DrivingDownMountain)
        {
            GameManager.Instance.StartDelivering();
            GameHUD.Say("Press E at the sled to keep driving to the Whos.", Color.white, 5f);
        }

        Debug.Log("Santa left the sled!");
    }
}