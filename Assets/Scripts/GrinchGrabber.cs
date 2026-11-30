using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

[DefaultExecutionOrder(10000)]
public class GiantGrinchGrab : MonoBehaviour
{
    public static GiantGrinchGrab Instance;

    public static void OnDelivered()
    {
        if (Instance != null) Instance.CheckAllDelivered();
    }

    [Header("Spawn")]
    public float walkSpeed = 9f;
    public float delayBeforeAppearing = 2f;
    public string platformName = "Whoville";

    [Header("Rhythm numbers (set by the difficulty menu when the fight starts)")]
    public float bpm = 150f;
    public float songSeconds = 55f;
    public float approachTime = 0.9f;
    public float noteChance = 0.75f;
    public float chordChance = 0.15f;
    public float requiredAccuracy = 0.8f;
    public float perfectWindow = 0.055f;
    public float goodWindow = 0.12f;
    public float missGrip = 9f;
    public float wrongKeyGrip = 3f;
    public float hitRelief = 1.2f;

    [Header("Camera")]
    public float grabFov = 100f;
    public float pulseFov = 5f;

    [Header("Testing")]
    public bool pressGToTest = true;

    private class Note
    {
        public float time;
        public int lane;
        public int state;
    }

    private class Chunk
    {
        public Transform t;
        public Vector3 v;
        public float size;
        public bool landed;
    }

    private bool done, active, held, rhythmCam, rhythmOn;
    private bool introCam, outroCam, cinema, menuOpen;
    private float introT, camBlend;
    private Vector3 introPos, outroPos, outroLook, liftFrom;
    private Quaternion introRot;
    private int difficulty = -1;
    private string titleBig = "", titleSmall = "";
    private float titleUntil;

    private Transform player;
    private Behaviour moveScript;
    private Transform grinch, handHold, headPoint;
    private Material bodyMat;
    private Color bodyColor;
    private float groundLevel;

    private readonly List<Note> notes = new List<Note>();
    private double dspStart;
    private double songPos = -3;
    private float hp = 100f, grip, dmgPerfect, pulse, flashHit;
    private int combo, bestCombo;
    private readonly float[] laneFlash = new float[4];
    private string judgeText = "";
    private float judgeUntil;
    private Color judgeColor = Color.white;

    private AudioSource src;
    private AudioClip song, blip, buzz, roar;
    private readonly List<AudioSource> dimmed = new List<AudioSource>();
    private readonly List<float> dimmedVol = new List<float>();

    private string message = "";
    private float messageUntil;
    private float origFov = 60f;

    private bool searched;
    private FieldInfo deliveredField, totalField;

    private static readonly KeyCode[][] Keys =
    {
        new[] { KeyCode.D, KeyCode.LeftArrow },
        new[] { KeyCode.F, KeyCode.DownArrow },
        new[] { KeyCode.J, KeyCode.UpArrow },
        new[] { KeyCode.K, KeyCode.RightArrow }
    };
    private static readonly string[] KeyNames = { "D", "F", "J", "K" };
    private static readonly Color[] LaneColors =
    {
        new Color(1f, 0.3f, 0.3f), new Color(0.3f, 0.6f, 1f),
        new Color(0.3f, 0.95f, 0.4f), new Color(1f, 0.85f, 0.2f)
    };

    private void Awake()
    {
        Instance = this;
    }

    private void Update()
    {
        if (pressGToTest && Input.GetKeyDown(KeyCode.G)) Begin();
        CheckAllDelivered();
    }

    // ------------------------------------------------------------ trigger

    private void CheckAllDelivered()
    {
        if (done || active || GameManager.Instance == null) return;
        if (BurnedWhoville.Active) return;

        if (!searched)
        {
            searched = true;
            System.Type t = GameManager.Instance.GetType();
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

            foreach (FieldInfo f in t.GetFields(flags))
            {
                string n = f.Name.ToLower();
                if (f.FieldType == typeof(int) && n.Contains("deliver") && !n.Contains("total")) deliveredField = f;
                if (f.FieldType == typeof(int) && n.Contains("total")) totalField = f;
            }

            Debug.Log("GiantGrinchGrab: watching " + (deliveredField != null ? deliveredField.Name : "NOTHING (press G to test)"));
        }

        if (deliveredField == null) return;

        int now = (int)deliveredField.GetValue(GameManager.Instance);
        int total = totalField != null ? (int)totalField.GetValue(GameManager.Instance) : 10;

        if (now >= total && total > 0) Begin();
    }

    public void Begin()
    {
        if (active) return;

        player = FindPlayer();
        if (player == null)
        {
            Debug.LogWarning("GiantGrinchGrab: could not find Santa.");
            return;
        }

        StartCoroutine(Fight());
    }

    private Transform FindPlayer()
    {
        SledInteraction si = FindAnyObjectByType<SledInteraction>();
        if (si != null)
        {
            FieldInfo f = typeof(SledInteraction).GetField("santaMovement",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

            if (f != null)
            {
                Component c = f.GetValue(si) as Component;
                if (c != null)
                {
                    moveScript = c as Behaviour;
                    return c.transform;
                }
            }
        }

        SantaMovement sm = FindAnyObjectByType<SantaMovement>();
        if (sm != null)
        {
            moveScript = sm;
            return sm.transform;
        }

        return null;
    }

    private Vector3 FindWhovilleCenter()
    {
        GameObject[] all = FindObjectsByType<GameObject>(FindObjectsInactive.Include);
        foreach (GameObject g in all)
        {
            if (g.name.ToLower() != platformName.ToLower()) continue;

            Renderer[] rs = g.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                return b.center;
            }
            return g.transform.position;
        }

        return player.position + Vector3.forward * 40f;
    }

    // ------------------------------------------------------------ the whole fight

    private IEnumerator Fight()
    {
        active = true;

        src = gameObject.GetComponent<AudioSource>();
        if (src == null) src = gameObject.AddComponent<AudioSource>();
        src.spatialBlend = 0f;
        src.playOnAwake = false;

        if (blip == null)
        {
            blip = MakeBlip(880f, 0.07f, false);
            buzz = MakeBlip(110f, 0.18f, true);
            roar = MakeRoar();
        }

        Say("Something is shaking the ground...", 2f);
        yield return new WaitForSeconds(delayBeforeAppearing);

        groundLevel = player.position.y - 1f;
        RaycastHit hit;
        if (Physics.Raycast(player.position + Vector3.up * 2f, Vector3.down, out hit, 20f,
                            ~0, QueryTriggerInteraction.Ignore))
        {
            groundLevel = hit.point.y;
        }

        Vector3 spawn = FindWhovilleCenter();
        spawn.y = groundLevel;

        Vector3 flat = spawn - player.position;
        flat.y = 0f;
        if (flat.magnitude < 25f)
        {
            Vector3 dir = flat.sqrMagnitude > 0.01f ? flat.normalized : Vector3.forward;
            spawn = player.position + dir * 35f;
            spawn.y = groundLevel;
        }

        BuildGrinch(spawn);
        Say("THE GIANT GRINCH IS COMING!", 3f);

        while (true)
        {
            Vector3 to = player.position - grinch.position;
            to.y = 0f;
            if (to.magnitude < 6.5f) break;

            grinch.rotation = Quaternion.LookRotation(to.normalized);
            Vector3 p = grinch.position + to.normalized * walkSpeed * Time.deltaTime;
            p.y = groundLevel + Mathf.Abs(Mathf.Sin(Time.time * 6f)) * 0.5f;
            grinch.position = p;
            yield return null;
        }

        // Freeze Santa
        Vector3 grabbedAt = player.position;
        CharacterController cc = player.GetComponent<CharacterController>();
        Rigidbody rb = player.GetComponent<Rigidbody>();

        if (moveScript != null) moveScript.enabled = false;
        if (cc != null) cc.enabled = false;
        if (rb != null) rb.isKinematic = true;

        Vector3 look = player.position - grinch.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f) grinch.rotation = Quaternion.LookRotation(look.normalized);

        Camera cam = Camera.main;
        if (cam != null) origFov = cam.fieldOfView;

        DimOtherAudio();

        // ---------------- BOSS INTRO
        cinema = true;
        introCam = true;
        introT = 0f;
        titleBig = "THE GRINCH";
        titleSmall = "- GIANT BOSS -";
        bool roared = false;

        while (introT < 1f)
        {
            introT += Time.deltaTime / 3.4f;

            if (!roared && introT > 0.12f)
            {
                roared = true;
                src.PlayOneShot(roar, 1f);
            }

            if (introT > 0.3f && titleUntil < Time.time) titleUntil = Time.time + 2.4f;

            yield return null;
        }

        if (cam != null)
        {
            introPos = cam.transform.position;
            introRot = cam.transform.rotation;
        }

        introCam = false;
        cinema = false;
        liftFrom = grabbedAt;
        camBlend = 0f;
        held = true;
        rhythmCam = true;

        Say("HE GRABBED YOU!", 2f);
        yield return new WaitForSeconds(1.3f);

        // ---------------- DIFFICULTY + RHYTHM (retry until you win)
        while (true)
        {
            yield return StartCoroutine(ChooseDifficulty());

            ApplyDifficulty(difficulty);
            song = MakeSong();
            BuildChart();

            yield return StartCoroutine(PlaySong());

            if (hp <= 0f) break;

            if (grip >= 100f) Say("HE SQUEEZED YOU!  TRY AGAIN!", 2.5f);
            else Say("HE'S STILL STANDING!  TRY AGAIN!", 2.5f);

            yield return new WaitForSeconds(2.8f);
        }

        rhythmOn = false;
        src.Stop();
        RestoreOtherAudio();

        // ---------------- THE GRINCH EXPLODES, AND THAT'S THE END
        yield return StartCoroutine(Explosion(grabbedAt));

        done = true;
        active = false;
    }

    // ------------------------------------------------------------ explosion ending

    private IEnumerator Explosion(Vector3 grabbedAt)
    {
        rhythmCam = false;
        outroCam = true;
        cinema = true;
        titleBig = "";

        Camera cam = Camera.main;
        Vector3 basePos = grinch.position + grinch.forward * 24f + Vector3.up * 9f + grinch.right * 7f;
        outroPos = basePos;
        outroLook = grinch.position + Vector3.up * 6f;

        Say("He's swelling up...", 1.8f);

        // Swell up and turn red
        float t = 0f;
        while (t < 1.8f)
        {
            t += Time.deltaTime;
            float k = t / 1.8f;
            grinch.localScale = Vector3.one * (1f + 0.5f * k * k + 0.04f * Mathf.Sin(t * 50f) * k);
            SetCol(bodyMat, Color.Lerp(new Color(0.35f, 0.7f, 0.2f), new Color(1f, 0.2f, 0.1f), k));
            outroPos = basePos + Random.insideUnitSphere * 0.15f * k;
            yield return null;
        }

        // BOOM
        Vector3 center = grinch.position + Vector3.up * 6f;
        float gy = groundLevel;

        src.PlayOneShot(MakeBoom(), 1f);
        Destroy(grinch.gameObject);
        held = false;

        // Flash and blood on the camera lens
        Material overlayMat = null;
        if (cam != null)
        {
            GameObject overlay = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(overlay.GetComponent<Collider>());
            overlay.transform.SetParent(cam.transform, false);
            overlay.transform.localPosition = new Vector3(0f, 0f, 0.4f);
            overlay.transform.localScale = new Vector3(3f, 3f, 1f);
            overlayMat = new Material(Shader.Find("Sprites/Default"));
            overlay.GetComponent<Renderer>().sharedMaterial = overlayMat;
            overlayMat.color = Color.white;
        }

        GameObject lightObj = new GameObject("BoomLight");
        lightObj.transform.position = center;
        Light boomLight = lightObj.AddComponent<Light>();
        boomLight.type = LightType.Point;
        boomLight.color = new Color(1f, 0.3f, 0.2f);
        boomLight.range = 60f;
        boomLight.intensity = 25f;

        // Blood particle burst
        GameObject pgo = new GameObject("BloodBurst");
        pgo.transform.position = center;
        ParticleSystem ps = pgo.AddComponent<ParticleSystem>();
        ps.Stop();

        ParticleSystem.MainModule main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(8f, 28f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 1.3f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0f, 0f), new Color(1f, 0.1f, 0.1f));
        main.gravityModifier = 1.3f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 1500;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 700) });

        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 2f;

        ParticleSystemRenderer prend = pgo.GetComponent<ParticleSystemRenderer>();
        prend.material = new Material(Shader.Find("Sprites/Default"));

        ps.Play();

        // Flying chunks
        Material mGreen = MakeMat(new Color(0.35f, 0.7f, 0.2f));
        Material mRed = MakeMat(new Color(0.7f, 0.02f, 0.05f));
        Material mWhite = MakeMat(Color.white);
        Material mSplat = MakeMat(new Color(0.55f, 0f, 0.02f));

        List<Chunk> chunks = new List<Chunk>();
        for (int i = 0; i < 40; i++)
        {
            Chunk c = new Chunk();
            c.size = Random.Range(0.4f, 1.6f);

            Material m = i % 3 == 0 ? mGreen : (i % 3 == 1 ? mRed : mWhite);
            GameObject g = GameObject.CreatePrimitive(i % 2 == 0 ? PrimitiveType.Sphere : PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.transform.position = center + Random.insideUnitSphere * 1.5f;
            g.transform.localScale = Vector3.one * c.size;
            g.transform.rotation = Random.rotation;
            g.GetComponent<Renderer>().sharedMaterial = m;

            Vector3 dir = Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y) * 0.8f + 0.3f;
            c.t = g.transform;
            c.v = dir.normalized * Random.Range(10f, 26f);
            chunks.Add(c);
        }

        titleBig = "KA-BOOM!";
        titleUntil = Time.time + 2.5f;
        Say("THE GRINCH EXPLODED!", 3.5f);

        // Lower Santa to the ground while it all flies
        Vector3 playerFrom = player.position;
        float total = 0f;
        float splatTimer = 0f;

        while (total < 4f)
        {
            total += Time.deltaTime;

            float shake = Mathf.Max(0f, 1.2f * (1f - total / 1.5f));
            outroPos = basePos + Random.insideUnitSphere * shake;

            if (overlayMat != null)
            {
                float f = Mathf.Clamp01(total / 0.35f);
                Color flash = Color.Lerp(Color.white, new Color(0.7f, 0f, 0.02f, 0.55f), f);
                float alpha = Mathf.Lerp(1f, 0.55f, f);
                if (total > 1f) alpha = Mathf.Lerp(0.55f, 0.3f, Mathf.Clamp01((total - 1f) / 3f));
                flash.a = alpha;
                overlayMat.color = flash;
            }

            boomLight.intensity = Mathf.Max(0f, 25f * (1f - total / 0.5f));

            player.position = Vector3.Lerp(playerFrom, grabbedAt, Mathf.Clamp01(total / 0.6f));

            foreach (Chunk c in chunks)
            {
                if (c.landed) continue;

                c.v += Physics.gravity * Time.deltaTime;
                c.t.position += c.v * Time.deltaTime;
                c.t.Rotate(Vector3.one * 200f * Time.deltaTime);

                if (c.t.position.y <= gy + c.size * 0.5f)
                {
                    Vector3 p = c.t.position;
                    p.y = gy + c.size * 0.5f;
                    c.t.position = p;
                    c.landed = true;
                    MakeSplat(p, gy, mSplat, Random.Range(1.5f, 3.5f));
                }
            }

            splatTimer += Time.deltaTime;
            if (total < 1.2f && splatTimer > 0.03f)
            {
                splatTimer = 0f;
                Vector2 r = Random.insideUnitCircle * Random.Range(4f, 26f);
                MakeSplat(new Vector3(center.x + r.x, gy, center.z + r.y), gy, mSplat, Random.Range(0.8f, 3f));
            }

            yield return null;
        }

        cinema = false;
        titleBig = "";
        Say("YOU SAVED CHRISTMAS!", 5f);
        yield return new WaitForSeconds(2.5f);

        // The game ends right here
        if (GameManager.Instance != null) GameManager.Instance.CompleteGame();
    }

    private void MakeSplat(Vector3 p, float groundY, Material mat, float size)
    {
        GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(s.GetComponent<Collider>());
        s.transform.position = new Vector3(p.x, groundY + 0.04f, p.z);
        s.transform.localScale = new Vector3(size, 0.01f, size * Random.Range(0.6f, 1.2f));
        s.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        s.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private AudioClip MakeBoom()
    {
        int sr = 22050;
        int n = (int)(1.4f * sr);
        float[] d = new float[n];
        System.Random r = new System.Random(5);
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            float noise = (float)(r.NextDouble() * 2.0 - 1.0);
            lp = lp * 0.85f + noise * 0.15f;
            float env = Mathf.Exp(-t * 3.2f);
            float thump = Mathf.Sin(2f * Mathf.PI * 45f * t) * Mathf.Exp(-t * 6f);
            d[i] = Mathf.Clamp((lp * 2f + thump) * env, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("Boom", n, 1, sr, false);
        clip.SetData(d, 0);
        return clip;
    }

    // ------------------------------------------------------------ difficulty

    private IEnumerator ChooseDifficulty()
    {
        difficulty = -1;
        menuOpen = true;
        GameCursor.SetUI(true);

        while (difficulty < 0)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) difficulty = 0;
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) difficulty = 1;
            if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) difficulty = 2;
            yield return null;
        }

        menuOpen = false;
        GameCursor.SetUI(false);
    }

    private void ApplyDifficulty(int d)
    {
        switch (d)
        {
            case 0:
                bpm = 110f; songSeconds = 40f; approachTime = 1.35f; noteChance = 0.5f; chordChance = 0f;
                requiredAccuracy = 0.6f; perfectWindow = 0.08f; goodWindow = 0.17f;
                missGrip = 5f; wrongKeyGrip = 1f; hitRelief = 2f;
                break;
            case 1:
                bpm = 130f; songSeconds = 48f; approachTime = 1.1f; noteChance = 0.65f; chordChance = 0.08f;
                requiredAccuracy = 0.7f; perfectWindow = 0.065f; goodWindow = 0.14f;
                missGrip = 7f; wrongKeyGrip = 2f; hitRelief = 1.5f;
                break;
            default:
                bpm = 150f; songSeconds = 55f; approachTime = 0.9f; noteChance = 0.75f; chordChance = 0.15f;
                requiredAccuracy = 0.8f; perfectWindow = 0.055f; goodWindow = 0.12f;
                missGrip = 9f; wrongKeyGrip = 3f; hitRelief = 1.2f;
                break;
        }
    }

    // ------------------------------------------------------------ rhythm

    private void BuildChart()
    {
        notes.Clear();
        System.Random rng = new System.Random(1225);
        float step = 60f / bpm / 2f;
        float t = 2.4f;
        int lastLane = -1;

        while (t < songSeconds - 2f)
        {
            if (rng.NextDouble() < noteChance)
            {
                int lane = rng.Next(4);
                if (lane == lastLane && rng.NextDouble() < 0.5) lane = (lane + 1 + rng.Next(3)) % 4;

                notes.Add(new Note { time = t, lane = lane });
                lastLane = lane;

                if (rng.NextDouble() < chordChance)
                {
                    int l2 = (lane + 1 + rng.Next(3)) % 4;
                    notes.Add(new Note { time = t, lane = l2 });
                }
            }
            t += step;
        }

        dmgPerfect = 100f / (notes.Count * requiredAccuracy);
    }

    private IEnumerator PlaySong()
    {
        foreach (Note n in notes) n.state = 0;
        hp = 100f;
        grip = 0f;
        combo = 0;
        judgeUntil = 0f;

        dspStart = AudioSettings.dspTime + 3.0;
        src.clip = song;
        src.PlayScheduled(dspStart);

        rhythmOn = true;

        while (hp > 0f && grip < 100f && songPos < songSeconds)
        {
            RhythmFrame();
            yield return null;
        }

        src.Stop();
        rhythmOn = false;
    }

    private void RhythmFrame()
    {
        songPos = AudioSettings.dspTime - dspStart;

        float beat = 60f / bpm;
        pulse = songPos >= 0 ? Mathf.Exp(-(float)(songPos % beat) * 8f) : 0f;

        for (int lane = 0; lane < 4; lane++)
        {
            laneFlash[lane] = Mathf.Max(0f, laneFlash[lane] - Time.deltaTime * 5f);

            bool pressed = Input.GetKeyDown(Keys[lane][0]) || Input.GetKeyDown(Keys[lane][1]);
            if (pressed)
            {
                laneFlash[lane] = 1f;
                Judge(lane);
            }
        }

        foreach (Note n in notes)
        {
            if (n.state == 0 && songPos - n.time > goodWindow)
            {
                n.state = 2;
                combo = 0;
                grip += missGrip;
                ShowJudge("MISS", new Color(1f, 0.25f, 0.25f));
                src.PlayOneShot(buzz, 0.6f);
            }
        }

        grip = Mathf.Clamp(grip, 0f, 100f);
    }

    private void Judge(int lane)
    {
        Note best = null;
        float bestDelta = 999f;

        foreach (Note n in notes)
        {
            if (n.state != 0 || n.lane != lane) continue;
            float d = Mathf.Abs(n.time - (float)songPos);
            if (d <= goodWindow && d < bestDelta)
            {
                best = n;
                bestDelta = d;
            }
        }

        if (best == null)
        {
            if (songPos > 0)
            {
                grip += wrongKeyGrip;
                combo = 0;
            }
            return;
        }

        best.state = 1;
        combo++;
        if (combo > bestCombo) bestCombo = combo;
        grip = Mathf.Max(0f, grip - hitRelief);
        flashHit = 1f;

        if (bestDelta <= perfectWindow)
        {
            hp -= dmgPerfect;
            ShowJudge("PERFECT!", new Color(1f, 0.95f, 0.3f));
        }
        else
        {
            hp -= dmgPerfect * 0.65f;
            ShowJudge("GOOD", new Color(0.5f, 0.9f, 1f));
        }

        src.PlayOneShot(blip, 0.5f);
    }

    private void ShowJudge(string text, Color c)
    {
        judgeText = text;
        judgeColor = c;
        judgeUntil = Time.time + 0.5f;
    }

    // ------------------------------------------------------------ camera

    private void LateUpdate()
    {
        Camera cam = Camera.main;

        if (introCam && grinch != null && cam != null)
        {
            float k = Mathf.Clamp01(introT);
            float e = k * k * (3f - 2f * k);

            float dist = Mathf.Lerp(26f, 15f, e);
            Vector3 pos = grinch.position + grinch.forward * dist
                          + Vector3.up * Mathf.Lerp(4f, 8f, e)
                          + grinch.right * Mathf.Lerp(-9f, -5f, e);

            bool shaking = introT > 0.12f && introT < 0.5f;
            if (shaking) pos += Random.insideUnitSphere * 0.25f;

            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation(grinch.position + Vector3.up * 8f - pos);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 55f, 5f * Time.deltaTime);

            grinch.localScale = Vector3.one * (shaking ? 1f + 0.05f * Mathf.Sin(Time.time * 40f) : 1f);
            return;
        }

        if (outroCam && cam != null)
        {
            cam.transform.position = outroPos;
            cam.transform.rotation = Quaternion.LookRotation(outroLook - outroPos);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 50f, 4f * Time.deltaTime);
        }

        if (!held || grinch == null) return;

        float blend = 1f;
        if (camBlend < 1f)
        {
            camBlend = Mathf.Min(1f, camBlend + Time.deltaTime / 0.9f);
            blend = camBlend * camBlend * (3f - 2f * camBlend);
        }

        Vector3 target = handHold.position + Vector3.up * 0.5f;
        player.position = Vector3.Lerp(liftFrom, target, blend);

        if (!outroCam)
        {
            grinch.localScale = Vector3.one * (1f + 0.035f * pulse);
        }

        flashHit = Mathf.Max(0f, flashHit - Time.deltaTime * 6f);
        Color c = Color.Lerp(bodyColor, new Color(0.9f, 0.2f, 0.15f), grip / 100f * 0.7f);
        c = Color.Lerp(c, Color.white, flashHit * 0.8f);
        if (!outroCam) SetCol(bodyMat, c);

        if (rhythmCam && cam != null)
        {
            Vector3 camPos = handHold.position + Vector3.up * 1.6f;
            Quaternion camRot = Quaternion.LookRotation((headPoint.position - camPos).normalized);

            cam.transform.position = Vector3.Lerp(introPos, camPos, blend);
            cam.transform.rotation = Quaternion.Slerp(introRot, camRot, blend);

            float tf = grabFov - pulse * pulseFov;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, tf, 6f * Time.deltaTime);
        }
    }

    // ------------------------------------------------------------ audio

    private void DimOtherAudio()
    {
        dimmed.Clear();
        dimmedVol.Clear();

        foreach (AudioSource a in FindObjectsByType<AudioSource>())
        {
            if (a == null || a.gameObject == gameObject) continue;
            dimmed.Add(a);
            dimmedVol.Add(a.volume);
            a.volume = a.volume * 0.1f;
        }
    }

    private void RestoreOtherAudio()
    {
        for (int i = 0; i < dimmed.Count; i++)
        {
            if (dimmed[i] != null) dimmed[i].volume = dimmedVol[i];
        }
        dimmed.Clear();
        dimmedVol.Clear();
    }

    private AudioClip MakeRoar()
    {
        int sr = 22050;
        int n = (int)(1.6f * sr);
        float[] d = new float[n];
        System.Random r = new System.Random(3);
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            float noise = (float)(r.NextDouble() * 2.0 - 1.0);
            lp = lp * 0.92f + noise * 0.08f;
            float env = Mathf.Clamp01(t * 8f) * Mathf.Exp(-t * 1.6f);
            float saw = ((t * 70f) % 1f) * 2f - 1f;
            d[i] = Mathf.Clamp((lp * 5f + saw * 0.5f) * env, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("Roar", n, 1, sr, false);
        clip.SetData(d, 0);
        return clip;
    }

    private AudioClip MakeSong()
    {
        int sr = 22050;
        int n = (int)((songSeconds + 2f) * sr);
        float[] d = new float[n];

        float beat = 60f / bpm;
        float[] bass = { 55f, 55f, 82.4f, 73.4f, 49f, 49f, 73.4f, 65.4f };
        float[] lead = { 220f, 261.6f, 329.6f, 392f, 329.6f, 261.6f };
        System.Random r = new System.Random(7);

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            float b = t / beat;
            int bi = (int)b;
            float bf = (b - bi) * beat;
            float half = bf % (beat / 2f);
            int hi = (int)(b * 2f);

            float s = 0f;
            s += Mathf.Sin(2f * Mathf.PI * 70f * bf) * Mathf.Exp(-bf * 14f) * 0.8f;

            if (bi % 2 == 1) s += ((float)r.NextDouble() * 2f - 1f) * Mathf.Exp(-bf * 18f) * 0.35f;

            s += ((float)r.NextDouble() * 2f - 1f) * Mathf.Exp(-half * 60f) * 0.12f;

            float bfq = bass[hi % bass.Length];
            float sq = Mathf.Sin(2f * Mathf.PI * bfq * t) > 0f ? 1f : -1f;
            s += sq * 0.14f * Mathf.Exp(-half * 4f);

            float lf = lead[hi % lead.Length];
            s += Mathf.Sin(2f * Mathf.PI * lf * t) * 0.07f * Mathf.Exp(-half * 7f);

            d[i] = Mathf.Clamp(s, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("GrinchBeat", n, 1, sr, false);
        clip.SetData(d, 0);
        return clip;
    }

    private AudioClip MakeBlip(float freq, float seconds, bool square)
    {
        int sr = 22050;
        int n = (int)(seconds * sr);
        float[] d = new float[n];

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            float w = Mathf.Sin(2f * Mathf.PI * freq * t);
            if (square) w = w > 0f ? 1f : -1f;
            d[i] = w * Mathf.Exp(-t * 20f) * 0.5f;
        }

        AudioClip clip = AudioClip.Create("Blip", n, 1, sr, false);
        clip.SetData(d, 0);
        return clip;
    }

    // ------------------------------------------------------------ model

    private Material MakeMat(Color c)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        Material m = new Material(sh);
        SetCol(m, c);
        return m;
    }

    private void SetCol(Material m, Color c)
    {
        if (m == null) return;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }

    private GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private void BuildGrinch(Vector3 pos)
    {
        GameObject root = new GameObject("GiantGrinch");
        root.transform.position = pos;
        grinch = root.transform;

        bodyColor = new Color(0.35f, 0.7f, 0.2f);
        bodyMat = MakeMat(bodyColor);
        Material belly = MakeMat(new Color(0.6f, 0.82f, 0.4f));
        Material yellow = MakeMat(new Color(1f, 0.9f, 0.1f));
        Material red = MakeMat(new Color(0.85f, 0.1f, 0.1f));
        Material dark = MakeMat(new Color(0.08f, 0.05f, 0.05f));
        Material white = MakeMat(Color.white);

        Transform r = grinch;

        Part(PrimitiveType.Sphere, r, new Vector3(0f, 5f, 0f), new Vector3(6f, 7f, 5f), bodyMat);
        Part(PrimitiveType.Sphere, r, new Vector3(0f, 4.6f, 1.8f), new Vector3(4.2f, 4.8f, 2.2f), belly);
        Part(PrimitiveType.Sphere, r, new Vector3(0f, 10.5f, 0.3f), new Vector3(4.2f, 3.8f, 3.8f), bodyMat);

        for (int s = -1; s <= 1; s += 2)
        {
            Part(PrimitiveType.Sphere, r, new Vector3(s * 0.9f, 10.9f, 2.0f), Vector3.one * 0.95f, yellow);
            Part(PrimitiveType.Sphere, r, new Vector3(s * 0.9f, 10.9f, 2.45f), Vector3.one * 0.38f, red);

            GameObject brow = Part(PrimitiveType.Cube, r, new Vector3(s * 1.0f, 11.7f, 2.0f),
                                   new Vector3(1.4f, 0.25f, 0.3f), dark);
            brow.transform.localRotation = Quaternion.Euler(0f, 0f, s * -22f);
        }

        Part(PrimitiveType.Cube, r, new Vector3(0f, 9.6f, 2.0f), new Vector3(2.2f, 0.28f, 0.3f), dark);
        Part(PrimitiveType.Sphere, r, new Vector3(0f, 10.3f, 2.3f), new Vector3(0.6f, 0.5f, 0.6f), dark);

        Part(PrimitiveType.Sphere, r, new Vector3(0f, 12.3f, 0f), new Vector3(3.2f, 1.9f, 3.2f), red);
        Part(PrimitiveType.Sphere, r, new Vector3(0f, 13.4f, -0.3f), Vector3.one * 0.9f, white);

        for (int s = -1; s <= 1; s += 2)
        {
            Part(PrimitiveType.Cylinder, r, new Vector3(s * 1.4f, 1.8f, 0f), new Vector3(1.6f, 1.8f, 1.6f), bodyMat);
            Part(PrimitiveType.Sphere, r, new Vector3(s * 1.4f, 0.35f, 0.6f), new Vector3(1.8f, 0.8f, 2.4f), dark);
        }

        GameObject la = Part(PrimitiveType.Capsule, r, new Vector3(-3.6f, 4.8f, 0.4f), new Vector3(1.3f, 2.6f, 1.3f), bodyMat);
        la.transform.localRotation = Quaternion.Euler(0f, 0f, -12f);

        GameObject ra = Part(PrimitiveType.Capsule, r, new Vector3(3.2f, 7.2f, 2.4f), new Vector3(1.3f, 2.4f, 1.3f), bodyMat);
        ra.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Part(PrimitiveType.Sphere, r, new Vector3(3.2f, 7.2f, 5.0f), Vector3.one * 2.0f, bodyMat);

        GameObject hold = new GameObject("HandHold");
        hold.transform.SetParent(r, false);
        hold.transform.localPosition = new Vector3(3.2f, 8.6f, 5.0f);
        handHold = hold.transform;

        GameObject head = new GameObject("HeadPoint");
        head.transform.SetParent(r, false);
        head.transform.localPosition = new Vector3(0f, 10.6f, 0.5f);
        headPoint = head.transform;
    }

    // ------------------------------------------------------------ screen

    private void Say(string text, float seconds)
    {
        message = text;
        messageUntil = Time.time + seconds;
    }

    private void Box(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private void Text(Rect r, string text, int size, Color c)
    {
        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.fontSize = size;
        st.fontStyle = FontStyle.Bold;
        st.alignment = TextAnchor.MiddleCenter;

        st.normal.textColor = Color.black;
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, st);

        st.normal.textColor = c;
        GUI.Label(r, text, st);
    }

    private void OnGUI()
    {
        if (cinema)
        {
            float bar = Screen.height * 0.12f;
            Box(new Rect(0, 0, Screen.width, bar), Color.black);
            Box(new Rect(0, Screen.height - bar, Screen.width, bar), Color.black);
        }

        if (Time.time < titleUntil)
        {
            if (titleBig != "")
                Text(new Rect(0, Screen.height * 0.38f, Screen.width, 100), titleBig, 72, new Color(1f, 0.25f, 0.2f));
            if (titleSmall != "")
                Text(new Rect(0, Screen.height * 0.38f + 90f, Screen.width, 50), titleSmall, 30, Color.white);
        }

        if (Time.time < messageUntil && !menuOpen)
        {
            Text(new Rect(0, Screen.height * 0.16f, Screen.width, 60), message, 34, Color.white);
        }

        if (menuOpen)
        {
            Box(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.6f));
            Text(new Rect(0, Screen.height * 0.18f, Screen.width, 70), "CHOOSE YOUR DIFFICULTY", 46, Color.white);
            Text(new Rect(0, Screen.height * 0.18f + 60f, Screen.width, 40),
                 "Click a button, or press 1 / 2 / 3", 22, new Color(0.8f, 0.8f, 0.8f));

            string[] labels = { "1  -  EASY\nChill beat", "2  -  NORMAL\nA fair fight", "3  -  HARD\nThe real Grinch" };
            Color[] cols = { new Color(0.3f, 0.8f, 0.3f), new Color(1f, 0.8f, 0.2f), new Color(0.95f, 0.25f, 0.2f) };

            float bw = 260f;
            float bh = 130f;
            float g = 24f;
            float x0 = (Screen.width - (3 * bw + 2 * g)) / 2f;
            float y0 = Screen.height * 0.42f;

            GUIStyle bs = new GUIStyle(GUI.skin.button);
            bs.fontSize = 26;
            bs.fontStyle = FontStyle.Bold;

            for (int i = 0; i < 3; i++)
            {
                GUI.backgroundColor = cols[i];
                if (GUI.Button(new Rect(x0 + i * (bw + g), y0, bw, bh), labels[i], bs))
                {
                    difficulty = i;
                }
            }
            GUI.backgroundColor = Color.white;
        }

        if (!rhythmOn) return;

        float laneW = 110f;
        float gap = 8f;
        float total = 4 * laneW + 3 * gap;
        float x0r = (Screen.width - total) / 2f;
        float topY = Screen.height * 0.16f;
        float hitY = Screen.height * 0.83f;

        for (int l = 0; l < 4; l++)
        {
            float x = x0r + l * (laneW + gap);
            Box(new Rect(x, topY, laneW, hitY - topY + 40f), new Color(0f, 0f, 0f, 0.4f));
        }

        foreach (Note n in notes)
        {
            if (n.state != 0) continue;

            float y = hitY - (float)((n.time - songPos) / approachTime) * (hitY - topY);
            if (y < topY - 30f || y > hitY + 50f) continue;

            float x = x0r + n.lane * (laneW + gap);
            Box(new Rect(x + 5, y - 14, laneW - 10, 28), LaneColors[n.lane]);
            Box(new Rect(x + 5, y - 14, laneW - 10, 6), new Color(1f, 1f, 1f, 0.5f));
        }

        Box(new Rect(x0r - 6, hitY - 2, total + 12, 4), Color.white);

        for (int l = 0; l < 4; l++)
        {
            float x = x0r + l * (laneW + gap);
            Color kc = Color.Lerp(new Color(0.15f, 0.15f, 0.15f, 0.9f), LaneColors[l], laneFlash[l]);
            Box(new Rect(x + 5, hitY + 8, laneW - 10, 40), kc);
            Text(new Rect(x + 5, hitY + 8, laneW - 10, 40), KeyNames[l], 24, Color.white);
        }

        float bwid = 460f;
        float bx = (Screen.width - bwid) / 2f;

        Box(new Rect(bx - 3, 12, bwid + 6, 24), Color.black);
        Box(new Rect(bx, 15, bwid * Mathf.Clamp01(hp / 100f), 18), new Color(0.3f, 0.85f, 0.2f));
        Text(new Rect(bx, 10, bwid, 28), "GIANT GRINCH", 15, Color.white);

        Box(new Rect(bx - 3, 42, bwid + 6, 24), Color.black);
        Box(new Rect(bx, 45, bwid * Mathf.Clamp01(grip / 100f), 18), new Color(0.95f, 0.2f, 0.15f));
        Text(new Rect(bx, 40, bwid, 28), "HIS GRIP (don't let it fill!)", 15, Color.white);

        if (Time.time < judgeUntil)
        {
            Text(new Rect(0, hitY - 90, Screen.width, 50), judgeText, 36, judgeColor);
        }

        if (combo >= 3)
        {
            Text(new Rect(x0r + total + 20, hitY - 60, 200, 50), combo + " COMBO", 28, Color.white);
        }

        if (songPos < 0)
        {
            Text(new Rect(0, Screen.height * 0.45f, Screen.width, 80),
                 "GET READY!  " + Mathf.CeilToInt((float)-songPos), 54, Color.white);
        }
    }
}