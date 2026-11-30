using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SittingWoman : MonoBehaviour
{
    [Header("Where she sits")]
    public bool useSledSpot = true;       // true = near the sled, false = where this object is
    public float alongRoad = 3f;          // distance toward the mountain from the sled
    public float sideways = -9f;          // negative = left of the road, positive = right

    [Header("Look")]
    public Color shirtColor = new Color(1f, 0.62f, 0.78f);
    public Color shortsColor = new Color(0.93f, 0.3f, 0.55f);
    public Color skinColor = new Color(0.96f, 0.76f, 0.62f);
    public Color hairColor = new Color(0.4f, 0.22f, 0.12f);

    [Header("Game")]
    public bool canReceivePresents = false;   // true = she counts as a Who you can deliver to
    public int presentsToGive = 2;

    private Transform root;
    private Shader litShader;
    private Dictionary<string, Material> mats = new Dictionary<string, Material>();

    private Transform belly;
    private Transform head;
    private Vector3 bellyScale;
    private Vector3 headPos;

    private IEnumerator Start()
    {
        yield return null;

        litShader = Shader.Find("Universal Render Pipeline/Lit");

        if (litShader == null)
        {
            litShader = Shader.Find("Standard");
        }

        Vector3 pos = transform.position;
        Vector3 facing = Vector3.forward;

        if (useSledSpot)
        {
            SledController sled = FindAnyObjectByType<SledController>();

            if (sled != null)
            {
                Vector3 c = sled.transform.position;
                Vector3 pathDir = sled.transform.forward;

                if (sled.mountainUpWaypoints != null &&
                    sled.mountainUpWaypoints.Length > 0 &&
                    sled.mountainUpWaypoints[0] != null)
                {
                    Vector3 d = sled.mountainUpWaypoints[0].position - c;
                    d.y = 0f;

                    if (d.sqrMagnitude > 1f)
                    {
                        pathDir = d;
                    }
                }

                pathDir.y = 0f;
                pathDir.Normalize();

                Vector3 right = Vector3.Cross(Vector3.up, pathDir);

                pos = c + pathDir * alongRoad + right * sideways;
                pos.y = FindGroundY(pos, c.y);

                facing = c - pos;
                facing.y = 0f;
            }
        }

        if (facing.sqrMagnitude < 0.01f)
        {
            facing = Vector3.forward;
        }

        root = new GameObject("SittingWoman_Generated").transform;
        root.position = pos;
        root.rotation = Quaternion.LookRotation(facing.normalized, Vector3.up);

        BuildChair();
        BuildWoman();

        if (canReceivePresents)
        {
            BoxCollider box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 2f, 0.3f);
            box.size = new Vector3(2.8f, 4.2f, 3.2f);

            WhoNPCController who = root.gameObject.AddComponent<WhoNPCController>();
            who.presentsToGive = presentsToGive;
        }
    }

    private float FindGroundY(Vector3 pos, float fallbackY)
    {
        RaycastHit[] hits = Physics.RaycastAll(pos + Vector3.up * 30f, Vector3.down, 80f, ~0,
                                               QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        float y = fallbackY - 0.5f;

        foreach (RaycastHit h in hits)
        {
            if (h.collider.GetComponentInParent<SledController>() != null)
            {
                continue;
            }

            if (Mathf.Abs(h.point.y - fallbackY) > 4f)
            {
                continue;
            }

            if (h.distance < best)
            {
                best = h.distance;
                y = h.point.y;
            }
        }

        return y;
    }

    // ---------------------------------------------------------- Helpers

    private Material Mat(Color c, float smooth = 0.25f)
    {
        string key = c.ToString() + smooth;
        Material m;

        if (mats.TryGetValue(key, out m))
        {
            return m;
        }

        m = new Material(litShader);

        if (m.HasProperty("_BaseColor")) { m.SetColor("_BaseColor", c); }
        if (m.HasProperty("_Color")) { m.SetColor("_Color", c); }
        if (m.HasProperty("_Smoothness")) { m.SetFloat("_Smoothness", smooth); }

        mats[key] = m;
        return m;
    }

    private GameObject Prim(PrimitiveType type, Vector3 localPos, Vector3 scale, Material m)
    {
        GameObject g = GameObject.CreatePrimitive(type);

        Collider c = g.GetComponent<Collider>();

        if (c != null)
        {
            DestroyImmediate(c);
        }

        g.transform.SetParent(root, false);
        g.transform.localPosition = localPos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    private GameObject Ball(Vector3 localPos, Vector3 scale, Material m)
    {
        return Prim(PrimitiveType.Sphere, localPos, scale, m);
    }

    private void Limb(Vector3 a, Vector3 b, float diameter, Material m)
    {
        Vector3 mid = (a + b) * 0.5f;
        float len = (b - a).magnitude;

        GameObject g = Prim(PrimitiveType.Cylinder, mid, new Vector3(diameter, len * 0.5f, diameter), m);
        g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
    }

    // ------------------------------------------------------------- Chair

    private void BuildChair()
    {
        Material wood = Mat(new Color(0.5f, 0.32f, 0.16f));

        Prim(PrimitiveType.Cube, new Vector3(0f, 0.5f, 0f), new Vector3(2.4f, 0.15f, 1.9f), wood);
        Prim(PrimitiveType.Cube, new Vector3(0f, 1.4f, -0.9f), new Vector3(2.4f, 1.7f, 0.14f), wood);

        float[] xs = { -1.1f, 1.1f };
        float[] zs = { -0.8f, 0.8f };

        foreach (float x in xs)
        {
            foreach (float z in zs)
            {
                Prim(PrimitiveType.Cube, new Vector3(x, 0.25f, z), new Vector3(0.14f, 0.5f, 0.14f), wood);
            }
        }
    }

    // ------------------------------------------------------------- Woman

    private void BuildWoman()
    {
        Material shirt = Mat(shirtColor);
        Material shorts = Mat(shortsColor);
        Material skin = Mat(skinColor, 0.35f);
        Material hair = Mat(hairColor, 0.3f);
        Material shoe = Mat(new Color(0.96f, 0.96f, 0.96f));
        Material black = Mat(new Color(0.05f, 0.05f, 0.05f), 0.6f);
        Material white = Mat(new Color(1f, 1f, 1f), 0.6f);
        Material blush = Mat(new Color(1f, 0.55f, 0.55f), 0.3f);
        Material mouth = Mat(new Color(0.65f, 0.12f, 0.15f), 0.4f);
        Material bow = Mat(new Color(1f, 0.4f, 0.7f));

        // Hips, belly, chest
        Ball(new Vector3(0f, 1.05f, 0f), new Vector3(2.4f, 1.1f, 1.9f), shorts);
        belly = Ball(new Vector3(0f, 1.55f, 0.5f), new Vector3(2.0f, 1.5f, 1.3f), shirt).transform;
        Ball(new Vector3(0f, 2.0f, -0.05f), new Vector3(2.3f, 2.1f, 1.9f), shirt);

        bellyScale = belly.localScale;

        // Legs
        float[] sides = { -1f, 1f };

        foreach (float s in sides)
        {
            float x = 0.65f * s;

            Limb(new Vector3(x, 1.05f, 0.1f), new Vector3(x, 1.05f, 1.3f), 0.95f, shorts);
            Limb(new Vector3(x, 1.05f, 1.3f), new Vector3(x, 1.05f, 1.7f), 0.85f, skin);
            Ball(new Vector3(x, 1.05f, 1.7f), Vector3.one * 0.85f, skin);
            Limb(new Vector3(x, 1.05f, 1.7f), new Vector3(x, 0.15f, 1.75f), 0.55f, skin);

            Prim(PrimitiveType.Cube, new Vector3(x, 0.14f, 2.0f), new Vector3(0.6f, 0.28f, 1.0f), shoe);
            Ball(new Vector3(x, 0.14f, 2.45f), new Vector3(0.6f, 0.28f, 0.4f), shoe);
        }

        // Arms
        foreach (float s in sides)
        {
            Vector3 shoulder = new Vector3(1.15f * s, 2.45f, 0f);
            Vector3 elbow = new Vector3(1.3f * s, 1.7f, 0.25f);
            Vector3 hand = new Vector3(0.6f * s, 1.75f, 0.95f);
            Vector3 mid = Vector3.Lerp(shoulder, elbow, 0.5f);

            Ball(shoulder, Vector3.one * 0.95f, shirt);
            Limb(shoulder, Vector3.Lerp(shoulder, elbow, 0.55f), 0.8f, shirt);
            Limb(mid, elbow, 0.6f, skin);
            Ball(elbow, Vector3.one * 0.62f, skin);
            Limb(elbow, hand, 0.5f, skin);
            Ball(hand, Vector3.one * 0.46f, skin);
        }

        // Head
        head = Ball(new Vector3(0f, 3.55f, 0.05f), Vector3.one * 1.25f, skin).transform;
        headPos = head.localPosition;

        Ball(new Vector3(0f, 3.15f, 0.28f), new Vector3(0.95f, 0.6f, 0.8f), skin);   // double chin

        foreach (float s in sides)
        {
            Ball(new Vector3(0.4f * s, 3.4f, 0.52f), new Vector3(0.3f, 0.22f, 0.12f), blush);
            Ball(new Vector3(0.22f * s, 3.65f, 0.6f), Vector3.one * 0.22f, white);
            Ball(new Vector3(0.22f * s, 3.65f, 0.67f), Vector3.one * 0.12f, black);
            Ball(new Vector3(0.28f * s, 4.4f, -0.15f), new Vector3(0.38f, 0.3f, 0.2f), bow);
        }

        Ball(new Vector3(0f, 3.5f, 0.67f), Vector3.one * 0.18f, Mat(skinColor * 0.92f));

        // Smile
        for (int i = 0; i < 7; i++)
        {
            float t = (i - 3) / 3f;
            float x = t * 0.2f;
            float y = 3.25f + 0.07f * t * t;
            Ball(new Vector3(x, y, 0.62f), Vector3.one * 0.06f, mouth);
        }

        // Hair
        Ball(new Vector3(0f, 3.65f, -0.2f), Vector3.one * 1.35f, hair);
        Ball(new Vector3(0f, 3.9f, -0.05f), Vector3.one * 1.2f, hair);
        Ball(new Vector3(0f, 4.35f, -0.15f), Vector3.one * 0.6f, hair);
    }

    // ------------------------------------------------------------ Update

    private void Update()
    {
        if (belly == null || head == null)
        {
            return;
        }

        float b = Mathf.Sin(Time.time * 1.6f);

        belly.localScale = bellyScale * (1f + 0.015f * b);
        head.localPosition = headPos + Vector3.up * 0.015f * b;
    }
}