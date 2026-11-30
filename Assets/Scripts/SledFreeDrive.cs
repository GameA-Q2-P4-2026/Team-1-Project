using UnityEngine;

public class SledFreeDrive : MonoBehaviour
{
    public float speed = 14f;
    public float reverseSpeed = 6f;
    public float turnSpeed = 90f;
    public float acceleration = 8f;

    private float currentSpeed = 0f;
    private LayerMask groundLayers;
    private float groundOffset = 0.6f;

    // Called by the sled interaction
    public void Setup(LayerMask layers, float offset)
    {
        groundLayers = layers;
        groundOffset = offset;
    }

    private void OnEnable()
    {
        currentSpeed = 0f;
    }

    private void Update()
    {
        float vertical = Input.GetAxis("Vertical");
        float horizontal = Input.GetAxis("Horizontal");

        float target = 0f;

        if (vertical > 0f)
        {
            target = speed * vertical;
        }
        else if (vertical < 0f)
        {
            target = reverseSpeed * vertical;
        }

        currentSpeed = Mathf.MoveTowards(currentSpeed, target, acceleration * Time.deltaTime);

        float steer = Mathf.Clamp01(Mathf.Abs(currentSpeed) / speed);
        float dir = currentSpeed < 0f ? -1f : 1f;

        transform.Rotate(Vector3.up, horizontal * turnSpeed * steer * dir * Time.deltaTime);
        transform.Translate(Vector3.forward * currentSpeed * Time.deltaTime, Space.Self);

        SnapToGround();
    }

    private void SnapToGround()
    {
        if (groundLayers.value == 0)
        {
            return;
        }

        RaycastHit hit;
        Vector3 origin = transform.position + Vector3.up * 50f;

        if (Physics.Raycast(origin, Vector3.down, out hit, 100f, groundLayers,
                            QueryTriggerInteraction.Ignore))
        {
            Vector3 p = transform.position;
            p.y = hit.point.y + groundOffset;
            transform.position = p;

            Quaternion slope = Quaternion.FromToRotation(transform.up, hit.normal) * transform.rotation;
            transform.rotation = Quaternion.Slerp(transform.rotation, slope, 12f * Time.deltaTime);
        }
    }
}