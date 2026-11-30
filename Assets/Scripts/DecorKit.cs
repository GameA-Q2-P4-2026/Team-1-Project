using UnityEngine;

public static class DecorKit
{
    private static Material template;
    private static Mesh coneMesh;
    private static Mesh pyramidMesh;

    public static readonly Color Snow = new Color(0.96f, 0.98f, 1f);

    private static Material Template()
    {
        if (template == null)
        {
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            template = new Material(tmp.GetComponent<Renderer>().sharedMaterial);
            Object.Destroy(tmp);
        }

        return template;
    }

    // ---------- Meshes ----------

    private static Mesh GetCone()
    {
        if (coneMesh != null)
        {
            return coneMesh;
        }

        const int seg = 14;
        Vector3[] v = new Vector3[seg * 3];
        int[] t = new int[seg * 3];

        for (int i = 0; i < seg; i++)
        {
            float a0 = i * Mathf.PI * 2f / seg;
            float a1 = (i + 1) * Mathf.PI * 2f / seg;

            v[i * 3] = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
            v[i * 3 + 1] = new Vector3(0f, 1f, 0f);
            v[i * 3 + 2] = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));

            t[i * 3] = i * 3;
            t[i * 3 + 1] = i * 3 + 1;
            t[i * 3 + 2] = i * 3 + 2;
        }

        Mesh m = new Mesh();
        m.name = "UnitCone";
        m.vertices = v;
        m.triangles = t;
        m.RecalculateNormals();
        m.RecalculateBounds();

        coneMesh = m;
        return m;
    }

    // Four-sided roof, visible from outside and inside
    private static Mesh GetPyramid()
    {
        if (pyramidMesh != null)
        {
            return pyramidMesh;
        }

        Vector3[] corners =
        {
            new Vector3(-1f, 0f, -1f), new Vector3(-1f, 0f, 1f),
            new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, -1f)
        };
        Vector3 apex = Vector3.up;

        Vector3[] v = new Vector3[24];
        int[] t = new int[24];
        int n = 0;

        for (int i = 0; i < 4; i++)
        {
            Vector3 a = corners[i];
            Vector3 b = corners[(i + 1) % 4];

            v[n] = a; v[n + 1] = b; v[n + 2] = apex;
            t[n] = n; t[n + 1] = n + 1; t[n + 2] = n + 2;
            n += 3;

            v[n] = a; v[n + 1] = apex; v[n + 2] = b;
            t[n] = n; t[n + 1] = n + 1; t[n + 2] = n + 2;
            n += 3;
        }

        Mesh m = new Mesh();
        m.name = "UnitPyramid";
        m.vertices = v;
        m.triangles = t;
        m.RecalculateNormals();
        m.RecalculateBounds();

        pyramidMesh = m;
        return m;
    }

    private static GameObject MeshObject(string name, Mesh mesh, Transform parent,
                                         Vector3 localPos, Vector3 scale, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;

        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = Template();
        PresentBuilder.Paint(mr, color);

        return go;
    }

    public static GameObject Cone(Transform parent, Vector3 localPos, float radius, float height, Color color)
    {
        return MeshObject("Cone", GetCone(), parent, localPos, new Vector3(radius, height, radius), color);
    }

    public static GameObject Pyramid(Transform parent, Vector3 localPos, float halfW, float halfD, float height, Color color)
    {
        return MeshObject("Pyramid", GetPyramid(), parent, localPos, new Vector3(halfW, height, halfD), color);
    }

    // ---------- Small pieces ----------

    public static GameObject Ball(Transform parent, Vector3 localPos, float diameter, Color color)
    {
        return PresentBuilder.MakePart(parent, PrimitiveType.Sphere, localPos,
            Vector3.one * diameter, Vector3.zero, color);
    }

    public static void Glow(GameObject go, Color color, float intensity)
    {
        Renderer r = go.GetComponent<Renderer>();
        PresentBuilder.Paint(r, color);

        Material m = r.material;
        m.EnableKeyword("_EMISSION");

        if (m.HasProperty("_EmissionColor"))
        {
            m.SetColor("_EmissionColor", color * intensity);
        }
    }

    public static GameObject GlowBall(Transform parent, Vector3 localPos, float diameter, Color color)
    {
        GameObject g = Ball(parent, localPos, diameter, color);
        Glow(g, color, 2.2f);
        return g;
    }

    public static GameObject Gift(Transform parent, Vector3 localPos, float size, float yaw)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = "DecorGift";
        Object.Destroy(g.GetComponent<Collider>());

        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        g.transform.localScale = Vector3.one * size;

        PresentBuilder.DecorateRandom(g);
        return g;
    }

    public static GameObject Drift(Transform parent, Vector3 worldPos, float size)
    {
        GameObject g = PresentBuilder.MakePart(parent, PrimitiveType.Sphere, worldPos,
            new Vector3(size, size * 0.35f, size * 0.8f),
            new Vector3(0f, Random.Range(0f, 180f), 0f), Snow);
        g.name = "SnowDrift";
        return g;
    }

    private static GameObject NewRoot(string name, Transform parent, Vector3 worldPos, float scale)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = worldPos;
        root.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        root.transform.localScale = Vector3.one * scale;
        return root;
    }

    // ---------- Objects ----------

    public static GameObject Tree(Transform parent, Vector3 worldPos, float scale, bool solid, bool decorated)
    {
        GameObject root = NewRoot(decorated ? "ChristmasTree" : "Tree", parent, worldPos, scale);
        Transform t = root.transform;

        PresentBuilder.MakePart(t, PrimitiveType.Cylinder, new Vector3(0f, 0.6f, 0f),
            new Vector3(0.7f, 0.6f, 0.7f), Vector3.zero, new Color(0.35f, 0.22f, 0.12f));

        float[] radius = { 2.2f, 1.7f, 1.2f };
        float[] height = { 2.6f, 2.4f, 2.2f };
        float[] baseY = { 1.0f, 2.4f, 3.7f };

        Color green = Color.Lerp(new Color(0.08f, 0.38f, 0.20f), new Color(0.15f, 0.50f, 0.25f), Random.value);
        const float cap = 0.4f;

        for (int i = 0; i < 3; i++)
        {
            Cone(t, new Vector3(0f, baseY[i], 0f), radius[i], height[i], green);
            Cone(t, new Vector3(0f, baseY[i] + height[i] * (1f - cap), 0f),
                 radius[i] * cap * 1.04f, height[i] * cap * 1.04f, Snow);
        }

        if (decorated)
        {
            Color[] bulbs =
            {
                new Color(0.9f, 0.1f, 0.15f), new Color(1f, 0.85f, 0.3f),
                new Color(0.3f, 0.6f, 1f), new Color(1f, 0.5f, 0.85f)
            };

            for (int i = 0; i < 30; i++)
            {
                int tier = Random.Range(0, 3);
                float f = Random.Range(0.12f, 0.7f);
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float rad = radius[tier] * (1f - f) + 0.05f;

                Vector3 p = new Vector3(Mathf.Cos(ang) * rad, baseY[tier] + f * height[tier], Mathf.Sin(ang) * rad);
                Color c = bulbs[Random.Range(0, bulbs.Length)];

                if (i % 3 == 0)
                {
                    Ball(t, p, 0.3f, c);
                }
                else
                {
                    GlowBall(t, p, 0.17f, c);
                }
            }

            GlowBall(t, new Vector3(0f, 6.0f, 0f), 0.5f, new Color(1f, 0.85f, 0.3f));
            GameObject star = PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0f, 6.0f, 0f),
                new Vector3(0.7f, 0.12f, 0.12f), new Vector3(0f, 0f, 45f), new Color(1f, 0.85f, 0.3f));
            Glow(star, new Color(1f, 0.85f, 0.3f), 2.2f);
        }

        if (solid)
        {
            CapsuleCollider cc = root.AddComponent<CapsuleCollider>();
            cc.center = new Vector3(0f, 1.4f, 0f);
            cc.radius = 0.6f;
            cc.height = 2.8f;
        }

        return root;
    }

    public static GameObject CandyCane(Transform parent, Vector3 worldPos, float scale, float yaw)
    {
        GameObject root = new GameObject("CandyCane");
        root.transform.SetParent(parent, false);
        root.transform.position = worldPos;
        root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        root.transform.localScale = Vector3.one * scale;
        Transform t = root.transform;

        Color red = new Color(0.9f, 0.1f, 0.15f);
        Color white = new Color(0.98f, 0.98f, 0.98f);

        for (int i = 0; i < 8; i++)
        {
            PresentBuilder.MakePart(t, PrimitiveType.Cylinder, new Vector3(0f, 0.125f + i * 0.25f, 0f),
                new Vector3(0.16f, 0.125f, 0.16f), Vector3.zero, i % 2 == 0 ? red : white);
        }

        const float R = 0.35f;
        const int hook = 7;

        for (int i = 0; i < hook; i++)
        {
            float a = Mathf.PI - i * Mathf.PI / (hook - 1);
            Vector3 p = new Vector3(R + R * Mathf.Cos(a), 2f + R * Mathf.Sin(a), 0f);
            Ball(t, p, 0.2f, (i + 8) % 2 == 0 ? red : white);
        }

        return root;
    }

    public static GameObject Snowman(Transform parent, Vector3 worldPos, float scale)
    {
        GameObject root = NewRoot("Snowman", parent, worldPos, scale);
        Transform t = root.transform;

        Color coal = new Color(0.08f, 0.08f, 0.08f);

        Ball(t, new Vector3(0f, 0.7f, 0f), 1.4f, Snow);
        Ball(t, new Vector3(0f, 1.65f, 0f), 1.0f, Snow);
        Ball(t, new Vector3(0f, 2.35f, 0f), 0.7f, Snow);

        PresentBuilder.MakePart(t, PrimitiveType.Cube, new Vector3(0f, 2.33f, 0.38f),
            new Vector3(0.08f, 0.08f, 0.35f), Vector3.zero, new Color(1f, 0.5f, 0.1f));
        Ball(t, new Vector3(-0.12f, 2.45f, 0.3f), 0.08f, coal);
        Ball(t, new Vector3(0.12f, 2.45f, 0.3f), 0.08f, coal);

        for (int i = 0; i < 3; i++)
        {
            Ball(t, new Vector3(0f, 1.9f - i * 0.25f, 0.48f - i * 0.03f), 0.09f, coal);
        }

        PresentBuilder.MakePart(t, PrimitiveType.Cylinder, new Vector3(0f, 2.0f, 0f),
            new Vector3(0.62f, 0.05f, 0.62f), Vector3.zero, new Color(0.85f, 0.1f, 0.15f));

        PresentBuilder.MakePart(t, PrimitiveType.Cylinder, new Vector3(0f, 2.68f, 0f),
            new Vector3(0.65f, 0.03f, 0.65f), Vector3.zero, coal);
        PresentBuilder.MakePart(t, PrimitiveType.Cylinder, new Vector3(0f, 2.9f, 0f),
            new Vector3(0.4f, 0.22f, 0.4f), Vector3.zero, coal);

        for (int side = -1; side <= 1; side += 2)
        {
            PresentBuilder.MakePart(t, PrimitiveType.Cylinder, new Vector3(side * 0.85f, 1.8f, 0f),
                new Vector3(0.05f, 0.5f, 0.05f), new Vector3(0f, 0f, -side * 55f),
                new Color(0.4f, 0.25f, 0.12f));
        }

        SphereCollider sc = root.AddComponent<SphereCollider>();
        sc.center = new Vector3(0f, 1.3f, 0f);
        sc.radius = 0.9f;

        return root;
    }

    public static GameObject GiftStack(Transform parent, Vector3 worldPos, float scale)
    {
        GameObject root = NewRoot("GiftStack", parent, worldPos, scale);
        Transform t = root.transform;

        float s1 = Random.Range(0.8f, 1.2f);
        Gift(t, new Vector3(0f, s1 / 2f, 0f), s1, Random.Range(-20f, 20f));

        float s2 = Random.Range(0.6f, 0.9f);
        Gift(t, new Vector3(s1 * 0.85f, s2 / 2f, 0.2f), s2, Random.Range(-30f, 30f));

        float s3 = s1 * 0.55f;
        Gift(t, new Vector3(0f, s1 + s3 / 2f, 0f), s3, Random.Range(0f, 90f));

        return root;
    }

    public static GameObject LampPost(Transform parent, Vector3 worldPos)
    {
        GameObject root = NewRoot("LampPost", parent, worldPos, 1f);
        Transform t = root.transform;

        Color iron = new Color(0.15f, 0.15f, 0.18f);

        PresentBuilder.MakePart(t, PrimitiveType.Cylinder, new Vector3(0f, 1.4f, 0f),
            new Vector3(0.14f, 1.4f, 0.14f), Vector3.zero, iron);
        PresentBuilder.MakePart(t, PrimitiveType.Cylinder, new Vector3(0f, 0.15f, 0f),
            new Vector3(0.4f, 0.15f, 0.4f), Vector3.zero, iron);
        GlowBall(t, new Vector3(0f, 3.05f, 0f), 0.55f, new Color(1f, 0.85f, 0.5f));
        Cone(t, new Vector3(0f, 3.25f, 0f), 0.35f, 0.3f, iron);

        CapsuleCollider cc = root.AddComponent<CapsuleCollider>();
        cc.center = new Vector3(0f, 1.4f, 0f);
        cc.radius = 0.25f;
        cc.height = 2.8f;

        return root;
    }
}