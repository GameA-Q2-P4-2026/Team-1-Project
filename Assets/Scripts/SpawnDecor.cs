using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class SpawnDecor : MonoBehaviour
{
    [Header("Turn parts on or off")]
    public bool tweakLighting = true;
    public bool duskSky = true;
    public bool postEffects = true;
    public bool trees = true;
    public bool lampPosts = true;
    public bool snowman = true;
    public bool gifts = true;
    public bool campfire = true;
    public bool signpost = true;
    public bool drifts = true;

    [Header("Amounts")]
    public int treeCount = 16;
    public int driftCount = 14;
    public int seed = 7;

    private Vector3 center;
    private Vector3 pathDir;
    private Vector3 right;
    private Transform root;
    private Shader litShader;

    private Dictionary<string, Material> mats = new Dictionary<string, Material>();
    private List<Material> twinkleMats = new List<Material>();
    private List<Color> twinkleColors = new List<Color>();
    private List<Transform> flames = new List<Transform>();
    private List<Vector3> flameScales = new List<Vector3>();
    private List<Vector3> used = new List<Vector3>();
    private Light fireLight;

    private static Mesh coneMesh;

    private void Start()
    {
        litShader = Shader.Find("Universal Render Pipeline/Lit");

        if (litShader == null)
        {
            litShader = Shader.Find("Standard");
        }

        FindCenter();

        Random.State old = Random.state;
        Random.InitState(seed);

        root = new GameObject("SpawnDecor_Generated").transform;

        SetupTwinkle();
        SetupLighting();

        if (postEffects) { SetupPost(); }

        // Hand-made start area in the Asset Library? Use it (lighting above still applies).
        if (AssetLibrary.TrySpawnArea("Area.SpawnArea") == null)
        {
            if (trees) { BuildTrees(); }
            if (lampPosts) { BuildLampPosts(); }
            if (snowman) { BuildSnowman(); }
            if (gifts) { BuildGifts(); }
            if (campfire) { BuildCampfire(); }
            if (signpost) { BuildSign(); }
            if (drifts) { BuildDrifts(); }
        }

        Random.state = old;
    }

    // ------------------------------------------------------------ Layout

    private void FindCenter()
    {
        SledController sled = FindAnyObjectByType<SledController>();

        if (sled != null)
        {
            center = sled.transform.position;
            pathDir = sled.transform.forward;

            if (sled.mountainUpWaypoints != null &&
                sled.mountainUpWaypoints.Length > 0 &&
                sled.mountainUpWaypoints[0] != null)
            {
                Vector3 d = sled.mountainUpWaypoints[0].position - center;
                d.y = 0f;

                if (d.sqrMagnitude > 1f)
                {
                    pathDir = d;
                }
            }
        }
        else
        {
            SantaMovement s = FindAnyObjectByType<SantaMovement>();
            center = s != null ? s.transform.position : Vector3.zero;
            pathDir = Vector3.forward;
        }

        pathDir.y = 0f;

        if (pathDir.sqrMagnitude < 0.01f)
        {
            pathDir = Vector3.forward;
        }

        pathDir.Normalize();
        right = Vector3.Cross(Vector3.up, pathDir);
    }

    private Vector3 At(float along, float lateral)
    {
        return center + pathDir * along + right * lateral;
    }

    private bool NearPath(Vector3 p, float width)
    {
        Vector3 d = p - center;
        float along = Vector3.Dot(d, pathDir);
        float lat = Vector3.Dot(d, right);

        if (new Vector2(d.x, d.z).magnitude < 7f)
        {
            return true;
        }

        return along > -6f && along < 75f && Mathf.Abs(lat) < width;
    }

    private bool TooClose(Vector3 p, float dist)
    {
        foreach (Vector3 u in used)
        {
            if (new Vector2(u.x - p.x, u.z - p.z).magnitude < dist)
            {
                return true;
            }
        }

        return false;
    }

    private bool Ground(Vector3 p, out Vector3 hitPoint)
    {
        hitPoint = p;

        Vector3 from = new Vector3(p.x, center.y + 40f, p.z);
        RaycastHit h;

        if (!Physics.Raycast(from, Vector3.down, out h, 120f, ~0, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        if (h.collider.GetComponentInParent<SledController>() != null)
        {
            return false;
        }

        if (Mathf.Abs(h.point.y - center.y) > 3f)
        {
            return false;
        }

        hitPoint = h.point;
        return true;
    }

    private Transform Group(string name)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(root, false);
        return g.transform;
    }

    // --------------------------------------------------------- Materials

    private void SetBase(Material m, Color c)
    {
        if (m.HasProperty("_BaseColor")) { m.SetColor("_BaseColor", c); }
        if (m.HasProperty("_Color")) { m.SetColor("_Color", c); }
    }

    private Material Mat(Color c, float smooth = 0.2f)
    {
        string key = "m" + c.ToString() + smooth;
        Material m;

        if (mats.TryGetValue(key, out m))
        {
            return m;
        }

        m = new Material(litShader);
        SetBase(m, c);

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
        SetBase(m, c);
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

    // ------------------------------------------------------- Primitives

    private GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material m)
    {
        GameObject g = GameObject.CreatePrimitive(type);

        Collider c = g.GetComponent<Collider>();

        if (c != null)
        {
            DestroyImmediate(c);
        }

        g.transform.SetParent(parent, false);
        g.transform.position = pos;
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

        int n = 18;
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

    private GameObject Cone(Transform parent, Vector3 basePos, float diameter, float height, Material m, Quaternion rot)
    {
        GameObject g = new GameObject("Cone");
        g.transform.SetParent(parent, false);
        g.transform.position = basePos;
        g.transform.rotation = rot;
        g.transform.localScale = new Vector3(diameter, height, diameter);

        g.AddComponent<MeshFilter>().sharedMesh = GetCone();
        g.AddComponent<MeshRenderer>().sharedMaterial = m;
        return g;
    }

    private GameObject Bulb(Vector3 pos, float size, Transform parent)
    {
        int i = Random.Range(0, twinkleMats.Count);
        return Prim(PrimitiveType.Sphere, parent, pos, Vector3.one * size, twinkleMats[i]);
    }

    private void AddLight(Transform parent, Vector3 pos, Color color, float intensity, float range)
    {
        GameObject g = new GameObject("Light");
        g.transform.SetParent(parent, false);
        g.transform.position = pos;

        Light l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;

        if (fireLight == null && color.r > 0.9f && color.b < 0.5f && intensity > 3f)
        {
            fireLight = l;
        }
    }

    // ---------------------------------------------------------- Lighting

    private void SetupLighting()
    {
        if (tweakLighting)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.005f;
            RenderSettings.fogColor = new Color(0.55f, 0.65f, 0.8f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.38f, 0.44f, 0.58f);

            Light sun = RenderSettings.sun;

            if (sun == null)
            {
                foreach (Light l in FindObjectsByType<Light>())
                {
                    if (l.type == LightType.Directional)
                    {
                        sun = l;
                        break;
                    }
                }
            }

            if (sun != null)
            {
                sun.color = new Color(0.8f, 0.86f, 1f);
                sun.intensity = 0.9f;
            }
        }

        if (duskSky)
        {
            Shader s = Shader.Find("Skybox/Procedural");

            if (s != null)
            {
                Material sky = new Material(s);
                sky.SetColor("_SkyTint", new Color(0.35f, 0.4f, 0.65f));
                sky.SetColor("_GroundColor", new Color(0.5f, 0.55f, 0.65f));
                sky.SetFloat("_Exposure", 0.75f);
                sky.SetFloat("_AtmosphereThickness", 0.9f);
                sky.SetFloat("_SunSize", 0.03f);

                RenderSettings.skybox = sky;

                if (Camera.main != null)
                {
                    Camera.main.clearFlags = CameraClearFlags.Skybox;
                }

                DynamicGI.UpdateEnvironment();
            }
        }
    }

    private void SetupPost()
    {
        GameObject g = new GameObject("PostFX");
        g.transform.SetParent(root, false);

        Volume vol = g.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 10f;

        VolumeProfile prof = ScriptableObject.CreateInstance<VolumeProfile>();

        Bloom bloom = prof.Add<Bloom>(true);
        bloom.intensity.Override(0.9f);
        bloom.threshold.Override(1f);

        Vignette vig = prof.Add<Vignette>(true);
        vig.intensity.Override(0.3f);

        vol.profile = prof;

        if (Camera.main != null)
        {
            UniversalAdditionalCameraData data = Camera.main.GetUniversalAdditionalCameraData();

            if (data != null)
            {
                data.renderPostProcessing = true;
            }
        }
    }

    // ------------------------------------------------------------- Trees

    private void BuildTrees()
    {
        Transform g = Group("Trees");
        int placed = 0;
        int tries = 0;

        while (placed < treeCount && tries < treeCount * 15)
        {
            tries++;

            float ang = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(12f, 38f);
            Vector3 p = center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * dist;

            if (NearPath(p, 6f) || TooClose(p, 4f))
            {
                continue;
            }

            Vector3 gp;

            if (!Ground(p, out gp))
            {
                continue;
            }

            used.Add(gp);
            MakeTree(gp, Random.Range(4f, 8f), Random.value < 0.75f, g);
            placed++;
        }
    }

    private void MakeTree(Vector3 pos, float h, bool decorated, Transform parent)
    {
        GameObject tree = new GameObject("Tree");
        tree.transform.SetParent(parent, false);
        tree.transform.position = pos;

        Material trunk = Mat(new Color(0.35f, 0.22f, 0.1f));
        Material green = Mat(new Color(0.08f, 0.35f, 0.15f));
        Material white = Mat(new Color(0.95f, 0.97f, 1f));

        Prim(PrimitiveType.Cylinder, tree.transform, pos + Vector3.up * h * 0.12f,
             new Vector3(h * 0.07f, h * 0.12f, h * 0.07f), trunk);

        float[] baseY = new float[3];
        float[] widths = new float[3];
        float tierH = h * 0.38f;

        for (int i = 0; i < 3; i++)
        {
            baseY[i] = h * (0.18f + i * 0.22f);
            widths[i] = h * (0.62f - 0.14f * i);

            Cone(tree.transform, pos + Vector3.up * baseY[i], widths[i], tierH, green, Quaternion.identity);
            Cone(tree.transform, pos + Vector3.up * (baseY[i] + tierH * 0.5f),
                 widths[i] * 0.56f, tierH * 0.5f, white, Quaternion.identity);
        }

        Prim(PrimitiveType.Sphere, tree.transform, pos + Vector3.up * (h + 0.1f),
             Vector3.one * h * 0.07f, Glow(new Color(1f, 0.85f, 0.3f), 3f));

        if (decorated)
        {
            for (int i = 0; i < 12; i++)
            {
                int t = Random.Range(0, 3);
                float f = Random.Range(0.1f, 0.6f);
                float a = Random.Range(0f, Mathf.PI * 2f);
                float r = (1f - f) * widths[t] * 0.5f + 0.05f;
                float y = baseY[t] + f * tierH;

                Vector3 bp = pos + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                Bulb(bp, 0.16f, tree.transform);
            }
        }
    }

    // --------------------------------------------------------- Lamp posts

    private void BuildLampPosts()
    {
        Transform g = Group("LampPosts");

        float[] alongs = { 8f, 18f, 28f, 38f };
        Vector3[] leftTop = new Vector3[alongs.Length];
        Vector3[] rightTop = new Vector3[alongs.Length];
        bool[] okL = new bool[alongs.Length];
        bool[] okR = new bool[alongs.Length];

        for (int i = 0; i < alongs.Length; i++)
        {
            Vector3 p;

            if (Ground(At(alongs[i], -4.5f), out p))
            {
                leftTop[i] = MakeLampPost(p, g);
                okL[i] = true;
            }

            if (Ground(At(alongs[i], 4.5f), out p))
            {
                rightTop[i] = MakeLampPost(p, g);
                okR[i] = true;
            }
        }

        // String lights
        for (int i = 0; i < alongs.Length; i++)
        {
            if (okL[i] && okR[i])
            {
                MakeString(leftTop[i], rightTop[i], 0.8f, 14, g);
            }

            if (i + 1 < alongs.Length)
            {
                if (okL[i] && okL[i + 1]) { MakeString(leftTop[i], leftTop[i + 1], 0.8f, 10, g); }
                if (okR[i] && okR[i + 1]) { MakeString(rightTop[i], rightTop[i + 1], 0.8f, 10, g); }
            }
        }
    }

    private Vector3 MakeLampPost(Vector3 pos, Transform parent)
    {
        Material red = Mat(new Color(0.85f, 0.1f, 0.1f));
        Material white = Mat(new Color(0.96f, 0.96f, 0.96f));
        Color warm = new Color(1f, 0.85f, 0.55f);

        int segs = 5;

        for (int i = 0; i < segs; i++)
        {
            Prim(PrimitiveType.Cylinder, parent, pos + Vector3.up * (i + 0.5f),
                 new Vector3(0.18f, 0.5f, 0.18f), i % 2 == 0 ? red : white);
        }

        Vector3 top = pos + Vector3.up * (segs + 0.25f);

        Prim(PrimitiveType.Sphere, parent, top, Vector3.one * 0.55f, Glow(warm, 3f));
        Cone(parent, top + Vector3.up * 0.25f, 0.6f, 0.45f, red, Quaternion.identity);
        AddLight(parent, top, warm, 2.5f, 11f);

        return top - Vector3.up * 0.2f;
    }

    private void MakeString(Vector3 a, Vector3 b, float sag, int count, Transform parent)
    {
        for (int i = 0; i <= count; i++)
        {
            float t = i / (float)count;
            Vector3 p = Vector3.Lerp(a, b, t) - Vector3.up * sag * Mathf.Sin(Mathf.PI * t);
            Bulb(p, 0.17f, parent);
        }
    }

    // ----------------------------------------------------------- Snowman

    private void BuildSnowman()
    {
        Vector3 p;

        if (!Ground(At(6f, 10f), out p))
        {
            return;
        }

        Transform g = Group("Snowman");
        Material white = Mat(new Color(0.96f, 0.98f, 1f));
        Material black = Mat(new Color(0.05f, 0.05f, 0.05f));
        Material orange = Mat(new Color(1f, 0.5f, 0.1f));
        Material red = Mat(new Color(0.85f, 0.1f, 0.1f));
        Material brown = Mat(new Color(0.35f, 0.22f, 0.1f));

        Vector3 face = center - p;
        face.y = 0f;
        face.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, face);

        // Artist snowman model? Use it instead of the spheres.
        if (AssetLibrary.TrySpawn("Snowman", g, p, Quaternion.LookRotation(face, Vector3.up)) != null)
        {
            return;
        }

        Vector3 bottom = p + Vector3.up * 0.8f;
        Vector3 middle = p + Vector3.up * 2.1f;
        Vector3 head = p + Vector3.up * 3.1f;

        Prim(PrimitiveType.Sphere, g, bottom, Vector3.one * 1.8f, white);
        Prim(PrimitiveType.Sphere, g, middle, Vector3.one * 1.3f, white);
        Prim(PrimitiveType.Sphere, g, head, Vector3.one * 0.9f, white);

        Prim(PrimitiveType.Cylinder, g, head + Vector3.up * 0.42f, new Vector3(0.9f, 0.04f, 0.9f), black);
        Prim(PrimitiveType.Cylinder, g, head + Vector3.up * 0.7f, new Vector3(0.58f, 0.3f, 0.58f), black);

        Prim(PrimitiveType.Cylinder, g, p + Vector3.up * 2.62f, new Vector3(1.0f, 0.07f, 1.0f), red);

        Cone(g, head + face * 0.38f, 0.14f, 0.45f, orange, Quaternion.FromToRotation(Vector3.up, face));

        Prim(PrimitiveType.Sphere, g, head + face * 0.4f + side * 0.15f + Vector3.up * 0.12f, Vector3.one * 0.08f, black);
        Prim(PrimitiveType.Sphere, g, head + face * 0.4f - side * 0.15f + Vector3.up * 0.12f, Vector3.one * 0.08f, black);

        for (int i = 0; i < 3; i++)
        {
            Prim(PrimitiveType.Sphere, g, middle + face * 0.64f + Vector3.up * (0.25f - i * 0.25f),
                 Vector3.one * 0.1f, black);
        }

        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 dir = (side * s + Vector3.up * 0.5f).normalized;
            GameObject arm = Prim(PrimitiveType.Cylinder, g, middle + side * s * 0.95f + Vector3.up * 0.2f,
                                  new Vector3(0.06f, 0.6f, 0.06f), brown);
            arm.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir);
        }
    }

    // ------------------------------------------------------------- Gifts

    private void BuildGifts()
    {
        Transform g = Group("Gifts");
        Vector3 basePos = At(-6f, 5f);

        List<Vector3> tops = new List<Vector3>();
        List<Vector3> sizes = new List<Vector3>();

        for (int i = 0; i < 9; i++)
        {
            Vector3 p;
            Vector3 size;

            if (i < 6)
            {
                Vector3 want = basePos + new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f));

                if (!Ground(want, out p))
                {
                    tops.Add(Vector3.zero);
                    sizes.Add(Vector3.zero);
                    continue;
                }

                size = new Vector3(Random.Range(0.6f, 1.2f), Random.Range(0.5f, 1.1f), Random.Range(0.6f, 1.2f));
                tops.Add(p + Vector3.up * size.y);
                sizes.Add(size);
            }
            else
            {
                int under = i - 6;

                if (sizes[under] == Vector3.zero)
                {
                    continue;
                }

                size = sizes[under] * 0.6f;
                p = tops[under];
            }

            Color boxColor = Color.HSVToRGB(Random.value, 0.8f, 0.9f);
            Color ribbonColor = Color.HSVToRGB(Random.value, 0.15f, 1f);

            GameObject box = Prim(PrimitiveType.Cube, g, p + Vector3.up * size.y * 0.5f, size, Mat(boxColor));
            box.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            MakeRibbon(box.transform, new Vector3(0.18f, 1.02f, 1.02f), Mat(ribbonColor));
            MakeRibbon(box.transform, new Vector3(1.02f, 1.02f, 0.18f), Mat(ribbonColor));
        }
    }

    private void MakeRibbon(Transform box, Vector3 localScale, Material m)
    {
        GameObject r = GameObject.CreatePrimitive(PrimitiveType.Cube);
        DestroyImmediate(r.GetComponent<Collider>());
        r.transform.SetParent(box, false);
        r.transform.localScale = localScale;
        r.GetComponent<Renderer>().sharedMaterial = m;
    }

    // ---------------------------------------------------------- Campfire

    private void BuildCampfire()
    {
        Vector3 p;

        if (!Ground(At(-8f, -8f), out p))
        {
            return;
        }

        Transform g = Group("Campfire");
        Material stone = Mat(new Color(0.45f, 0.45f, 0.5f));
        Material wood = Mat(new Color(0.32f, 0.2f, 0.1f));

        for (int i = 0; i < 9; i++)
        {
            float a = i * Mathf.PI * 2f / 9f;
            Vector3 sp = p + new Vector3(Mathf.Cos(a), 0.12f, Mathf.Sin(a)) * 1.0f;
            sp.y = p.y + 0.12f;
            Prim(PrimitiveType.Sphere, g, sp, new Vector3(0.45f, 0.3f, 0.45f), stone);
        }

        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.PI * 2f / 3f;
            Vector3 outDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 axis = (-outDir + Vector3.up * 0.8f).normalized;

            GameObject log = Prim(PrimitiveType.Cylinder, g, p + outDir * 0.45f + Vector3.up * 0.4f,
                                  new Vector3(0.2f, 0.7f, 0.2f), wood);
            log.transform.rotation = Quaternion.FromToRotation(Vector3.up, axis);
        }

        for (int i = 0; i < 2; i++)
        {
            float a = (40f + i * 180f) * Mathf.Deg2Rad;
            Vector3 outDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));

            GameObject bench = Prim(PrimitiveType.Cylinder, g, p + outDir * 2.7f + Vector3.up * 0.3f,
                                    new Vector3(0.5f, 1.2f, 0.5f), wood);
            bench.transform.rotation = Quaternion.FromToRotation(Vector3.up, tangent);
        }

        Material orange = Glow(new Color(1f, 0.45f, 0.1f), 3f);
        Material yellow = Glow(new Color(1f, 0.85f, 0.2f), 4f);

        AddFlame(g, p + Vector3.up * 0.2f, new Vector3(0.7f, 1.3f, 0.7f), orange);
        AddFlame(g, p + Vector3.up * 0.2f, new Vector3(0.45f, 1.0f, 0.45f), yellow);
        AddFlame(g, p + new Vector3(0.2f, 0.2f, 0.1f), new Vector3(0.4f, 0.8f, 0.4f), orange);

        AddLight(g, p + Vector3.up * 1.2f, new Color(1f, 0.55f, 0.2f), 3.5f, 14f);
    }

    private void AddFlame(Transform parent, Vector3 pos, Vector3 scale, Material m)
    {
        GameObject f = Cone(parent, pos, scale.x, scale.y, m, Quaternion.identity);
        flames.Add(f.transform);
        flameScales.Add(scale);
    }

    // -------------------------------------------------------------- Sign

    private void BuildSign()
    {
        Vector3 p;

        if (!Ground(At(5f, 5.5f), out p))
        {
            return;
        }

        Transform g = Group("Sign");
        Material wood = Mat(new Color(0.4f, 0.26f, 0.12f));
        Quaternion face = Quaternion.LookRotation(pathDir, Vector3.up);

        Prim(PrimitiveType.Cube, g, p + Vector3.up * 1.5f, new Vector3(0.25f, 3f, 0.25f), wood);

        GameObject board = Prim(PrimitiveType.Cube, g, p + Vector3.up * 3f, new Vector3(5.2f, 1.2f, 0.15f), wood);
        board.transform.rotation = face;

        GameObject textObj = new GameObject("SignText");
        textObj.transform.SetParent(g, false);
        textObj.transform.position = p + Vector3.up * 3f - pathDir * 0.1f;
        textObj.transform.rotation = face;

        TextMeshPro t = textObj.AddComponent<TextMeshPro>();
        t.text = "GRINCH'S CAVE >>";
        t.alignment = TextAlignmentOptions.Center;
        t.fontSize = 5f;
        t.fontStyle = FontStyles.Bold;
        t.color = new Color(1f, 0.95f, 0.8f);
        t.rectTransform.sizeDelta = new Vector2(5f, 1f);
    }

    // ------------------------------------------------------------ Drifts

    private void BuildDrifts()
    {
        Transform g = Group("Drifts");
        Material white = Mat(new Color(0.95f, 0.97f, 1f), 0.4f);

        int placed = 0;
        int tries = 0;

        while (placed < driftCount && tries < driftCount * 15)
        {
            tries++;

            float ang = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(8f, 36f);
            Vector3 p = center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * dist;

            if (NearPath(p, 5f))
            {
                continue;
            }

            Vector3 gp;

            if (!Ground(p, out gp))
            {
                continue;
            }

            GameObject d = Prim(PrimitiveType.Sphere, g, gp + Vector3.down * 0.3f,
                                new Vector3(Random.Range(3f, 6f), Random.Range(0.8f, 1.4f), Random.Range(2f, 5f)), white);
            d.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            placed++;
        }
    }

    // ------------------------------------------------------------ Update

    private void Update()
    {
        for (int i = 0; i < twinkleMats.Count; i++)
        {
            float k = 1.2f + 1.3f * (0.5f + 0.5f * Mathf.Sin(Time.time * 2.5f + i * 1.7f));
            twinkleMats[i].SetColor("_EmissionColor", twinkleColors[i] * k);
        }

        for (int i = 0; i < flames.Count; i++)
        {
            if (flames[i] == null)
            {
                continue;
            }

            float n = Mathf.PerlinNoise(Time.time * 3f, i * 7.3f);
            float s = 1f + 0.2f * Mathf.Sin(Time.time * 9f + i * 2f) + (n - 0.5f) * 0.3f;

            Vector3 b = flameScales[i];
            flames[i].localScale = new Vector3(b.x * (2f - s), b.y * s, b.z * (2f - s));
        }

        if (fireLight != null)
        {
            fireLight.intensity = 3.5f + Mathf.Sin(Time.time * 11f) * 0.5f +
                                  (Mathf.PerlinNoise(Time.time * 4f, 3f) - 0.5f);
        }
    }
}