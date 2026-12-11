using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class WhovilleBuilder : MonoBehaviour
{
    [Header("Find the platform (the name's capital letters don't matter)")]
    public string platformName = "Whoville";
    public string rampName = "LaunchRamp";

    [Header("Houses")]
    public int houseCount = 28;
    public float houseWidthOverride = 0f;     // 0 = automatic
    public int seed = 21;

    public string[] houseNames =
    {
        "Donovan", "King Mazzia", "Liam", "Josiah", "Elijah", "Brycen", "Hannah",
        "Sabastian", "Logan", "Caleb", "Tobias", "Dillon", "Aiden", "Jessica",
        "Lakoda", "Hung", "Ken", "Izabel", "Nathanael", "Aaron", "Ella",
        "Brennan", "Kanaiela", "Caleb", "Camden", "Luke", "Samuel", "Cindy Lou"
    };

    [Header("Turn parts on or off")]
    public bool houseLights = true;
    public bool plaza = true;
    public bool edgeFence = true;
    public bool entranceArch = true;

    private Transform platform;
    private Collider platformCol;
    private Bounds pb;
    private float topY;

    private Transform root;
    private Shader litShader;
    private Vector3 plazaCenter;
    private float plazaRadius;
    private bool plazaBuilt = false;
    private float houseK = 1f;

    private Dictionary<string, Material> mats = new Dictionary<string, Material>();
    private List<Material> twinkleMats = new List<Material>();
    private List<Color> twinkleColors = new List<Color>();
    private static Mesh coneMesh;

    // ------------------------------------------------------------- Start

    private IEnumerator Start()
    {
        // Wait so the mountain and the other scripts are done first
        for (int i = 0; i < 4; i++)
        {
            yield return null;
        }

        litShader = Shader.Find("Universal Render Pipeline/Lit");

        if (litShader == null)
        {
            litShader = Shader.Find("Standard");
        }

        // A whole hand-made Whoville in the Asset Library? Use it, build nothing.
        if (AssetLibrary.TrySpawnArea("Area.Whoville") != null)
        {
            yield break;
        }

        if (!FindPlatform())
        {
            yield break;
        }

        Random.State old = Random.state;
        Random.InitState(seed);

        root = new GameObject("Whoville_Generated").transform;

        SetupTwinkle();

        if (plaza) { BuildPlaza(); }

        BuildHouses();

        if (edgeFence) { BuildFence(); }
        if (entranceArch) { BuildArch(); }

        Random.state = old;
    }

    private bool FindPlatform()
    {
        foreach (Transform t in FindObjectsByType<Transform>())
        {
            if (string.Equals(t.name, platformName, System.StringComparison.OrdinalIgnoreCase))
            {
                platform = t;
                break;
            }
        }

        if (platform == null)
        {
            Debug.LogWarning("WhovilleBuilder: no object named " + platformName + " found in the scene.");
            return false;
        }

        bool has = false;

        foreach (Renderer r in platform.GetComponentsInChildren<Renderer>())
        {
            if (!has) { pb = r.bounds; has = true; }
            else { pb.Encapsulate(r.bounds); }
        }

        platformCol = platform.GetComponentInChildren<Collider>();

        if (!has && platformCol != null)
        {
            pb = platformCol.bounds;
            has = true;
        }

        if (!has)
        {
            Debug.LogWarning("WhovilleBuilder: the platform has no mesh or collider, so I can't measure it.");
            return false;
        }

        topY = pb.max.y;

        Debug.Log("WhovilleBuilder: platform '" + platform.name + "' center " + pb.center +
                  " size " + pb.size + " top " + topY.ToString("F2") +
                  (platformCol == null ? "  (NO COLLIDER FOUND)" : ""));

        return true;
    }

    private bool Surface(float x, float z, out float y)
    {
        y = topY;

        if (platformCol != null)
        {
            Ray ray = new Ray(new Vector3(x, pb.max.y + 30f, z), Vector3.down);
            RaycastHit hit;

            if (platformCol.Raycast(ray, out hit, 100f))
            {
                if (Mathf.Abs(hit.point.y - topY) > 2f)
                {
                    return false;
                }

                y = hit.point.y;
                return true;
            }

            return false;
        }

        return x >= pb.min.x && x <= pb.max.x && z >= pb.min.z && z <= pb.max.z;
    }

    // --------------------------------------------------------- Materials

    private Material Mat(Color c, float smooth = 0.25f)
    {
        string key = "m" + c.ToString() + smooth;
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

    private Material Glow(Color c, float power)
    {
        string key = "g" + c.ToString() + power;
        Material m;

        if (mats.TryGetValue(key, out m))
        {
            return m;
        }

        m = new Material(litShader);

        if (m.HasProperty("_BaseColor")) { m.SetColor("_BaseColor", c); }
        if (m.HasProperty("_Color")) { m.SetColor("_Color", c); }

        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * power);

        mats[key] = m;
        return m;
    }

    private void SetupTwinkle()
    {
        Color[] cols =
        {
            new Color(1f, 0.15f, 0.15f),
            new Color(1f, 0.8f, 0.2f),
            new Color(0.3f, 0.5f, 1f),
            new Color(0.3f, 1f, 0.4f),
            new Color(1f, 0.4f, 0.8f)
        };

        foreach (Color c in cols)
        {
            twinkleColors.Add(c);
            twinkleMats.Add(Glow(c, 2.5f));
        }
    }

    private void Update()
    {
        for (int i = 0; i < twinkleMats.Count; i++)
        {
            float k = 1.2f + 1.3f * (0.5f + 0.5f * Mathf.Sin(Time.time * 2.5f + i * 1.7f));
            twinkleMats[i].SetColor("_EmissionColor", twinkleColors[i] * k);
        }
    }

    // ------------------------------------------------------- Primitives

    private GameObject Prim(PrimitiveType type, Transform parent, Vector3 lp, Vector3 scale, Material m,
                            bool keepCollider = false)
    {
        GameObject g = GameObject.CreatePrimitive(type);

        if (!keepCollider)
        {
            Collider c = g.GetComponent<Collider>();

            if (c != null)
            {
                DestroyImmediate(c);
            }
        }

        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    private Mesh GetCone()
    {
        if (coneMesh != null)
        {
            return coneMesh;
        }

        int n = 16;
        Vector3[] v = new Vector3[n + 2];

        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            v[i] = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
        }

        v[n] = new Vector3(0f, 1f, 0f);
        v[n + 1] = Vector3.zero;

        int[] t = new int[n * 6];
        int k = 0;

        for (int i = 0; i < n; i++)
        {
            int a = i;
            int b = (i + 1) % n;

            t[k++] = a; t[k++] = n; t[k++] = b;
            t[k++] = n + 1; t[k++] = a; t[k++] = b;
        }

        coneMesh = new Mesh();
        coneMesh.vertices = v;
        coneMesh.triangles = t;
        coneMesh.RecalculateNormals();
        coneMesh.RecalculateBounds();
        return coneMesh;
    }

    private GameObject Cone(Transform parent, Vector3 lp, float diameter, float height, Material m)
    {
        GameObject g = new GameObject("Cone");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localScale = new Vector3(diameter, height, diameter);
        g.AddComponent<MeshFilter>().sharedMesh = GetCone();
        g.AddComponent<MeshRenderer>().sharedMaterial = m;
        return g;
    }

    // A roof shaped like a tent (ridge along the z axis)
    private GameObject Prism(Transform parent, Vector3 lp, float w, float h, float d, Material m)
    {
        Vector3 A = new Vector3(-w / 2f, 0f, d / 2f);
        Vector3 B = new Vector3(w / 2f, 0f, d / 2f);
        Vector3 C = new Vector3(0f, h, d / 2f);
        Vector3 A2 = new Vector3(-w / 2f, 0f, -d / 2f);
        Vector3 B2 = new Vector3(w / 2f, 0f, -d / 2f);
        Vector3 C2 = new Vector3(0f, h, -d / 2f);

        List<Vector3> v = new List<Vector3>();
        List<int> t = new List<int>();

        AddTri(v, t, A, B, C);
        AddTri(v, t, A2, C2, B2);
        AddTri(v, t, B, B2, C2);
        AddTri(v, t, B, C2, C);
        AddTri(v, t, A, C, C2);
        AddTri(v, t, A, C2, A2);

        Mesh mesh = new Mesh();
        mesh.SetVertices(v);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        GameObject g = new GameObject("Roof");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        g.AddComponent<MeshRenderer>().sharedMaterial = m;
        return g;
    }

    private void AddTri(List<Vector3> v, List<int> t, Vector3 p0, Vector3 p1, Vector3 p2)
    {
        int s = v.Count;
        v.Add(p0);
        v.Add(p1);
        v.Add(p2);
        t.Add(s);
        t.Add(s + 1);
        t.Add(s + 2);
    }

    private TextMeshPro MakeText(Transform parent, Vector3 lp, Quaternion lr, string text, float size,
                                 Color color, Vector2 rect)
    {
        GameObject g = new GameObject("Text");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localRotation = lr;

        TextMeshPro t = g.AddComponent<TextMeshPro>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = color;
        t.rectTransform.sizeDelta = rect;
        t.enableAutoSizing = true;
        t.fontSizeMin = 1f;
        t.fontSizeMax = size;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    private void Bulb(Transform parent, Vector3 lp, float size)
    {
        int i = Random.Range(0, twinkleMats.Count);
        Prim(PrimitiveType.Sphere, parent, lp, Vector3.one * size, twinkleMats[i]);
    }

    private void Stripes(Transform parent, Vector3 basePos, float height, float thick, int segs)
    {
        Material red = Mat(new Color(0.85f, 0.1f, 0.1f));
        Material white = Mat(new Color(0.97f, 0.97f, 0.97f));
        float seg = height / segs;

        for (int i = 0; i < segs; i++)
        {
            Prim(PrimitiveType.Cylinder, parent, basePos + Vector3.up * (seg * (i + 0.5f)),
                 new Vector3(thick, seg * 0.5f, thick), i % 2 == 0 ? red : white);
        }
    }

    private void MakeTree(Transform parent, Vector3 pos, float h, int bulbs)
    {
        Material trunk = Mat(new Color(0.35f, 0.22f, 0.1f));
        Material green = Mat(new Color(0.08f, 0.35f, 0.15f));
        Material white = Mat(new Color(0.95f, 0.97f, 1f));

        Prim(PrimitiveType.Cylinder, parent, pos + Vector3.up * h * 0.12f,
             new Vector3(h * 0.07f, h * 0.12f, h * 0.07f), trunk);

        float tierH = h * 0.38f;
        float[] baseY = new float[3];
        float[] widths = new float[3];

        for (int i = 0; i < 3; i++)
        {
            baseY[i] = h * (0.18f + i * 0.22f);
            widths[i] = h * (0.62f - 0.14f * i);

            Cone(parent, pos + Vector3.up * baseY[i], widths[i], tierH, green);
            Cone(parent, pos + Vector3.up * (baseY[i] + tierH * 0.5f), widths[i] * 0.56f, tierH * 0.5f, white);
        }

        Prim(PrimitiveType.Sphere, parent, pos + Vector3.up * (h + 0.1f), Vector3.one * h * 0.07f,
             Glow(new Color(1f, 0.85f, 0.3f), 3f));

        for (int i = 0; i < bulbs; i++)
        {
            int t = Random.Range(0, 3);
            float f = Random.Range(0.1f, 0.6f);
            float a = Random.Range(0f, Mathf.PI * 2f);
            float r = (1f - f) * widths[t] * 0.5f + 0.05f;

            Bulb(parent, pos + new Vector3(Mathf.Cos(a) * r, baseY[t] + f * tierH, Mathf.Sin(a) * r), 0.16f);
        }
    }

    private void Gift(Transform parent, Vector3 lp, Vector3 size, float yaw)
    {
        Color boxColor = Color.HSVToRGB(Random.value, 0.8f, 0.9f);
        GameObject box = Prim(PrimitiveType.Cube, parent, lp + Vector3.up * size.y * 0.5f, size, Mat(boxColor));
        box.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

        Material rib = Mat(new Color(1f, 1f, 1f));

        GameObject a = GameObject.CreatePrimitive(PrimitiveType.Cube);
        DestroyImmediate(a.GetComponent<Collider>());
        a.transform.SetParent(box.transform, false);
        a.transform.localScale = new Vector3(0.2f, 1.03f, 1.03f);
        a.GetComponent<Renderer>().sharedMaterial = rib;

        GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        DestroyImmediate(b.GetComponent<Collider>());
        b.transform.SetParent(box.transform, false);
        b.transform.localScale = new Vector3(1.03f, 1.03f, 0.2f);
        b.GetComponent<Renderer>().sharedMaterial = rib;
    }

    private void Snowman(Transform parent, Vector3 pos, float s, Color scarfColor)
    {
        Material white = Mat(new Color(0.96f, 0.98f, 1f));
        Material black = Mat(new Color(0.05f, 0.05f, 0.05f));
        Material orange = Mat(new Color(1f, 0.5f, 0.1f));
        Material scarf = Mat(scarfColor);

        Prim(PrimitiveType.Sphere, parent, pos + Vector3.up * 0.55f * s, Vector3.one * 1.1f * s, white);
        Prim(PrimitiveType.Sphere, parent, pos + Vector3.up * 1.4f * s, Vector3.one * 0.8f * s, white);
        Prim(PrimitiveType.Sphere, parent, pos + Vector3.up * 2.05f * s, Vector3.one * 0.55f * s, white);

        Prim(PrimitiveType.Cylinder, parent, pos + Vector3.up * 2.32f * s, new Vector3(0.6f, 0.03f, 0.6f) * s, black);
        Prim(PrimitiveType.Cylinder, parent, pos + Vector3.up * 2.5f * s, new Vector3(0.38f, 0.2f, 0.38f) * s, black);
        Prim(PrimitiveType.Cylinder, parent, pos + Vector3.up * 1.8f * s, new Vector3(0.62f, 0.04f, 0.62f) * s, scarf);

        GameObject nose = Cone(parent, pos + new Vector3(0f, 2.05f * s, 0.25f * s), 0.1f * s, 0.35f * s, orange);
        nose.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        Prim(PrimitiveType.Sphere, parent, pos + new Vector3(0.1f * s, 2.12f * s, 0.24f * s), Vector3.one * 0.06f * s, black);
        Prim(PrimitiveType.Sphere, parent, pos + new Vector3(-0.1f * s, 2.12f * s, 0.24f * s), Vector3.one * 0.06f * s, black);
    }

    // ------------------------------------------------------------ Plaza

    private void BuildPlaza()
    {
        float D = Mathf.Min(pb.size.x, pb.size.z);
        float y;

        if (!Surface(pb.center.x, pb.center.z, out y))
        {
            Debug.LogWarning("WhovilleBuilder: the middle of the platform has no surface, so the plaza was skipped.");
            return;
        }

        plazaCenter = new Vector3(pb.center.x, y, pb.center.z);
        plazaRadius = Mathf.Clamp(D * 0.09f, 3f, 14f);
        plazaBuilt = true;

        Transform g = new GameObject("Plaza").transform;
        g.SetParent(root, false);

        Prim(PrimitiveType.Cylinder, g, plazaCenter + Vector3.up * 0.05f,
             new Vector3(plazaRadius * 2f, 0.05f, plazaRadius * 2f), Mat(new Color(0.92f, 0.9f, 0.86f)));

        float treeH = Mathf.Clamp(D * 0.22f, 7f, 18f);
        MakeTree(g, plazaCenter, treeH, 50);

        // Presents around the tree
        for (int i = 0; i < 10; i++)
        {
            float a = i * Mathf.PI * 2f / 10f + 0.3f;
            float r = plazaRadius * 0.55f;

            Gift(g, plazaCenter + new Vector3(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r),
                 Vector3.one * Random.Range(0.5f, 1.1f), Random.Range(0f, 360f));
        }

        // Candy-cane posts around the plaza edge
        for (int i = 0; i < 24; i++)
        {
            float a = i * Mathf.PI * 2f / 24f;
            Vector3 p = plazaCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * plazaRadius * 0.96f;

            Stripes(g, p, 1.0f, 0.18f, 2);
            Bulb(g, p + Vector3.up * 1.1f, 0.26f);
        }

        // Lamp posts with real lights
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI * 2f / 6f + 0.26f;
            Vector3 p = plazaCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * plazaRadius * 1.2f;

            Stripes(g, p, 4.5f, 0.2f, 5);
            Prim(PrimitiveType.Sphere, g, p + Vector3.up * 4.7f, Vector3.one * 0.6f, Glow(new Color(1f, 0.85f, 0.55f), 3f));

            GameObject l = new GameObject("Light");
            l.transform.SetParent(g, false);
            l.transform.position = p + Vector3.up * 4.7f;

            Light light = l.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.85f, 0.55f);
            light.intensity = 2.2f;
            light.range = 14f;
            light.shadows = LightShadows.None;
        }
    }

    // ------------------------------------------------------------ Houses

    private Vector3 RingPoint(float angle, float frac)
    {
        return new Vector3(pb.center.x + Mathf.Cos(angle) * frac * pb.size.x, 0f,
                           pb.center.z + Mathf.Sin(angle) * frac * pb.size.z);
    }

    private void BuildHouses()
    {
        float D = Mathf.Min(pb.size.x, pb.size.z);
        float houseW = houseWidthOverride > 0f ? houseWidthOverride : Mathf.Clamp(D * 0.08f, 2f, 14f);
        houseK = houseW / 6f;

        int n1 = houseCount / 2;
        int n2 = houseCount - n1;

        List<Vector3> slots = new List<Vector3>();

        for (int i = 0; i < n1; i++)
        {
            slots.Add(RingPoint(i * Mathf.PI * 2f / n1 + 0.1f, 0.41f));
        }

        for (int i = 0; i < n2; i++)
        {
            slots.Add(RingPoint((i + 0.5f) * Mathf.PI * 2f / n2 + 0.1f, 0.24f));
        }

        Vector3 c = pb.center;
        float[] shrink = { 1f, 0.88f, 0.76f };
        int built = 0;

        for (int i = 0; i < slots.Count; i++)
        {
            bool placed = false;

            foreach (float s in shrink)
            {
                Vector3 p = c + (slots[i] - c) * s;
                float y;

                if (!Surface(p.x, p.z, out y))
                {
                    continue;
                }

                Vector3 toCenter = c - p;
                toCenter.y = 0f;

                if (toCenter.sqrMagnitude < 0.01f)
                {
                    toCenter = Vector3.forward;
                }

                toCenter.Normalize();

                // The doorway also needs ground in front of it
                float fy;

                if (!Surface(p.x + toCenter.x * houseW * 0.8f, p.z + toCenter.z * houseW * 0.8f, out fy))
                {
                    continue;
                }

                string label = houseNames[i % houseNames.Length];

                BuildHouse(i, new Vector3(p.x, y, p.z), Quaternion.LookRotation(toCenter, Vector3.up), label);
                placed = true;
                built++;
                break;
            }

            if (!placed)
            {
                Debug.LogWarning("WhovilleBuilder: house " + (i + 1) + " didn't fit on the platform.");
            }
        }

        Debug.Log("WhovilleBuilder: built " + built + " of " + houseCount + " houses.");
    }

    private void BuildHouse(int index, Vector3 pos, Quaternion rot, string label)
    {
        Random.InitState(seed + index * 131 + 7);

        float k = houseK;
        bool king = label.StartsWith("King");

        GameObject house = new GameObject("House_" + label);
        house.transform.SetParent(root, false);
        house.transform.position = pos;
        house.transform.rotation = rot;
        house.transform.localScale = Vector3.one * k;
        Transform h = house.transform;

        float hue = Mathf.Repeat(index * 0.618034f + 0.05f, 1f);
        Color wallC = Color.HSVToRGB(hue, Random.Range(0.4f, 0.7f), Random.Range(0.85f, 0.98f));
        Color trimC = Color.HSVToRGB(Mathf.Repeat(hue + 0.08f, 1f), 0.2f, 1f);
        Color roofC = Color.HSVToRGB(Mathf.Repeat(hue + 0.5f, 1f), Random.Range(0.55f, 0.85f), Random.Range(0.6f, 0.9f));
        Color accentC = Color.HSVToRGB(Mathf.Repeat(hue + 0.33f, 1f), 0.8f, 0.95f);

        if (king)
        {
            roofC = new Color(0.95f, 0.75f, 0.15f);
        }

        Material mWall = Mat(wallC, 0.15f);
        Material mTrim = Mat(trimC);
        Material mRoof = Mat(roofC, 0.3f);
        Material mAccent = Mat(accentC);
        Material white = Mat(new Color(0.97f, 0.98f, 1f));
        Material wood = Mat(new Color(0.45f, 0.3f, 0.15f));
        Material glass = Glow(new Color(1f, 0.85f, 0.45f), 1.8f);

        float w = 6f * Random.Range(0.9f, 1.2f);
        float d = w * Random.Range(0.85f, 1.1f);
        float H = Random.Range(3.4f, 4.0f);
        bool twoStory = (index % 5 == 3);
        float t = 0.3f;
        float doorW = 1.7f;
        float doorH = 2.3f;
        float floorY = 0.2f;
        float side = (index % 2 == 0) ? 1f : -1f;

        // Everything from here to the wreath is the house "shell".
        // If an artist made a house model, the shell is still built (for its
        // colliders) but hidden, and the artist's model is shown instead.
        int shellStart = h.childCount;

        // Floor and ceiling
        Prim(PrimitiveType.Cube, h, new Vector3(0f, 0.1f, 0f), new Vector3(w + 0.3f, 0.2f, d + 0.3f), wood);
        Prim(PrimitiveType.Cube, h, new Vector3(0f, floorY + H + 0.1f, 0f), new Vector3(w, 0.2f, d), mWall);

        // Walls (with a doorway in the front)
        float wy = floorY + H * 0.5f;
        float pw = (w - doorW) * 0.5f;

        Prim(PrimitiveType.Cube, h, new Vector3(0f, wy, -d * 0.5f + t * 0.5f), new Vector3(w, H, t), mWall, true);
        Prim(PrimitiveType.Cube, h, new Vector3(-w * 0.5f + t * 0.5f, wy, 0f), new Vector3(t, H, d), mWall, true);
        Prim(PrimitiveType.Cube, h, new Vector3(w * 0.5f - t * 0.5f, wy, 0f), new Vector3(t, H, d), mWall, true);
        Prim(PrimitiveType.Cube, h, new Vector3(-(doorW * 0.5f + pw * 0.5f), wy, d * 0.5f - t * 0.5f), new Vector3(pw, H, t), mWall, true);
        Prim(PrimitiveType.Cube, h, new Vector3(doorW * 0.5f + pw * 0.5f, wy, d * 0.5f - t * 0.5f), new Vector3(pw, H, t), mWall, true);

        float lh = H - doorH;
        Prim(PrimitiveType.Cube, h, new Vector3(0f, floorY + doorH + lh * 0.5f, d * 0.5f - t * 0.5f), new Vector3(doorW, lh, t), mWall, true);

        // Door frame
        Prim(PrimitiveType.Cube, h, new Vector3(-doorW * 0.5f, floorY + doorH * 0.5f, d * 0.5f + 0.02f), new Vector3(0.15f, doorH, 0.14f), mTrim);
        Prim(PrimitiveType.Cube, h, new Vector3(doorW * 0.5f, floorY + doorH * 0.5f, d * 0.5f + 0.02f), new Vector3(0.15f, doorH, 0.14f), mTrim);
        Prim(PrimitiveType.Cube, h, new Vector3(0f, floorY + doorH, d * 0.5f + 0.02f), new Vector3(doorW + 0.3f, 0.15f, 0.14f), mTrim);

        // Windows (front and sides)
        float winY = floorY + H * 0.58f;

        for (int s = -1; s <= 1; s += 2)
        {
            float x = s * (doorW * 0.5f + pw * 0.5f);

            Prim(PrimitiveType.Cube, h, new Vector3(x, winY, d * 0.5f + 0.01f), new Vector3(1.5f, 1.3f, 0.08f), mTrim);
            Prim(PrimitiveType.Cube, h, new Vector3(x, winY, d * 0.5f + 0.05f), new Vector3(1.2f, 1.0f, 0.06f), glass);
            Prim(PrimitiveType.Cube, h, new Vector3(x, winY, d * 0.5f + 0.09f), new Vector3(0.08f, 1.0f, 0.05f), mTrim);
            Prim(PrimitiveType.Cube, h, new Vector3(x, winY, d * 0.5f + 0.09f), new Vector3(1.2f, 0.08f, 0.05f), mTrim);

            Prim(PrimitiveType.Cube, h, new Vector3(s * (w * 0.5f + 0.01f), winY, 0f), new Vector3(0.08f, 1.3f, 1.5f), mTrim);
            Prim(PrimitiveType.Cube, h, new Vector3(s * (w * 0.5f + 0.05f), winY, 0f), new Vector3(0.06f, 1.0f, 1.2f), glass);
        }

        // Second story (a few houses)
        float ws = w;
        float ds = d;
        float roofBase = floorY + H + 0.2f;

        if (twoStory)
        {
            ws = w * 0.88f;
            ds = d * 0.88f;
            float H2 = H * 0.85f;

            Prim(PrimitiveType.Cube, h, new Vector3(0f, roofBase + H2 * 0.5f, 0f), new Vector3(ws, H2, ds), mWall);

            for (int s = -1; s <= 1; s += 2)
            {
                Prim(PrimitiveType.Cube, h, new Vector3(s * ws * 0.22f, roofBase + H2 * 0.55f, ds * 0.5f + 0.02f), new Vector3(1.2f, 1.1f, 0.06f), mTrim);
                Prim(PrimitiveType.Cube, h, new Vector3(s * ws * 0.22f, roofBase + H2 * 0.55f, ds * 0.5f + 0.05f), new Vector3(0.95f, 0.85f, 0.06f), glass);
            }

            roofBase += H2;
        }

        // Roof: 8 different styles
        int type = (index * 3 + 1) % 8;
        float roofTop = BuildRoof(h, type, roofBase, ws, ds, mRoof, mAccent, mTrim, white, accentC, roofC);

        if (king)
        {
            Prim(PrimitiveType.Sphere, h, new Vector3(0f, roofTop + 0.6f, 0f), Vector3.one * 0.9f, Glow(new Color(1f, 0.85f, 0.2f), 3f));
        }

        // Door mat and wreath
        Prim(PrimitiveType.Cube, h, new Vector3(0f, 0.22f, d * 0.5f + 0.6f), new Vector3(1.6f, 0.04f, 0.9f), Mat(new Color(0.7f, 0.1f, 0.12f)));

        if (index % 4 != 1)
        {
            Material green = Mat(new Color(0.1f, 0.45f, 0.2f));

            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 2f / 10f;
                Prim(PrimitiveType.Sphere, h, new Vector3(Mathf.Cos(a) * 0.28f, floorY + doorH + lh * 0.5f + Mathf.Sin(a) * 0.28f, d * 0.5f + 0.12f),
                     Vector3.one * 0.15f, green);
            }

            Prim(PrimitiveType.Sphere, h, new Vector3(0f, floorY + doorH + lh * 0.5f - 0.3f, d * 0.5f + 0.15f), Vector3.one * 0.16f, Mat(new Color(0.85f, 0.1f, 0.12f)));
        }

        // Artist house model? "House_<Name>" wins over the general "House" slot.
        int shellEnd = h.childCount;
        GameObject art = AssetLibrary.TrySpawn("House_" + label, h, pos, rot, 1f, index);

        if (art == null)
        {
            art = AssetLibrary.TrySpawn("House", h, pos, rot, 1f, index);
        }

        if (art != null)
        {
            for (int c = shellStart; c < shellEnd; c++)
            {
                foreach (Renderer r in h.GetChild(c).GetComponentsInChildren<Renderer>())
                {
                    r.enabled = false;
                }
            }
        }

        // Inside: rug, bed, and the sleeping Who
        BuildInterior(h, index, d, t, floorY, accentC, hue);

        // Exterior decorations: 3 different ones per house
        List<int> pool = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7 };

        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            int tmp = pool[i];
            pool[i] = pool[j];
            pool[j] = tmp;
        }

        for (int n = 0; n < 3; n++)
        {
            Decorate(h, pool[n], w, d, H, floorY, doorW, side, accentC, mTrim);
        }

        // Name sign (on the opposite side of the decorations)
        BuildSign(h, label, king, w, d, doorW, -side);

        // Light inside
        if (houseLights)
        {
            GameObject l = new GameObject("InteriorLight");
            l.transform.SetParent(h, false);
            l.transform.localPosition = new Vector3(0f, floorY + H * 0.7f, 0f);

            Light light = l.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.82f, 0.5f);
            light.intensity = 1.4f;
            light.range = 7f * k;
            light.shadows = LightShadows.None;
        }

        // Path from the plaza to the door
        if (plazaBuilt)
        {
            Vector3 fwd = rot * Vector3.forward;
            Vector3 door = pos + fwd * (d * 0.5f + 1.2f) * k;
            Vector3 toDoor = door - plazaCenter;
            toDoor.y = 0f;
            float len = toDoor.magnitude - plazaRadius;

            if (len > 0.5f)
            {
                Vector3 mid = plazaCenter + toDoor.normalized * (plazaRadius + len * 0.5f);

                GameObject path = Prim(PrimitiveType.Cube, root, new Vector3(mid.x, pos.y + 0.03f, mid.z),
                                       new Vector3(1.6f * k, 0.04f, len), Mat(new Color(0.88f, 0.85f, 0.8f)));
                path.transform.rotation = Quaternion.LookRotation(toDoor.normalized, Vector3.up);
            }
        }
    }

    private float BuildRoof(Transform h, int type, float rb, float ws, float ds, Material mRoof, Material mAccent,
                            Material mTrim, Material white, Color accentC, Color roofC)
    {
        float top = rb + 1f;
        Material gold = Glow(accentC, 2f);

        switch (type)
        {
            case 0: // Classic pointy Who-hat roof
                {
                    float R = Mathf.Max(ws, ds) * 1.25f;
                    float ch = ws * 1.0f + Random.Range(0f, 0.8f);

                    Cone(h, new Vector3(0f, rb, 0f), R, ch, mRoof);
                    Cone(h, new Vector3(0f, rb + ch * 0.55f, 0f), R * 0.5f, ch * 0.45f, white);
                    Prim(PrimitiveType.Sphere, h, new Vector3(0f, rb + ch, 0f), Vector3.one * 0.5f, gold);
                    top = rb + ch;
                    break;
                }
            case 1: // Tent roof with a chimney
                {
                    float ph = ws * 0.55f;

                    Prism(h, new Vector3(0f, rb, 0f), ws + 0.8f, ph, ds + 0.8f, mRoof);
                    Prim(PrimitiveType.Cube, h, new Vector3(0f, rb + ph + 0.04f, 0f), new Vector3(0.3f, 0.12f, ds + 0.8f), white);
                    Chimney(h, new Vector3(ws * 0.38f, rb, -ds * 0.22f), white);
                    top = rb + ph;
                    break;
                }
            case 2: // Onion dome
                {
                    Prim(PrimitiveType.Sphere, h, new Vector3(0f, rb + ws * 0.35f, 0f), new Vector3(ws * 0.95f, ws * 0.7f, ds * 0.95f), mRoof);
                    Cone(h, new Vector3(0f, rb + ws * 0.68f, 0f), 0.5f, 1.4f, mAccent);
                    Prim(PrimitiveType.Sphere, h, new Vector3(0f, rb + ws * 0.68f + 1.4f, 0f), Vector3.one * 0.35f, gold);
                    top = rb + ws * 0.68f + 1.4f;
                    break;
                }
            case 3: // Flat roof with candy canes and a star
                {
                    Prim(PrimitiveType.Cube, h, new Vector3(0f, rb + 0.12f, 0f), new Vector3(ws + 0.5f, 0.28f, ds + 0.5f), mRoof);
                    Prim(PrimitiveType.Cube, h, new Vector3(0f, rb + 0.3f, 0f), new Vector3(ws + 0.2f, 0.1f, ds + 0.2f), white);

                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Stripes(h, new Vector3(sx * (ws * 0.5f + 0.1f), rb, sz * (ds * 0.5f + 0.1f)), 0.9f, 0.2f, 2);
                        }
                    }

                    Chimney(h, new Vector3(ws * 0.3f, rb, -ds * 0.2f), white);
                    Prim(PrimitiveType.Cylinder, h, new Vector3(0f, rb + 0.9f, 0f), new Vector3(0.1f, 0.6f, 0.1f), mTrim);
                    Prim(PrimitiveType.Sphere, h, new Vector3(0f, rb + 1.7f, 0f), Vector3.one * 0.8f, gold);
                    top = rb + 1.7f;
                    break;
                }
            case 4: // Crooked tall cone
                {
                    float R = Mathf.Max(ws, ds) * 1.2f;
                    float ch = ws * 1.6f;

                    GameObject c = Cone(h, new Vector3(0f, rb, 0f), R, ch, mRoof);
                    c.transform.localRotation = Quaternion.Euler(8f, 0f, -10f);
                    Prim(PrimitiveType.Sphere, h, new Vector3(-ch * 0.17f, rb + ch * 0.98f, ch * 0.14f), Vector3.one * 0.45f, gold);
                    top = rb + ch;
                    break;
                }
            case 5: // Stepped pyramid
                {
                    Prim(PrimitiveType.Cube, h, new Vector3(0f, rb + 0.2f, 0f), new Vector3(ws + 0.6f, 0.4f, ds + 0.6f), mRoof);
                    Prim(PrimitiveType.Cube, h, new Vector3(0f, rb + 0.6f, 0f), new Vector3(ws * 0.72f, 0.4f, ds * 0.72f), mAccent);
                    Prim(PrimitiveType.Cube, h, new Vector3(0f, rb + 1.0f, 0f), new Vector3(ws * 0.45f, 0.4f, ds * 0.45f), mRoof);
                    Cone(h, new Vector3(0f, rb + 1.2f, 0f), ws * 0.4f, 1.6f, mAccent);
                    Chimney(h, new Vector3(ws * 0.38f, rb, -ds * 0.38f), white);
                    top = rb + 2.8f;
                    break;
                }
            case 6: // Mushroom roof
                {
                    Cone(h, new Vector3(0f, rb, 0f), ws * 1.7f, ws * 0.55f, mRoof);
                    Prim(PrimitiveType.Sphere, h, new Vector3(0f, rb + ws * 0.55f, 0f), Vector3.one * 0.7f, mAccent);

                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI * 2f / 6f;
                        float r = ws * 0.5f;
                        float hh = ws * 0.55f * (1f - r / (ws * 0.85f));
                        Prim(PrimitiveType.Sphere, h, new Vector3(Mathf.Cos(a) * r, rb + hh + 0.05f, Mathf.Sin(a) * r), new Vector3(0.4f, 0.15f, 0.4f), white);
                    }

                    top = rb + ws * 0.55f + 0.4f;
                    break;
                }
            default: // Two spires
                {
                    Prim(PrimitiveType.Cube, h, new Vector3(0f, rb + 0.15f, 0f), new Vector3(ws + 0.5f, 0.3f, ds + 0.5f), mTrim);
                    Cone(h, new Vector3(-ws * 0.25f, rb + 0.3f, 0f), ws * 0.6f, ws * 1.1f, mRoof);
                    Cone(h, new Vector3(ws * 0.25f, rb + 0.3f, 0f), ws * 0.6f, ws * 0.8f, mAccent);
                    Prim(PrimitiveType.Sphere, h, new Vector3(-ws * 0.25f, rb + 0.3f + ws * 1.1f, 0f), Vector3.one * 0.35f, gold);
                    Prim(PrimitiveType.Sphere, h, new Vector3(ws * 0.25f, rb + 0.3f + ws * 0.8f, 0f), Vector3.one * 0.35f, gold);
                    top = rb + 0.3f + ws * 1.1f;
                    break;
                }
        }

        return top;
    }

    private void Chimney(Transform h, Vector3 basePos, Material white)
    {
        Material brick = Mat(new Color(0.6f, 0.25f, 0.2f));

        Prim(PrimitiveType.Cube, h, basePos + Vector3.up * 1.0f, new Vector3(0.6f, 2.0f, 0.6f), brick);
        Prim(PrimitiveType.Cube, h, basePos + Vector3.up * 2.05f, new Vector3(0.75f, 0.15f, 0.75f), white);

        for (int i = 0; i < 3; i++)
        {
            Prim(PrimitiveType.Sphere, h, basePos + new Vector3(0.1f * i, 2.5f + i * 0.5f, 0f),
                 Vector3.one * (0.35f + i * 0.12f), white);
        }
    }

    private void BuildInterior(Transform h, int index, float d, float t, float floorY, Color accentC, float hue)
    {
        Material wood = Mat(new Color(0.45f, 0.3f, 0.15f));
        Material white = Mat(new Color(0.97f, 0.97f, 0.97f));
        Material skin = Mat(Color.HSVToRGB(Random.Range(0.02f, 0.1f), 0.25f, 0.98f), 0.35f);
        Color hairColor = Color.HSVToRGB(Random.Range(0f, 1f), Random.Range(0.3f, 0.8f), Random.Range(0.4f, 0.95f));
        Material hair = Mat(hairColor, 0.3f);
        Material dark = Mat(new Color(0.15f, 0.08f, 0.08f));
        Material pink = Mat(new Color(1f, 0.55f, 0.55f));

        float bedZ = -d * 0.5f + t + 1.25f;

        Prim(PrimitiveType.Cylinder, h, new Vector3(0f, floorY + 0.03f, 0.4f), new Vector3(2.8f, 0.02f, 2.8f), Mat(accentC));

        Prim(PrimitiveType.Cube, h, new Vector3(0f, floorY + 0.3f, bedZ), new Vector3(1.5f, 0.5f, 2.3f), wood);
        Prim(PrimitiveType.Cube, h, new Vector3(0f, floorY + 0.62f, bedZ), new Vector3(1.4f, 0.22f, 2.2f),
             Mat(Color.HSVToRGB(Mathf.Repeat(hue + 0.15f, 1f), 0.4f, 1f)));
        Prim(PrimitiveType.Cube, h, new Vector3(0f, floorY + 0.82f, bedZ - 0.8f), new Vector3(0.95f, 0.2f, 0.55f), white);
        Prim(PrimitiveType.Cube, h, new Vector3(0f, floorY + 0.85f, bedZ + 0.35f), new Vector3(1.45f, 0.3f, 1.4f),
             Mat(Color.HSVToRGB(Mathf.Repeat(hue + 0.6f, 1f), 0.7f, 0.9f)));

        // The sleeping Who (face turned toward the door)
        float hy = floorY + 1.1f;
        float hz = bedZ - 0.78f;

        Prim(PrimitiveType.Sphere, h, new Vector3(0f, hy, hz), Vector3.one * 0.62f, skin);
        Prim(PrimitiveType.Sphere, h, new Vector3(0.14f, hy + 0.02f, hz + 0.28f), new Vector3(0.14f, 0.025f, 0.03f), dark);
        Prim(PrimitiveType.Sphere, h, new Vector3(-0.14f, hy + 0.02f, hz + 0.28f), new Vector3(0.14f, 0.025f, 0.03f), dark);
        Prim(PrimitiveType.Sphere, h, new Vector3(0f, hy - 0.05f, hz + 0.31f), Vector3.one * 0.1f, pink);
        Prim(PrimitiveType.Sphere, h, new Vector3(0.2f, hy - 0.08f, hz + 0.26f), new Vector3(0.12f, 0.08f, 0.04f), pink);
        Prim(PrimitiveType.Sphere, h, new Vector3(-0.2f, hy - 0.08f, hz + 0.26f), new Vector3(0.12f, 0.08f, 0.04f), pink);
        Prim(PrimitiveType.Sphere, h, new Vector3(0f, hy - 0.16f, hz + 0.28f), new Vector3(0.1f, 0.03f, 0.03f), dark);

        GameObject tuft = Cone(h, new Vector3(0f, hy + 0.28f, hz), 0.3f, 0.7f, hair);
        tuft.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-18f, 18f));
        Cone(h, new Vector3(0.18f, hy + 0.25f, hz), 0.18f, 0.4f, hair);

        // A little interior glow-ball and gifts
        Prim(PrimitiveType.Sphere, h, new Vector3(0.95f, floorY + 0.5f, bedZ - 0.2f), Vector3.one * 0.25f,
             Glow(new Color(1f, 0.8f, 0.4f), 2f));

        // Interaction: a box that reaches out to the doorway
        GameObject sleeper = new GameObject("Sleeper");
        sleeper.transform.SetParent(h, false);
        sleeper.transform.localPosition = new Vector3(0f, floorY + 1f, bedZ + 0.4f);

        BoxCollider box = sleeper.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0f, 0.9f);
        box.size = new Vector3(1.9f, 2.0f, 3.4f);

        GameObject spot = new GameObject("GiftSpot");
        spot.transform.SetParent(h, false);
        spot.transform.localPosition = new Vector3(0f, floorY, d * 0.5f - 0.7f);

        SleepingWho sw = sleeper.AddComponent<SleepingWho>();
        sw.presentsToGive = 1;
        sw.giftSpot = spot.transform;

        // Floating Z z z above the roof
        TextMeshPro z = MakeText(h, new Vector3(0f, floorY + 9.5f, 0f), Quaternion.identity, "Z z z", 6f,
                                 new Color(0.85f, 0.9f, 1f), new Vector2(4f, 1.5f));
        sw.zText = z;
        sw.whoName = h.name.Replace("House_", "");
    }

    private void Decorate(Transform h, int kind, float w, float d, float H, float floorY, float doorW, float side,
                          Color accentC, Material mTrim)
    {
        switch (kind)
        {
            case 0: // Lights along the front edge of the roof
                {
                    for (int j = 0; j <= 11; j++)
                    {
                        float x = -w * 0.5f + j * (w / 11f);
                        float y = floorY + H - 0.05f - 0.18f * Mathf.Sin(Mathf.PI * j / 11f);
                        Bulb(h, new Vector3(x, y, d * 0.5f + 0.15f), 0.2f);
                    }

                    break;
                }
            case 1: // Snowman
                {
                    Snowman(h, new Vector3(side * (w * 0.5f + 1.4f), 0f, d * 0.25f), 0.9f, accentC);
                    break;
                }
            case 2: // Small pine
                {
                    MakeTree(h, new Vector3(side * (w * 0.5f + 1.5f), 0f, -d * 0.2f), 3.6f, 8);
                    break;
                }
            case 3: // Pile of gifts by the door
                {
                    float x = side * (doorW * 0.5f + 1.1f);

                    Gift(h, new Vector3(x, 0.2f, d * 0.5f + 0.8f), new Vector3(0.7f, 0.6f, 0.7f), 15f);
                    Gift(h, new Vector3(x + side * 0.7f, 0.2f, d * 0.5f + 0.6f), new Vector3(0.55f, 0.5f, 0.55f), -20f);
                    Gift(h, new Vector3(x + side * 0.1f, 0.8f, d * 0.5f + 0.8f), new Vector3(0.45f, 0.4f, 0.45f), 40f);
                    break;
                }
            case 4: // Lamp post
                {
                    Vector3 p = new Vector3(side * (w * 0.5f + 0.8f), 0.2f, d * 0.5f + 0.8f);

                    Stripes(h, p, 2.8f, 0.16f, 4);
                    Prim(PrimitiveType.Sphere, h, p + Vector3.up * 3.0f, Vector3.one * 0.5f, Glow(new Color(1f, 0.85f, 0.55f), 3f));
                    break;
                }
            case 5: // Candy-cane fence along the side
                {
                    for (int j = 0; j < 5; j++)
                    {
                        float z = -d * 0.4f + j * (d * 0.8f / 4f);
                        Vector3 p = new Vector3(side * (w * 0.5f + 2.3f), 0.2f, z);

                        Stripes(h, p, 1.0f, 0.15f, 2);
                        Bulb(h, p + Vector3.up * 1.1f, 0.22f);
                    }

                    break;
                }
            case 6: // Big ornament on a stand
                {
                    Vector3 p = new Vector3(side * (w * 0.5f + 1.5f), 0.2f, d * 0.3f);

                    Prim(PrimitiveType.Cylinder, h, p + Vector3.up * 0.6f, new Vector3(0.12f, 0.6f, 0.12f), mTrim);
                    Prim(PrimitiveType.Sphere, h, p + Vector3.up * 1.7f, Vector3.one * 1.2f, Mat(accentC, 0.9f));
                    Prim(PrimitiveType.Cylinder, h, p + Vector3.up * 2.35f, new Vector3(0.2f, 0.08f, 0.2f), Glow(new Color(1f, 0.85f, 0.2f), 2f));
                    break;
                }
            default: // Icicles under the front edge
                {
                    Material ice = Glow(new Color(0.8f, 0.93f, 1f), 0.8f);

                    for (int j = 0; j < 14; j++)
                    {
                        float x = -w * 0.5f + 0.2f + j * ((w - 0.4f) / 13f);
                        GameObject c = Cone(h, new Vector3(x, floorY + H, d * 0.5f + 0.1f), 0.12f, Random.Range(0.3f, 0.7f), ice);
                        c.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);
                    }

                    break;
                }
        }
    }

    private void BuildSign(Transform h, string label, bool king, float w, float d, float doorW, float side)
    {
        Material wood = Mat(new Color(0.45f, 0.3f, 0.15f));
        Material board = king ? Mat(new Color(0.95f, 0.75f, 0.15f), 0.6f) : wood;
        Material white = Mat(new Color(0.97f, 0.98f, 1f));

        float x = side * (doorW * 0.5f + 1.5f);
        float z = d * 0.5f + 2.6f;

        Prim(PrimitiveType.Cube, h, new Vector3(x, 1.1f, z), new Vector3(0.16f, 1.8f, 0.16f), wood);
        Prim(PrimitiveType.Cube, h, new Vector3(x, 2.0f, z), new Vector3(3.0f, 0.8f, 0.14f), board);
        Prim(PrimitiveType.Cube, h, new Vector3(x, 2.42f, z), new Vector3(3.1f, 0.12f, 0.22f), white);

        // The text faces the plaza (the viewer looks toward the house, so the text points away: -z)
        Color textColor = king ? new Color(0.35f, 0.1f, 0.05f) : new Color(1f, 0.95f, 0.8f);

        MakeText(h, new Vector3(x, 2.0f, z + 0.09f), Quaternion.Euler(0f, 180f, 0f), label, 5f, textColor,
                 new Vector2(2.8f, 0.7f));

        if (king)
        {
            Material gold = Glow(new Color(1f, 0.82f, 0.2f), 1.5f);

            Prim(PrimitiveType.Cylinder, h, new Vector3(x, 2.62f, z), new Vector3(0.9f, 0.08f, 0.9f), gold);

            for (int i = 0; i < 5; i++)
            {
                float cx = x + (i - 2) * 0.32f;
                Cone(h, new Vector3(cx, 2.68f, z), 0.28f, 0.5f - Mathf.Abs(i - 2) * 0.08f, gold);
                Prim(PrimitiveType.Sphere, h, new Vector3(cx, 3.2f - Mathf.Abs(i - 2) * 0.08f, z), Vector3.one * 0.12f,
                     Glow(new Color(1f, 0.2f, 0.3f), 2f));
            }
        }
    }

    // ------------------------------------------------------------- Fence

    private void BuildFence()
    {
        Transform g = new GameObject("EdgeFence").transform;
        g.SetParent(root, false);

        Vector3 min = new Vector3(pb.min.x + 1.2f, 0f, pb.min.z + 1.2f);
        Vector3 max = new Vector3(pb.max.x - 1.2f, 0f, pb.max.z - 1.2f);

        float step = 4.5f;
        int count = 0;

        for (float x = min.x; x <= max.x && count < 160; x += step)
        {
            count += Post(g, x, min.z);
            count += Post(g, x, max.z);
        }

        for (float z = min.z + step; z < max.z && count < 160; z += step)
        {
            count += Post(g, min.x, z);
            count += Post(g, max.x, z);
        }
    }

    private int Post(Transform g, float x, float z)
    {
        float y;

        if (!Surface(x, z, out y))
        {
            return 0;
        }

        Stripes(g, new Vector3(x, y, z), 1.3f, 0.2f, 3);
        Bulb(g, new Vector3(x, y + 1.45f, z), 0.3f);
        return 1;
    }

    // -------------------------------------------------------------- Arch

    private void BuildArch()
    {
        Transform ramp = null;

        foreach (Transform t in FindObjectsByType<Transform>())
        {
            if (string.Equals(t.name, rampName, System.StringComparison.OrdinalIgnoreCase))
            {
                ramp = t;
                break;
            }
        }

        if (ramp == null)
        {
            Debug.Log("WhovilleBuilder: no ramp named " + rampName + " found, so there is no welcome arch.");
            return;
        }

        Vector3 dir = ramp.position - pb.center;
        dir.y = 0f;

        if (dir.sqrMagnitude < 1f)
        {
            return;
        }

        dir.Normalize();

        float extent = Mathf.Abs(dir.x) * pb.extents.x + Mathf.Abs(dir.z) * pb.extents.z;
        Vector3 p = Vector3.zero;
        bool ok = false;
        float y = topY;

        for (float back = 3f; back < extent; back += 1.5f)
        {
            Vector3 c = pb.center + dir * (extent - back);

            if (Surface(c.x, c.z, out y))
            {
                p = c;
                ok = true;
                break;
            }
        }

        if (!ok)
        {
            Debug.LogWarning("WhovilleBuilder: couldn't find a spot for the welcome arch.");
            return;
        }

        Transform g = new GameObject("WelcomeArch").transform;
        g.SetParent(root, false);

        Vector3 perp = Vector3.Cross(Vector3.up, dir);
        float gap = 9f;
        float height = 7f;

        Vector3 left = new Vector3(p.x, y, p.z) - perp * gap * 0.5f;
        Vector3 rightP = new Vector3(p.x, y, p.z) + perp * gap * 0.5f;

        Stripes(g, left, height, 0.9f, 7);
        Stripes(g, rightP, height, 0.9f, 7);

        GameObject beam = Prim(PrimitiveType.Cube, g, new Vector3(p.x, y + height + 0.5f, p.z),
                               new Vector3(gap + 1.6f, 1.6f, 0.8f), Mat(new Color(0.55f, 0.1f, 0.15f)));
        beam.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

        // Text on the side that faces the ramp, and a second one on the platform side
        Color gold = new Color(1f, 0.9f, 0.5f);
        Vector3 beamPos = beam.transform.position;

        MakeText(g, beamPos + dir * 0.45f, Quaternion.LookRotation(-dir, Vector3.up), "WELCOME TO WHOVILLE", 8f, gold,
                 new Vector2(gap, 1.4f));
        MakeText(g, beamPos - dir * 0.45f, Quaternion.LookRotation(dir, Vector3.up), "MERRY CHRISTMAS!", 8f, gold,
                 new Vector2(gap, 1.4f));

        for (int i = 0; i <= 14; i++)
        {
            float f = i / 14f;
            Vector3 b = Vector3.Lerp(left, rightP, f) + Vector3.up * (height - 0.25f - 0.6f * Mathf.Sin(Mathf.PI * f));
            Bulb(g, b + dir * 0.6f, 0.28f);
        }

        Prim(PrimitiveType.Sphere, g, beamPos + Vector3.up * 1.4f, Vector3.one * 1.1f, Glow(new Color(1f, 0.85f, 0.3f), 3f));
    }
}