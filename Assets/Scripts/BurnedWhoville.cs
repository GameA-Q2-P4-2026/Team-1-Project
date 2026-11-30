using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// ALTERNATE UNIVERSE: if you finished the haunted house, Whoville is burning.
// Hold E at a ruined house and the elves rebuild it fast. Deliver the presents,
// then the Grinch ambushes you in the bow arena (BowBossFight.cs).
//
// This script creates itself - you do NOT need to add it to an object.
public class BurnedWhoville : MonoBehaviour
{
    public static bool Active;                  // true once the town has burned
    public static BurnedWhoville Instance;

    [Header("Rebuilding")]
    public float holdSeconds = 1.6f;            // hold E this long to rebuild a house
    public int elfCount = 6;
    public float elfSpeed = 9f;

    [Header("Testing")]
    public bool testKeys = true;                // F7 = burn the town, F6 = jump to the boss

    private class Ruin
    {
        public Transform house;
        public Vector3 baseScale;
        public Vector3 center;
        public float size;
        public GameObject rubble;
        public List<ParticleSystem> fx = new List<ParticleSystem>();
        public bool rebuilt;
        public bool building;
    }

    private class Elf
    {
        public Transform root;
        public Transform armL, armR, legL, legR;
        public Vector3 offset;
        public float phase;
    }

    private readonly List<Ruin> ruins = new List<Ruin>();
    private readonly List<Elf> elves = new List<Elf>();
    private readonly List<Light> flames = new List<Light>();
    private readonly List<float> flameBase = new List<float>();

    private int rebuiltCount;
    private Ruin holdTarget;
    private float holdProgress;
    private bool hammering;
    private float hammerTimer;
    private float cheerTimer;
    private bool bossStarted;
    private bool elvesBuilt;
    private float groundY;

    private Transform santa;
    private ParticleSystem embers;

    private AudioSource sfx;
    private AudioSource crackle;
    private AudioClip hammerClip, chimeClip, crackleClip;

    private string message = "";
    private float messageUntil;

    private static Mesh coneMesh;
    private static Material fxMat;
    private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (FindAnyObjectByType<BurnedWhoville>() == null)
        {
            new GameObject("BurnedWhoville").AddComponent<BurnedWhoville>();
        }
    }

    private void Awake()
    {
        Instance = this;
        Active = false;
    }

    // ------------------------------------------------------------ main loop

    private void Update()
    {
        GameManager gm = GameManager.Instance;

        if (gm == null)
        {
            return;
        }

        if (testKeys)
        {
            if (Input.GetKeyDown(KeyCode.F7) && !Active)
            {
                gm.mazeCompleted = true;
                gm.presentsCollected = gm.totalPresents;
                gm.presentsDelivered = 0;
                gm.ChangeStage(GameManager.GameStage.DeliveringPresents);
            }

            if (Input.GetKeyDown(KeyCode.F6) && !bossStarted)
            {
                bossStarted = true;
                BowBossFight.Begin();
            }
        }

        GameManager.GameStage st = gm.currentStage;

        if (!Active && gm.mazeCompleted &&
            (st == GameManager.GameStage.DrivingDownMountain || st == GameManager.GameStage.DeliveringPresents))
        {
            Burn();
        }

        if (!Active)
        {
            return;
        }

        FlickerFlames();
        FollowEmbers();

        if (st == GameManager.GameStage.DeliveringPresents)
        {
            if (!elvesBuilt)
            {
                BuildElves();
            }

            UpdateRebuild();
        }
        else
        {
            hammering = false;
            holdTarget = null;
            holdProgress = 0f;
        }

        UpdateElves();

        if (!bossStarted && gm.totalPresents > 0 && gm.presentsDelivered >= gm.totalPresents)
        {
            bossStarted = true;
            Say("THE GRINCH IS WATCHING...", 4f);
            BowBossFight.Begin();
        }
    }

    // ------------------------------------------------------------ burning

    private void Burn()
    {
        Active = true;

        SetupAudio();

        SleepingWho[] sleepers = FindObjectsByType<SleepingWho>();
        HashSet<Transform> seen = new HashSet<Transform>();

        foreach (SleepingWho sw in sleepers)
        {
            Transform h = sw.transform.parent;

            if (h == null || !seen.Add(h))
            {
                continue;
            }

            ruins.Add(MakeRuin(h));
        }

        BuildTownFires();
        BuildEmbers();

        Say("WHOVILLE IS BURNING!  Hold [E] at a ruined house - the elves will rebuild it fast!", 8f);
        Debug.Log("BurnedWhoville: burned " + ruins.Count + " houses.");
    }

    private Ruin MakeRuin(Transform h)
    {
        Ruin r = new Ruin();
        r.house = h;
        r.baseScale = h.localScale;

        Bounds b = new Bounds(h.position, Vector3.zero);
        bool has = false;

        foreach (Renderer rd in h.GetComponentsInChildren<Renderer>())
        {
            if (!has)
            {
                b = rd.bounds;
                has = true;
            }
            else
            {
                b.Encapsulate(rd.bounds);
            }
        }

        r.center = h.position;
        r.size = has ? Mathf.Clamp(Mathf.Max(b.size.x, b.size.z), 6f, 30f) : 10f;

        float k = Mathf.Max(0.5f, h.localScale.x);

        GameObject rub = new GameObject("Ruin_" + h.name);
        rub.transform.position = h.position;
        rub.transform.rotation = h.rotation;
        r.rubble = rub;

        Transform t = rub.transform;
        Material charred = Mat(new Color(0.06f, 0.045f, 0.04f));
        Material ash = Mat(new Color(0.17f, 0.15f, 0.14f));
        Material wood = Mat(new Color(0.13f, 0.07f, 0.04f));
        Material brick = Mat(new Color(0.25f, 0.1f, 0.08f));
        Material ember = Glow(new Color(1f, 0.35f, 0.05f), 2.5f);

        Prim(PrimitiveType.Cube, t, new Vector3(0f, 0.1f * k, 0f), new Vector3(6.4f * k, 0.2f * k, 6.2f * k), ash);

        for (int i = 0; i < 9; i++)
        {
            float len = Random.Range(1.5f, 3.6f) * k;
            Vector3 p = new Vector3(Random.Range(-2.6f, 2.6f) * k, len * 0.3f + 0.2f * k, Random.Range(-2.6f, 2.6f) * k);
            GameObject beam = Prim(PrimitiveType.Cube, t, p, new Vector3(0.26f * k, len, 0.26f * k), i % 3 == 0 ? wood : charred);
            beam.transform.localRotation = Quaternion.Euler(Random.Range(-70f, 70f), Random.Range(0f, 360f), Random.Range(-70f, 70f));
        }

        for (int i = 0; i < 3; i++)
        {
            float hh = Random.Range(0.8f, 2.0f) * k;
            Vector3 p = new Vector3(Random.Range(-3f, 3f) * k, hh * 0.5f, (i % 2 == 0 ? 1f : -1f) * 2.9f * k);
            Prim(PrimitiveType.Cube, t, p, new Vector3(Random.Range(1f, 2.2f) * k, hh, 0.3f * k), charred);
        }

        Prim(PrimitiveType.Cube, t, new Vector3(2.4f * k, 1.5f * k, -2.3f * k), new Vector3(0.7f * k, 3f * k, 0.7f * k), brick);

        for (int i = 0; i < 7; i++)
        {
            Prim(PrimitiveType.Sphere, t, new Vector3(Random.Range(-2.5f, 2.5f) * k, 0.25f * k, Random.Range(-2.5f, 2.5f) * k),
                 Vector3.one * Random.Range(0.12f, 0.3f) * k, ember);
        }

        for (int i = 0; i < 3; i++)
        {
            Vector3 lp = new Vector3(Random.Range(-1.8f, 1.8f) * k, 0.3f * k, Random.Range(-1.8f, 1.8f) * k);
            r.fx.Add(MakeFire(t, lp, 0.9f * k));
        }

        r.fx.Add(MakeSmoke(t, new Vector3(0f, 1.2f * k, 0f), 1.4f * k));

        GameObject lg = new GameObject("FireLight");
        lg.transform.SetParent(t, false);
        lg.transform.localPosition = new Vector3(0f, 2f * k, 0f);

        Light light = lg.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.45f, 0.12f);
        light.range = 16f;
        light.intensity = 3f;
        light.shadows = LightShadows.None;

        flames.Add(light);
        flameBase.Add(3f);

        h.gameObject.SetActive(false);

        return r;
    }

    private void BuildTownFires()
    {
        GameObject plaza = GameObject.Find("Plaza");

        if (plaza == null)
        {
            return;
        }

        Vector3 c = plaza.transform.position;

        GameObject root = new GameObject("PlazaFire");
        root.transform.position = c;

        MakeFire(root.transform, Vector3.up * 1f, 3.5f);
        MakeFire(root.transform, Vector3.up * 5f, 2.5f);
        MakeSmoke(root.transform, Vector3.up * 6f, 4f);

        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI * 2f / 6f;
            MakeFire(root.transform, new Vector3(Mathf.Cos(a), 0.2f, Mathf.Sin(a)) * 5f, 1.4f);
        }

        GameObject lg = new GameObject("PlazaLight");
        lg.transform.SetParent(root.transform, false);
        lg.transform.localPosition = Vector3.up * 5f;

        Light light = lg.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.4f, 0.1f);
        light.range = 40f;
        light.intensity = 5f;
        light.shadows = LightShadows.None;

        flames.Add(light);
        flameBase.Add(5f);
    }

    private void BuildEmbers()
    {
        GameObject go = new GameObject("FallingEmbers");
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

        embers = go.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule m = embers.main;
        m.loop = true;
        m.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.1f), new Color(1f, 0.85f, 0.3f));
        m.gravityModifier = -0.02f;
        m.maxParticles = 600;
        m.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule em = embers.emission;
        em.rateOverTime = 90f;

        ParticleSystem.ShapeModule sh = embers.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(45f, 45f, 1f);

        ParticleSystem.NoiseModule nz = embers.noise;
        nz.enabled = true;
        nz.strength = 1.5f;
        nz.frequency = 0.4f;

        ParticleSystem.ColorOverLifetimeModule col = embers.colorOverLifetime;
        col.enabled = true;
        col.color = FadeGradient();

        embers.GetComponent<ParticleSystemRenderer>().sharedMaterial = FxMaterial();
    }

    private void FollowEmbers()
    {
        if (embers == null)
        {
            return;
        }

        if (santa == null)
        {
            FindSanta();
        }

        if (santa != null)
        {
            embers.transform.position = santa.position + Vector3.down * 1.5f;
        }
    }

    private void FlickerFlames()
    {
        for (int i = 0; i < flames.Count; i++)
        {
            if (flames[i] != null)
            {
                float n = Mathf.PerlinNoise(Time.time * 7f, i * 3.1f);
                flames[i].intensity = flameBase[i] * (0.65f + 0.7f * n);
            }
        }
    }

    // ------------------------------------------------------------ rebuilding

    private void UpdateRebuild()
    {
        if (santa == null)
        {
            FindSanta();

            if (santa == null)
            {
                return;
            }
        }

        Ruin near = null;
        float best = 9999f;

        foreach (Ruin r in ruins)
        {
            if (r.rebuilt || r.building)
            {
                continue;
            }

            Vector3 d = santa.position - r.center;
            d.y = 0f;
            float dist = d.magnitude;
            float reach = r.size * 0.5f + 4f;

            if (dist < reach && dist < best)
            {
                best = dist;
                near = r;
            }
        }

        if (near != holdTarget)
        {
            holdTarget = near;
            holdProgress = 0f;
        }

        bool holding = near != null && Input.GetKey(KeyCode.E) && !GameCursor.UIOpen;
        hammering = holding;

        if (holding)
        {
            holdProgress += Time.deltaTime / holdSeconds;
            hammerTimer -= Time.deltaTime;

            if (hammerTimer <= 0f && sfx != null)
            {
                hammerTimer = 0.26f;
                sfx.PlayOneShot(hammerClip, 0.7f);
            }

            if (holdProgress >= 1f)
            {
                holdProgress = 0f;
                StartCoroutine(Rebuild(near));
            }
        }
        else
        {
            holdProgress = Mathf.Max(0f, holdProgress - Time.deltaTime * 2f);
        }
    }

    private IEnumerator Rebuild(Ruin r)
    {
        r.building = true;
        cheerTimer = 0.9f;

        if (sfx != null)
        {
            sfx.PlayOneShot(chimeClip, 0.9f);
        }

        foreach (ParticleSystem ps in r.fx)
        {
            if (ps != null)
            {
                ps.Stop();
            }
        }

        Dust(r.house.position + Vector3.up * 1.5f);

        Vector3 target = r.baseScale;

        r.house.gameObject.SetActive(true);
        r.house.localScale = new Vector3(target.x, target.y * 0.02f, target.z);

        float t = 0f;
        float dur = 1.1f;

        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            float e = EaseOutBack(k);

            r.house.localScale = new Vector3(target.x, Mathf.Max(0.01f, target.y * e), target.z);

            if (r.rubble != null)
            {
                r.rubble.transform.localScale = Vector3.one * Mathf.Max(0.001f, 1f - k * 1.4f);
            }

            yield return null;
        }

        r.house.localScale = target;

        if (r.rubble != null)
        {
            Destroy(r.rubble);
        }

        r.rebuilt = true;
        r.building = false;
        rebuiltCount++;

        Say("HOUSE REBUILT!  Now give the Who a present - press [E] at the door.", 3.5f);
    }

    private float EaseOutBack(float x)
    {
        float c1 = 1.70158f;
        float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    private void Dust(Vector3 pos)
    {
        GameObject go = new GameObject("RebuildDust");
        go.transform.position = pos;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop();

        ParticleSystem.MainModule m = ps.main;
        m.duration = 1f;
        m.loop = false;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(3f, 9f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.6f), new Color(0.8f, 0.9f, 1f));
        m.gravityModifier = 0.2f;
        m.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 90) });

        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 2f;

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FadeGradient();

        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = FxMaterial();
        ps.Play();

        Destroy(go, 3f);
    }

    // ------------------------------------------------------------ elves

    private void FindSanta()
    {
        SantaMovement sm = FindAnyObjectByType<SantaMovement>();

        if (sm != null)
        {
            santa = sm.transform;
        }
    }

    private void BuildElves()
    {
        if (santa == null)
        {
            FindSanta();

            if (santa == null)
            {
                return;
            }
        }

        elvesBuilt = true;

        for (int i = 0; i < elfCount; i++)
        {
            Elf e = new Elf();
            e.root = BuildElf(i, e);
            e.phase = Random.Range(0f, 6f);

            float side = (i % 2 == 0) ? -1f : 1f;
            e.offset = new Vector3(side * (1.6f + (i / 2) * 1.2f), 0f, -2.2f - (i / 2) * 1.4f);

            e.root.position = santa.position + santa.rotation * e.offset;
            elves.Add(e);
        }
    }

    private Transform BuildElf(int index, Elf e)
    {
        Transform root = new GameObject("Elf" + index).transform;

        Color tunic = (index % 2 == 0) ? new Color(0.1f, 0.55f, 0.2f) : new Color(0.8f, 0.12f, 0.12f);
        Material mTunic = Mat(tunic);
        Material mSkin = Mat(new Color(1f, 0.83f, 0.7f));
        Material mHat = Mat(index % 2 == 0 ? new Color(0.8f, 0.12f, 0.12f) : new Color(0.1f, 0.55f, 0.2f));
        Material white = Mat(Color.white);
        Material dark = Mat(new Color(0.1f, 0.07f, 0.05f));
        Material metal = Mat(new Color(0.55f, 0.55f, 0.6f));
        Material gold = Glow(new Color(1f, 0.85f, 0.2f), 1.5f);

        Prim(PrimitiveType.Capsule, root, new Vector3(0f, 0.75f, 0f), new Vector3(0.55f, 0.42f, 0.5f), mTunic);
        Prim(PrimitiveType.Cube, root, new Vector3(0f, 0.7f, 0f), new Vector3(0.58f, 0.08f, 0.53f), dark);
        Prim(PrimitiveType.Cube, root, new Vector3(0f, 0.7f, 0.26f), new Vector3(0.12f, 0.1f, 0.03f), gold);

        Prim(PrimitiveType.Sphere, root, new Vector3(0f, 1.35f, 0f), Vector3.one * 0.5f, mSkin);
        Prim(PrimitiveType.Sphere, root, new Vector3(0.1f, 1.38f, 0.22f), Vector3.one * 0.07f, dark);
        Prim(PrimitiveType.Sphere, root, new Vector3(-0.1f, 1.38f, 0.22f), Vector3.one * 0.07f, dark);
        Prim(PrimitiveType.Sphere, root, new Vector3(0f, 1.27f, 0.25f), new Vector3(0.12f, 0.05f, 0.04f), Mat(new Color(0.9f, 0.4f, 0.4f)));

        for (int s = -1; s <= 1; s += 2)
        {
            GameObject ear = Cone(root, new Vector3(s * 0.26f, 1.38f, 0f), 0.14f, 0.3f, mSkin);
            ear.transform.localRotation = Quaternion.Euler(0f, 0f, -s * 75f);
        }

        Cone(root, new Vector3(0f, 1.52f, 0f), 0.52f, 0.62f, mHat);
        Prim(PrimitiveType.Sphere, root, new Vector3(0f, 2.15f, 0f), Vector3.one * 0.15f, white);
        Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 1.55f, 0f), new Vector3(0.54f, 0.04f, 0.54f), white);

        GameObject pl = new GameObject("ArmL");
        pl.transform.SetParent(root, false);
        pl.transform.localPosition = new Vector3(-0.33f, 1.05f, 0f);
        Prim(PrimitiveType.Capsule, pl.transform, new Vector3(0f, -0.25f, 0f), new Vector3(0.14f, 0.26f, 0.14f), mTunic);
        Prim(PrimitiveType.Sphere, pl.transform, new Vector3(0f, -0.52f, 0f), Vector3.one * 0.14f, mSkin);
        e.armL = pl.transform;

        GameObject pr = new GameObject("ArmR");
        pr.transform.SetParent(root, false);
        pr.transform.localPosition = new Vector3(0.33f, 1.05f, 0f);
        Prim(PrimitiveType.Capsule, pr.transform, new Vector3(0f, -0.25f, 0f), new Vector3(0.14f, 0.26f, 0.14f), mTunic);
        Prim(PrimitiveType.Sphere, pr.transform, new Vector3(0f, -0.52f, 0f), Vector3.one * 0.14f, mSkin);
        Prim(PrimitiveType.Cylinder, pr.transform, new Vector3(0f, -0.62f, 0.12f), new Vector3(0.05f, 0.18f, 0.05f), dark);
        Prim(PrimitiveType.Cube, pr.transform, new Vector3(0f, -0.82f, 0.12f), new Vector3(0.12f, 0.1f, 0.2f), metal);
        e.armR = pr.transform;

        for (int s = -1; s <= 1; s += 2)
        {
            GameObject leg = new GameObject(s < 0 ? "LegL" : "LegR");
            leg.transform.SetParent(root, false);
            leg.transform.localPosition = new Vector3(s * 0.14f, 0.45f, 0f);
            Prim(PrimitiveType.Cylinder, leg.transform, new Vector3(0f, -0.2f, 0f), new Vector3(0.16f, 0.2f, 0.16f), mHat);
            Prim(PrimitiveType.Sphere, leg.transform, new Vector3(0f, -0.42f, 0.05f), new Vector3(0.2f, 0.14f, 0.3f), dark);

            if (s < 0) { e.legL = leg.transform; } else { e.legR = leg.transform; }
        }

        root.localScale = Vector3.one * 1.2f;
        return root;
    }

    private void UpdateElves()
    {
        if (elves.Count == 0 || santa == null)
        {
            return;
        }

        UpdateGround();

        if (cheerTimer > 0f)
        {
            cheerTimer -= Time.deltaTime;
        }

        for (int i = 0; i < elves.Count; i++)
        {
            Elf e = elves[i];
            Vector3 pos = e.root.position;
            Vector3 target;
            bool atWork = false;

            if (hammering && holdTarget != null)
            {
                float a = i * Mathf.PI * 2f / elves.Count;
                float rad = holdTarget.size * 0.4f + 1.5f;
                target = holdTarget.center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rad;
                atWork = true;
            }
            else
            {
                target = santa.position + santa.rotation * e.offset;
            }

            target.y = groundY;

            Vector3 flat = target - pos;
            flat.y = 0f;
            float dist = flat.magnitude;

            if (dist > 45f)
            {
                pos = target;
                dist = 0f;
            }

            bool moving = dist > 0.35f;

            if (moving)
            {
                float sp = elfSpeed * Mathf.Clamp(dist / 2f, 0.5f, 1.8f);
                pos += flat.normalized * Mathf.Min(dist, sp * Time.deltaTime);
                e.root.rotation = Quaternion.Slerp(e.root.rotation, Quaternion.LookRotation(flat.normalized), 12f * Time.deltaTime);
            }
            else
            {
                Vector3 look = (atWork && holdTarget != null ? holdTarget.center : santa.position) - pos;
                look.y = 0f;

                if (look.sqrMagnitude > 0.01f)
                {
                    e.root.rotation = Quaternion.Slerp(e.root.rotation, Quaternion.LookRotation(look.normalized), 8f * Time.deltaTime);
                }
            }

            float hop = 0f;

            if (cheerTimer > 0f)
            {
                hop = Mathf.Abs(Mathf.Sin((cheerTimer + e.phase) * 12f)) * 0.5f;
            }
            else if (moving)
            {
                hop = Mathf.Abs(Mathf.Sin(Time.time * 12f + e.phase)) * 0.08f;
            }

            pos.y = groundY + hop;
            e.root.position = pos;

            if (cheerTimer > 0f)
            {
                e.armL.localRotation = Quaternion.Euler(-170f, 0f, 0f);
                e.armR.localRotation = Quaternion.Euler(-170f, 0f, 0f);
            }
            else if (atWork && !moving)
            {
                float sw = Mathf.Sin(Time.time * 24f + e.phase);
                e.armR.localRotation = Quaternion.Euler(-80f - sw * 50f, 0f, 0f);
                e.armL.localRotation = Quaternion.Euler(-60f + sw * 30f, 0f, 0f);
            }
            else if (moving)
            {
                float sw = Mathf.Sin(Time.time * 12f + e.phase) * 45f;
                e.armL.localRotation = Quaternion.Euler(sw, 0f, 0f);
                e.armR.localRotation = Quaternion.Euler(-sw, 0f, 0f);
                e.legL.localRotation = Quaternion.Euler(-sw, 0f, 0f);
                e.legR.localRotation = Quaternion.Euler(sw, 0f, 0f);
            }
            else
            {
                e.armL.localRotation = Quaternion.identity;
                e.armR.localRotation = Quaternion.identity;
                e.legL.localRotation = Quaternion.identity;
                e.legR.localRotation = Quaternion.identity;
            }
        }
    }

    private void UpdateGround()
    {
        RaycastHit[] hits = Physics.RaycastAll(santa.position + Vector3.up * 1f, Vector3.down, 6f, ~0,
                                               QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        float y = groundY;
        bool found = false;

        foreach (RaycastHit h in hits)
        {
            if (h.transform.IsChildOf(santa) || h.transform == santa)
            {
                continue;
            }

            if (h.distance < best)
            {
                best = h.distance;
                y = h.point.y;
                found = true;
            }
        }

        if (!found)
        {
            y = santa.position.y - 1f;
        }

        groundY = Mathf.Lerp(groundY, y, 0.3f);

        if (groundY == 0f)
        {
            groundY = y;
        }
    }

    // ------------------------------------------------------------ audio

    private void SetupAudio()
    {
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.spatialBlend = 0f;
        sfx.playOnAwake = false;

        int sr = 22050;

        int n = (int)(0.18f * sr);
        float[] d = new float[n];
        System.Random rng = new System.Random(2);

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            d[i] = (Mathf.Sin(2f * Mathf.PI * (650f - 1800f * t) * t) * 0.7f + noise * 0.3f) * Mathf.Exp(-t * 28f);
        }

        hammerClip = AudioClip.Create("hammer", n, 1, sr, false);
        hammerClip.SetData(d, 0);

        n = (int)(0.9f * sr);
        d = new float[n];

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            float a = Mathf.Sin(2f * Mathf.PI * 1318f * t) * Mathf.Exp(-t * 5f);
            float b = t > 0.12f ? Mathf.Sin(2f * Mathf.PI * 1760f * (t - 0.12f)) * Mathf.Exp(-(t - 0.12f) * 4f) : 0f;
            float c = t > 0.24f ? Mathf.Sin(2f * Mathf.PI * 2093f * (t - 0.24f)) * Mathf.Exp(-(t - 0.24f) * 3.5f) : 0f;
            d[i] = (a + b + c) * 0.3f;
        }

        chimeClip = AudioClip.Create("chime", n, 1, sr, false);
        chimeClip.SetData(d, 0);

        n = 4 * sr;
        d = new float[n];
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = lp * 0.9f + noise * 0.1f;
            float pop = rng.NextDouble() < 0.0012 ? (float)(rng.NextDouble() * 2.0 - 1.0) * 0.9f : 0f;
            d[i] = Mathf.Clamp(lp * 0.8f + pop, -1f, 1f);
        }

        crackleClip = AudioClip.Create("crackle", n, 1, sr, false);
        crackleClip.SetData(d, 0);

        crackle = gameObject.AddComponent<AudioSource>();
        crackle.clip = crackleClip;
        crackle.loop = true;
        crackle.volume = 0.22f;
        crackle.spatialBlend = 0f;
        crackle.Play();
    }

    // ------------------------------------------------------------ helpers

    private void Say(string text, float seconds)
    {
        message = text;
        messageUntil = Time.time + seconds;
    }

    private static Shader LitShader()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");

        if (s == null)
        {
            s = Shader.Find("Standard");
        }

        return s;
    }

    private static Material Mat(Color c)
    {
        string key = "m" + c.ToString();
        Material m;

        if (mats.TryGetValue(key, out m) && m != null)
        {
            return m;
        }

        m = new Material(LitShader());

        if (m.HasProperty("_BaseColor")) { m.SetColor("_BaseColor", c); }
        if (m.HasProperty("_Color")) { m.SetColor("_Color", c); }
        if (m.HasProperty("_Smoothness")) { m.SetFloat("_Smoothness", 0.2f); }

        mats[key] = m;
        return m;
    }

    private static Material Glow(Color c, float power)
    {
        string key = "g" + c.ToString() + power;
        Material m;

        if (mats.TryGetValue(key, out m) && m != null)
        {
            return m;
        }

        m = new Material(LitShader());

        if (m.HasProperty("_BaseColor")) { m.SetColor("_BaseColor", c); }
        if (m.HasProperty("_Color")) { m.SetColor("_Color", c); }

        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * power);

        mats[key] = m;
        return m;
    }

    private static GameObject Prim(PrimitiveType type, Transform parent, Vector3 lp, Vector3 scale, Material m)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        Collider c = g.GetComponent<Collider>();

        if (c != null)
        {
            Destroy(c);
        }

        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    private static Mesh GetCone()
    {
        if (coneMesh != null)
        {
            return coneMesh;
        }

        int n = 14;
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

    private static GameObject Cone(Transform parent, Vector3 lp, float diameter, float height, Material m)
    {
        GameObject g = new GameObject("Cone");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localScale = new Vector3(diameter, height, diameter);
        g.AddComponent<MeshFilter>().sharedMesh = GetCone();
        g.AddComponent<MeshRenderer>().sharedMaterial = m;
        return g;
    }

    public static Material FxMaterial()
    {
        if (fxMat == null)
        {
            Texture2D tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);

            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 16f;
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }

            tex.Apply();

            fxMat = new Material(Shader.Find("Sprites/Default"));
            fxMat.mainTexture = tex;
        }

        return fxMat;
    }

    public static ParticleSystem.MinMaxGradient FadeGradient()
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        return new ParticleSystem.MinMaxGradient(g);
    }

    public static ParticleSystem MakeFire(Transform parent, Vector3 lp, float scale)
    {
        GameObject go = new GameObject("Fire");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule m = ps.main;
        m.loop = true;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f * scale, 3.5f * scale);
        m.startSize = new ParticleSystem.MinMaxCurve(0.7f * scale, 1.5f * scale);
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.35f, 0.05f, 0.9f), new Color(1f, 0.8f, 0.2f, 0.9f));
        m.maxParticles = 120;
        m.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 26f;

        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 14f;
        sh.radius = 0.35f * scale;

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FadeGradient();

        ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f)));

        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = FxMaterial();
        return ps;
    }

    public static ParticleSystem MakeSmoke(Transform parent, Vector3 lp, float scale)
    {
        GameObject go = new GameObject("Smoke");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule m = ps.main;
        m.loop = true;
        m.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5.5f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f);
        m.startSize = new ParticleSystem.MinMaxCurve(1.5f * scale, 2.8f * scale);
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.08f, 0.08f, 0.08f, 0.55f), new Color(0.25f, 0.22f, 0.2f, 0.45f));
        m.maxParticles = 80;
        m.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 9f;

        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 10f;
        sh.radius = 0.5f * scale;

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = FadeGradient();

        ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.6f)));

        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = FxMaterial();
        return ps;
    }

    // ------------------------------------------------------------ screen

    private void Label(Rect r, string text, int size, Color c)
    {
        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.fontSize = size;
        st.fontStyle = FontStyle.Bold;
        st.alignment = TextAnchor.MiddleCenter;
        st.wordWrap = true;

        st.normal.textColor = Color.black;
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, st);

        st.normal.textColor = c;
        GUI.Label(r, text, st);
    }

    private void Box(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private void OnGUI()
    {
        if (!Active || GameManager.Instance == null)
        {
            return;
        }

        GameManager gm = GameManager.Instance;

        if (BowBossFight.Running)
        {
            return;
        }

        if (gm.currentStage == GameManager.GameStage.DeliveringPresents)
        {
            Label(new Rect(0, 12, Screen.width, 34), "WHOVILLE IS BURNING", 26, new Color(1f, 0.5f, 0.15f));
            Label(new Rect(0, 44, Screen.width, 28),
                  "Houses rebuilt: " + rebuiltCount + " / " + ruins.Count + "     Presents delivered: " +
                  gm.presentsDelivered + " / " + gm.totalPresents, 18, Color.white);

            if (holdTarget != null)
            {
                float w = 320f;
                float x = (Screen.width - w) / 2f;
                float y = Screen.height * 0.72f;

                Label(new Rect(0, y - 40, Screen.width, 34), "HOLD [E] - THE ELVES WILL REBUILD IT!", 24, new Color(1f, 0.92f, 0.5f));
                Box(new Rect(x - 3, y - 3, w + 6, 22), Color.black);
                Box(new Rect(x, y, w * Mathf.Clamp01(holdProgress), 16), new Color(1f, 0.7f, 0.15f));
            }
        }

        if (Time.time < messageUntil)
        {
            Label(new Rect(Screen.width * 0.1f, Screen.height * 0.14f, Screen.width * 0.8f, 70), message, 28, Color.white);
        }
    }
}