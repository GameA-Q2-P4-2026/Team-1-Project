using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The haunted house. Replaces the old green maze.
// First person, free roam, jump over barricades, a bloody Grinch hunts you.
[DefaultExecutionOrder(10000)]
public class MazeController : MonoBehaviour
{
    [Header("Assign in the Inspector")]
    public SantaMovement santa;
    public Transform returnPoint;   // use InsideSpawn (in the Grinch's house)

    [Header("Haunted house")]
    public float timeLimitSeconds = 300f;   // find ALL presents in this time or the Grinch gets you
    public float cellSize = 2.4f;
    public float wallHeight = 4f;

    [Header("Grinch")]
    public float grinchWakeDelay = 10f;     // seconds before he starts hunting
    public float grinchStartSpeed = 3.6f;
    public float grinchEndSpeed = 6.2f;     // he speeds up as time runs out
    public float catchDistance = 1.7f;

    [Header("Feel")]
    public float mouseSensitivity = 2.5f;
    [Range(0f, 1f)] public float jumpscareVolume = 0.8f;
    public bool strobeEffects = true;       // turn off for no flashing lights

    [Header("Testing only: jump into the house")]
    public KeyCode testKey = KeyCode.F8;

    // ------------------------------------------------------------ data

    private enum State { Outside, Playing, Scare, Escaping }
    private State state = State.Outside;

    private class HLight
    {
        public Light light;
        public float baseI, seed, deadUntil;
    }

    private const int W = 31, H = 23;

    private readonly bool[,] floorC = new bool[W, H];
    private readonly bool[,] blocked = new bool[W, H];
    private readonly bool[,] barrierC = new bool[W, H];
    private readonly bool[,] reach = new bool[W, H];
    private readonly int[,] dist = new int[W, H];
    private readonly List<RectInt> rooms = new List<RectInt>();
    private readonly Vector2Int startCell = new Vector2Int(2, 2);

    private Transform worldRoot;
    private Shader lit;
    private Mesh coneMesh;
    private readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    private readonly List<HLight> hlights = new List<HLight>();
    private System.Random rnd = new System.Random(1225);
    private bool built, visited, exiting;

    // grinch
    private GameObject grinch;
    private Transform gModel, gArmL, gArmR, gForeL, gForeR, gJaw, gHead;
    private Light gLight;
    private Material eyeMat;
    private bool grinchAwake;
    private float grinchDist = 999f, animT, repathT, breathT, stepT, heartT, sfxT;

    // player
    private Camera cam;
    private float yaw, pitch, baseFov, baseNear;
    private float prevSpeedX, prevSpeedZ, moveSpeed, bobT;
    private Vector3 lastSantaPos;
    private Light flash, fill;
    private float flashOffUntil;
    private bool horrorOn;
    private readonly List<Renderer> hiddenSanta = new List<Renderer>();

    // run state
    private float timeLeft, elapsed;
    private int attempt;
    private readonly List<GameObject> presents = new List<GameObject>();

    // screen
    private float fade, flashAlpha;
    private string message = "", bigText = "";
    private float messageUntil;
    private Texture2D vignette;
    private Vector3 scareCamPos;
    private Quaternion scareCamRot;
    private float scareFov = 75f;

    // lighting backup
    private Light sun;
    private bool sunWasEnabled, fogWas;
    private AmbientMode amMode;
    private Color amLight, fogCol;
    private float amInt, fogDen;
    private FogMode fogMode;

    // audio
    private const int Rate = 22050;
    private AudioSource musicSrc, heartSrc, uiSrc, sfxSrc, grinchSrc;
    private AudioClip musicClip, heartClip, breathClip, stepClip, creakClip, bangClip, chimeClip, screechClip, roarClip;
    private AudioClip[] screamClips;
    private bool audioReady;
    private float chimeT;

    // ------------------------------------------------------------ start

    private void Start()
    {
        lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");

        BuildLayout();
        BuildWorld();
        BuildGrinch();
        MakeVignette();
        StartCoroutine(BuildAudio());
    }

    // ------------------------------------------------------------ layout

    private void Carve(int x, int y, int w, int h)
    {
        for (int i = x; i < x + w; i++)
            for (int j = y; j < y + h; j++)
                if (i >= 0 && i < W && j >= 0 && j < H) floorC[i, j] = true;
    }

    private bool InGrid(int x, int y)
    {
        return x >= 0 && x < W && y >= 0 && y < H;
    }

    private void BuildLayout()
    {
        RectInt[] rs =
        {
            new RectInt(1, 1, 6, 6), new RectInt(9, 1, 6, 6), new RectInt(17, 1, 6, 6), new RectInt(25, 1, 5, 6),
            new RectInt(1, 13, 7, 6), new RectInt(10, 13, 6, 6), new RectInt(18, 13, 6, 6), new RectInt(26, 13, 4, 6)
        };

        foreach (RectInt r in rs)
        {
            rooms.Add(r);
            Carve(r.x, r.y, r.width, r.height);
        }

        Carve(1, 9, 29, 2);     // upper hall
        Carve(1, 20, 29, 2);    // lower hall

        int[] topDoors = { 3, 11, 19, 26 };
        int[] midDoors = { 3, 12, 20, 27 };
        foreach (int d in topDoors) Carve(d, 7, 2, 2);
        foreach (int d in midDoors) { Carve(d, 11, 2, 2); Carve(d, 19, 1, 1); Carve(d, 19, 2, 1); }

        Carve(7, 3, 2, 2); Carve(15, 3, 2, 2); Carve(23, 3, 2, 2);
        Carve(8, 15, 2, 2); Carve(16, 15, 2, 2); Carve(24, 15, 2, 2);

        // barricades you have to jump over (they span the whole corridor)
        int[,] bars =
        {
            { 8, 9 }, { 8, 10 }, { 16, 9 }, { 16, 10 }, { 24, 9 }, { 24, 10 },
            { 9, 20 }, { 9, 21 }, { 15, 20 }, { 15, 21 }, { 21, 20 }, { 21, 21 },
            { 15, 3 }, { 15, 4 }, { 23, 3 }, { 23, 4 }, { 16, 15 }, { 16, 16 }
        };

        for (int i = 0; i < bars.GetLength(0); i++)
        {
            barrierC[bars[i, 0], bars[i, 1]] = true;
        }

        // furniture inside the rooms (never on the outer ring, so doors stay open)
        for (int ri = 0; ri < rooms.Count; ri++)
        {
            RectInt r = rooms[ri];
            int want = rnd.Next(4, 7);
            int placed = 0;

            for (int tries = 0; tries < 60 && placed < want; tries++)
            {
                int x = rnd.Next(r.xMin + 1, r.xMax - 1);
                int y = rnd.Next(r.yMin + 1, r.yMax - 1);

                if (Mathf.Abs(x - startCell.x) + Mathf.Abs(y - startCell.y) < 4) continue;
                if (blocked[x, y] || NearBlocked(x, y)) continue;

                blocked[x, y] = true;
                placed++;
            }
        }

        FloodReach();
    }

    private bool NearBlocked(int x, int y)
    {
        for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
                if (InGrid(x + i, y + j) && blocked[x + i, y + j]) return true;
        return false;
    }

    private static readonly int[] DX = { 1, -1, 0, 0 };
    private static readonly int[] DY = { 0, 0, 1, -1 };

    private void FloodReach()
    {
        System.Array.Clear(reach, 0, reach.Length);
        Queue<Vector2Int> q = new Queue<Vector2Int>();
        q.Enqueue(startCell);
        reach[startCell.x, startCell.y] = true;

        while (q.Count > 0)
        {
            Vector2Int c = q.Dequeue();
            for (int d = 0; d < 4; d++)
            {
                int nx = c.x + DX[d], ny = c.y + DY[d];
                if (!InGrid(nx, ny) || reach[nx, ny] || !floorC[nx, ny] || blocked[nx, ny]) continue;
                reach[nx, ny] = true;
                q.Enqueue(new Vector2Int(nx, ny));
            }
        }
    }

    // distance field from a cell (used so the Grinch can find his way to you)
    private void DistField(Vector2Int from)
    {
        for (int i = 0; i < W; i++)
            for (int j = 0; j < H; j++)
                dist[i, j] = 9999;

        if (!InGrid(from.x, from.y) || !floorC[from.x, from.y]) return;

        Queue<Vector2Int> q = new Queue<Vector2Int>();
        q.Enqueue(from);
        dist[from.x, from.y] = 0;

        while (q.Count > 0)
        {
            Vector2Int c = q.Dequeue();
            for (int d = 0; d < 4; d++)
            {
                int nx = c.x + DX[d], ny = c.y + DY[d];
                if (!InGrid(nx, ny) || !floorC[nx, ny] || blocked[nx, ny] || dist[nx, ny] != 9999) continue;
                dist[nx, ny] = dist[c.x, c.y] + 1;
                q.Enqueue(new Vector2Int(nx, ny));
            }
        }
    }

    private Vector3 CellLocal(int x, int y)
    {
        return new Vector3(x * cellSize, 0f, y * cellSize);
    }

    private Vector3 CellWorld(int x, int y)
    {
        return transform.TransformPoint(CellLocal(x, y));
    }

    private Vector2Int WorldToCell(Vector3 w)
    {
        Vector3 l = transform.InverseTransformPoint(w);
        return new Vector2Int(Mathf.RoundToInt(l.x / cellSize), Mathf.RoundToInt(l.z / cellSize));
    }

    // ------------------------------------------------------------ build the house

    private Material Mat(Color c, float emit = 0f, float smooth = 0.1f)
    {
        string key = c.r.ToString("F2") + c.g.ToString("F2") + c.b.ToString("F2") + emit + "_" + smooth;
        Material m;
        if (mats.TryGetValue(key, out m)) return m;

        m = new Material(lit);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);

        if (emit > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emit);
        }

        mats[key] = m;
        return m;
    }

    private GameObject BoxAt(Transform parent, Vector3 lp, Vector3 size, Quaternion rot, Material m, bool collider)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        if (!collider) Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localRotation = rot;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    private GameObject Prim(PrimitiveType type, Transform parent, Vector3 lp, Vector3 scale, Material m)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    private GameObject Cone(Transform parent, Vector3 lp, Vector3 scale, Material m)
    {
        if (coneMesh == null) coneMesh = MakeConeMesh();

        GameObject g = new GameObject("Cone");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localScale = scale;
        g.AddComponent<MeshFilter>().sharedMesh = coneMesh;
        g.AddComponent<MeshRenderer>().sharedMaterial = m;
        return g;
    }

    private Mesh MakeConeMesh()
    {
        int n = 12;
        Vector3[] v = new Vector3[n + 2];

        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            v[i] = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
        }

        v[n] = new Vector3(0f, 1f, 0f);
        v[n + 1] = Vector3.zero;

        List<int> tri = new List<int>();
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            tri.Add(n); tri.Add(j); tri.Add(i);
            tri.Add(n + 1); tri.Add(i); tri.Add(j);
        }

        Mesh m = new Mesh();
        m.vertices = v;
        m.triangles = tri.ToArray();
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private float Rf(float a, float b)
    {
        return a + (float)rnd.NextDouble() * (b - a);
    }

    private void BuildWorld()
    {
        if (built) return;
        built = true;

        worldRoot = new GameObject("HauntedHouse").transform;
        worldRoot.SetParent(transform, false);
        Transform r = worldRoot;

        float cs = cellSize;
        Material wallM = Mat(new Color(0.22f, 0.24f, 0.2f));
        Material floorM = Mat(new Color(0.14f, 0.09f, 0.06f), 0f, 0.3f);
        Material ceilM = Mat(new Color(0.08f, 0.08f, 0.08f));
        Material blood = Mat(new Color(0.45f, 0.02f, 0.03f), 0f, 0.8f);
        Material bloodDark = Mat(new Color(0.28f, 0.0f, 0.02f), 0f, 0.8f);
        Material wood = Mat(new Color(0.2f, 0.12f, 0.07f));
        Material darkWood = Mat(new Color(0.1f, 0.06f, 0.04f));

        // floor and ceiling
        float cx = (W - 1) * cs * 0.5f, cz = (H - 1) * cs * 0.5f;
        BoxAt(r, new Vector3(cx, -0.5f, cz), new Vector3(W * cs + 4f, 1f, H * cs + 4f), Quaternion.identity, floorM, true);
        BoxAt(r, new Vector3(cx, wallHeight + 0.5f, cz), new Vector3(W * cs + 4f, 1f, H * cs + 4f), Quaternion.identity, ceilM, false);

        // walls (only the ones next to a floor)
        for (int x = 0; x < W; x++)
        {
            for (int y = 0; y < H; y++)
            {
                if (floorC[x, y]) continue;

                bool near = false;
                for (int i = -1; i <= 1 && !near; i++)
                    for (int j = -1; j <= 1 && !near; j++)
                        if (InGrid(x + i, y + j) && floorC[x + i, y + j]) near = true;

                if (!near) continue;

                BoxAt(r, CellLocal(x, y) + Vector3.up * (wallHeight * 0.5f), new Vector3(cs, wallHeight, cs), Quaternion.identity, wallM, true);
            }
        }

        // an outer shell so you can never see or leave the house
        float sx = W * cs + 6f, sz = H * cs + 6f;
        BoxAt(r, new Vector3(cx, wallHeight * 0.5f, -cs * 1.5f - 2f), new Vector3(sx, wallHeight, 2f), Quaternion.identity, wallM, true);
        BoxAt(r, new Vector3(cx, wallHeight * 0.5f, (H - 1) * cs + cs * 1.5f + 2f), new Vector3(sx, wallHeight, 2f), Quaternion.identity, wallM, true);
        BoxAt(r, new Vector3(-cs * 1.5f - 2f, wallHeight * 0.5f, cz), new Vector3(2f, wallHeight, sz), Quaternion.identity, wallM, true);
        BoxAt(r, new Vector3((W - 1) * cs + cs * 1.5f + 2f, wallHeight * 0.5f, cz), new Vector3(2f, wallHeight, sz), Quaternion.identity, wallM, true);

        // wall decorations: creepy portraits with glowing eyes and blood smears
        Material frameM = Mat(new Color(0.25f, 0.15f, 0.05f));
        Material canvasM = Mat(new Color(0.05f, 0.05f, 0.06f));
        Material eyeM = Mat(new Color(1f, 0.1f, 0.05f), 3f);

        for (int x = 0; x < W; x++)
        {
            for (int y = 0; y < H; y++)
            {
                if (floorC[x, y]) continue;

                for (int d = 0; d < 4; d++)
                {
                    int nx = x + DX[d], ny = y + DY[d];
                    if (!InGrid(nx, ny) || !floorC[nx, ny]) continue;

                    Vector3 outward = new Vector3(DX[d], 0f, DY[d]);
                    Vector3 face = CellLocal(x, y) + outward * (cs * 0.5f + 0.03f);
                    Quaternion rot = Quaternion.LookRotation(outward);
                    double roll = rnd.NextDouble();

                    if (roll < 0.09)
                    {
                        Vector3 p = face + Vector3.up * 2.1f;
                        BoxAt(r, p, new Vector3(1.2f, 1.6f, 0.1f), rot, frameM, false);
                        BoxAt(r, p + outward * 0.03f, new Vector3(1.0f, 1.4f, 0.08f), rot, canvasM, false);
                        Prim(PrimitiveType.Sphere, r, p + rot * new Vector3(-0.2f, 0.25f, 0.09f), Vector3.one * 0.12f, eyeM);
                        Prim(PrimitiveType.Sphere, r, p + rot * new Vector3(0.2f, 0.25f, 0.09f), Vector3.one * 0.12f, eyeM);
                    }
                    else if (roll < 0.22)
                    {
                        float h = Rf(0.6f, 3.2f);
                        BoxAt(r, face + Vector3.up * h, new Vector3(Rf(0.4f, 1.6f), Rf(0.3f, 1.6f), 0.03f), rot * Quaternion.Euler(0f, 0f, Rf(-30f, 30f)), blood, false);

                        for (int k = 0; k < 3; k++)
                        {
                            float len = Rf(0.3f, 1.2f);
                            BoxAt(r, face + Vector3.up * (h - len * 0.5f) + rot * new Vector3(Rf(-0.5f, 0.5f), 0f, 0f),
                                  new Vector3(0.05f, len, 0.03f), rot, bloodDark, false);
                        }
                    }
                }
            }
        }

        // floor blood and rugs
        int bc = 0;
        for (int x = 0; x < W; x++)
        {
            for (int y = 0; y < H; y++)
            {
                if (!floorC[x, y] || rnd.NextDouble() > 0.07) continue;

                bc++;
                BoxAt(r, CellLocal(x, y) + new Vector3(Rf(-0.6f, 0.6f), 0.02f + bc * 0.0003f, Rf(-0.6f, 0.6f)),
                      new Vector3(Rf(0.5f, 1.6f), 0.01f, Rf(0.5f, 1.6f)), Quaternion.Euler(0f, Rf(0f, 360f), 0f), blood, false);
            }
        }

        foreach (RectInt room in rooms)
        {
            Vector3 c = CellLocal(0, 0) + new Vector3((room.xMin + room.xMax - 1) * 0.5f * cs, 0.015f, (room.yMin + room.yMax - 1) * 0.5f * cs);
            BoxAt(r, c, new Vector3(cs * 3f, 0.02f, cs * 2f), Quaternion.identity, Mat(new Color(0.22f, 0.04f, 0.06f)), false);
        }

        // barricades: crates and toppled shelves you have to jump
        for (int x = 0; x < W; x++)
        {
            for (int y = 0; y < H; y++)
            {
                if (!barrierC[x, y]) continue;

                Vector3 p = CellLocal(x, y);
                BoxAt(r, p + Vector3.up * 0.4f, new Vector3(cs * 0.95f, 0.8f, cs * 0.55f), Quaternion.Euler(0f, Rf(-4f, 4f), 0f), wood, true);
                BoxAt(r, p + new Vector3(0f, 0.85f, 0f), new Vector3(cs * 0.7f, 0.12f, cs * 0.3f), Quaternion.Euler(0f, Rf(-8f, 8f), Rf(-4f, 4f)), darkWood, false);
                BoxAt(r, p + new Vector3(Rf(-0.6f, 0.6f), 0.82f, 0.28f), new Vector3(0.4f, 0.03f, 0.4f), Quaternion.identity, blood, false);
            }
        }

        // furniture
        for (int x = 0; x < W; x++)
            for (int y = 0; y < H; y++)
                if (blocked[x, y]) BuildFurniture(r, x, y);

        // lights
        foreach (RectInt room in rooms)
        {
            Vector3 c = new Vector3((room.xMin + room.xMax - 1) * 0.5f * cs, wallHeight - 0.5f, (room.yMin + room.yMax - 1) * 0.5f * cs);
            AddHouseLight(r, c, rnd.NextDouble() < 0.3 ? new Color(0.6f, 0.7f, 1f) : new Color(1f, 0.7f, 0.4f));
        }

        for (int x = 4; x <= 28; x += 6)
        {
            AddHouseLight(r, new Vector3(x * cs, wallHeight - 0.5f, 9.5f * cs), new Color(1f, 0.65f, 0.35f));
            AddHouseLight(r, new Vector3(x * cs, wallHeight - 0.5f, 20.5f * cs), new Color(0.7f, 0.8f, 1f));
        }
    }

    private void AddHouseLight(Transform parent, Vector3 lp, Color col)
    {
        GameObject g = new GameObject("HouseLight");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;

        Light l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = col;
        l.range = 10f;
        l.intensity = 1.1f;
        l.shadows = LightShadows.None;

        Prim(PrimitiveType.Sphere, g.transform, new Vector3(0f, 0f, 0f), Vector3.one * 0.3f, Mat(col, 2.5f));
        Prim(PrimitiveType.Cylinder, g.transform, new Vector3(0f, 0.5f, 0f), new Vector3(0.03f, 0.5f, 0.03f), Mat(new Color(0.05f, 0.05f, 0.05f)));

        HLight h = new HLight();
        h.light = l;
        h.baseI = 1.1f;
        h.seed = Rf(0f, 100f);
        hlights.Add(h);
    }

    private void BuildFurniture(Transform r, int x, int y)
    {
        Vector3 p = CellLocal(x, y);
        float yaw = Rf(0f, 360f);
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);

        Material wood = Mat(new Color(0.18f, 0.1f, 0.06f));
        Material blood = Mat(new Color(0.5f, 0.02f, 0.03f), 0f, 0.8f);
        Material sheet = Mat(new Color(0.55f, 0.55f, 0.5f));

        int type = rnd.Next(0, 4);

        if (type == 0)          // table with a candle
        {
            BoxAt(r, p + Vector3.up * 0.8f, new Vector3(1.6f, 0.12f, 1.0f), rot, wood, true);
            BoxAt(r, p + Vector3.up * 0.4f, new Vector3(0.2f, 0.8f, 0.2f), rot, wood, true);
            Prim(PrimitiveType.Cylinder, r, p + new Vector3(0f, 1.0f, 0f), new Vector3(0.1f, 0.12f, 0.1f), Mat(new Color(0.9f, 0.85f, 0.7f)));
            Prim(PrimitiveType.Sphere, r, p + new Vector3(0f, 1.18f, 0f), new Vector3(0.06f, 0.1f, 0.06f), Mat(new Color(1f, 0.6f, 0.2f), 3f));
        }
        else if (type == 1)     // wardrobe
        {
            BoxAt(r, p + Vector3.up * 1.4f, new Vector3(1.4f, 2.8f, 0.9f), rot, wood, true);
            BoxAt(r, p + Vector3.up * 1.4f + rot * new Vector3(0f, 0f, 0.46f), new Vector3(0.04f, 2.4f, 0.03f), rot, Mat(Color.black), false);
        }
        else if (type == 2)     // bloody bed
        {
            BoxAt(r, p + Vector3.up * 0.35f, new Vector3(1.4f, 0.7f, 2.2f), rot, wood, true);
            BoxAt(r, p + Vector3.up * 0.75f, new Vector3(1.3f, 0.12f, 2.0f), rot, sheet, false);
            BoxAt(r, p + Vector3.up * 0.82f + rot * new Vector3(0.1f, 0f, 0.2f), new Vector3(0.8f, 0.02f, 0.9f), rot, blood, false);
        }
        else                    // coffin
        {
            BoxAt(r, p + Vector3.up * 0.45f, new Vector3(0.9f, 0.9f, 2.1f), rot, Mat(new Color(0.06f, 0.04f, 0.03f)), true);
            BoxAt(r, p + Vector3.up * 0.95f, new Vector3(0.8f, 0.08f, 1.9f), rot * Quaternion.Euler(0f, 12f, 0f), wood, false);
        }
    }

    // ------------------------------------------------------------ presents

    private void SpawnPresents()
    {
        foreach (GameObject g in presents) if (g != null) Destroy(g);
        presents.Clear();

        int want = GameManager.Instance != null ? GameManager.Instance.totalPresents : 10;

        List<Vector2Int> cand = new List<Vector2Int>();
        for (int x = 0; x < W; x++)
            for (int y = 0; y < H; y++)
                if (reach[x, y] && !blocked[x, y] && !barrierC[x, y] &&
                    Mathf.Abs(x - startCell.x) + Mathf.Abs(y - startCell.y) > 3)
                    cand.Add(new Vector2Int(x, y));

        for (int i = cand.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            Vector2Int t = cand[i]; cand[i] = cand[j]; cand[j] = t;
        }

        List<Vector2Int> chosen = new List<Vector2Int>();
        int[] spacing = { 6, 4, 2, 0 };

        foreach (int sp in spacing)
        {
            foreach (Vector2Int c in cand)
            {
                if (chosen.Count >= want) break;
                if (chosen.Contains(c)) continue;

                bool ok = true;
                foreach (Vector2Int o in chosen)
                    if (Mathf.Abs(o.x - c.x) + Mathf.Abs(o.y - c.y) < sp) { ok = false; break; }

                if (ok) chosen.Add(c);
            }
        }

        foreach (Vector2Int c in chosen)
        {
            GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.name = "HauntedPresent";
            p.transform.SetParent(worldRoot, false);
            p.transform.localPosition = CellLocal(c.x, c.y) + new Vector3(Rf(-0.5f, 0.5f), 0.4f, Rf(-0.5f, 0.5f));
            p.transform.localRotation = Quaternion.Euler(0f, Rf(0f, 360f), 0f);
            p.transform.localScale = new Vector3(0.7f, 0.7f, 0.7f);
            p.GetComponent<Renderer>().sharedMaterial = Mat(new Color(0.85f, 0.1f, 0.15f), 0.6f);

            Prim(PrimitiveType.Cube, p.transform, Vector3.zero, new Vector3(0.18f, 1.04f, 1.04f), Mat(new Color(1f, 0.85f, 0.3f), 1f));
            Prim(PrimitiveType.Cube, p.transform, Vector3.zero, new Vector3(1.04f, 1.04f, 0.18f), Mat(new Color(1f, 0.85f, 0.3f), 1f));

            GameObject lg = new GameObject("Glow");
            lg.transform.SetParent(p.transform, false);
            lg.transform.localPosition = Vector3.up * 1.2f;
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.85f, 0.4f);
            l.range = 5f;
            l.intensity = 1.2f;
            l.shadows = LightShadows.None;

            PresentController pc = p.AddComponent<PresentController>();
            pc.source = PresentController.Source.Maze;

            presents.Add(p);
        }
    }

    private float NearestPresentDistance()
    {
        float best = 9999f;
        Vector3 sp = santa.transform.position;

        foreach (GameObject g in presents)
        {
            if (g == null || !g.activeInHierarchy) continue;
            float d = Vector3.Distance(sp, g.transform.position);
            if (d < best) best = d;
        }

        return best;
    }

    // ------------------------------------------------------------ the Grinch

    private void BuildGrinch()
    {
        grinch = new GameObject("HauntedGrinch");
        grinch.transform.SetParent(transform, false);

        gModel = new GameObject("Model").transform;
        gModel.SetParent(grinch.transform, false);
        Transform t = gModel;

        Material green = Mat(new Color(0.22f, 0.48f, 0.18f), 0f, 0.15f);
        Material dgreen = Mat(new Color(0.12f, 0.3f, 0.1f));
        Material belly = Mat(new Color(0.45f, 0.6f, 0.22f));
        Material bloodM = Mat(new Color(0.55f, 0.02f, 0.03f), 0f, 0.9f);
        Material bloodD = Mat(new Color(0.3f, 0.0f, 0.02f), 0f, 0.9f);
        Material white = Mat(new Color(0.95f, 0.93f, 0.85f));
        Material black = Mat(new Color(0.02f, 0.02f, 0.02f));
        eyeMat = Mat(new Color(1f, 0.55f, 0.05f), 4f);
        Material mouthM = Mat(new Color(0.25f, 0.0f, 0.03f));
        Material hatRed = Mat(new Color(0.55f, 0.04f, 0.05f));

        // legs and feet
        for (int s = -1; s <= 1; s += 2)
        {
            Prim(PrimitiveType.Capsule, t, new Vector3(s * 0.4f, 0.8f, 0f), new Vector3(0.42f, 0.8f, 0.42f), dgreen);
            Prim(PrimitiveType.Cube, t, new Vector3(s * 0.4f, 0.1f, 0.18f), new Vector3(0.5f, 0.2f, 0.85f), dgreen);
        }

        // body and pot belly
        Prim(PrimitiveType.Capsule, t, new Vector3(0f, 1.8f, 0f), new Vector3(1.35f, 0.95f, 1.1f), green);
        Prim(PrimitiveType.Sphere, t, new Vector3(0f, 1.55f, 0.35f), new Vector3(1.0f, 0.95f, 0.7f), belly);

        // head
        gHead = new GameObject("Head").transform;
        gHead.SetParent(t, false);
        gHead.localPosition = new Vector3(0f, 2.55f, 0.1f);
        Prim(PrimitiveType.Sphere, gHead, Vector3.zero, new Vector3(0.95f, 1.05f, 0.95f), green);

        // ears
        for (int s = -1; s <= 1; s += 2)
        {
            GameObject ear = Cone(gHead, new Vector3(s * 0.4f, 0.1f, 0f), new Vector3(0.3f, 0.8f, 0.2f), green);
            ear.transform.localRotation = Quaternion.Euler(0f, 0f, -s * 70f);
        }

        // glowing eyes with slit pupils and angry brows
        for (int s = -1; s <= 1; s += 2)
        {
            Prim(PrimitiveType.Sphere, gHead, new Vector3(s * 0.28f, 0.1f, 0.38f), Vector3.one * 0.26f, eyeMat);
            Prim(PrimitiveType.Cube, gHead, new Vector3(s * 0.28f, 0.1f, 0.5f), new Vector3(0.04f, 0.2f, 0.04f), black);

            GameObject brow = Prim(PrimitiveType.Cube, gHead, new Vector3(s * 0.28f, 0.33f, 0.4f), new Vector3(0.38f, 0.08f, 0.1f), dgreen);
            brow.transform.localRotation = Quaternion.Euler(0f, 0f, s * 28f);
        }

        Prim(PrimitiveType.Sphere, gHead, new Vector3(0f, -0.05f, 0.45f), Vector3.one * 0.18f, dgreen);

        // jaw with jagged teeth
        gJaw = new GameObject("Jaw").transform;
        gJaw.SetParent(gHead, false);
        gJaw.localPosition = new Vector3(0f, -0.28f, 0.3f);
        Prim(PrimitiveType.Sphere, gJaw, Vector3.zero, new Vector3(0.62f, 0.18f, 0.35f), mouthM);

        for (int i = -4; i <= 4; i++)
        {
            GameObject up = Cone(gJaw, new Vector3(i * 0.065f, 0.07f, 0.12f), new Vector3(0.06f, 0.16f, 0.06f), white);
            up.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);
            up.transform.localPosition += Vector3.up * 0.09f;

            Cone(gJaw, new Vector3(i * 0.065f + 0.03f, -0.06f, 0.12f), new Vector3(0.05f, 0.12f, 0.05f), white);
        }

        // ragged bloody Santa hat
        GameObject hat = Cone(gHead, new Vector3(0f, 0.38f, -0.05f), new Vector3(0.85f, 0.85f, 0.85f), hatRed);
        hat.transform.localRotation = Quaternion.Euler(-25f, 0f, 8f);
        Prim(PrimitiveType.Cylinder, gHead, new Vector3(0f, 0.42f, 0f), new Vector3(0.95f, 0.05f, 0.95f), Mat(new Color(0.75f, 0.72f, 0.65f)));
        Prim(PrimitiveType.Sphere, gHead, new Vector3(0f, 0.9f, -0.5f), Vector3.one * 0.22f, white);

        // arms: shoulder pivot -> upper arm -> elbow pivot -> forearm, hand and claws
        for (int s = -1; s <= 1; s += 2)
        {
            Transform sh = new GameObject("Shoulder").transform;
            sh.SetParent(t, false);
            sh.localPosition = new Vector3(s * 0.9f, 2.15f, 0f);
            Prim(PrimitiveType.Capsule, sh, new Vector3(0f, -0.5f, 0f), new Vector3(0.32f, 0.5f, 0.32f), green);

            Transform el = new GameObject("Elbow").transform;
            el.SetParent(sh, false);
            el.localPosition = new Vector3(0f, -1.0f, 0f);
            Prim(PrimitiveType.Capsule, el, new Vector3(0f, -0.45f, 0f), new Vector3(0.26f, 0.45f, 0.26f), green);
            Prim(PrimitiveType.Sphere, el, new Vector3(0f, -0.95f, 0f), Vector3.one * 0.32f, bloodM);

            for (int c = -1; c <= 1; c++)
            {
                GameObject claw = Cone(el, new Vector3(c * 0.09f, -1.0f, 0.05f), new Vector3(0.05f, 0.32f, 0.05f), white);
                claw.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);
                claw.transform.localPosition += Vector3.down * 0.3f + Vector3.up * 0.3f;
            }

            if (s < 0) { gArmL = sh; gForeL = el; } else { gArmR = sh; gForeR = el; }
        }

        // blood everywhere
        for (int i = 0; i < 26; i++)
        {
            float th = Rf(0f, 6.28f);
            float y = Rf(1.2f, 2.5f);
            Vector3 dir = new Vector3(Mathf.Sin(th), 0f, Mathf.Cos(th));
            Vector3 p = new Vector3(dir.x * 0.65f, y, dir.z * 0.55f);
            GameObject b = Prim(PrimitiveType.Sphere, t, p, new Vector3(Rf(0.15f, 0.4f), Rf(0.15f, 0.45f), 0.08f), i % 2 == 0 ? bloodM : bloodD);
            b.transform.localRotation = Quaternion.LookRotation(dir);
        }

        for (int i = 0; i < 12; i++)
        {
            float th = Rf(-1.2f, 1.2f);
            Vector3 dir = new Vector3(Mathf.Sin(th), 0f, Mathf.Cos(th));
            Vector3 p = new Vector3(dir.x * 0.46f, Rf(-0.3f, 0.3f), dir.z * 0.42f);
            GameObject b = Prim(PrimitiveType.Sphere, gHead, p, new Vector3(Rf(0.1f, 0.22f), Rf(0.1f, 0.25f), 0.06f), bloodM);
            b.transform.localRotation = Quaternion.LookRotation(dir);
        }

        for (int i = 0; i < 6; i++)
        {
            float len = Rf(0.3f, 0.9f);
            Prim(PrimitiveType.Cylinder, gHead, new Vector3(Rf(-0.25f, 0.25f), -0.45f - len * 0.5f, 0.35f), new Vector3(0.05f, len * 0.5f, 0.05f), bloodM);
        }

        // red glow so you can see him coming in the dark
        GameObject lg = new GameObject("GrinchGlow");
        lg.transform.SetParent(grinch.transform, false);
        lg.transform.localPosition = new Vector3(0f, 2.4f, 0.5f);
        gLight = lg.AddComponent<Light>();
        gLight.type = LightType.Point;
        gLight.color = new Color(1f, 0.2f, 0.1f);
        gLight.range = 9f;
        gLight.intensity = 1.6f;
        gLight.shadows = LightShadows.None;

        grinchSrc = grinch.AddComponent<AudioSource>();
        grinchSrc.spatialBlend = 1f;
        grinchSrc.minDistance = 4f;
        grinchSrc.maxDistance = 55f;
        grinchSrc.rolloffMode = AudioRolloffMode.Linear;
        grinchSrc.playOnAwake = false;

        grinch.SetActive(false);
    }

    private void GrinchUpdate()
    {
        float dt = Time.deltaTime;
        Vector3 sp = santa.transform.position;
        Vector3 gp = grinch.transform.position;

        Vector3 flat = sp - gp;
        flat.y = 0f;
        grinchDist = flat.magnitude;

        repathT -= dt;
        Vector2Int sc = WorldToCell(sp);
        if (repathT <= 0f)
        {
            repathT = 0.2f;
            DistField(sc);
        }

        Vector2Int gc = WorldToCell(gp);
        Vector3 target = sp;

        if (InGrid(gc.x, gc.y) && dist[gc.x, gc.y] < 9999 && grinchDist > cellSize * 1.6f)
        {
            int best = dist[gc.x, gc.y];
            Vector2Int bc = gc;

            for (int d = 0; d < 4; d++)
            {
                int nx = gc.x + DX[d], ny = gc.y + DY[d];
                if (!InGrid(nx, ny) || !floorC[nx, ny] || blocked[nx, ny]) continue;
                if (dist[nx, ny] < best) { best = dist[nx, ny]; bc = new Vector2Int(nx, ny); }
            }

            if (bc != gc) target = CellWorld(bc.x, bc.y);
        }

        float frac = Mathf.Clamp01(elapsed / Mathf.Max(1f, timeLimitSeconds));
        float speed = Mathf.Lerp(grinchStartSpeed, grinchEndSpeed, frac);
        if (grinchDist > 30f) speed *= 1.35f;

        Vector3 to = target - gp;
        to.y = 0f;
        float step = speed * dt;
        Vector3 move = to.magnitude <= step ? to : to.normalized * step;

        Vector3 np = gp + move;
        np.y = transform.position.y;
        grinch.transform.position = np;

        if (to.sqrMagnitude > 0.01f)
        {
            Quaternion look = Quaternion.LookRotation(to.normalized, Vector3.up);
            grinch.transform.rotation = Quaternion.Slerp(grinch.transform.rotation, look, 8f * dt);
        }

        // animation: lean in, swing the arms, bob, jaw pants
        float rate = 2f + speed * 0.8f;
        animT += dt * rate;
        float sw = Mathf.Sin(animT * Mathf.PI);

        gModel.localRotation = Quaternion.Euler(14f + sw * 2f, 0f, sw * 3f);
        gModel.localPosition = new Vector3(0f, Mathf.Abs(sw) * 0.12f, 0f);
        gArmL.localRotation = Quaternion.Euler(sw * 55f - 10f, 0f, 8f);
        gArmR.localRotation = Quaternion.Euler(-sw * 55f - 10f, 0f, -8f);
        gForeL.localRotation = Quaternion.Euler(-40f - Mathf.Max(0f, sw) * 30f, 0f, 0f);
        gForeR.localRotation = Quaternion.Euler(-40f - Mathf.Max(0f, -sw) * 30f, 0f, 0f);
        gJaw.localScale = new Vector3(1f, 1f + (0.6f + 0.6f * Mathf.Sin(Time.time * 9f)) * 0.8f, 1f);

        if (gLight != null) gLight.intensity = 1.4f + 0.5f * Mathf.Sin(Time.time * 13f);

        // sounds: pants and heavy footsteps
        breathT -= dt;
        if (breathT <= 0f && audioReady)
        {
            grinchSrc.PlayOneShot(breathClip, 1f);
            breathT = Mathf.Lerp(0.5f, 1.1f, Mathf.Clamp01(grinchDist / 30f));
        }

        stepT -= dt;
        if (stepT <= 0f && audioReady)
        {
            grinchSrc.PlayOneShot(stepClip, 0.9f);
            stepT = 0.5f * 4f / Mathf.Max(2f, speed);
        }
    }

    private void WakeGrinch()
    {
        grinchAwake = true;

        // far away from Santa: the farthest room cell from the start
        DistField(startCell);
        int bestD = -1;
        Vector2Int bc = new Vector2Int(28, 20);

        for (int x = 0; x < W; x++)
            for (int y = 0; y < H; y++)
                if (floorC[x, y] && !blocked[x, y] && dist[x, y] < 9999 && dist[x, y] > bestD) { bestD = dist[x, y]; bc = new Vector2Int(x, y); }

        grinch.transform.position = CellWorld(bc.x, bc.y);
        grinch.SetActive(true);
        repathT = 0f;

        if (audioReady) uiSrc.PlayOneShot(roarClip, 0.9f * jumpscareVolume);
        Say("SOMETHING WOKE UP...  RUN!", 5f);
        flashOffUntil = Time.time + 0.8f;
    }

    // ------------------------------------------------------------ audio

    private AudioClip Gen(string name, float seconds, System.Func<float, float> f)
    {
        int n = (int)(seconds * Rate);
        float[] d = new float[n];

        for (int i = 0; i < n; i++)
        {
            d[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
        }

        AudioClip c = AudioClip.Create(name, n, 1, Rate, false);
        c.SetData(d, 0);
        return c;
    }

    private float Noise()
    {
        return (float)(rnd.NextDouble() * 2.0 - 1.0);
    }

    private AudioClip MakeScream(float pitch, float dur)
    {
        float ph = 0f;

        return Gen("scream", dur, t =>
        {
            float k = t / dur;
            float f0 = (650f + 500f * Mathf.Sin(Mathf.PI * k) + 80f * Mathf.Sin(2f * Mathf.PI * 9f * t)) * pitch;
            ph += 2f * Mathf.PI * f0 / Rate;
            if (ph > 6.2831853f) ph -= 6.2831853f;

            float s = 0f;
            for (int h = 1; h <= 10; h++)
            {
                float x = (f0 * h - 1400f) / 700f;
                s += (Mathf.Exp(-x * x) + 0.3f / h) * Mathf.Sin(h * ph);
            }
            s /= 3.5f;

            float n = Noise() * 0.35f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 30f * t));
            float env = Mathf.Clamp01(t / 0.04f) * Mathf.Clamp01((dur - t) / 0.25f) * (0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 6f * t));
            return (s + n) * env * 1.3f;
        });
    }

    private IEnumerator BuildAudio()
    {
        double TwoPi = 2.0 * System.Math.PI;

        // scary music: low dissonant drone, a whine, wind and a slightly out-of-tune music box
        float lp = 0f;
        float[] boxNotes = { 426.8f, 507.5f, 639.5f, 603.6f, 569.7f, 507.5f, 479.1f, 426.8f };

        musicClip = Gen("music", 20f, t =>
        {
            double td = t;
            float lfo = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 0.1f * t);
            float drone = (float)(0.35 * System.Math.Sin(TwoPi * 55.0 * td) + 0.3 * System.Math.Sin(TwoPi * 58.25 * td)
                                + 0.18 * System.Math.Sin(TwoPi * 110.5 * td) + 0.1 * System.Math.Sin(TwoPi * 77.8 * td)) * lfo;

            float whine = (float)System.Math.Sin(TwoPi * 1760.0 * td + 3.0 * System.Math.Sin(TwoPi * 0.05 * td)) * 0.03f
                          * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 0.15f * t));

            lp += (Noise() - lp) * 0.02f;
            float wind = lp * 0.5f * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 0.05f * t));

            int idx = Mathf.Min(7, (int)(t / 2.5f));
            float local = t - idx * 2.5f;
            float f = boxNotes[idx];
            float box = ((float)System.Math.Sin(TwoPi * f * local) * Mathf.Exp(-local * 2.2f) * 0.08f
                       + (float)System.Math.Sin(TwoPi * f * 2.0 * local) * Mathf.Exp(-local * 4f) * 0.03f) * Mathf.Min(1f, local * 80f);

            return (drone + whine + wind + box) * 0.55f;
        });
        yield return null;

        heartClip = Gen("heart", 0.6f, t =>
        {
            float a = Mathf.Sin(2f * Mathf.PI * 55f * t) * Mathf.Exp(-t * 18f);
            float t2 = t - 0.2f;
            float b = t2 > 0f ? Mathf.Sin(2f * Mathf.PI * 48f * t2) * Mathf.Exp(-t2 * 16f) * 0.8f : 0f;
            return (a + b) * 0.9f;
        });

        float lp2 = 0f;
        breathClip = Gen("breath", 1f, t =>
        {
            lp2 += (Noise() - lp2) * 0.18f;
            float env = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.9f)), 1.6f);
            return (lp2 * 1.6f + Mathf.Sin(2f * Mathf.PI * 70f * t) * 0.08f) * env * 0.8f;
        });

        stepClip = Gen("step", 0.3f, t =>
        {
            float f = Mathf.Lerp(60f, 28f, t / 0.3f);
            return (Mathf.Sin(2f * Mathf.PI * f * t) * 0.9f + Noise() * 0.25f) * Mathf.Exp(-t * 14f);
        });
        yield return null;

        float cph = 0f;
        creakClip = Gen("creak", 1.4f, t =>
        {
            float f = 90f + 60f * Mathf.Sin(2f * Mathf.PI * 1.3f * t) + t * 30f;
            cph += 2f * Mathf.PI * f / Rate;
            float saw = (cph % 6.2831853f) / Mathf.PI - 1f;
            return (saw * 0.3f + Noise() * 0.05f) * Mathf.Sin(Mathf.PI * t / 1.4f);
        });

        bangClip = Gen("bang", 0.6f, t => (Noise() * 0.8f + Mathf.Sin(2f * Mathf.PI * 60f * t)) * Mathf.Exp(-t * 9f));

        chimeClip = Gen("chime", 0.4f, t =>
        {
            float f = t < 0.2f ? 1568f : 2093f;
            return Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-(t % 0.2f) * 14f) * 0.35f;
        });
        yield return null;

        screamClips = new AudioClip[] { MakeScream(0.8f, 1.5f), MakeScream(1.05f, 1.3f), MakeScream(1.35f, 1.1f) };
        yield return null;

        roarClip = MakeScream(0.45f, 1.9f);
        yield return null;

        float sph = 0f;
        screechClip = Gen("screech", 1.7f, t =>
        {
            float f = Mathf.Lerp(900f, 2600f, Mathf.Clamp01(t / 0.6f)) + 120f * Mathf.Sin(2f * Mathf.PI * 14f * t);
            sph += 2f * Mathf.PI * f / Rate;
            float saw = (sph % 6.2831853f) / Mathf.PI - 1f;
            float boom = Mathf.Sin(2f * Mathf.PI * 50f * t) * Mathf.Exp(-t * 4f);
            float env = Mathf.Clamp01(t / 0.01f) * Mathf.Clamp01((1.7f - t) / 0.5f);
            return Mathf.Clamp((saw * 0.6f + Noise() * 0.6f + boom) * env * 2.2f, -1f, 1f);
        });

        GameObject host = gameObject;
        musicSrc = host.AddComponent<AudioSource>();
        musicSrc.clip = musicClip;
        musicSrc.loop = true;
        musicSrc.spatialBlend = 0f;
        musicSrc.volume = 0.55f;
        musicSrc.playOnAwake = false;

        heartSrc = host.AddComponent<AudioSource>();
        heartSrc.spatialBlend = 0f;
        heartSrc.playOnAwake = false;

        uiSrc = host.AddComponent<AudioSource>();
        uiSrc.spatialBlend = 0f;
        uiSrc.playOnAwake = false;

        GameObject sfxObj = new GameObject("HauntSfx");
        sfxObj.transform.SetParent(transform, false);
        sfxSrc = sfxObj.AddComponent<AudioSource>();
        sfxSrc.spatialBlend = 1f;
        sfxSrc.minDistance = 5f;
        sfxSrc.maxDistance = 60f;
        sfxSrc.rolloffMode = AudioRolloffMode.Linear;
        sfxSrc.playOnAwake = false;

        audioReady = true;

        if (state != State.Outside && !musicSrc.isPlaying) musicSrc.Play();
    }

    private void RandomSfx()
    {
        if (!audioReady) return;

        Vector3 sp = santa.transform.position;
        Vector2 d = Random.insideUnitCircle.normalized * Random.Range(10f, 30f);
        Vector3 pos = sp + new Vector3(d.x, 1.5f, d.y);

        sfxSrc.transform.position = pos;

        float r = Random.value;
        if (r < 0.5f) sfxSrc.PlayOneShot(screamClips[Random.Range(0, screamClips.Length)], 0.9f);
        else if (r < 0.75f) sfxSrc.PlayOneShot(creakClip, 0.8f);
        else sfxSrc.PlayOneShot(bangClip, 0.9f);

        if (r < 0.5f) flashOffUntil = Time.time + Random.Range(0.1f, 0.35f);
    }

    // ------------------------------------------------------------ update

    private void Update()
    {
        if (GameManager.Instance == null || santa == null) return;

        GameManager.GameStage stage = GameManager.Instance.currentStage;

        if (Input.GetKeyDown(testKey) && state == State.Outside && !visited)
        {
            GameManager.Instance.StartMaze();
            stage = GameManager.Instance.currentStage;
        }

        if (state == State.Outside && !visited && stage == GameManager.GameStage.Maze)
        {
            visited = true;
            StartCoroutine(EnterHouse());
        }
        else if ((state == State.Playing || state == State.Scare) && stage != GameManager.GameStage.Maze && !exiting)
        {
            StartCoroutine(ExitHouse());
        }

        if (state != State.Outside)
        {
            UpdateLights();
        }

        if (state == State.Playing)
        {
            PlayUpdate();
        }
    }

    private void PlayUpdate()
    {
        float dt = Time.deltaTime;

        elapsed += dt;
        timeLeft -= dt;

        if (elapsed >= grinchWakeDelay && !grinchAwake) WakeGrinch();

        if (grinchAwake) GrinchUpdate();
        else grinchDist = 999f;

        // moving speed for the head bob
        Vector3 p = santa.transform.position;
        Vector3 dv = p - lastSantaPos;
        dv.y = 0f;
        moveSpeed = Mathf.Lerp(moveSpeed, dv.magnitude / Mathf.Max(0.0001f, dt), 10f * dt);
        lastSantaPos = p;

        // heartbeat gets faster when he is close
        float near = Mathf.Clamp01(1f - grinchDist / 28f);
        heartT -= dt;
        if (heartT <= 0f && audioReady && grinchAwake)
        {
            heartSrc.PlayOneShot(heartClip, Mathf.Lerp(0.3f, 1f, near));
            heartT = Mathf.Lerp(1.0f, 0.38f, near);
        }

        // random screams, creaks and bangs
        sfxT -= dt;
        if (sfxT <= 0f)
        {
            sfxT = Random.Range(6f, 14f);
            RandomSfx();
        }

        // hint chime when a present is close
        chimeT -= dt;
        float pd = NearestPresentDistance();
        if (pd < 12f && chimeT <= 0f && audioReady)
        {
            uiSrc.PlayOneShot(chimeClip, Mathf.Lerp(0.8f, 0.2f, pd / 12f));
            chimeT = Mathf.Lerp(0.5f, 2.2f, pd / 12f);
        }

        // flashlight flicker
        if (flash != null)
        {
            if (grinchAwake && grinchDist < 14f && Random.value < 0.01f) flashOffUntil = Time.time + Random.Range(0.1f, 0.4f);
            float n = Mathf.PerlinNoise(7.3f, Time.time * 8f);
            flash.intensity = Time.time < flashOffUntil ? 0f : 5f * (0.88f + 0.12f * n);
        }

        // caught, or out of time
        if (grinchAwake && grinchDist < catchDistance)
        {
            StartCoroutine(Jumpscare("caught"));
            return;
        }

        if (timeLeft <= 0f)
        {
            StartCoroutine(Jumpscare("time"));
        }
    }

    private void UpdateLights()
    {
        float t = Time.time;

        foreach (HLight h in hlights)
        {
            if (h.light == null) continue;

            if (t > h.deadUntil && Random.value < (grinchAwake ? 0.003f : 0.0012f))
            {
                h.deadUntil = t + Random.Range(0.1f, 0.7f);
            }

            float n = Mathf.PerlinNoise(h.seed, t * 6f);
            h.light.intensity = t < h.deadUntil ? 0f : h.baseI * (0.5f + 0.7f * n);
        }
    }

    // ------------------------------------------------------------ camera (first person)

    private void LateUpdate()
    {
        if (state == State.Outside) return;

        cam = Camera.main;
        if (cam == null) return;

        float t = Time.time;

        if (state == State.Scare)
        {
            float sh = 0.05f;
            Vector3 off = new Vector3(Mathf.PerlinNoise(t * 40f, 0f) - 0.5f, Mathf.PerlinNoise(t * 41f, 3f) - 0.5f, Mathf.PerlinNoise(t * 39f, 7f) - 0.5f) * 2f * sh;
            Quaternion q = Quaternion.Euler((Mathf.PerlinNoise(t * 30f, 1f) - 0.5f) * 10f, (Mathf.PerlinNoise(t * 31f, 2f) - 0.5f) * 10f, (Mathf.PerlinNoise(t * 29f, 4f) - 0.5f) * 14f);
            cam.transform.SetPositionAndRotation(scareCamPos + off, scareCamRot * q);
            cam.fieldOfView = scareFov;
            return;
        }

        if (state == State.Playing && !GameCursor.UIOpen)
        {
            yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
            pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
            pitch = Mathf.Clamp(pitch, -75f, 75f);
        }

        float near = Mathf.Clamp01(1f - grinchDist / 22f);
        float shakeDeg = 0.15f + near * near * 3f;
        float shakePos = 0.004f + near * near * 0.05f;

        bobT += Time.deltaTime * moveSpeed * 1.6f;
        float bob = Mathf.Sin(bobT) * 0.06f * Mathf.Min(1f, moveSpeed / 5f);

        Vector3 head = santa.transform.position + Vector3.up * (1.65f + bob);
        head += new Vector3(Mathf.PerlinNoise(t * 17f, 0f) - 0.5f, Mathf.PerlinNoise(t * 19f, 5f) - 0.5f, Mathf.PerlinNoise(t * 13f, 9f) - 0.5f) * 2f * shakePos;

        Quaternion look = Quaternion.Euler(pitch, yaw, 0f);
        Quaternion shake = Quaternion.Euler((Mathf.PerlinNoise(t * 11f, 1f) - 0.5f) * 2f * shakeDeg,
                                            (Mathf.PerlinNoise(t * 12f, 2f) - 0.5f) * 2f * shakeDeg,
                                            (Mathf.PerlinNoise(t * 9f, 3f) - 0.5f) * 3f * shakeDeg);

        cam.transform.SetPositionAndRotation(head, look * shake);

        float targetFov = baseFov + (Input.GetKey(KeyCode.LeftShift) && moveSpeed > 4f ? 9f : 0f) + near * 6f;
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, 6f * Time.deltaTime);
    }

    // ------------------------------------------------------------ enter / leave

    private void Teleport(Vector3 pos, float yawDeg)
    {
        CharacterController cc = santa.GetComponent<CharacterController>();

        if (cc != null) cc.enabled = false;
        santa.transform.position = pos;
        santa.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
        if (cc != null) cc.enabled = true;
    }

    private void HorrorOn()
    {
        if (horrorOn) return;
        horrorOn = true;

        cam = Camera.main;
        if (cam != null)
        {
            baseFov = cam.fieldOfView;
            baseNear = cam.nearClipPlane;
            cam.nearClipPlane = 0.05f;
            baseFov = Mathf.Max(60f, baseFov);

            GameObject fl = new GameObject("Flashlight");
            fl.transform.SetParent(cam.transform, false);
            flash = fl.AddComponent<Light>();
            flash.type = LightType.Spot;
            flash.spotAngle = 62f;
            flash.range = 24f;
            flash.intensity = 5f;
            flash.color = new Color(1f, 0.95f, 0.8f);
            flash.shadows = LightShadows.None;

            GameObject fi = new GameObject("PlayerGlow");
            fi.transform.SetParent(cam.transform, false);
            fill = fi.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.range = 6f;
            fill.intensity = 0.7f;
            fill.color = new Color(0.9f, 0.9f, 1f);
            fill.shadows = LightShadows.None;
        }

        // darkness and fog
        sun = RenderSettings.sun;
        if (sun == null)
        {
            foreach (Light l in FindObjectsByType<Light>())
            {
                if (l.type == LightType.Directional && l.enabled) { sun = l; break; }
            }
        }

        if (sun != null) { sunWasEnabled = sun.enabled; sun.enabled = false; }

        amMode = RenderSettings.ambientMode;
        amLight = RenderSettings.ambientLight;
        amInt = RenderSettings.ambientIntensity;
        fogWas = RenderSettings.fog;
        fogCol = RenderSettings.fogColor;
        fogMode = RenderSettings.fogMode;
        fogDen = RenderSettings.fogDensity;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.05f, 0.045f, 0.065f);
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.02f, 0.02f, 0.03f);
        RenderSettings.fogDensity = 0.035f;

        // the sunrise timer waits while you are in here
        ChristmasEveTimer.Suspended = true;

        // first person: hide Santa's body
        hiddenSanta.Clear();
        foreach (Renderer rr in santa.GetComponentsInChildren<Renderer>())
        {
            if (rr.enabled) { hiddenSanta.Add(rr); rr.enabled = false; }
        }
    }

    private void HorrorOff()
    {
        if (!horrorOn) return;
        horrorOn = false;

        if (cam != null)
        {
            cam.nearClipPlane = baseNear;
            cam.fieldOfView = baseFov;
        }

        if (flash != null) Destroy(flash.gameObject);
        if (fill != null) Destroy(fill.gameObject);

        if (sun != null) sun.enabled = sunWasEnabled;

        RenderSettings.ambientMode = amMode;
        RenderSettings.ambientLight = amLight;
        RenderSettings.ambientIntensity = amInt;
        RenderSettings.fog = fogWas;
        RenderSettings.fogColor = fogCol;
        RenderSettings.fogMode = fogMode;
        RenderSettings.fogDensity = fogDen;

        ChristmasEveTimer.Suspended = false;

        foreach (Renderer rr in hiddenSanta) if (rr != null) rr.enabled = true;
        hiddenSanta.Clear();
    }

    private IEnumerator EnterHouse()
    {
        santa.canMove = false;
        yield return Fade(1f, 0.6f);

        HorrorOn();
        GameCursor.SetUI(false);
        state = State.Playing;

        attempt = 0;
        BeginAttempt();

        if (audioReady && musicSrc != null) musicSrc.Play();

        yield return Fade(0f, 1.2f);
        Say("HAUNTED HOUSE!   Find all " + GameManager.Instance.totalPresents + " presents.   SHIFT = run    SPACE = jump    E = pick up", 8f);
    }

    private void BeginAttempt()
    {
        attempt++;
        timeLeft = timeLimitSeconds;
        elapsed = 0f;
        grinchAwake = false;
        grinchDist = 999f;
        grinch.SetActive(false);
        heartT = 0f;
        sfxT = Random.Range(4f, 8f);
        flashOffUntil = 0f;
        bigText = "";

        GameManager.Instance.presentsCollected = 0;
        SpawnPresents();

        Teleport(CellWorld(startCell.x, startCell.y) + Vector3.up * 1.1f, 0f);
        yaw = 0f;
        pitch = 0f;
        lastSantaPos = santa.transform.position;
        moveSpeed = 0f;
        santa.canMove = true;
    }

    private IEnumerator ExitHouse()
    {
        exiting = true;
        state = State.Escaping;
        santa.canMove = false;

        if (musicSrc != null) musicSrc.Stop();
        if (grinch != null) grinch.SetActive(false);
        Say("You escaped the haunted house!", 3f);

        yield return Fade(1f, 0.7f);

        HorrorOff();

        if (returnPoint != null)
        {
            Teleport(returnPoint.position, returnPoint.eulerAngles.y);
        }

        santa.canMove = true;
        state = State.Outside;
        exiting = false;

        yield return Fade(0f, 0.9f);
    }

    // ------------------------------------------------------------ jump scare

    private IEnumerator Jumpscare(string reason)
    {
        state = State.Scare;
        santa.canMove = false;

        if (musicSrc != null) musicSrc.Pause();

        if (cam == null) cam = Camera.main;
        Vector3 camP = cam != null ? cam.transform.position : santa.transform.position + Vector3.up * 1.6f;
        Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 headLocal = new Vector3(0f, 2.55f, 0.1f);

        grinch.SetActive(true);
        if (gLight != null) gLight.intensity = 3f;
        if (audioReady) uiSrc.PlayOneShot(screechClip, jumpscareVolume);

        float t = 0f;
        float total = 2.0f;

        while (t < total)
        {
            t += Time.deltaTime;

            float k = Mathf.Clamp01(t / 0.25f);
            float e = 1f - (1f - k) * (1f - k);
            float d = Mathf.Lerp(3.4f, 1.0f, e);

            Vector3 headTarget = camP + fwd * d - Vector3.up * 0.05f;
            Quaternion face = Quaternion.LookRotation(-fwd, Vector3.up);

            grinch.transform.rotation = face;
            grinch.transform.position = headTarget - face * headLocal + Random.insideUnitSphere * 0.03f;

            gJaw.localScale = new Vector3(1f, 2.6f + 0.6f * Mathf.Sin(t * 40f), 1f);
            gModel.localRotation = Quaternion.Euler(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
            gArmL.localRotation = Quaternion.Euler(-100f + Random.Range(-10f, 10f), 0f, 10f);
            gArmR.localRotation = Quaternion.Euler(-100f + Random.Range(-10f, 10f), 0f, -10f);

            scareCamPos = camP;
            scareCamRot = Quaternion.LookRotation(headTarget - camP, Vector3.up);
            scareFov = Mathf.Lerp(75f, 95f, e);

            if (strobeEffects)
            {
                flashAlpha = (Mathf.Sin(t * 70f) > 0f) ? Random.Range(0.2f, 0.6f) : 0f;
                if (t < 0.12f) flashAlpha = 0.9f;
            }
            else
            {
                flashAlpha = t < 0.15f ? 0.4f : 0f;
            }

            yield return null;
        }

        flashAlpha = 0f;
        yield return Fade(1f, 0.15f);

        bigText = reason == "time" ? "TIME'S UP.  THE GRINCH FOUND YOU." : "THE GRINCH CAUGHT YOU.";
        yield return new WaitForSeconds(2.2f);
        bigText = "";

        grinch.SetActive(false);
        if (gLight != null) gLight.intensity = 1.6f;
        gJaw.localScale = Vector3.one;

        state = State.Playing;
        BeginAttempt();

        if (musicSrc != null) musicSrc.UnPause();
        Say("Attempt " + attempt + ".   Find all " + GameManager.Instance.totalPresents + " presents!", 5f);

        yield return Fade(0f, 0.8f);
    }

    private IEnumerator Fade(float to, float dur)
    {
        float from = fade;
        float t = 0f;

        while (t < dur)
        {
            t += Time.deltaTime;
            fade = Mathf.Lerp(from, to, t / dur);
            yield return null;
        }

        fade = to;
    }

    // ------------------------------------------------------------ screen

    private void Say(string text, float seconds)
    {
        message = text;
        messageUntil = Time.time + seconds;
    }

    private void MakeVignette()
    {
        int n = 128;
        vignette = new Texture2D(n, n, TextureFormat.RGBA32, false);
        vignette.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = x / (n - 1f) * 2f - 1f;
                float dy = y / (n - 1f) * 2f - 1f;
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / 1.41f);
                vignette.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0.25f, 1f, d)));
            }
        }

        vignette.Apply();
    }

    private void Box2(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private void Label(Rect r, string text, int size, Color c, TextAnchor anchor)
    {
        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.fontSize = size;
        st.fontStyle = FontStyle.Bold;
        st.alignment = anchor;
        st.wordWrap = true;

        st.normal.textColor = Color.black;
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, st);

        st.normal.textColor = c;
        GUI.Label(r, text, st);
    }

    private void OnGUI()
    {
        float W2 = Screen.width, H2 = Screen.height;
        Rect full = new Rect(0, 0, W2, H2);

        if (state != State.Outside)
        {
            // dark edges, and red edges when the Grinch is near
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(full, vignette);

            float danger = Mathf.Clamp01(1f - grinchDist / 20f);
            if (danger > 0.01f && state == State.Playing)
            {
                GUI.color = new Color(0.8f, 0f, 0f, danger * 0.7f);
                GUI.DrawTexture(full, vignette);
            }

            GUI.color = Color.white;

            if (state == State.Playing)
            {
                int total = GameManager.Instance != null ? GameManager.Instance.totalPresents : 10;
                int got = GameManager.Instance != null ? GameManager.Instance.presentsCollected : 0;

                Label(new Rect(0, 14, W2, 40), "PRESENTS  " + got + " / " + total, 28, new Color(1f, 0.9f, 0.5f), TextAnchor.UpperCenter);

                int m = Mathf.Max(0, (int)(timeLeft / 60f));
                int s = Mathf.Max(0, (int)(timeLeft % 60f));
                Color tc = timeLeft < 30f && Mathf.Sin(Time.time * 10f) > 0f ? new Color(1f, 0.2f, 0.2f) : Color.white;
                Label(new Rect(0, 52, W2, 40), m + ":" + s.ToString("00"), 34, tc, TextAnchor.UpperCenter);
            }

            if (flashAlpha > 0.001f)
            {
                GUI.color = new Color(1f, 0.9f, 0.9f, flashAlpha);
                GUI.DrawTexture(full, Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
        }

        if (state != State.Outside && Time.time < messageUntil)
        {
            Label(new Rect(W2 * 0.12f, H2 * 0.2f, W2 * 0.76f, 90), message, 26, new Color(1f, 0.85f, 0.6f), TextAnchor.UpperCenter);
        }

        if (fade > 0.001f)
        {
            Box2(full, new Color(0f, 0f, 0f, fade));
        }

        if (bigText != "")
        {
            Label(new Rect(0, H2 * 0.4f, W2, 120), bigText, 44, new Color(0.9f, 0.1f, 0.1f), TextAnchor.MiddleCenter);
        }
    }
}