using UnityEngine;

public class ChinchillaController : MonoBehaviour
{
    [Header("Where it lives")]
    public Transform center;            // empty = Santa's starting spot
    public float radius = 6f;
    public LayerMask groundLayers;      // empty = the Ground layer

    [Header("Moves")]
    public float hopHeight = 0.7f;
    public float hopDistance = 2.2f;
    public float hopTime = 0.45f;
    public float danceTime = 4f;

    private enum State { Wait, Hop, Dance }
    private State state = State.Wait;

    private Transform root;
    private Transform earL;
    private Transform earR;
    private Transform tail;

    private Vector3 centerPos;
    private Vector3 flat;
    private Vector3 hopStart;
    private Vector3 hopEnd;
    private Vector3 target;
    private float timer;
    private float stateLength;
    private int hopsLeft;
    private float yaw;
    private float hopYaw;
    private int groundMask;

    private static readonly Color gray = new Color(0.60f, 0.62f, 0.68f);
    private static readonly Color dark = new Color(0.38f, 0.39f, 0.44f);
    private static readonly Color light = new Color(0.93f, 0.93f, 0.95f);
    private static readonly Color pink = new Color(0.95f, 0.65f, 0.70f);
    private static readonly Color black = new Color(0.05f, 0.05f, 0.05f);

    private void Start()
    {
        centerPos = Vector3.zero;

        if (center != null)
        {
            centerPos = center.position;
        }
        else
        {
            SantaMovement santa = FindAnyObjectByType<SantaMovement>();
            if (santa != null)
            {
                centerPos = santa.transform.position;
            }
        }

        groundMask = groundLayers.value != 0 ? groundLayers.value : LayerMask.GetMask("Ground");

        Build();

        flat = centerPos + new Vector3(3f, 0f, 3f);

        for (int i = 0; i < 20; i++)
        {
            Vector2 r = Random.insideUnitCircle * radius;
            Vector3 p = centerPos + new Vector3(r.x, 0f, r.y);

            if (!IsBlocked(p))
            {
                flat = p;
                break;
            }
        }

        yaw = Random.Range(0f, 360f);
        PickTarget();
        EnterWait(1f);
        Apply(0f, 0f, 0f);
    }

    // ---------- Model ----------

    private void Build()
    {
        root = new GameObject("Chinchilla").transform;
        Transform t = root;

        PresentBuilder.MakePart(t, PrimitiveType.Sphere, new Vector3(0f, 0.32f, 0f),
            new Vector3(0.42f, 0.38f, 0.55f), Vector3.zero, gray);
        PresentBuilder.MakePart(t, PrimitiveType.Sphere, new Vector3(0f, 0.25f, 0.1f),
            new Vector3(0.38f, 0.30f, 0.50f), Vector3.zero, light);

        PresentBuilder.MakePart(t, PrimitiveType.Sphere, new Vector3(0f, 0.5f, 0.34f),
            new Vector3(0.30f, 0.28f, 0.30f), Vector3.zero, gray);
        PresentBuilder.MakePart(t, PrimitiveType.Sphere, new Vector3(0f, 0.46f, 0.5f),
            new Vector3(0.14f, 0.12f, 0.14f), Vector3.zero, light);
        PresentBuilder.MakePart(t, PrimitiveType.Sphere, new Vector3(0f, 0.47f, 0.57f),
            Vector3.one * 0.05f, Vector3.zero, pink);

        PresentBuilder.MakePart(t, PrimitiveType.Sphere, new Vector3(-0.09f, 0.54f, 0.46f),
            Vector3.one * 0.06f, Vector3.zero, black);
        PresentBuilder.MakePart(t, PrimitiveType.Sphere, new Vector3(0.09f, 0.54f, 0.46f),
            Vector3.one * 0.06f, Vector3.zero, black);

        earL = MakeEar(-0.12f);
        earR = MakeEar(0.12f);

        for (int side = -1; side <= 1; side += 2)
        {
            PresentBuilder.MakePart(t, PrimitiveType.Sphere, new Vector3(side * 0.15f, 0.15f, -0.12f),
                new Vector3(0.16f, 0.22f, 0.30f), Vector3.zero, gray);
            PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(side * 0.15f, 0.04f, -0.02f),
                new Vector3(0.10f, 0.06f, 0.18f), Vector3.zero, light);
            PresentBuilder.MakePart(t, PrimitiveType.Sphere, new Vector3(side * 0.08f, 0.15f, 0.3f),
                Vector3.one * 0.07f, Vector3.zero, pink);
        }

        GameObject tailPivot = new GameObject("Tail");
        tailPivot.transform.SetParent(t, false);
        tailPivot.transform.localPosition = new Vector3(0f, 0.3f, -0.3f);
        PresentBuilder.MakePart(tailPivot.transform, PrimitiveType.Sphere, new Vector3(0f, 0f, -0.22f),
            new Vector3(0.16f, 0.16f, 0.5f), Vector3.zero, dark);
        tail = tailPivot.transform;
    }

    private Transform MakeEar(float x)
    {
        GameObject pivot = new GameObject("Ear");
        pivot.transform.SetParent(root, false);
        pivot.transform.localPosition = new Vector3(x, 0.6f, 0.3f);

        PresentBuilder.MakePart(pivot.transform, PrimitiveType.Sphere, new Vector3(0f, 0.1f, 0f),
            new Vector3(0.2f, 0.26f, 0.05f), Vector3.zero, dark);
        PresentBuilder.MakePart(pivot.transform, PrimitiveType.Sphere, new Vector3(0f, 0.1f, 0.02f),
            new Vector3(0.13f, 0.18f, 0.04f), Vector3.zero, pink);

        return pivot.transform;
    }

    // ---------- Behaviour ----------

    private float GroundY(Vector3 p)
    {
        if (Physics.Raycast(new Vector3(p.x, centerPos.y + 20f, p.z), Vector3.down,
                            out RaycastHit hit, 80f, groundMask, QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }

        return centerPos.y - 1f;
    }

    private bool IsBlocked(Vector3 p)
    {
        Vector3 c = new Vector3(p.x, GroundY(p) + 0.45f, p.z);
        return Physics.CheckSphere(c, 0.3f, ~groundMask, QueryTriggerInteraction.Ignore);
    }

    private void PickTarget()
    {
        Vector2 r = Random.insideUnitCircle * radius;
        target = new Vector3(centerPos.x + r.x, 0f, centerPos.z + r.y);
    }

    private void EnterWait(float seconds)
    {
        state = State.Wait;
        timer = 0f;
        stateLength = seconds;
    }

    private void StartHopSequence()
    {
        hopsLeft = Random.Range(3, 6);
        NextHop();
    }

    private void NextHop()
    {
        Vector3 to = target - flat;
        to.y = 0f;

        if (to.magnitude < 0.6f)
        {
            PickTarget();
            to = target - flat;
            to.y = 0f;
        }

        Vector3 dir = to.normalized;
        float step = Mathf.Min(hopDistance, to.magnitude);
        Vector3 end = flat + dir * step;

        if (IsBlocked(end))
        {
            PickTarget();
            EnterWait(0.3f);
            return;
        }

        hopStart = flat;
        hopEnd = end;
        hopYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        timer = 0f;
        state = State.Hop;
    }

    private void Update()
    {
        if (root == null)
        {
            return;
        }

        float dt = Time.deltaTime;
        timer += dt;

        float lift = 0f;
        float lean = 0f;
        float wiggle = 0f;

        switch (state)
        {
            case State.Wait:
                if (timer >= stateLength)
                {
                    StartHopSequence();
                }
                break;

            case State.Hop:
                float t = Mathf.Clamp01(timer / hopTime);
                flat = Vector3.Lerp(hopStart, hopEnd, t);
                lift = Mathf.Sin(t * Mathf.PI) * hopHeight;
                lean = -Mathf.Sin(t * Mathf.PI) * 15f;
                yaw = Mathf.LerpAngle(yaw, hopYaw, 12f * dt);

                if (t >= 1f)
                {
                    hopsLeft--;

                    if (hopsLeft <= 0)
                    {
                        state = State.Dance;
                        timer = 0f;
                    }
                    else
                    {
                        NextHop();
                    }
                }
                break;

            case State.Dance:
                yaw += 360f * dt;
                lift = Mathf.Abs(Mathf.Sin(timer * 9f)) * 0.35f;
                lean = Mathf.Sin(timer * 9f) * 10f;
                wiggle = Mathf.Sin(timer * 9f) * 12f;

                if (timer >= danceTime)
                {
                    EnterWait(Random.Range(1f, 2.5f));
                }
                break;
        }

        bool dancing = state == State.Dance;
        float flap = dancing ? Mathf.Sin(Time.time * 14f) * 25f : Mathf.Sin(Time.time * 3f) * 4f;

        earL.localRotation = Quaternion.Euler(0f, 0f, 15f + flap);
        earR.localRotation = Quaternion.Euler(0f, 0f, -15f - flap);

        float sway = dancing ? Mathf.Sin(Time.time * 12f) * 35f : Mathf.Sin(Time.time * 3f) * 8f;
        tail.localRotation = Quaternion.Euler(35f, sway, 0f);

        Apply(lift, lean, wiggle);
    }

    private void Apply(float lift, float lean, float wiggle)
    {
        root.position = new Vector3(flat.x, GroundY(flat) + lift, flat.z);
        root.rotation = Quaternion.Euler(lean, yaw, wiggle);
    }
}