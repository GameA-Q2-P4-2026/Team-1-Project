using UnityEngine;

public class PetController : MonoBehaviour
{
    public enum Kind { Dog, Cat }

    private Kind kind;
    private Vector3 center;
    private float radius;
    private float moveSpeed;
    private int groundMask;
    private int obstacleMask;

    private Vector3 target;
    private float waitTimer;
    private bool moving;
    private float phase;

    private readonly Transform[] legs = new Transform[4];
    private Transform tail;
    private float tailBase;

    public void Setup(Kind k, Vector3 areaCenter, float areaRadius, float speed,
                      LayerMask ground, Color bodyColor)
    {
        kind = k;
        center = areaCenter;
        radius = areaRadius;
        moveSpeed = speed;
        groundMask = ground.value;
        obstacleMask = ~ground.value;

        Vector3 p = transform.position;
        p.y = GroundY(p, p.y);
        transform.position = p;

        if (kind == Kind.Dog)
        {
            BuildDog(bodyColor);
        }
        else
        {
            BuildCat(bodyColor);
        }

        waitTimer = Random.Range(0f, 2f);
        PickTarget();
    }

    private static Color Darker(Color c, float f)
    {
        return new Color(c.r * f, c.g * f, c.b * f);
    }

    private void BuildLegs(float legTop, float legLen, float spreadX, float spreadZ, float thick, Color c)
    {
        float[] lx = { -spreadX, spreadX, -spreadX, spreadX };
        float[] lz = { spreadZ, spreadZ, -spreadZ, -spreadZ };

        for (int i = 0; i < 4; i++)
        {
            GameObject pivot = new GameObject("Leg");
            pivot.transform.SetParent(transform, false);
            pivot.transform.localPosition = new Vector3(lx[i], legTop, lz[i]);

            PresentBuilder.MakePart(pivot.transform, PrimitiveType.Cube,
                new Vector3(0f, -legLen / 2f, 0f), new Vector3(thick, legLen, thick),
                Vector3.zero, c);

            legs[i] = pivot.transform;
        }
    }

    private void BuildTail(Vector3 pos, float length, float thick, float baseAngle, Color c)
    {
        GameObject pivot = new GameObject("Tail");
        pivot.transform.SetParent(transform, false);
        pivot.transform.localPosition = pos;

        PresentBuilder.MakePart(pivot.transform, PrimitiveType.Cube,
            new Vector3(0f, length / 2f, 0f), new Vector3(thick, length, thick),
            Vector3.zero, c);

        tail = pivot.transform;
        tailBase = baseAngle;
        tail.localRotation = Quaternion.Euler(tailBase, 0f, 0f);
    }

    private void BuildDog(Color body)
    {
        Color dark = Darker(body, 0.6f);
        Color black = new Color(0.05f, 0.05f, 0.05f);
        Transform t = transform;

        BuildLegs(0.3f, 0.3f, 0.14f, 0.3f, 0.1f, body);

        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0f, 0.45f, 0f),
            new Vector3(0.4f, 0.32f, 0.85f), Vector3.zero, body);
        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0f, 0.66f, 0.5f),
            new Vector3(0.3f, 0.28f, 0.3f), Vector3.zero, body);
        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0f, 0.6f, 0.68f),
            new Vector3(0.16f, 0.12f, 0.18f), Vector3.zero, dark);
        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0f, 0.63f, 0.78f),
            new Vector3(0.07f, 0.06f, 0.05f), Vector3.zero, black);

        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(-0.13f, 0.82f, 0.46f),
            new Vector3(0.08f, 0.16f, 0.1f), Vector3.zero, dark);
        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0.13f, 0.82f, 0.46f),
            new Vector3(0.08f, 0.16f, 0.1f), Vector3.zero, dark);

        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(-0.08f, 0.7f, 0.65f),
            new Vector3(0.05f, 0.05f, 0.03f), Vector3.zero, black);
        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0.08f, 0.7f, 0.65f),
            new Vector3(0.05f, 0.05f, 0.03f), Vector3.zero, black);

        BuildTail(new Vector3(0f, 0.55f, -0.42f), 0.28f, 0.07f, -35f, body);
    }

    private void BuildCat(Color body)
    {
        Color dark = Darker(body, 0.6f);
        Color black = new Color(0.05f, 0.05f, 0.05f);
        Color pink = new Color(0.95f, 0.6f, 0.65f);
        Transform t = transform;

        BuildLegs(0.22f, 0.22f, 0.1f, 0.2f, 0.07f, body);

        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0f, 0.32f, 0f),
            new Vector3(0.26f, 0.22f, 0.55f), Vector3.zero, body);
        PresentBuilder.MakePart(t, PrimitiveType.Sphere, new Vector3(0f, 0.45f, 0.35f),
            Vector3.one * 0.26f, Vector3.zero, body);

        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(-0.08f, 0.6f, 0.35f),
            new Vector3(0.07f, 0.1f, 0.04f), new Vector3(0f, 0f, 15f), dark);
        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0.08f, 0.6f, 0.35f),
            new Vector3(0.07f, 0.1f, 0.04f), new Vector3(0f, 0f, -15f), dark);

        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(-0.06f, 0.48f, 0.47f),
            new Vector3(0.04f, 0.05f, 0.03f), Vector3.zero, black);
        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0.06f, 0.48f, 0.47f),
            new Vector3(0.04f, 0.05f, 0.03f), Vector3.zero, black);
        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0f, 0.43f, 0.48f),
            new Vector3(0.04f, 0.03f, 0.03f), Vector3.zero, pink);

        BuildTail(new Vector3(0f, 0.36f, -0.28f), 0.4f, 0.05f, -20f, body);
    }

    // ---------- Walking ----------

    private float GroundY(Vector3 p, float fallback)
    {
        if (groundMask != 0 &&
            Physics.Raycast(p + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 100f,
                            groundMask, QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }

        return fallback;
    }

    private void PickTarget()
    {
        Vector2 r = Random.insideUnitCircle * radius;
        target = new Vector3(center.x + r.x, transform.position.y, center.z + r.y);
    }

    private void Update()
    {
        moving = false;

        if (waitTimer > 0f)
        {
            waitTimer -= Time.deltaTime;
        }
        else
        {
            Vector3 to = target - transform.position;
            to.y = 0f;

            if (to.magnitude < 0.4f)
            {
                waitTimer = Random.Range(1f, kind == Kind.Cat ? 5f : 3f);
                PickTarget();
            }
            else
            {
                Vector3 dir = to.normalized;
                Vector3 next = transform.position + dir * moveSpeed * Time.deltaTime;

                if (Physics.CheckSphere(next + Vector3.up * 0.5f, 0.3f, obstacleMask,
                                        QueryTriggerInteraction.Ignore))
                {
                    waitTimer = Random.Range(0.3f, 1f);
                    PickTarget();
                }
                else
                {
                    next.y = GroundY(next, transform.position.y);
                    transform.position = next;
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation, Quaternion.LookRotation(dir), 8f * Time.deltaTime);
                    moving = true;
                }
            }
        }

        Animate();
    }

    private void Animate()
    {
        float swing = 0f;

        if (moving)
        {
            phase += Time.deltaTime * 4f * moveSpeed;
            swing = 35f;
        }

        // Diagonal legs move together
        float[] offset = { 0f, Mathf.PI, Mathf.PI, 0f };

        for (int i = 0; i < 4; i++)
        {
            if (legs[i] == null)
            {
                continue;
            }

            float angle = Mathf.Sin(phase + offset[i]) * swing;
            legs[i].localRotation = Quaternion.Slerp(
                legs[i].localRotation, Quaternion.Euler(angle, 0f, 0f), 15f * Time.deltaTime);
        }

        if (tail != null)
        {
            float wagSpeed = kind == Kind.Dog ? (moving ? 14f : 8f) : 2f;
            float wagSize = kind == Kind.Dog ? 28f : 12f;
            tail.localRotation = Quaternion.Euler(tailBase, Mathf.Sin(Time.time * wagSpeed) * wagSize, 0f);
        }
    }
}