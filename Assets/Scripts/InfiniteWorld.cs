using System.Collections;
using UnityEngine;

public class InfiniteWorld : MonoBehaviour
{
    [Header("Turn parts on or off")]
    public bool bigGround = true;
    public bool hills = true;
    public bool forest = true;
    public bool skyDome = true;
    public bool setFog = true;
    public bool matchGroundColor = true;

    [Header("Ground")]
    public bool stopAtRamp = true;
    public string rampName = "LaunchRamp";
    public float groundDrop = 0f;

    [Header("Amounts")]
    public int hillCount = 26;
    public int treeCount = 260;
    public float forestMin = 45f;
    public float forestMax = 320f;
    public int seed = 11;

    [Header("Look")]
    public float fogDensity = 0.006f;
    public Color fogColor = new Color(0.6f, 0.68f, 0.82f);
    public Color skyTop = new Color(0.1f, 0.15f, 0.35f);
    public string groundLayerName = "Ground";

    private Vector3 center;
    private Vector3 pathDir;
    private Transform root;
    private GameObject groundObj;
    private float planeTop;
    private Transform skyTf;
    private Shader litShader;

    private bool hasCut = false;
    private Vector3 cutDir;
    private float cutDist;

    private static Mesh coneMesh;

    private IEnumerator Start()
    {
        // Wait one frame so this runs after the other scripts
        yield return null;

        litShader = Shader.Find("Universal Render Pipeline/Lit");

        if (litShader == null)
        {
            litShader = Shader.Find("Standard");
        }

        FindCenter();
        FindRampCut();

        Random.State old = Random.state;
        Random.InitState(seed);

        root = new GameObject("InfiniteWorld_Generated").transform;

        Color groundColor;
        float groundY = FindGroundY(out groundColor);

        if (!matchGroundColor)
        {
            groundColor = new Color(0.93f, 0.96f, 1f);
        }

        planeTop = groundY - 0.15f - groundDrop;

        if (setFog)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.fogColor = fogColor;
        }

        Camera cam = Camera.main;

        if (cam != null)
        {
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 1600f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = fogColor;
        }

        // A hand-made outer world in the Asset Library? Use it (fog above still applies).
        if (AssetLibrary.TrySpawnArea("Area.World") == null)
        {
            if (bigGround) { BuildGround(groundColor); }
            if (hills) { BuildHills(groundColor); }
            if (forest) { BuildForest(); }
            if (skyDome) { BuildSkyDome(); }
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
    }

    // The ground will stop at the far end of the ramp
    private void FindRampCut()
    {
        hasCut = false;

        if (!stopAtRamp)
        {
            return;
        }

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
            Debug.Log("InfiniteWorld: no object named " + rampName + " found, so the ground will not stop.");
            return;
        }

        Bounds b = new Bounds(ramp.position, Vector3.one);
        bool has = false;

        foreach (Renderer r in ramp.GetComponentsInChildren<Renderer>())
        {
            if (!has) { b = r.bounds; has = true; }
            else { b.Encapsulate(r.bounds); }
        }

        if (!has)
        {
            foreach (Collider c in ramp.GetComponentsInChildren<Collider>())
            {
                if (!has) { b = c.bounds; has = true; }
                else { b.Encapsulate(c.bounds); }
            }
        }

        Vector3 d = b.center - center;
        d.y = 0f;

        if (d.sqrMagnitude < 1f)
        {
            return;
        }

        cutDir = d.normalized;

        float max = float.MinValue;

        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 corner = b.center + new Vector3(sx * b.extents.x, sy * b.extents.y, sz * b.extents.z);
                    max = Mathf.Max(max, Vector3.Dot(corner - center, cutDir));
                }
            }
        }

        cutDist = max;
        hasCut = true;

        Debug.Log("InfiniteWorld: the ground stops " + cutDist.ToString("F1") + " m from the sled, at the end of " + ramp.name);
    }

    private float FindGroundY(out Color color)
    {
        color = new Color(0.93f, 0.96f, 1f);
        float y = center.y - 0.5f;

        RaycastHit[] hits = Physics.RaycastAll(center + Vector3.up * 3f, Vector3.down, 60f, ~0,
                                               QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;

        foreach (RaycastHit h in hits)
        {
            if (h.collider.GetComponentInParent<SledController>() != null)
            {
                continue;
            }

            if (h.distance < best)
            {
                best = h.distance;
                y = h.point.y;

                Renderer r = h.collider.GetComponent<Renderer>();

                if (r != null && r.sharedMaterial != null)
                {
                    Material m = r.sharedMaterial;

                    if (m.HasProperty("_BaseColor")) { color = m.GetColor("_BaseColor"); }
                    else if (m.HasProperty("_Color")) { color = m.GetColor("_Color"); }

                    color.a = 1f;
                }
            }
        }

        return y;
    }

    private bool OnEndlessGround(Vector3 p, out Vector3 point)
    {
        point = p;
        RaycastHit h;
        Vector3 from = new Vector3(p.x, planeTop + 80f, p.z);

        if (!Physics.Raycast(from, Vector3.down, out h, 300f, ~0, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        if (h.collider.gameObject != groundObj)
        {
            return false;
        }

        point = h.point;
        return true;
    }

    // --------------------------------------------------------- Materials

    private Material Mat(Color c, float smooth)
    {
        Material m = new Material(litShader);

        if (m.HasProperty("_BaseColor")) { m.SetColor("_BaseColor", c); }
        if (m.HasProperty("_Color")) { m.SetColor("_Color", c); }
        if (m.HasProperty("_Smoothness")) { m.SetFloat("_Smoothness", smooth); }

        return m;
    }

    // ------------------------------------------------------------ Ground

    private void BuildGround(Color color)
    {
        float size = 8000f;

        groundObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        groundObj.name = "EndlessGround";
        groundObj.transform.SetParent(root, false);
        groundObj.transform.localScale = new Vector3(size, 2f, size);

        Vector3 pos = new Vector3(center.x, planeTop - 1f, center.z);

        if (hasCut)
        {
            // The edge of the ground sits exactly at the end of the ramp
            groundObj.transform.rotation = Quaternion.LookRotation(cutDir, Vector3.up);
            pos += cutDir * (cutDist - size * 0.5f);
        }

        groundObj.transform.position = pos;

        Renderer r = groundObj.GetComponent<Renderer>();
        r.sharedMaterial = Mat(color, 0.15f);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        int layer = LayerMask.NameToLayer(groundLayerName);

        if (layer >= 0)
        {
            groundObj.layer = layer;
        }

        Physics.SyncTransforms();
    }

    // ------------------------------------------------------------- Hills

    private void BuildHills(Color color)
    {
        if (groundObj == null)
        {
            return;
        }

        Transform g = new GameObject("Hills").transform;
        g.SetParent(root, false);

        int placed = 0;
        int tries = 0;

        while (placed < hillCount && tries < hillCount * 20)
        {
            tries++;

            float ang = Random.Range(0f, Mathf.PI * 2f);
            Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));

            // Keep the view toward the mountain clear
            if (Vector3.Angle(dir, pathDir) < 25f)
            {
                continue;
            }

            float dist = Random.Range(250f, 600f);
            Vector3 p = center + dir * dist;

            // Don't put big hills over the end of the ground
            if (hasCut && Vector3.Dot(p - center, cutDir) > cutDist - 450f)
            {
                continue;
            }

            Vector3 gp;

            if (!OnEndlessGround(p, out gp))
            {
                continue;
            }

            float s = Random.Range(50f, 140f);
            Vector3 scale = new Vector3(Random.Range(180f, 420f), s, Random.Range(150f, 320f));

            GameObject h = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(h.GetComponent<Collider>());
            h.transform.SetParent(g, false);
            h.transform.position = new Vector3(gp.x, planeTop - s * 0.1f, gp.z);
            h.transform.localScale = scale;
            h.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            Color c = Color.Lerp(color, new Color(0.85f, 0.9f, 1f), Random.value * 0.5f);
            h.GetComponent<Renderer>().sharedMaterial = Mat(c, 0.1f);

            placed++;
        }
    }

    // ------------------------------------------------------------ Forest

    private Mesh GetCone()
    {
        if (coneMesh != null)
        {
            return coneMesh;
        }

        int n = 12;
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

    private void Cone(Transform parent, Vector3 basePos, float diameter, float height, Material m)
    {
        GameObject g = new GameObject("Cone");
        g.transform.SetParent(parent, false);
        g.transform.position = basePos;
        g.transform.localScale = new Vector3(diameter, height, diameter);
        g.AddComponent<MeshFilter>().sharedMesh = GetCone();

        MeshRenderer mr = g.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void Tier(Transform parent, Vector3 pos, float baseY, float w, float h, Material green, Material white)
    {
        Cone(parent, pos + Vector3.up * baseY, w, h, green);
        Cone(parent, pos + Vector3.up * (baseY + h * 0.5f), w * 0.56f, h * 0.5f, white);
    }

    private void BuildForest()
    {
        if (groundObj == null)
        {
            return;
        }

        Transform g = new GameObject("FarForest").transform;
        g.SetParent(root, false);

        Material green = Mat(new Color(0.08f, 0.33f, 0.15f), 0.1f);
        Material white = Mat(new Color(0.95f, 0.97f, 1f), 0.1f);

        Vector3 right = Vector3.Cross(Vector3.up, pathDir);

        int placed = 0;
        int tries = 0;

        while (placed < treeCount && tries < treeCount * 12)
        {
            tries++;

            float ang = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(forestMin, forestMax);
            Vector3 p = center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * dist;

            // Skip the mountain area
            Vector3 d = p - center;
            float along = Vector3.Dot(d, pathDir);
            float lat = Vector3.Dot(d, right);

            if (along > 10f && along < 170f && Mathf.Abs(lat) < 45f)
            {
                continue;
            }

            // Skip the edge where the ground stops
            if (hasCut && Vector3.Dot(d, cutDir) > cutDist - 20f)
            {
                continue;
            }

            Vector3 gp;

            // Only on the endless ground, never on the island or the mountain
            if (!OnEndlessGround(p, out gp))
            {
                continue;
            }

            float h = Random.Range(6f, 14f);

            Tier(g, gp, h * 0.05f, h * 0.55f, h * 0.55f, green, white);
            Tier(g, gp, h * 0.35f, h * 0.38f, h * 0.65f, green, white);

            placed++;
        }

        StaticBatchingUtility.Combine(g.gameObject);
    }

    // --------------------------------------------------------------- Sky

    private void BuildSkyDome()
    {
        Shader s = Shader.Find("Sprites/Default");

        if (s == null)
        {
            return;
        }

        int rings = 20;
        int segs = 32;

        Vector3[] v = new Vector3[(rings + 1) * (segs + 1)];
        Color[] col = new Color[v.Length];

        for (int i = 0; i <= rings; i++)
        {
            float phi = Mathf.PI * i / rings;
            float y = Mathf.Cos(phi);
            float r = Mathf.Sin(phi);

            for (int j = 0; j <= segs; j++)
            {
                float th = Mathf.PI * 2f * j / segs;
                int idx = i * (segs + 1) + j;

                v[idx] = new Vector3(r * Mathf.Cos(th), y, r * Mathf.Sin(th));

                float up = Mathf.Clamp01(y);
                col[idx] = Color.Lerp(fogColor, skyTop, Mathf.Pow(up, 0.55f));
            }
        }

        int[] t = new int[rings * segs * 6];
        int k = 0;

        for (int i = 0; i < rings; i++)
        {
            for (int j = 0; j < segs; j++)
            {
                int a = i * (segs + 1) + j;
                int b = a + segs + 1;

                t[k++] = a; t[k++] = b; t[k++] = a + 1;
                t[k++] = a + 1; t[k++] = b; t[k++] = b + 1;
            }
        }

        Mesh m = new Mesh();
        m.vertices = v;
        m.colors = col;
        m.triangles = t;
        m.RecalculateBounds();

        GameObject dome = new GameObject("SkyDome");
        dome.transform.SetParent(root, false);
        dome.transform.localScale = Vector3.one * 800f;

        dome.AddComponent<MeshFilter>().sharedMesh = m;

        MeshRenderer mr = dome.AddComponent<MeshRenderer>();
        mr.sharedMaterial = new Material(s);
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        skyTf = dome.transform;
    }

    private void LateUpdate()
    {
        if (skyTf != null && Camera.main != null)
        {
            skyTf.position = Camera.main.transform.position;
        }
    }
}