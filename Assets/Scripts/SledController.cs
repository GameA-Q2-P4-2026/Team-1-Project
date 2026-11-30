using UnityEngine;

public class SledController : MonoBehaviour
{
    private enum Mode { Idle, Route, FreeDrive, Flying }

    [Header("Routes")]
    public Transform[] mountainUpWaypoints;
    public Transform[] mountainDownWaypoints;

    [Header("Driving")]
    public float speed = 12f;
    public float turnSpeed = 90f;
    public float acceleration = 8f;

    [Header("Path Rules")]
    public float maximumDistanceFromPath = 7f;
    public float waypointReachRadius = 4f;

    [Header("Terrain (optional)")]
    public LayerMask groundLayers;
    public float groundOffset = 0.6f;

    [Header("Flying")]
    public float launchDrop = 1.5f;       // ground this far below = we left the ramp
    public float minLaunchSpeed = 5f;
    public float launchBoost = 4f;        // extra upward push at takeoff
    public float flightGravity = 14f;
    public float flapImpulse = 6f;        // lift per Space tap
    public float maxRiseSpeed = 8f;
    public float maxFallSpeed = 25f;
    public float flySpeed = 18f;          // forward speed while holding W
    public float glideSpeed = 8f;         // forward speed with no keys
    public float flyTurnSpeed = 60f;
    public float respawnHeight = -30f;

    [Header("Camera")]
    public CameraController cameraController;

    private Mode mode = Mode.Idle;

    private Transform[] currentWaypoints;
    private Vector3 routeStartPos;
    private Quaternion routeStartRot;

    private Vector3 freeStartPos;
    private Quaternion freeStartRot;

    private int waypointIndex;
    private float currentSpeed;

    private bool routeFinished;
    private bool warned;
    private bool gameOver;

    // flight state
    private float yaw;
    private float pitch;
    private float roll;
    private float verticalSpeed;
    private float horizontalSpeed;

    public bool RouteFinished
    {
        get { return mode == Mode.Route && routeFinished; }
    }

    public bool IsFlying
    {
        get { return mode == Mode.Flying; }
    }

    public void StartRoute(bool goingUp)
    {
        currentWaypoints = goingUp ? mountainUpWaypoints : mountainDownWaypoints;

        if (currentWaypoints == null || currentWaypoints.Length == 0)
        {
            Debug.LogError("Sled route has no waypoints!");
            return;
        }

        // Going down: turn the sled to face the first waypoint
        if (!goingUp)
        {
            Vector3 toFirst = currentWaypoints[0].position - transform.position;
            toFirst.y = 0f;

            if (toFirst.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(toFirst.normalized, Vector3.up);
            }
        }

        routeStartPos = transform.position;
        routeStartRot = transform.rotation;

        ResetRoute();
        mode = Mode.Route;
    }

    public void StartFreeDrive()
    {
        freeStartPos = transform.position;
        freeStartRot = transform.rotation;

        currentSpeed = 0f;
        routeFinished = false;
        mode = Mode.FreeDrive;
    }

    private void ResetRoute()
    {
        waypointIndex = 0;
        currentSpeed = 0f;
        routeFinished = false;
    }

    private void Update()
    {
        if (gameOver)
        {
            return;
        }

        if (mode == Mode.Route)
        {
            if (routeFinished)
            {
                return;
            }

            Drive();
            SnapToGround(false);
            CheckPath();
            CheckWaypoint();
        }
        else if (mode == Mode.FreeDrive)
        {
            Drive();
            SnapToGround(true);

            if (mode == Mode.FreeDrive)
            {
                FollowWithCamera(transform.eulerAngles.y);
            }
        }
        else if (mode == Mode.Flying)
        {
            Fly();
            FollowWithCamera(yaw);
        }
    }

    private void Drive()
    {
        float vertical = Input.GetAxis("Vertical");
        float horizontal = Input.GetAxis("Horizontal");

        float targetSpeed = vertical > 0f ? speed * vertical : 0f;

        currentSpeed = Mathf.MoveTowards(
            currentSpeed, targetSpeed, acceleration * Time.deltaTime);

        float steer = Mathf.Clamp01(currentSpeed / speed);

        transform.Rotate(Vector3.up, horizontal * turnSpeed * steer * Time.deltaTime);
        transform.Translate(Vector3.forward * currentSpeed * Time.deltaTime, Space.Self);
    }

    private void SnapToGround(bool allowLaunch)
    {
        if (groundLayers.value == 0)
        {
            if (!warned)
            {
                warned = true;
                Debug.LogWarning("Sled: Ground Layers is set to Nothing, so the sled won't follow the slope!", this);
            }
            return;
        }

        Vector3 origin = transform.position + Vector3.up * 50f;

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 100f,
                            groundLayers, QueryTriggerInteraction.Ignore))
        {
            float targetY = hit.point.y + groundOffset;

            // Ground suddenly far below us = we drove off the end of the ramp
            if (allowLaunch &&
                transform.position.y - targetY > launchDrop &&
                currentSpeed > minLaunchSpeed)
            {
                StartFlying();
                return;
            }

            Vector3 p = transform.position;
            p.y = targetY;
            transform.position = p;

            Quaternion slope =
                Quaternion.FromToRotation(transform.up, hit.normal) * transform.rotation;

            transform.rotation = Quaternion.Slerp(
                transform.rotation, slope, 12f * Time.deltaTime);
        }
        else if (!warned)
        {
            warned = true;
            Debug.LogWarning("Sled: no ground found below the sled. Is the ground on the Ground layer?", this);
        }
    }

    // ---------- Flying ----------

    private void StartFlying()
    {
        Vector3 v = transform.forward * currentSpeed;

        verticalSpeed = v.y + launchBoost;
        horizontalSpeed = new Vector2(v.x, v.z).magnitude;

        yaw = transform.eulerAngles.y;
        pitch = Mathf.DeltaAngle(0f, transform.eulerAngles.x);
        roll = Mathf.DeltaAngle(0f, transform.eulerAngles.z);

        mode = Mode.Flying;
        Debug.Log("Sled launched! Tap Space to stay up.");
    }

    private void Fly()
    {
        float dt = Time.deltaTime;
        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");

        yaw += h * flyTurnSpeed * dt;

        float targetSpeed = glideSpeed;
        if (v > 0f)
        {
            targetSpeed = Mathf.Lerp(glideSpeed, flySpeed, v);
        }
        else if (v < 0f)
        {
            targetSpeed = glideSpeed * 0.5f;
        }

        horizontalSpeed = Mathf.MoveTowards(horizontalSpeed, targetSpeed, acceleration * dt);

        if (Input.GetKeyDown(KeyCode.Space))
        {
            verticalSpeed = Mathf.Min(
                Mathf.Max(verticalSpeed, 0f) + flapImpulse, maxRiseSpeed);
        }

        verticalSpeed -= flightGravity * dt;
        verticalSpeed = Mathf.Max(verticalSpeed, -maxFallSpeed);

        Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        transform.position += (forward * horizontalSpeed + Vector3.up * verticalSpeed) * dt;

        float targetPitch = Mathf.Clamp(-verticalSpeed * 2.5f, -30f, 30f);
        pitch = Mathf.Lerp(pitch, targetPitch, 6f * dt);
        roll = Mathf.Lerp(roll, -h * 20f, 6f * dt);

        transform.rotation = Quaternion.Euler(pitch, yaw, roll);

        CheckLanding();
    }

    private void CheckLanding()
    {
        if (transform.position.y < respawnHeight)
        {
            transform.SetPositionAndRotation(freeStartPos, freeStartRot);
            currentSpeed = 0f;
            mode = Mode.FreeDrive;
            Debug.Log("Sled fell off the world, back to the start.");
            return;
        }

        if (groundLayers.value == 0)
        {
            return;
        }

        if (Physics.Raycast(transform.position + Vector3.up * 3f, Vector3.down,
                            out RaycastHit hit, 500f, groundLayers,
                            QueryTriggerInteraction.Ignore))
        {
            float floorY = hit.point.y + groundOffset;

            if (transform.position.y <= floorY && verticalSpeed <= 0f)
            {
                Vector3 p = transform.position;
                p.y = floorY;
                transform.position = p;

                currentSpeed = Mathf.Min(horizontalSpeed, speed);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);

                mode = Mode.FreeDrive;
                Debug.Log("Sled landed!");
            }
        }
    }

    private void FollowWithCamera(float targetYaw)
    {
        if (cameraController == null)
        {
            cameraController = FindAnyObjectByType<CameraController>();
        }

        if (cameraController == null || Input.GetMouseButton(1))
        {
            return;
        }

        cameraController.AlignYaw(targetYaw, 3f * Time.deltaTime);
    }

    // ---------- Route checks ----------

    private void CheckPath()
    {
        Vector3 a = waypointIndex == 0
            ? routeStartPos
            : currentWaypoints[waypointIndex - 1].position;

        Vector3 b = currentWaypoints[waypointIndex].position;

        float dist = DistanceToSegmentXZ(transform.position, a, b);

        if (dist > maximumDistanceFromPath)
        {
            Debug.Log("OFF PATH! heading to point " + waypointIndex +
                      " | distance " + dist.ToString("F1") +
                      " | sled at " + transform.position +
                      " | rotation " + transform.eulerAngles +
                      " | segment " + a + " -> " + b);

            FailRoute();
        }
    }

    private static float DistanceToSegmentXZ(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector2 P = new Vector2(p.x, p.z);
        Vector2 A = new Vector2(a.x, a.z);
        Vector2 B = new Vector2(b.x, b.z);

        Vector2 ab = B - A;
        float len2 = ab.sqrMagnitude;

        float t = len2 < 0.0001f
            ? 0f
            : Mathf.Clamp01(Vector2.Dot(P - A, ab) / len2);

        return Vector2.Distance(P, A + ab * t);
    }

    private void FailRoute()
    {
        transform.SetPositionAndRotation(routeStartPos, routeStartRot);
        ResetRoute();

        gameOver = true;
        GameCursor.SetUI(true);   // frees the mouse so you can click
    }

    private void OnGUI()
    {
        if (!gameOver)
        {
            return;
        }

        // Dark overlay
        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.65f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;

        GUIStyle style = new GUIStyle(GUI.skin.button);
        style.richText = true;
        style.fontSize = 64;
        style.fontStyle = FontStyle.Bold;
        style.normal.textColor = Color.red;
        style.hover.textColor = Color.white;
        style.alignment = TextAnchor.MiddleCenter;

        float w = 700f;
        float h = 260f;
        Rect rect = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);

        if (GUI.Button(rect, "GAME OVER\n<size=28>Click to restart</size>", style))
        {
            gameOver = false;
            GameCursor.SetUI(false);
        }
    }

    private void CheckWaypoint()
    {
        Vector3 d = transform.position - currentWaypoints[waypointIndex].position;
        d.y = 0f;

        if (d.magnitude < waypointReachRadius)
        {
            waypointIndex++;

            if (waypointIndex >= currentWaypoints.Length)
            {
                FinishRoute();
            }
        }
    }

    private void FinishRoute()
    {
        routeFinished = true;
        currentSpeed = 0f;

        Debug.Log("Sled route completed!");
    }

    // Can Santa get off right now?
    public bool CanExit()
    {
        return RouteFinished || mode == Mode.FreeDrive;
    }

    public void StopRoute()
    {
        if (gameOver)
        {
            gameOver = false;
            GameCursor.SetUI(false);
        }

        mode = Mode.Idle;
        routeFinished = false;
        currentSpeed = 0f;

        SettleOnGround();
    }

    // If the sled was in the air, drop it onto the ground
    private void SettleOnGround()
    {
        if (groundLayers.value == 0)
        {
            return;
        }

        if (Physics.Raycast(transform.position + Vector3.up * 3f, Vector3.down,
                            out RaycastHit hit, 500f, groundLayers,
                            QueryTriggerInteraction.Ignore))
        {
            Vector3 p = transform.position;
            p.y = hit.point.y + groundOffset;
            transform.position = p;

            transform.rotation =
                Quaternion.FromToRotation(transform.up, hit.normal) * transform.rotation;
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (mountainUpWaypoints == null)
        {
            return;
        }

        Gizmos.color = Color.yellow;

        for (int i = 0; i < mountainUpWaypoints.Length; i++)
        {
            if (mountainUpWaypoints[i] == null)
            {
                continue;
            }

            Gizmos.DrawWireSphere(mountainUpWaypoints[i].position, waypointReachRadius);

            if (i > 0 && mountainUpWaypoints[i - 1] != null)
            {
                Gizmos.DrawLine(mountainUpWaypoints[i - 1].position,
                                mountainUpWaypoints[i].position);
            }
        }
    }
}