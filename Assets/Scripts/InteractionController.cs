using System;
using UnityEngine;

public class InteractionController : MonoBehaviour
{
    public Camera playerCamera;
    public float interactionDistance = 5f;   // aimed interaction, measured from Santa
    public float pickupRadius = 2.5f;        // E key works on anything this close

    private Interactable currentInteractable;

    private void Update()
    {
        FindInteractable();

        if (GameCursor.UIOpen || Time.frameCount == GameCursor.LastClosedFrame)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            Interactable target = currentInteractable;

            if (target == null)
            {
                target = FindNearbyInteractable();
            }

            if (target != null)
            {
                target.Interact();
            }
        }
        else if (Input.GetMouseButtonDown(0) && currentInteractable != null)
        {
            currentInteractable.Interact();
        }
    }

    private void FindInteractable()
    {
        currentInteractable = null;

        if (GameCursor.UIOpen)
        {
            return;
        }

        Ray ray = playerCamera.ScreenPointToRay(
            new Vector3(Screen.width / 2f, Screen.height / 2f));

        float maxDistance =
            Vector3.Distance(playerCamera.transform.position, transform.position)
            + interactionDistance;

        RaycastHit[] hits = Physics.RaycastAll(
            ray, maxDistance, ~0, QueryTriggerInteraction.Ignore);

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.IsChildOf(transform))
            {
                continue;   // ignore Santa's own colliders
            }

            if (Vector3.Distance(transform.position, hit.point) <= interactionDistance)
            {
                currentInteractable = hit.collider.GetComponentInParent<Interactable>();
            }

            return;   // the first real hit decides (walls block interaction)
        }
    }

    private Interactable FindNearbyInteractable()
    {
        Collider[] cols = Physics.OverlapSphere(
            transform.position, pickupRadius, ~0, QueryTriggerInteraction.Ignore);

        Interactable best = null;
        float bestDistance = float.MaxValue;

        foreach (Collider col in cols)
        {
            if (col.transform.IsChildOf(transform))
            {
                continue;
            }

            Interactable it = col.GetComponentInParent<Interactable>();

            if (it == null)
            {
                continue;
            }

            float d = Vector3.Distance(transform.position, col.ClosestPoint(transform.position));

            if (d < bestDistance)
            {
                bestDistance = d;
                best = it;
            }
        }

        return best;
    }
}