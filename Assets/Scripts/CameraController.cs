using UnityEngine;

public class CameraController : MonoBehaviour
{
    public Transform target;

    public float distance = 6f;
    public float height = 2.5f;
    public float sensitivity = 3f;

    [Header("Look mode")]
    public bool requireRightClickToLook = true;

    [Header("Wall collision")]
    public float collisionRadius = 0.3f;
    public float minDistance = 0.8f;

    private float mouseX;
    private float mouseY;

    // Used by the sled to swing the camera behind it while flying
    public void AlignYaw(float yaw, float amount)
    {
        mouseX = Mathf.LerpAngle(mouseX, yaw, amount);
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        bool looking = !GameCursor.UIOpen &&
                       (!requireRightClickToLook || Input.GetMouseButton(1));

        if (looking)
        {
            mouseX += Input.GetAxis("Mouse X") * sensitivity;
            mouseY -= Input.GetAxis("Mouse Y") * sensitivity;
            mouseY = Mathf.Clamp(mouseY, -30f, 60f);
        }

        Quaternion rotation = Quaternion.Euler(mouseY, mouseX, 0f);
        Vector3 offset = rotation * new Vector3(0f, height, -distance);

        Vector3 pivot = target.position + Vector3.up * 1.5f;
        Vector3 desired = target.position + offset;

        transform.position = ResolveCollision(pivot, desired);
        transform.LookAt(pivot);
    }

    private Vector3 ResolveCollision(Vector3 pivot, Vector3 desired)
    {
        Vector3 direction = desired - pivot;
        float dist = direction.magnitude;

        if (dist < 0.01f)
        {
            return desired;
        }

        direction /= dist;

        RaycastHit[] hits = Physics.SphereCastAll(
            pivot, collisionRadius, direction, dist,
            ~0, QueryTriggerInteraction.Ignore);

        float best = dist;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(target)) continue;
            if (hit.collider.GetComponentInParent<Interactable>() != null) continue;
            if (hit.collider.GetComponentInParent<SledController>() != null) continue;

            if (hit.distance > 0f && hit.distance < best)
            {
                best = hit.distance;
            }
        }

        best = Mathf.Max(best, minDistance);

        return pivot + direction * best;
    }
}