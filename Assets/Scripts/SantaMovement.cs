using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class SantaMovement : MonoBehaviour
{
    public float walkSpeed = 5f;
    public float runSpeed = 8f;
    public float gravity = -20f;
    public float jumpHeight = 1.5f;
    public float turnSmoothing = 12f;
    public Transform cameraTransform;

    [Header("Jump forgiveness")]
    public float coyoteTime = 0.15f;
    public float jumpBufferTime = 0.15f;

    private CharacterController controller;
    private float verticalVelocity;
    private float coyoteTimer;
    private float jumpBufferTimer;

    public bool canMove = true;

    private void Start()
    {
        controller = GetComponent<CharacterController>();

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }
    }

    private void Update()
    {
        if (!canMove || GameCursor.UIOpen || !controller.enabled)
        {
            return;
        }

        float x = Input.GetAxis("Horizontal");
        float z = Input.GetAxis("Vertical");

        // W moves toward where the crosshair points (flattened to the ground)
        Vector3 forward = cameraTransform.forward;
        forward.y = 0f;
        forward.Normalize();

        Vector3 right = cameraTransform.right;
        right.y = 0f;
        right.Normalize();

        Vector3 direction = Vector3.ClampMagnitude(forward * z + right * x, 1f);

        // Always face where the camera/crosshair is pointing (flattened to the ground)
        Vector3 aim = cameraTransform.forward;
        aim.y = 0f;

        if (aim.sqrMagnitude > 0.001f)
        {
            Quaternion look = Quaternion.LookRotation(aim.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(
                transform.rotation, look, turnSmoothing * Time.deltaTime);
        }

        float speed = walkSpeed;
        if (Input.GetKey(KeyCode.LeftShift))
        {
            speed = runSpeed;
        }

        if (controller.isGrounded)
        {
            coyoteTimer = coyoteTime;
        }
        else
        {
            coyoteTimer -= Time.deltaTime;
        }

        if (Input.GetKeyDown(KeyCode.Space))
        {
            jumpBufferTimer = jumpBufferTime;
        }
        else
        {
            jumpBufferTimer -= Time.deltaTime;
        }

        if (controller.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        if (jumpBufferTimer > 0f && coyoteTimer > 0f)
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
        }

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 move = direction * speed;
        move.y = verticalVelocity;
        controller.Move(move * Time.deltaTime);
    }
}