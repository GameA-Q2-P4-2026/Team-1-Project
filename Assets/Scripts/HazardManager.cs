using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

public class HazardManager : MonoBehaviour
{
    [Header("Grinch cave traps")]
    public bool caveTraps = true;
    public float caveFloorY = 20.8f;
    public Vector2 caveX = new Vector2(-10f, 10f);
    public Vector2 caveZ = new Vector2(111f, 139f);
    public float icicleInterval = 1.6f;
    public int pendulumCount = 4;
    public float pendulumSpeed = 1.6f;

    [Header("Ride to Whoville")]
    public bool rideObstacles = true;
    public float obstacleSpacing = 16f;
    public float rollerSpeed = 8f;
    public float crashRadius = 1.4f;

    [Header("Testing")]
    public bool pressSevenForCave = true;

    private class Pend { public Vector3 pivot; public float phase; public Transform ball, rope; }
    private class Icicle { public Vector3 pos; public float t; public GameObject disc, spike; public bool landed; }
    private class Obstacle
    {
        public Transform t; public float radius; public bool roller;
        public Vector3 center, right; public float range, phase;
    }

    private SantaMovement santa;
    private SledController sled;
    private GameManager.GameStage lastStage;

    private Transform caveRoot, rideRoot;
    private bool trapsOn, rideOn;
    private readonly List<Pend> pends = new List<Pend>();
    private readonly List<Icicle> icicles = new List<Icicle>();
    private readonly List<Obstacle> obstacles = new List<Obstacle>();
    private float nextIcicle, hurtUntil, flashUntil, immuneUntil, messageUntil;
    private string message = "";

    private Vector3 startPos, finalPoint;
    private Quaternion startRot;
    private float totalDist = 1f;

    private AudioSource src;
    private AudioClip buzz;
    private Mesh cone;
    private Material mRed, mGold, mIce, mRock, mSnow, mWood, mDisc;

    // ------------------------------------------------------------ main loop

    private void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        if (santa == null) santa = FindAnyObjectByType<SantaMovement>();
        if (sled == null) sled = FindAnyObjectByType<SledController>();

        if (gm.currentStage != lastStage)
        {
            GameManager.GameStage from = lastStage;
            lastStage = gm.currentStage;
            OnStage(from, lastStage);
        }

        if (pressSevenForCave && Input.GetKeyDown(KeyCode.Alpha7)) TestCave();

        if (trapsOn) UpdateCave();
        if (rideOn) UpdateRide();
    }

    private void OnStage(GameManager.GameStage from, GameManager.GameStage to)
    {
        if (to == GameManager.GameStage.CollectingPresents && caveTraps) BuildCave();
        if (from == GameManager.GameStage.CollectingPresents && to != GameManager.GameStage.CollectingPresents) ClearCave();

        if (to == GameManager.GameStage.DrivingDownMountain && rideObstacles) BuildRide();
        if (from == GameManager.GameStage.DrivingDownMountain && to != GameManager.GameStage.DrivingDownMountain) ClearRide();
    }

    private void TestCave()
    {
        if (trapsOn)
        {
            ClearCave();
            return;
        }

        if (santa != null)
        {
            CharacterController cc = santa.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            santa.transform.position = new Vector3(0f, caveFloorY + 1f, caveZ.x + 3f);
            if (cc != null) cc.enabled = true;
        }

        BuildCave();
    }

    // ------------------------------------------------------------ cave traps

    private void BuildCave()
    {
        ClearCave();
        EnsureAssets();

        caveRoot = new GameObject("CaveTraps").transform;

        float z0 = caveZ.x + 6f;
        float z1 = caveZ.y - 4f;

        for (int i = 0; i < pendulumCount; i++)
        {
            Pend p = new Pend();
            float z = Mathf.Lerp(z0, z1, (i + 0.5f) / pendulumCount);
            p.pivot = new Vector3(0f, caveFloorY + 7.5f, z);
            p.phase = i * 1.3f;

            p.ball = Part(PrimitiveType.Sphere, caveRoot, Vector3.zero, Vector3.one * 2.2f, mRed).transform;
            p.rope = Part(PrimitiveType.Cylinder, caveRoot, Vector3.zero, new Vector3(0.08f, 1f, 0.08f), mGold).transform;
            Part(PrimitiveType.Sphere, caveRoot, p.pivot, Vector3.one * 0.6f, mGold);

            pends.Add(p);
        }

        trapsOn = true;
        nextIcicle = Time.time + 2f;
        Say("WATCH OUT! The cave is full of traps!", 3f);
    }

    private void ClearCave()
    {
        trapsOn = false;
        pends.Clear();
        icicles.Clear();
        if (caveRoot != null) Destroy(caveRoot.gameObject);
    }

    private void UpdateCave()
    {
        if (santa == null) return;

        Vector3 pp = santa.transform.position;
        float t = Time.time;

        foreach (Pend p in pends)
        {
            float x = Mathf.Sin(t * pendulumSpeed + p.phase) * 5f;
            float y = p.pivot.y - Mathf.Sqrt(36f - x * x);
            Vector3 bp = new Vector3(p.pivot.x + x, y, p.pivot.z);

            p.ball.position = bp;

            Vector3 d = bp - p.pivot;
            p.rope.position = p.pivot + d * 0.5f;
            p.rope.rotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
            p.rope.localScale = new Vector3(0.08f, d.magnitude * 0.5f, 0.08f);

            if (Vector3.Distance(bp, pp) < 1.9f) Hurt();
        }

        bool inside = pp.x > caveX.x - 2f && pp.x < caveX.y + 2f &&
                      pp.z > caveZ.x - 2f && pp.z < caveZ.y + 2f;

        if (inside && Time.time >= nextIcicle)
        {
            nextIcicle = Time.time + icicleInterval;
            SpawnIcicle(pp);
        }

        const float tele = 1.2f;
        const float fall = 0.25f;
        float topY = caveFloorY + 9f;

        for (int i = icicles.Count - 1; i >= 0; i--)
        {
            Icicle ic = icicles[i];
            ic.t += Time.deltaTime;

            if (!ic.landed)
            {
                if (ic.t < tele)
                {
                    float s = Mathf.Lerp(0.8f, 3f, ic.t / tele);
                    ic.disc.transform.localScale = new Vector3(s, 0.02f, s);
                    ic.spike.transform.position = new Vector3(ic.pos.x, topY, ic.pos.z);
                }
                else if (ic.t < tele + fall)
                {
                    float k = (ic.t - tele) / fall;
                    float y = Mathf.Lerp(topY, caveFloorY + 0.1f, k * k);
                    ic.spike.transform.position = new Vector3(ic.pos.x, y, ic.pos.z);
                }
                else
                {
                    ic.landed = true;
                    ic.spike.transform.position = new Vector3(ic.pos.x, caveFloorY + 0.1f, ic.pos.z);

                    float dx = pp.x - ic.pos.x;
                    float dz = pp.z - ic.pos.z;
                    if (Mathf.Sqrt(dx * dx + dz * dz) < 1.5f && pp.y < caveFloorY + 4f) Hurt();
                }
            }
            else if (ic.t > tele + fall + 0.9f)
            {
                Destroy(ic.disc);
                Destroy(ic.spike);
                icicles.RemoveAt(i);
            }
        }
    }

    private void SpawnIcicle(Vector3 near)
    {
        Vector2 off = Random.insideUnitCircle * 4.5f;
        float x = Mathf.Clamp(near.x + off.x, caveX.x, caveX.y);
        float z = Mathf.Clamp(near.z + off.y, caveZ.x, caveZ.y);

        Icicle ic = new Icicle();
        ic.pos = new Vector3(x, caveFloorY, z);

        ic.disc = Part(PrimitiveType.Cylinder, caveRoot, new Vector3(x, caveFloorY + 0.06f, z),
                       new Vector3(1f, 0.02f, 1f), mDisc);

        ic.spike = new GameObject("Icicle");
        ic.spike.transform.SetParent(caveRoot, false);
        ic.spike.transform.position = new Vector3(x, caveFloorY + 9f, z);
        ic.spike.transform.localScale = new Vector3(1.3f, 3.2f, 1.3f);
        ic.spike.AddComponent<MeshFilter>().sharedMesh = cone;
        ic.spike.AddComponent<MeshRenderer>().sharedMaterial = mIce;

        icicles.Add(ic);
    }

    private void Hurt()
    {
        if (Time.time < hurtUntil) return;
        if (GameManager.Instance == null || GameManager.Instance.gameOver) return;

        hurtUntil = Time.time + 1.5f;
        flashUntil = Time.time + 0.45f;
        Say("OUCH!", 1f);
        if (src != null) src.PlayOneShot(buzz, 0.8f);
        GameManager.Instance.LoseHeart();
    }

    // ------------------------------------------------------------ ride to Whoville

    private void BuildRide()
    {
        ClearRide();

        if (sled == null || sled.mountainDownWaypoints == null || sled.mountainDownWaypoints.Length == 0) return;

        EnsureAssets();
        rideRoot = new GameObject("RideObstacles").transform;

        startPos = sled.transform.position;
        startRot = sled.transform.rotation;

        List<Vector3> pts = new List<Vector3>();
        pts.Add(startPos);
        foreach (Transform w in sled.mountainDownWaypoints)
        {
            if (w != null) pts.Add(w.position);
        }

        finalPoint = pts[pts.Count - 1];
        totalDist = Mathf.Max(1f, Flat(startPos, finalPoint));

        System.Random rng = new System.Random(99);
        float carried = 35f;

        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector3 a = pts[i];
            Vector3 b = pts[i + 1];
            Vector3 d = b - a;
            d.y = 0f;

            float len = d.magnitude;
            if (len < 1f) continue;

            Vector3 dir = d / len;
            Vector3 right = Vector3.Cross(Vector3.up, dir);

            float s = carried;

            while (s < len)
            {
                Vector3 c = a + dir * s;

                if (Flat(c, finalPoint) > 30f)
                {
                    PlaceObstacle(c, dir, right, rng);
                }

                s += obstacleSpacing * (0.8f + 0.4f * (float)rng.NextDouble());
            }

            carried = s - len;
        }

        rideOn = true;
        Say("DODGE! Hit anything and you restart the ride!", 4f);
        Debug.Log("HazardManager: placed " + obstacles.Count + " ride obstacles.");
    }

    private void PlaceObstacle(Vector3 c, Vector3 dir, Vector3 right, System.Random rng)
    {
        int roll = rng.Next(100);
        float off = ((float)rng.NextDouble() * 2f - 1f);

        Obstacle o = new Obstacle();
        o.right = right;

        GameObject root = new GameObject("Obstacle");
        root.transform.SetParent(rideRoot, false);
        o.t = root.transform;

        if (roll < 35)
        {
            // Rock
            Vector3 p = c + right * (off * 3.5f);
            p.y = GroundAt(p, c.y);
            root.transform.position = p;
            o.radius = 1.8f;

            Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.9f, 0f), new Vector3(3.4f, 2.4f, 3.2f), mRock);
            Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 1.8f, 0f), new Vector3(2.6f, 1f, 2.4f), mSnow);
        }
        else if (roll < 60)
        {
            // Fallen log across half the path
            float side = off >= 0f ? 1f : -1f;
            Vector3 p = c + right * (side * 4f);
            p.y = GroundAt(p, c.y);
            root.transform.position = p;
            root.transform.rotation = Quaternion.LookRotation(dir);
            o.radius = 3f;

            GameObject log = Part(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.8f, 0f), new Vector3(1.2f, 3f, 1.2f), mWood);
            log.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 1.45f, 0f), new Vector3(5.2f, 0.25f, 0.8f), mSnow);
        }
        else
        {
            // Rolling snowball
            o.roller = true;
            o.center = c;
            o.range = 9f;
            o.phase = (float)rng.NextDouble() * 20f;
            o.radius = 2.1f;

            Part(PrimitiveType.Sphere, root.transform, Vector3.zero, Vector3.one * 4.2f, mSnow);
            Part(PrimitiveType.Sphere, root.transform, new Vector3(0.9f, 0.8f, 1.7f), Vector3.one * 0.7f, mRock);
            Part(PrimitiveType.Sphere, root.transform, new Vector3(-0.9f, 0.8f, 1.7f), Vector3.one * 0.7f, mRock);
        }

        obstacles.Add(o);
    }

    private void ClearRide()
    {
        rideOn = false;
        obstacles.Clear();
        if (rideRoot != null) Destroy(rideRoot.gameObject);
    }

    private void UpdateRide()
    {
        if (sled == null) return;

        Vector3 sp = sled.transform.position;

        foreach (Obstacle o in obstacles)
        {
            if (o.roller)
            {
                float lat = Mathf.PingPong(Time.time * rollerSpeed + o.phase, o.range * 2f) - o.range;
                Vector3 p = o.center + o.right * lat;
                p.y = GroundAt(p, o.center.y) + o.radius * 0.9f;
                o.t.position = p;
                o.t.Rotate(Vector3.right * 220f * Time.deltaTime, Space.World);
            }

            Vector3 op = o.t.position;
            float dx = sp.x - op.x;
            float dz = sp.z - op.z;

            if (Mathf.Sqrt(dx * dx + dz * dz) < o.radius + crashRadius &&
                Mathf.Abs(sp.y - op.y) < 4f && Time.time > immuneUntil)
            {
                Crash();
                break;
            }
        }
    }

    private void Crash()
    {
        immuneUntil = Time.time + 2f;
        flashUntil = Time.time + 0.5f;
        Say("CRASH!  Back to the start of the ride!", 2.5f);
        if (src != null) src.PlayOneShot(buzz, 1f);

        sled.transform.SetPositionAndRotation(startPos, startRot);

        SetSledField("waypointIndex", 0);
        SetSledField("currentSpeed", 0f);
        SetSledField("routeFinished", false);
        SetSledField("routeStartPos", startPos);
        SetSledField("routeStartRot", startRot);
    }

    private void SetSledField(string field, object value)
    {
        FieldInfo f = typeof(SledController).GetField(field,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (f != null) f.SetValue(sled, value);
    }

    private float GroundAt(Vector3 p, float fallback)
    {
        if (sled != null && sled.groundLayers.value != 0)
        {
            RaycastHit hit;
            if (Physics.Raycast(p + Vector3.up * 80f, Vector3.down, out hit, 200f,
                                sled.groundLayers, QueryTriggerInteraction.Ignore))
            {
                return hit.point.y;
            }
        }
        return fallback;
    }

    private float Flat(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // ------------------------------------------------------------ assets

    private void EnsureAssets()
    {
        if (src != null) return;

        src = gameObject.AddComponent<AudioSource>();
        src.spatialBlend = 0f;
        src.playOnAwake = false;

        int sr = 22050;
        int n = (int)(0.2f * sr);
        float[] d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            float w = Mathf.Sin(2f * Mathf.PI * 110f * t) > 0f ? 1f : -1f;
            d[i] = w * Mathf.Exp(-t * 18f) * 0.5f;
        }
        buzz = AudioClip.Create("Buzz", n, 1, sr, false);
        buzz.SetData(d, 0);

        cone = MakeCone();

        mRed = MakeMat(new Color(0.85f, 0.1f, 0.15f));
        mGold = MakeMat(new Color(0.95f, 0.75f, 0.2f));
        mIce = MakeMat(new Color(0.65f, 0.9f, 1f));
        mRock = MakeMat(new Color(0.4f, 0.4f, 0.45f));
        mSnow = MakeMat(new Color(0.96f, 0.98f, 1f));
        mWood = MakeMat(new Color(0.35f, 0.2f, 0.1f));
        mDisc = MakeMat(new Color(1f, 0.15f, 0.1f));
    }

    private Mesh MakeCone()
    {
        int n = 12;
        Vector3[] v = new Vector3[n + 1];
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            v[i] = new Vector3(Mathf.Cos(a) * 0.5f, 1f, Mathf.Sin(a) * 0.5f);
        }
        v[n] = Vector3.zero;   // tip at the bottom

        List<int> tri = new List<int>();
        for (int i = 0; i < n; i++)
        {
            tri.Add(n);
            tri.Add(i);
            tri.Add((i + 1) % n);
        }

        Mesh m = new Mesh();
        m.vertices = v;
        m.triangles = tri.ToArray();
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private Material MakeMat(Color c)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        Material m = new Material(sh);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        return m;
    }

    private GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.position = parent.TransformPoint(pos);
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    // ------------------------------------------------------------ screen

    private void Say(string text, float seconds)
    {
        message = text;
        messageUntil = Time.time + seconds;
    }

    private void OnGUI()
    {
        if (Time.time < flashUntil)
        {
            GUI.color = new Color(1f, 0.1f, 0.1f, Mathf.Clamp01((flashUntil - Time.time) / 0.45f) * 0.5f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.fontStyle = FontStyle.Bold;
        st.alignment = TextAnchor.MiddleCenter;

        if (Time.time < messageUntil)
        {
            st.fontSize = 34;
            st.normal.textColor = Color.black;
            GUI.Label(new Rect(2, Screen.height * 0.12f + 2, Screen.width, 60), message, st);
            st.normal.textColor = new Color(1f, 0.9f, 0.3f);
            GUI.Label(new Rect(0, Screen.height * 0.12f, Screen.width, 60), message, st);
        }

        if (rideOn && sled != null)
        {
            float prog = 1f - Mathf.Clamp01(Flat(sled.transform.position, finalPoint) / totalDist);
            float w = 360f;
            float x = (Screen.width - w) / 2f;
            float y = Screen.height - 50f;

            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(x - 3, y - 3, w + 6, 22), Texture2D.whiteTexture);
            GUI.color = new Color(0.3f, 0.8f, 1f);
            GUI.DrawTexture(new Rect(x, y, w * prog, 16), Texture2D.whiteTexture);
            GUI.color = Color.white;

            st.fontSize = 16;
            st.normal.textColor = Color.white;
            GUI.Label(new Rect(x, y - 26, w, 22), "RIDE TO WHOVILLE", st);
        }
    }
}