using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// THE LOWER WING - an extra horror section for the Maze path.
//
//   1. The floor collapses and you go down a stairway into a flooded, candle-lit cellar.
//   2. Find the key and open the iron door.
//   3. A gallery of portraits whose eyes follow you.
//   4. A mirror room where your reflection moves late... then stops copying you.
//   5. Through the broken mirror: a ring of corridors, a tape recorder, and a huge thing that hunts you.
//      Hide in wardrobes and under beds. Hold SHIFT to hold your breath.
//   6. Six hidden diary pages and a tape tell what happened to the previous Santa.
//
// This script creates itself - you do NOT need to add it to an object.
// It needs BowAudio, which is inside BowBossFight.cs.
//
// It starts by itself in the Maze stage once you have collected "triggerPresents" presents.
// Press F10 to test it any time.
[DefaultExecutionOrder(10000)]
public class HauntedWing : MonoBehaviour
{
    public static bool Running;
    public static bool Done;
    private static HauntedWing inst;

    [Header("When does the floor collapse?")]
    public int triggerPresents = 4;
    public bool testKey = true;

    [Header("Tuning")]
    public float mouseSensitivity = 2.2f;
    public float baseFov = 72f;
    public float breathSeconds = 9f;
    public float monsterScale = 1.5f;
    public bool refillHeartsAtEnd = true;

    private static readonly Vector3 O = new Vector3(0f, -2600f, 0f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (FindAnyObjectByType<HauntedWing>() == null)
        {
            GameObject g = new GameObject("HauntedWing");
            g.AddComponent<HauntedWing>();
            DontDestroyOnLoad(g);
        }
    }

    // ------------------------------------------------------------ data

    private class Spot
    {
        public Vector3 pos;
        public float radius = 2.4f;
        public string prompt;
        public System.Func<bool> ok;
        public System.Action act;
        public System.Func<string> promptFn;
    }

    private class HideSpot
    {
        public Vector3 camPos;
        public float yaw;
        public Vector3 outPos;
        public bool underBed;
        public GameObject door;
    }

    private class WingLight
    {
        public Light l;
        public float baseI;
        public float seed;
        public string zone;
    }

    private class Portrait
    {
        public Transform root, eyeL, eyeR, pupL, pupR, mouth;
        public Material eyeMat;
    }

    private class Shard
    {
        public Transform t;
        public Vector3 v;
        public Vector3 spin;
    }

    private readonly List<Spot> spots = new List<Spot>();
    private readonly List<HideSpot> hides = new List<HideSpot>();
    private readonly List<WingLight> lights = new List<WingLight>();
    private readonly List<Portrait> portraits = new List<Portrait>();
    private readonly Dictionary<string, float> zoneScale = new Dictionary<string, float>();
    private readonly List<GameObject> pageObjs = new List<GameObject>();
    private readonly List<GameObject> chaseBlockers = new List<GameObject>();
    private readonly List<Shard> shards = new List<Shard>();

    private Transform santa, root;
    private SantaMovement move;
    private CharacterController cc;
    private Camera cam;
    private MazeController mazeCtrl;
    private GameObject hudCanvas;
    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();

    private float yaw, pitch, fovKick, shake, tilt, flash, fadeAlpha, bobT;
    private Vector3 lastFeet, playerVel, returnPos;
    private Quaternion returnRot;
    private float playerTop = 5f;
    private bool worldReady;
    private bool lookEnabled;
    private bool moveLocked;

    private readonly List<Renderer> hiddenSanta = new List<Renderer>();
    private bool prevSuspended;

    // progress
    private int step;                 // 0 stairs, 1 cellar, 2 gallery, 3 mirror, 4 ring, 5 chase
    private bool hasKey, doorOpen, galleryEvent, mirrorStarted, mirrorBroken, tapePlayed, chaseStarted;
    private readonly bool[] noteRead = new bool[6];
    private GameObject keyObj, ironDoor;
    private Transform tapePlayerT;

    // notes
    private bool reading;
    private string readTitle = "", readText = "";
    private float readOpenedAt;

    // hud
    private string titleText = "";
    private float titleUntil;
    private string subText = "";
    private float subUntil;
    private string toastText = "";
    private float toastUntil;
    private string promptText = "";
    private Spot promptSpot;
    private Texture2D vigTex, softTex;
    private float danger;

    // audio
    private AudioSource ambient, heart, sfx, whisperSrc, mAudio, mSfx;
    private AudioClip cDrone, cHeart, cScreech, cThud, cBoom, cGrowl, cPant, cWhisper, cDrip, cSnap, cPaper, cStatic;
    private float nextDrip, nextWhisper;
    private readonly List<AudioSource> dimmed = new List<AudioSource>();
    private readonly List<float> dimmedVol = new List<float>();

    // world save
    private AmbientMode savedAmbientMode;
    private Color savedAmbient, savedFogColor, savedBg;
    private bool savedFog;
    private FogMode savedFogMode;
    private float savedFogDensity;
    private Material savedSkybox;
    private CameraClearFlags savedClear;
    private float savedFov;
    private readonly List<Light> offLights = new List<Light>();
    private Light lantern;

    private static readonly string[] noteTitles =
    {
        "Page 1 - Dec 23",
        "Page 2 - Dec 24",
        "Page 3 - Dec 25",
        "Page 4 - Dec 26",
        "Page 5 - Dec 28",
        "Page 6 - Last page"
    };

    private static readonly string[] noteTexts =
    {
        "They told me the old man on the mountain keeps all the presents. I laughed. I came anyway.\n\nThe door shut behind me on its own. There is no handle on this side.",
        "The water rises a little every night.\n\nSomeone keeps lighting the candles. It isn't me. I have been counting them and there are always more.",
        "The portraits in the hall are all Santas. Every one of them has my face.\n\nI looked away to write this page and I swear the eyes moved to the paper.",
        "DO NOT STAND IN FRONT OF THE GLASS.\n\nIt learns how you move. On the third night it stopped copying me. On the fourth night it started copying someone else.",
        "I hear him in the walls now. Sleigh bells, but slow. Heavy.\n\nHe is very tall. He used to be called Nicholas.",
        "The way out is east. Do not run in the open - he hears the running.\n\nIf you have to hide, hold your breath. He cannot hear what does not breathe.\n\nI cannot hold mine any longer."
    };

    private static readonly string[] tapeLines =
    {
        "[ click ... hiss ... ]",
        "\"Day nine. The batteries are almost gone, so I will be quick.\"",
        "\"The Grinch isn't the one keeping us here. He never was. He just owns the house.\"",
        "\"The mirror showed me what I would become. I did not believe it.\"",
        "\"If you are hearing this, then you took my place. I am sorry. I am so sorry.\"",
        "\"Can you hear that? That bell? He's behind the door. Nicholas? Is that -\"",
        "[ static ]"
    };

    private static readonly float[] tapeTimes = { 2.5f, 5.5f, 6.5f, 6f, 6f, 5f, 2.5f };

    // ------------------------------------------------------------ trigger

    private void Awake()
    {
        inst = this;
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;

        if (gm == null)
        {
            return;
        }

        // test key works in every stage
        if (!Running && testKey && Input.GetKeyDown(KeyCode.F10) && !gm.gameOver && !BowBossFight.Running)
        {
            startedStage = gm.currentStage;
            StartCoroutine(Enter());
            return;
        }

        if (gm.currentStage == GameManager.GameStage.OpeningLetter && startedStage != GameManager.GameStage.OpeningLetter)
        {
            if (Running)
            {
                AbortNow();
            }

            Done = false;
            return;
        }

        if (!Running)
        {
            CheckTrigger(gm);
            return;
        }

        if (gm.gameOver || santa == null || cam == null || !worldReady)
        {
            return;
        }

        RunFrame(Time.deltaTime);
    }

    private GameManager.GameStage startedStage = GameManager.GameStage.Maze;

    // other scripts (like DebugSkip) can call this
    public static void StartTest()
    {
        if (inst != null && !Running && GameManager.Instance != null)
        {
            inst.startedStage = GameManager.Instance.currentStage;
            inst.StartCoroutine(inst.Enter());
        }
    }

    private void CheckTrigger(GameManager gm)
    {
        if (BowBossFight.Running || GameCursor.UIOpen || gm.gameOver)
        {
            return;
        }

        bool test = false;

        bool auto = !Done && gm.currentStage == GameManager.GameStage.Maze && gm.presentsCollected >= triggerPresents;

        if (test || auto)
        {
            startedStage = gm.currentStage;
            StartCoroutine(Enter());
        }
    }

    // ------------------------------------------------------------ flow

    private IEnumerator Enter()
    {
        Running = true;

        move = FindAnyObjectByType<SantaMovement>();

        if (move != null)
        {
            santa = move.transform;
            cc = santa.GetComponent<CharacterController>();
        }

        cam = Camera.main;

        if (santa == null || cam == null)
        {
            Debug.LogWarning("HauntedWing: could not find Santa or the main camera.");
            Running = false;
            yield break;
        }

        prevSuspended = ChristmasEveTimer.Suspended;
        ChristmasEveTimer.Suspended = true;

        returnPos = Feet();
        returnRot = santa.rotation;
        yaw = cam.transform.eulerAngles.y;
        pitch = 0f;

        InitAudio();

        // the floor gives way
        lookEnabled = true;
        GameCursor.SetUI(false);
        ShowToast("The floor is giving way...", 2f);
        sfx.PlayOneShot(cBoom, 0.8f);

        for (float t = 0f; t < 1.6f; t += Time.deltaTime)
        {
            shake = Mathf.Max(shake, 0.55f);
            yield return null;
        }

        sfx.PlayOneShot(cScreech, 0.6f);
        yield return Fade(1f, 0.5f);

        mazeCtrl = FindAnyObjectByType<MazeController>();

        if (mazeCtrl != null)
        {
            mazeCtrl.enabled = false;
        }

        hudCanvas = GameObject.Find("HUDCanvas");

        if (hudCanvas != null)
        {
            hudCanvas.SetActive(false);
        }

        hiddenCanvases.Clear();

        foreach (Canvas cv in FindObjectsByType<Canvas>())
        {
            if (cv != null && cv.enabled && cv.gameObject.activeInHierarchy && cv.renderMode != RenderMode.WorldSpace)
            {
                hiddenCanvases.Add(cv);
                cv.enabled = false;
            }
        }

        DimOtherAudio();
        SaveWorld();
        ApplyWorld();
        BuildWing();

        foreach (Renderer r in santa.GetComponentsInChildren<Renderer>())
        {
            if (r.enabled)
            {
                hiddenSanta.Add(r);
                r.enabled = false;
            }
        }

        move.canMove = true;
        Teleport(O + new Vector3(-4.2f, 2.3f, 0f));
        yaw = 90f;
        pitch = 8f;
        lastFeet = Feet();
        BuildLantern();
        worldReady = true;
        step = 0;

        ambient.Play();
        heart.Play();
        nextDrip = Time.time + 2f;
        nextWhisper = Time.time + 25f;

        yield return null;
        yield return Fade(0f, 1.8f);

        Title("THE LOWER WING", 3f);
        yield return new WaitForSeconds(3.2f);
        Sub("Something is down there.", 3f);
    }

    private void Teleport(Vector3 feetPos)
    {
        Vector3 offset = santa.position - Feet();

        if (cc != null)
        {
            cc.enabled = false;
        }

        santa.position = feetPos + offset;

        if (cc != null)
        {
            cc.enabled = true;
        }
    }

    private Vector3 Feet()
    {
        if (cc == null)
        {
            return santa.position - Vector3.up;
        }

        float h = cc.height * Mathf.Abs(santa.lossyScale.y);
        return santa.TransformPoint(cc.center) - Vector3.up * (h * 0.5f);
    }

    private float EyeHeight()
    {
        return cc != null ? cc.height * Mathf.Abs(santa.lossyScale.y) * 0.9f : 1.7f;
    }

    private IEnumerator Fade(float to, float seconds)
    {
        float from = fadeAlpha;
        float t = 0f;

        while (t < seconds)
        {
            t += Time.deltaTime;
            fadeAlpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / seconds));
            yield return null;
        }

        fadeAlpha = to;
    }

    private void Title(string s, float sec)
    {
        titleText = s;
        titleUntil = Time.time + sec;
    }

    private void Sub(string s, float sec)
    {
        subText = s;
        subUntil = Time.time + sec;
    }

    private void ShowToast(string s, float sec)
    {
        toastText = s;
        toastUntil = Time.time + sec;
    }

    private IEnumerator ExitWing(bool success)
    {
        moveLocked = true;
        yield return Fade(1f, 0.9f);
        CleanupWing();

        if (success)
        {
            GameManager gm = GameManager.Instance;

            if (gm != null && refillHeartsAtEnd)
            {
                gm.hearts = gm.maxHearts;
            }

            ShowToast("You climbed out of the Lower Wing.", 4f);
        }

        Done = true;
        StartCoroutine(Fade(0f, 0.8f));
    }

    private void AbortNow()
    {
        StopAllCoroutines();
        CleanupWing();
        fadeAlpha = 0f;
    }

    private void CleanupWing()
    {
        StopAllCoroutines();

        foreach (Renderer r in hiddenSanta)
        {
            if (r != null)
            {
                r.enabled = true;
            }
        }

        hiddenSanta.Clear();

        if (move != null)
        {
            move.canMove = true;
        }

        if (cc != null && !cc.enabled)
        {
            cc.enabled = true;
        }

        if (santa != null)
        {
            Teleport(returnPos);
            santa.rotation = returnRot;
        }

        if (root != null)
        {
            Destroy(root.gameObject);
        }

        if (lantern != null)
        {
            Destroy(lantern.gameObject);
        }

        foreach (Shard s in shards)
        {
            if (s.t != null) { Destroy(s.t.gameObject); }
        }

        shards.Clear();
        RestoreWorld();

        for (int i = 0; i < dimmed.Count; i++)
        {
            if (dimmed[i] != null)
            {
                dimmed[i].volume = dimmedVol[i];
            }
        }

        dimmed.Clear();

        if (ambient != null) { ambient.Stop(); }
        if (heart != null) { heart.Stop(); }
        if (whisperSrc != null) { whisperSrc.Stop(); }

        if (hudCanvas != null)
        {
            hudCanvas.SetActive(true);
        }

        foreach (Canvas cv in hiddenCanvases)
        {
            if (cv != null)
            {
                cv.enabled = true;
            }
        }

        hiddenCanvases.Clear();

        if (mazeCtrl != null)
        {
            mazeCtrl.enabled = true;
        }

        ChristmasEveTimer.Suspended = prevSuspended;

        spots.Clear();
        hides.Clear();
        lights.Clear();
        portraits.Clear();
        pageObjs.Clear();
        chaseBlockers.Clear();
        zoneScale.Clear();

        hasKey = doorOpen = galleryEvent = mirrorStarted = mirrorBroken = tapePlayed = chaseStarted = false;
        hidden = false;
        reading = false;
        monsterOn = false;
        caught = false;
        moveLocked = false;
        worldReady = false;
        fovKick = shake = tilt = flash = 0f;
        System.Array.Clear(noteRead, 0, noteRead.Length);
        Running = false;
    }

    private void DimOtherAudio()
    {
        foreach (AudioSource a in FindObjectsByType<AudioSource>())
        {
            if (a == null || a.gameObject == gameObject || a.gameObject.name == "SoundPolish")
            {
                continue;
            }

            dimmed.Add(a);
            dimmedVol.Add(a.volume);
            a.volume = a.volume * 0.05f;
        }
    }

    private void SaveWorld()
    {
        savedAmbientMode = RenderSettings.ambientMode;
        savedAmbient = RenderSettings.ambientLight;
        savedFog = RenderSettings.fog;
        savedFogColor = RenderSettings.fogColor;
        savedFogMode = RenderSettings.fogMode;
        savedFogDensity = RenderSettings.fogDensity;
        savedSkybox = RenderSettings.skybox;
        savedClear = cam.clearFlags;
        savedBg = cam.backgroundColor;
        savedFov = cam.fieldOfView;

        foreach (Light l in FindObjectsByType<Light>())
        {
            if (l.type == LightType.Directional && l.enabled)
            {
                offLights.Add(l);
                l.enabled = false;
            }
        }
    }

    private void ApplyWorld()
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.09f, 0.09f, 0.11f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.022f;
        RenderSettings.fogColor = new Color(0.02f, 0.03f, 0.035f);
        RenderSettings.skybox = null;

        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f);
    }

    private void RestoreWorld()
    {
        RenderSettings.ambientMode = savedAmbientMode;
        RenderSettings.ambientLight = savedAmbient;
        RenderSettings.fog = savedFog;
        RenderSettings.fogColor = savedFogColor;
        RenderSettings.fogMode = savedFogMode;
        RenderSettings.fogDensity = savedFogDensity;
        RenderSettings.skybox = savedSkybox;

        if (cam != null)
        {
            cam.clearFlags = savedClear;
            cam.backgroundColor = savedBg;
            cam.fieldOfView = savedFov;
        }

        foreach (Light l in offLights)
        {
            if (l != null)
            {
                l.enabled = true;
            }
        }

        offLights.Clear();
    }

    private void BuildLantern()
    {
        GameObject g = new GameObject("WingLantern");
        lantern = g.AddComponent<Light>();
        lantern.type = LightType.Point;
        lantern.color = new Color(1f, 0.82f, 0.55f);
        lantern.intensity = 0.9f;
        lantern.range = 7f;
        lantern.shadows = LightShadows.None;
    }

    // ------------------------------------------------------------ audio

    private void InitAudio()
    {
        if (cDrone != null)
        {
            return;
        }

        cDrone = BowAudio.Drone();
        cHeart = BowAudio.Heart();
        cScreech = BowAudio.Screech(1.1f, 9);
        cThud = BowAudio.Thud();
        cBoom = BowAudio.Boom();
        cGrowl = BowAudio.Growl();
        cPant = BowAudio.Pant();
        cWhisper = BowAudio.Whisper();
        cDrip = MakeDrip();
        cSnap = BowAudio.Twang();
        cPaper = MakePaper();
        cStatic = MakeStatic();

        ambient = gameObject.AddComponent<AudioSource>();
        ambient.clip = cDrone;
        ambient.loop = true;
        ambient.volume = 0.45f;
        ambient.spatialBlend = 0f;
        ambient.playOnAwake = false;

        heart = gameObject.AddComponent<AudioSource>();
        heart.clip = cHeart;
        heart.loop = true;
        heart.volume = 0f;
        heart.spatialBlend = 0f;
        heart.playOnAwake = false;

        sfx = gameObject.AddComponent<AudioSource>();
        sfx.spatialBlend = 0f;
        sfx.playOnAwake = false;

        whisperSrc = gameObject.AddComponent<AudioSource>();
        whisperSrc.spatialBlend = 0f;
        whisperSrc.playOnAwake = false;
        whisperSrc.volume = 0.5f;
    }

    private AudioClip MakeDrip()
    {
        int sr = 22050;
        int n = (int)(0.5f * sr);
        float[] d = new float[n];

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            float f = 1500f - 900f * t;
            d[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 22f) * 0.6f;
        }

        AudioClip c = AudioClip.Create("drip", n, 1, sr, false);
        c.SetData(d, 0);
        return c;
    }

    private AudioClip MakePaper()
    {
        int sr = 22050;
        int n = (int)(0.4f * sr);
        float[] d = new float[n];
        System.Random r = new System.Random(5);
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            float x = (float)(r.NextDouble() * 2.0 - 1.0);
            lp = lp * 0.6f + x * 0.4f;
            d[i] = lp * Mathf.Exp(-t * 7f) * (0.5f + 0.5f * Mathf.Sin(t * 90f)) * 0.7f;
        }

        AudioClip c = AudioClip.Create("paper", n, 1, sr, false);
        c.SetData(d, 0);
        return c;
    }

    private AudioClip MakeStatic()
    {
        int sr = 22050;
        int n = (int)(1.2f * sr);
        float[] d = new float[n];
        System.Random r = new System.Random(6);

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            d[i] = (float)(r.NextDouble() * 2.0 - 1.0) * 0.35f * Mathf.Clamp01(1f - t / 1.2f);
        }

        AudioClip c = AudioClip.Create("static", n, 1, sr, false);
        c.SetData(d, 0);
        return c;
    }

    // ------------------------------------------------------------ per-frame

    private Vector3 LocalFeet()
    {
        return Feet() - O;
    }

    private float hideYaw;
    private HideSpot curHide;
    private bool hidden;
    private float breath = 1f, gaspLock;
    private bool holding;
    private Vector3 noisePos;
    private float noiseTime = -99f;
    private bool caught;
    private float seenTimer;

    private void RunFrame(float dt)
    {
        // looking
        if (lookEnabled && !GameCursor.UIOpen && !reading && !caught)
        {
            float sens = mouseSensitivity * GameSettings.MouseMult;
            yaw += Input.GetAxis("Mouse X") * sens;
            pitch -= Input.GetAxis("Mouse Y") * sens;
            pitch = Mathf.Clamp(pitch, -80f, 80f);

            if (hidden)
            {
                yaw = hideYaw + Mathf.Clamp(Mathf.DeltaAngle(hideYaw, yaw), -38f, 38f);
                pitch = Mathf.Clamp(pitch, -22f, 22f);
            }
        }

        if (move != null)
        {
            move.canMove = !(reading || hidden || moveLocked || caught);
        }

        // player speed
        Vector3 f = Feet();
        Vector3 raw = (f - lastFeet) / Mathf.Max(dt, 0.0001f);
        raw.y = 0f;
        raw = Vector3.ClampMagnitude(raw, 20f);
        playerVel = Vector3.Lerp(playerVel, raw, 10f * dt);
        lastFeet = f;

        float spd = playerVel.magnitude;

        if (spd > playerTop)
        {
            playerTop = spd;
        }
        else
        {
            playerTop = Mathf.Max(5f, playerTop - dt * 0.05f);
        }

        // effects decay
        shake = Mathf.MoveTowards(shake, 0f, dt * 1.2f);
        fovKick = Mathf.Lerp(fovKick, 0f, 4f * dt);
        tilt = Mathf.Lerp(tilt, 0f, 5f * dt);
        flash = Mathf.MoveTowards(flash, 0f, dt * 2.2f);

        UpdateReading();
        UpdateInteract();
        UpdateBreath(dt);
        UpdateZones();
        UpdatePortraits();
        UpdateLights(dt);
        UpdateKeyBob();
        UpdateShards(dt);
        UpdateMonster(dt);
        UpdateMirrorClone(dt);
        UpdateAmbience(dt);

        // heartbeat follows danger
        heart.volume = Mathf.Lerp(heart.volume, danger * 0.9f, 3f * dt);
        heart.pitch = Mathf.Lerp(0.9f, 1.7f, danger);
    }

    private void UpdateReading()
    {
        if (!reading)
        {
            return;
        }

        bool close = Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Escape);

        if (close && Time.time - readOpenedAt > 0.3f)
        {
            reading = false;
            lastCloseFrame = Time.frameCount;
            sfx.PlayOneShot(cPaper, 0.6f);
        }
    }

    private int lastCloseFrame = -1;

    private void ReadNote(int i)
    {
        noteRead[i] = true;
        reading = true;
        readOpenedAt = Time.time;
        readTitle = noteTitles[i];
        readText = noteTexts[i];
        sfx.PlayOneShot(cPaper, 0.8f);
    }

    private int NotesFound()
    {
        int n = 0;

        for (int i = 0; i < noteRead.Length; i++)
        {
            if (noteRead[i])
            {
                n++;
            }
        }

        return n;
    }

    private void UpdateInteract()
    {
        promptSpot = null;
        promptText = "";

        if (reading || hidden || caught || moveLocked || Time.frameCount == lastCloseFrame)
        {
            return;
        }

        Vector3 eye = cam.transform.position;
        Vector3 fwd = cam.transform.forward;
        float best = 999f;

        for (int i = 0; i < spots.Count; i++)
        {
            Spot s = spots[i];

            if (s.ok != null && !s.ok())
            {
                continue;
            }

            Vector3 d = (O + s.pos) - eye;
            float dist = d.magnitude;

            if (dist > s.radius + 0.4f)
            {
                continue;
            }

            if (Vector3.Dot(d.normalized, fwd) < 0.5f && dist > 1.1f)
            {
                continue;
            }

            if (dist < best)
            {
                best = dist;
                promptSpot = s;
            }
        }

        if (promptSpot != null)
        {
            promptText = promptSpot.promptFn != null ? promptSpot.promptFn() : promptSpot.prompt;

            if (Input.GetKeyDown(KeyCode.E))
            {
                promptSpot.act();
            }
        }
    }

    private void UpdateBreath(float dt)
    {
        gaspLock -= dt;

        if (!hidden)
        {
            holding = false;
            breath = Mathf.Min(1f, breath + dt * 0.5f);
            return;
        }

        if (Input.GetKeyDown(KeyCode.E) && Time.time - hideEnterTime > 0.5f)
        {
            ExitHide();
            return;
        }

        holding = Input.GetKey(KeyCode.LeftShift) && breath > 0f && gaspLock <= 0f;

        if (holding)
        {
            breath -= dt / breathSeconds;

            if (breath <= 0f)
            {
                breath = 0f;
                holding = false;
                gaspLock = 2.5f;
                sfx.PlayOneShot(cPant, 1f);
                noisePos = O + curHide.outPos;
                noiseTime = Time.time;
                shake = Mathf.Max(shake, 0.2f);
            }
        }
        else
        {
            breath = Mathf.Min(1f, breath + dt * 0.3f);
        }
    }

    private float hideEnterTime;

    private void EnterHide(HideSpot h)
    {
        hidden = true;
        curHide = h;
        hideYaw = h.yaw;
        yaw = h.yaw;
        pitch = 0f;
        hideEnterTime = Time.time;
        breath = Mathf.Max(breath, 0.6f);

        if (cc != null)
        {
            cc.enabled = false;
        }

        if (lantern != null)
        {
            lantern.enabled = false;
        }

        sfx.PlayOneShot(cThud, 0.35f);
        Sub("Hold SHIFT to hold your breath.   E to come out.", 5f);
        OnPlayerHid();
    }

    private void ExitHide()
    {
        if (curHide == null)
        {
            hidden = false;
            return;
        }

        hidden = false;

        if (cc != null)
        {
            cc.enabled = true;
        }

        Teleport(O + curHide.outPos);
        yaw = curHide.yaw;
        curHide = null;

        if (lantern != null)
        {
            lantern.enabled = true;
        }
    }

    // ------------------------------------------------------------ zones and events

    private void UpdateZones()
    {
        Vector3 p = LocalFeet();

        if (!galleryEvent && p.x > 36.5f && p.x < 48f)
        {
            galleryEvent = true;
            StartCoroutine(GalleryEvent());
        }

        if (!mirrorStarted && p.x > 50f && p.x < 61f && Mathf.Abs(p.z) < 5.5f)
        {
            mirrorStarted = true;
            StartCoroutine(MirrorSequence());
        }

        if (p.x < 18f && p.x > 3f)
        {
            if (step < 1) { step = 1; }
        }
        else if (p.x >= 18.5f && p.x < 48f)
        {
            if (step < 2) { step = 2; }
        }
        else if (p.x >= 48f && p.x < 76f)
        {
            if (step < 3) { step = 3; }
        }
        else if (p.x >= 76f)
        {
            if (step < 4) { step = 4; }
        }
    }

    private string Objective()
    {
        if (mazeLine != null && step == 0)
        {
            return mazeLine;
        }

        if (step <= 1)
        {
            if (!hasKey) { return "Find a key. The iron door at the east end is locked."; }
            if (!doorOpen) { return "Unlock the iron door."; }
            return "Go through the iron door.";
        }

        if (step == 2) { return "Follow the gallery. Don't look back."; }

        if (step == 3)
        {
            if (!mirrorBroken) { return "Find a way out of the mirror room."; }
            return "Step through the broken mirror.";
        }

        if (!tapePlayed) { return "Play the tape."; }
        return "Reach the door on the east side.  Hide if you must.  SHIFT = hold breath.";
    }

    private string mazeLine = "Find the way out.";

    private IEnumerator GalleryEvent()
    {
        yield return new WaitForSeconds(0.4f);

        whisperSrc.PlayOneShot(cWhisper, 0.9f);
        SetZone("gallery", 0f);
        yield return new WaitForSeconds(GameSettings.ReduceFlashing ? 0.9f : 1.6f);
        sfx.PlayOneShot(cThud, 0.8f);

        // the portraits open their mouths and their eyes turn red
        foreach (Portrait pt in portraits)
        {
            if (pt.mouth != null)
            {
                pt.mouth.localScale = new Vector3(0.22f, 0.3f, 0.05f);
            }

            if (pt.eyeMat != null)
            {
                pt.eyeMat.SetColor("_BaseColor", new Color(1f, 0.1f, 0.05f));
                pt.eyeMat.SetColor("_Color", new Color(1f, 0.1f, 0.05f));
                pt.eyeMat.EnableKeyword("_EMISSION");
                pt.eyeMat.SetColor("_EmissionColor", new Color(1f, 0.05f, 0.02f) * 1.5f);
            }
        }

        SetZone("gallery", 0.25f);
        shake = 0.4f;
        fovKick = 10f;
        sfx.PlayOneShot(cScreech, 0.35f);
        yield return new WaitForSeconds(1.2f);
        SetZone("gallery", 1f);
        Sub("They all saw you.", 3f);
    }

    private void SetZone(string z, float v)
    {
        zoneScale[z] = v;
    }

    private void UpdateLights(float dt)
    {
        float amp = GameSettings.ReduceFlashing ? 0.15f : 0.45f;

        for (int i = 0; i < lights.Count; i++)
        {
            WingLight w = lights[i];

            if (w.l == null)
            {
                continue;
            }

            float scale = 1f;
            float zs;

            if (zoneScale.TryGetValue(w.zone, out zs))
            {
                scale = zs;
            }

            float n = Mathf.PerlinNoise(Time.time * 5f, w.seed);
            w.l.intensity = w.baseI * scale * (1f - amp * 0.5f + amp * n);
        }

        if (lantern != null && lantern.enabled)
        {
            lantern.transform.position = cam.transform.position + cam.transform.up * 0.25f - cam.transform.forward * 0.1f;
            lantern.intensity = 0.9f * (0.9f + 0.2f * Mathf.PerlinNoise(Time.time * 7f, 3.1f));
        }
    }

    private void UpdatePortraits()
    {
        if (portraits.Count == 0 || cam == null)
        {
            return;
        }

        Vector3 c = cam.transform.position;

        foreach (Portrait pt in portraits)
        {
            if (pt.root == null)
            {
                continue;
            }

            Vector3 local = pt.root.InverseTransformPoint(c);
            Vector3 eyeL = pt.eyeL.localPosition;
            Vector3 eyeR = pt.eyeR.localPosition;

            Vector3 dL = (local - eyeL).normalized;
            Vector3 dR = (local - eyeR).normalized;

            pt.pupL.localPosition = eyeL + new Vector3(dL.x * 0.03f, dL.y * 0.03f, 0.055f);
            pt.pupR.localPosition = eyeR + new Vector3(dR.x * 0.03f, dR.y * 0.03f, 0.055f);
        }
    }

    private void UpdateKeyBob()
    {
        if (keyObj != null && keyObj.activeSelf)
        {
            Vector3 lp = new Vector3(16f, 1.25f + Mathf.Sin(Time.time * 2f) * 0.05f, -6.5f);
            keyObj.transform.localPosition = lp;
            keyObj.transform.localRotation = Quaternion.Euler(0f, Time.time * 60f, 0f);
        }
    }

    private void UpdateShards(float dt)
    {
        for (int i = shards.Count - 1; i >= 0; i--)
        {
            Shard s = shards[i];

            if (s.t == null)
            {
                shards.RemoveAt(i);
                continue;
            }

            s.v += Vector3.down * 9f * dt;
            s.t.position += s.v * dt;
            s.t.Rotate(s.spin * dt);

            if (s.t.position.y < O.y + 0.1f)
            {
                s.v = Vector3.zero;
                s.spin = Vector3.zero;
            }
        }
    }

    private void UpdateAmbience(float dt)
    {
        Vector3 p = LocalFeet();

        if (Time.time > nextDrip)
        {
            nextDrip = Time.time + Random.Range(1.2f, 4f);

            if (p.x < 20f)
            {
                sfx.pitch = Random.Range(0.8f, 1.3f);
                sfx.PlayOneShot(cDrip, 0.35f);
                sfx.pitch = 1f;
            }
        }

        if (Time.time > nextWhisper && !hidden)
        {
            nextWhisper = Time.time + Random.Range(30f, 55f);
            whisperSrc.PlayOneShot(cWhisper, 0.5f);
        }
    }

    // ------------------------------------------------------------ camera

    private float camShake;

    private void LateUpdate()
    {
        if (Running && !worldReady && cam != null && shake > 0.01f)
        {
            cam.transform.position += Random.insideUnitSphere * shake * 0.1f * GameSettings.ShakeMult;
            cam.transform.rotation *= Quaternion.Euler(Random.Range(-1f, 1f) * shake * 2f, Random.Range(-1f, 1f) * shake * 2f, Random.Range(-1f, 1f) * shake * 3f);
            return;
        }

        if (!Running || !worldReady || cam == null || santa == null)
        {
            return;
        }

        float dt = Time.deltaTime;

        Vector3 eye;
        float shakeMult = GameSettings.ShakeMult;

        if (hidden && curHide != null)
        {
            eye = O + curHide.camPos;
        }
        else
        {
            float speed = playerVel.magnitude;
            bobT += speed * dt * 1.3f;
            float bob = (move != null && move.canMove) ? Mathf.Sin(bobT * 2f) * 0.04f * Mathf.Clamp01(speed / 6f) : 0f;
            eye = Feet() + Vector3.up * (EyeHeight() + bob);
        }

        float sh = (shake + monsterShake) * shakeMult;
        Vector3 jitter = Random.insideUnitSphere * sh * 0.08f;
        cam.transform.position = eye + jitter;

        float sk = sh * 2.5f;
        cam.transform.rotation = Quaternion.Euler(pitch + Random.Range(-sk, sk), yaw + Random.Range(-sk, sk), tilt * shakeMult + Random.Range(-sk, sk));

        float target = baseFov + fovKick - (holding ? 6f : 0f);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, target, 1f - Mathf.Exp(-10f * dt));
    }

    // ------------------------------------------------------------ build helpers

    private static Shader LitShader()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");

        if (s == null)
        {
            s = Shader.Find("Standard");
        }

        return s;
    }

    private static void SetCol(Material m, Color c)
    {
        if (m == null) { return; }
        if (m.HasProperty("_BaseColor")) { m.SetColor("_BaseColor", c); }
        if (m.HasProperty("_Color")) { m.SetColor("_Color", c); }
    }

    private static Material NewMat(Color c, float smooth)
    {
        Material m = new Material(LitShader());
        SetCol(m, c);

        if (m.HasProperty("_Smoothness"))
        {
            m.SetFloat("_Smoothness", smooth);
        }

        return m;
    }

    private static Material NewGlow(Color c, float power)
    {
        Material m = NewMat(c, 0.1f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * power);
        return m;
    }

    private static Material NewGlass(Color c)
    {
        Shader s = Shader.Find("Sprites/Default");
        Material m = new Material(s);
        m.color = c;
        return m;
    }

    private Material mStone, mStoneDark, mWood, mWoodDark, mPaper2, mFloor, mWater, mGold, mCream, mFlame, mPaperGlow, mBlack,
                     mRed, mWhite, mSkin, mGlass, mRust, mCarpet, mWall, mRobe, mMonSkin, mEyeGlow, mCloneCoat, mJar, mShard;

    private void InitMats()
    {
        mStone = NewMat(new Color(0.2f, 0.21f, 0.22f), 0.15f);
        mStoneDark = NewMat(new Color(0.1f, 0.11f, 0.12f), 0.1f);
        mWood = NewMat(new Color(0.27f, 0.16f, 0.08f), 0.2f);
        mWoodDark = NewMat(new Color(0.14f, 0.08f, 0.04f), 0.2f);
        mFloor = NewMat(new Color(0.18f, 0.11f, 0.07f), 0.3f);
        mWall = NewMat(new Color(0.26f, 0.07f, 0.09f), 0.1f);
        mWater = NewMat(new Color(0.03f, 0.08f, 0.1f), 0.12f);
        if (mWater.HasProperty("_Metallic")) { mWater.SetFloat("_Metallic", 0f); }
        if (mWater.HasProperty("_SpecularHighlights")) { mWater.SetFloat("_SpecularHighlights", 0f); }
        mWater.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        mGold = NewMat(new Color(0.75f, 0.58f, 0.18f), 0.7f);
        mCream = NewMat(new Color(0.9f, 0.85f, 0.7f), 0.2f);
        mFlame = NewGlow(new Color(1f, 0.6f, 0.2f), 1.1f);
        mPaperGlow = NewGlow(new Color(0.9f, 0.85f, 0.65f), 0.12f);
        mBlack = NewMat(new Color(0.02f, 0.02f, 0.02f), 0.1f);
        mRed = NewMat(new Color(0.55f, 0.05f, 0.05f), 0.3f);
        mWhite = NewMat(new Color(0.9f, 0.9f, 0.88f), 0.2f);
        mSkin = NewMat(new Color(0.6f, 0.52f, 0.46f), 0.2f);
        mGlass = NewGlass(new Color(0.55f, 0.8f, 0.9f, 0.14f));
        mRust = NewMat(new Color(0.28f, 0.14f, 0.08f), 0.3f);
        mCarpet = NewMat(new Color(0.3f, 0.04f, 0.06f), 0.05f);
        mRobe = NewMat(new Color(0.16f, 0.02f, 0.03f), 0.1f);
        mMonSkin = NewMat(new Color(0.42f, 0.47f, 0.43f), 0.15f);
        mEyeGlow = NewGlow(new Color(1f, 0.95f, 0.8f), 1.6f);
        mCloneCoat = NewMat(new Color(0.7f, 0.06f, 0.06f), 0.2f);
        mJar = NewMat(new Color(0.15f, 0.25f, 0.2f), 0.8f);
        mShard = NewGlass(new Color(0.7f, 0.9f, 1f, 0.55f));
    }

    private GameObject Box(Vector3 c, Vector3 s, Material m, bool col = true, Transform parent = null)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);

        if (!col)
        {
            Collider cl = g.GetComponent<Collider>();

            if (cl != null)
            {
                Destroy(cl);
            }
        }

        g.transform.SetParent(parent != null ? parent : root, false);
        g.transform.localPosition = c;
        g.transform.localScale = s;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    private GameObject Prim(PrimitiveType type, Vector3 c, Vector3 s, Material m, bool col = false, Transform parent = null)
    {
        GameObject g = GameObject.CreatePrimitive(type);

        if (!col)
        {
            Collider cl = g.GetComponent<Collider>();

            if (cl != null)
            {
                Destroy(cl);
            }
        }

        g.transform.SetParent(parent != null ? parent : root, false);
        g.transform.localPosition = c;
        g.transform.localScale = s;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    private void Slab(float x0, float x1, float z0, float z1, float yTop, float thick, Material m)
    {
        Box(new Vector3((x0 + x1) * 0.5f, yTop - thick * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, thick, z1 - z0), m);
    }

    // axis-aligned wall from a to b, with gaps (t0,t1 measured along the wall) that have a lintel above doorTop
    private void Wall(Vector3 a, Vector3 b, float y0, float y1, float thick, Material m, float doorTop, params Vector2[] gaps)
    {
        Vector3 along = b - a;
        along.y = 0f;
        float L = along.magnitude;
        Vector3 dir = along / L;
        bool alongX = Mathf.Abs(dir.x) > 0.5f;
        float h = y1 - y0;
        float cy = (y0 + y1) * 0.5f;

        System.Array.Sort(gaps, (p, q) => p.x.CompareTo(q.x));

        float t = 0f;

        for (int i = 0; i <= gaps.Length; i++)
        {
            float segEnd = i < gaps.Length ? gaps[i].x : L;

            if (segEnd - t > 0.01f)
            {
                Vector3 c = a + dir * ((t + segEnd) * 0.5f);
                Vector3 size = alongX ? new Vector3(segEnd - t, h, thick) : new Vector3(thick, h, segEnd - t);
                Box(new Vector3(c.x, cy, c.z), size, m);
            }

            if (i < gaps.Length)
            {
                float g0 = gaps[i].x;
                float g1 = gaps[i].y;

                if (doorTop < y1 - 0.01f)
                {
                    Vector3 c = a + dir * ((g0 + g1) * 0.5f);
                    float lh = y1 - doorTop;
                    Vector3 size = alongX ? new Vector3(g1 - g0, lh, thick) : new Vector3(thick, lh, g1 - g0);
                    Box(new Vector3(c.x, doorTop + lh * 0.5f, c.z), size, m);
                }

                t = g1;
            }
        }
    }

    private void Room(float x0, float x1, float z0, float z1, float ceilY, Material floorMat, Material ceilMat)
    {
        Slab(x0, x1, z0, z1, 0f, 0.5f, floorMat);
        Slab(x0, x1, z0, z1, ceilY + 0.4f, 0.4f, ceilMat);
    }

    private WingLight AddLight(Vector3 lp, Color col, float intensity, float range, string zone)
    {
        GameObject g = new GameObject("WingLight");
        g.transform.SetParent(root, false);
        g.transform.localPosition = lp;
        Light l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = col;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;

        WingLight w = new WingLight();
        w.l = l;
        w.baseI = intensity;
        w.seed = Random.value * 50f;
        w.zone = zone;
        lights.Add(w);
        return w;
    }

    private void Candle(Vector3 lp, bool withLight, string zone, float intensity = 1.3f, float range = 7f)
    {
        Prim(PrimitiveType.Cylinder, lp + new Vector3(0f, 0.12f, 0f), new Vector3(0.07f, 0.12f, 0.07f), mCream);
        Prim(PrimitiveType.Sphere, lp + new Vector3(0f, 0.3f, 0f), new Vector3(0.05f, 0.09f, 0.05f), mFlame);

        if (withLight)
        {
            AddLight(lp + new Vector3(0f, 0.5f, 0f), new Color(1f, 0.65f, 0.3f), intensity, range, zone);
        }
    }

    private void AddSpot(Vector3 lp, string prompt, System.Action act, System.Func<bool> ok = null, float radius = 2.4f)
    {
        Spot s = new Spot();
        s.pos = lp;
        s.prompt = prompt;
        s.act = act;
        s.ok = ok;
        s.radius = radius;
        spots.Add(s);
    }

    private void AddPage(Vector3 lp, int idx)
    {
        GameObject pg = Box(lp, new Vector3(0.38f, 0.015f, 0.28f), mPaperGlow, false);
        pg.transform.localRotation = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f);
        pageObjs.Add(pg);

        AddSpot(lp + new Vector3(0f, 0.1f, 0f), "[E] Read the page", delegate { ReadNote(idx); }, null, 2.2f);
    }

    // ------------------------------------------------------------ building the wing

    private void BuildWing()
    {
        GameObject r = new GameObject("LowerWing");
        r.transform.position = O;
        root = r.transform;

        InitMats();
        zoneScale["cellar"] = 1f;
        zoneScale["gallery"] = 1f;
        zoneScale["mirror"] = 1f;
        zoneScale["reflect"] = 1f;
        zoneScale["ring"] = 1f;

        BuildStairwell();
        BuildCellar();
        BuildGallery();
        BuildMirrorRoom();
        BuildRing();
        BuildExitStub();
        BuildMonster();
        BuildClone();
    }

    private void BuildStairwell()
    {
        // landing
        Slab(-6f, -2f, -2f, 2f, 2.2f, 0.4f, mStoneDark);
        Slab(-6f, 2.4f, -2.3f, 2.3f, 5.4f, 0.4f, mStoneDark);

        // ramp collider (invisible) with visual steps on top
        GameObject ramp = Box(new Vector3(0.155f, 1.01f, 0f), new Vector3(4.919f, 0.2f, 4f), mStone);
        ramp.transform.localRotation = Quaternion.Euler(0f, 0f, -26.565f);
        ramp.GetComponent<Renderer>().enabled = false;

        for (int i = 0; i < 11; i++)
        {
            float x = -1.8f + 0.4f * i;
            float top = 2.2f - 0.2f * (i + 0.5f);
            Box(new Vector3(x, (top - 0.5f) * 0.5f, 0f), new Vector3(0.4f, top + 0.5f, 3.96f), mStone, false);
        }

        // side walls (x -6 .. 2.4)
        Wall(new Vector3(-6f, 0f, 2f), new Vector3(2.4f, 0f, 2f), -0.5f, 5f, 0.4f, mStoneDark, 5f);
        Wall(new Vector3(-6f, 0f, -2f), new Vector3(2.4f, 0f, -2f), -0.5f, 5f, 0.4f, mStoneDark, 5f);

        // back wall with a boarded-up door
        Box(new Vector3(-6.2f, 2.9f, 0f), new Vector3(0.4f, 5.4f, 4.4f), mStoneDark);

        for (int i = 0; i < 4; i++)
        {
            Box(new Vector3(-5.9f, 3.3f + i * 0.35f, 0f), new Vector3(0.12f, 0.2f, 2.2f), mWoodDark, false)
                .transform.localRotation = Quaternion.Euler(Random.Range(-6f, 6f), 0f, 0f);
        }

        // crate with the first page
        Box(new Vector3(-5.2f, 2.45f, 1.3f), new Vector3(0.8f, 0.5f, 0.8f), mWood);
        AddPage(new Vector3(-5.2f, 2.73f, 1.3f), 0);

        Candle(new Vector3(-3.4f, 2.2f, -1.6f), true, "cellar", 1.4f, 8f);
        Candle(new Vector3(1.2f, 0.2f, 1.6f), false, "cellar");
    }

    private void BuildCellar()
    {
        Room(2.4f, 18f, -8f, 8f, 4.8f, mStoneDark, mStoneDark);

        // west wall (stairwell opening), north, south
        Wall(new Vector3(2.4f, 0f, -8f), new Vector3(2.4f, 0f, 8f), -0.5f, 4.8f, 0.5f, mStone, 4.8f, new Vector2(6f, 10f));
        Wall(new Vector3(2.4f, 0f, 8f), new Vector3(18f, 0f, 8f), -0.5f, 4.8f, 0.5f, mStone, 4.8f);
        Wall(new Vector3(2.4f, 0f, -8f), new Vector3(18f, 0f, -8f), -0.5f, 4.8f, 0.5f, mStone, 4.8f);
        // east wall with the iron door opening
        Wall(new Vector3(18f, 0f, -8f), new Vector3(18f, 0f, 8f), -0.5f, 4.8f, 0.5f, mStone, 3.2f, new Vector2(6.5f, 9.5f));

        // water covering the floor
        Prim(PrimitiveType.Cube, new Vector3(10.2f, 0.4f, 0f), new Vector3(15.4f, 0.02f, 15.6f), mWater);

        // pillars
        float[] px = { 7f, 13f };
        float[] pz = { -4f, 4f };

        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                Prim(PrimitiveType.Cylinder, new Vector3(px[i], 2.4f, pz[j]), new Vector3(0.9f, 2.4f, 0.9f), mStone, true);
            }
        }

        // shelves along the north wall with jars and candles
        Box(new Vector3(10.2f, 1.2f, 7.6f), new Vector3(15f, 0.1f, 0.6f), mWood, false);
        Box(new Vector3(10.2f, 2.3f, 7.6f), new Vector3(15f, 0.1f, 0.6f), mWood, false);

        for (int i = 0; i < 16; i++)
        {
            float x = 3.4f + i * 0.9f;
            float y = (i % 2 == 0) ? 1.25f : 2.35f;
            Prim(PrimitiveType.Cylinder, new Vector3(x, y + 0.18f, 7.6f), new Vector3(0.18f, 0.18f, 0.18f), mJar);
        }

        Candle(new Vector3(4.5f, 1.25f, 7.6f), true, "cellar");
        Candle(new Vector3(10f, 1.25f, 7.6f), true, "cellar");
        Candle(new Vector3(16f, 1.25f, 7.6f), true, "cellar");
        Candle(new Vector3(7f, 2.35f, 7.6f), false, "cellar");
        Candle(new Vector3(13f, 2.35f, 7.6f), false, "cellar");

        // barrels
        for (int i = 0; i < 4; i++)
        {
            Prim(PrimitiveType.Cylinder, new Vector3(4.2f + (i % 2) * 0.9f, 0.7f, 5.4f - (i / 2) * 0.9f), new Vector3(0.8f, 0.7f, 0.8f), mWoodDark, true);
        }

        // crates with page 2
        Box(new Vector3(10.5f, 0.5f, -6.8f), new Vector3(1.1f, 1f, 1.1f), mWood);
        Box(new Vector3(11.4f, 0.4f, -5.9f), new Vector3(0.8f, 0.8f, 0.8f), mWood);
        AddPage(new Vector3(10.5f, 1.04f, -6.8f), 1);

        // table with the key
        Box(new Vector3(16f, 0.5f, -6.5f), new Vector3(2.2f, 1f, 1.2f), mWood);
        Candle(new Vector3(16.8f, 1f, -6.2f), true, "cellar", 1.6f, 8f);

        keyObj = new GameObject("Key");
        keyObj.transform.SetParent(root, false);
        keyObj.transform.localPosition = new Vector3(16f, 1.25f, -6.5f);
        Material kg = NewGlow(new Color(0.9f, 0.7f, 0.2f), 0.5f);
        Prim(PrimitiveType.Cylinder, new Vector3(0f, 0f, 0f), new Vector3(0.16f, 0.012f, 0.16f), kg, false, keyObj.transform);
        Prim(PrimitiveType.Cube, new Vector3(0.18f, 0f, 0f), new Vector3(0.28f, 0.03f, 0.03f), kg, false, keyObj.transform);
        Prim(PrimitiveType.Cube, new Vector3(0.3f, -0.03f, 0f), new Vector3(0.03f, 0.08f, 0.03f), kg, false, keyObj.transform);
        Prim(PrimitiveType.Cube, new Vector3(0.24f, -0.03f, 0f), new Vector3(0.03f, 0.06f, 0.03f), kg, false, keyObj.transform);

        AddSpot(new Vector3(16f, 1.2f, -6.5f), "[E] Take the rusty key", delegate
        {
            hasKey = true;
            keyObj.SetActive(false);
            sfx.PlayOneShot(cSnap, 0.6f);
            ShowToast("You took the key.", 2.5f);
        }, delegate { return !hasKey; }, 2.6f);

        // the iron door
        ironDoor = new GameObject("IronDoor");
        ironDoor.transform.SetParent(root, false);
        ironDoor.transform.localPosition = new Vector3(18f, 0f, 0f);
        Box(new Vector3(0f, 1.6f, 0f), new Vector3(0.3f, 3.2f, 3.0f), mRust, true, ironDoor.transform);

        for (int i = 0; i < 3; i++)
        {
            Box(new Vector3(-0.2f, 0.6f + i * 1f, 0f), new Vector3(0.08f, 0.1f, 3.0f), mBlack, false, ironDoor.transform);
        }

        Prim(PrimitiveType.Sphere, new Vector3(-0.25f, 1.5f, 0.9f), new Vector3(0.25f, 0.25f, 0.25f), NewGlow(new Color(1f, 0.1f, 0.05f), 0.8f), false, ironDoor.transform);

        AddSpot(new Vector3(17f, 1.2f, 0f), "", delegate
        {
            if (hasKey)
            {
                StartCoroutine(OpenIronDoor());
            }
            else
            {
                sfx.PlayOneShot(cThud, 0.5f);
                ShowToast("Locked. You need a key.", 2f);
            }
        }, delegate { return !doorOpen; }, 2.6f);

        // the prompt changes once you have the key
        spots[spots.Count - 1].promptFn = delegate { return hasKey ? "[E] Unlock the iron door" : "[E] Locked iron door"; };
    }

    private IEnumerator OpenIronDoor()
    {
        doorOpen = true;
        sfx.PlayOneShot(cSnap, 0.8f);
        sfx.PlayOneShot(cBoom, 0.4f);
        Vector3 from = ironDoor.transform.localPosition;
        Vector3 to = from + new Vector3(0f, 3.4f, 0f);

        for (float t = 0f; t < 2.2f; t += Time.deltaTime)
        {
            ironDoor.transform.localPosition = Vector3.Lerp(from, to, t / 2.2f);
            shake = Mathf.Max(shake, 0.12f);
            yield return null;
        }

        ironDoor.SetActive(false);
        Sub("Something is whispering ahead.", 3f);
    }

    private void BuildGallery()
    {
        Room(18f, 48f, -2.5f, 2.5f, 4.2f, mFloor, mStoneDark);
        Wall(new Vector3(18f, 0f, 2.5f), new Vector3(48f, 0f, 2.5f), -0.5f, 4.2f, 0.4f, mWall, 4.2f);
        Wall(new Vector3(18f, 0f, -2.5f), new Vector3(48f, 0f, -2.5f), -0.5f, 4.2f, 0.4f, mWall, 4.2f);

        Box(new Vector3(33f, 0.02f, 0f), new Vector3(28f, 0.02f, 1.8f), mCarpet, false);

        float[] xs = { 22f, 27f, 32f, 37f, 42f };

        for (int i = 0; i < xs.Length; i++)
        {
            BuildPortrait(new Vector3(xs[i], 1.9f, 2.28f), new Vector3(0f, 0f, -1f), i);
            BuildPortrait(new Vector3(xs[i] + 2.5f, 1.9f, -2.28f), new Vector3(0f, 0f, 1f), i + 5);
        }

        // sconces and lights
        float[] lx = { 21f, 29f, 38f, 46f };

        for (int i = 0; i < lx.Length; i++)
        {
            Box(new Vector3(lx[i], 2.6f, 2.25f), new Vector3(0.2f, 0.3f, 0.12f), mGold, false);
            AddLight(new Vector3(lx[i], 3f, 1.4f), new Color(1f, 0.6f, 0.3f), 1.0f, 9f, "gallery");
            Prim(PrimitiveType.Sphere, new Vector3(lx[i], 2.85f, 2.2f), new Vector3(0.07f, 0.12f, 0.07f), mFlame);
        }

        // table with page 3
        Box(new Vector3(34.5f, 0.5f, -1.9f), new Vector3(1.1f, 1f, 0.8f), mWood);
        AddPage(new Vector3(34.5f, 1.04f, -1.9f), 2);
    }

    private void BuildPortrait(Vector3 pos, Vector3 normal, int idx)
    {
        GameObject g = new GameObject("Portrait");
        g.transform.SetParent(root, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.LookRotation(normal);

        Transform t = g.transform;
        Material canvas = NewMat(Color.Lerp(new Color(0.22f, 0.17f, 0.1f), new Color(0.1f, 0.14f, 0.1f), (idx % 5) / 4f), 0.1f);

        Box(new Vector3(0f, 0f, 0f), new Vector3(1.7f, 2.3f, 0.08f), mGold, false, t);
        Box(new Vector3(0f, 0f, 0.03f), new Vector3(1.4f, 2.0f, 0.06f), canvas, false, t);

        // a gaunt face, a drooping red hat, a white beard
        Material face = NewMat(Color.Lerp(new Color(0.65f, 0.55f, 0.5f), new Color(0.45f, 0.5f, 0.45f), (idx % 5) / 4f), 0.1f);
        Prim(PrimitiveType.Sphere, new Vector3(0f, 0.25f, 0.07f), new Vector3(0.52f, 0.66f, 0.12f), face, false, t);
        Box(new Vector3(0f, -0.52f, 0.06f), new Vector3(0.7f, 0.7f, 0.06f), mWhite, false, t);
        Box(new Vector3(0f, 0.72f, 0.06f), new Vector3(0.66f, 0.24f, 0.07f), mRed, false, t);
        Box(new Vector3(0.28f, 0.62f, 0.06f), new Vector3(0.2f, 0.4f, 0.07f), mRed, false, t);
        Box(new Vector3(0f, -0.88f, 0.05f), new Vector3(1.2f, 0.4f, 0.05f), mRed, false, t);

        Material eyeMat = NewGlow(new Color(0.95f, 0.95f, 0.9f), 0.25f);

        Portrait p = new Portrait();
        p.root = t;
        p.eyeMat = eyeMat;

        p.eyeL = Prim(PrimitiveType.Sphere, new Vector3(-0.11f, 0.33f, 0.1f), new Vector3(0.14f, 0.14f, 0.08f), eyeMat, false, t).transform;
        p.eyeR = Prim(PrimitiveType.Sphere, new Vector3(0.11f, 0.33f, 0.1f), new Vector3(0.14f, 0.14f, 0.08f), eyeMat, false, t).transform;
        p.pupL = Prim(PrimitiveType.Sphere, new Vector3(-0.11f, 0.33f, 0.15f), new Vector3(0.06f, 0.06f, 0.04f), mBlack, false, t).transform;
        p.pupR = Prim(PrimitiveType.Sphere, new Vector3(0.11f, 0.33f, 0.15f), new Vector3(0.06f, 0.06f, 0.04f), mBlack, false, t).transform;
        p.mouth = Prim(PrimitiveType.Sphere, new Vector3(0f, 0.04f, 0.12f), new Vector3(0.22f, 0.04f, 0.04f), mBlack, false, t).transform;

        portraits.Add(p);
    }

    private float MX(float x, bool mirrored)
    {
        return mirrored ? 124f - x : x;
    }

    private void Furnish(bool mirrored)
    {
        string zone = mirrored ? "reflect" : "mirror";
        Color lc = mirrored ? new Color(0.7f, 0.85f, 1f) : new Color(1f, 0.62f, 0.3f);

        // candelabras
        for (int i = 0; i < 2; i++)
        {
            float z = i == 0 ? -4.5f : 4.5f;
            float x = MX(53f, mirrored);
            Prim(PrimitiveType.Cylinder, new Vector3(x, 0.8f, z), new Vector3(0.08f, 0.8f, 0.08f), mGold, true);
            Prim(PrimitiveType.Cylinder, new Vector3(x, 1.65f, z), new Vector3(0.3f, 0.03f, 0.3f), mGold);
            Candle(new Vector3(x, 1.68f, z), false, zone);
            AddLight(new Vector3(x, 2.2f, z), lc, mirrored ? 1.3f : 1.5f, 9f, zone);
        }

        // rug
        Box(new Vector3(MX(55f, mirrored), 0.02f, 0f), new Vector3(6f, 0.02f, 5f), mCarpet, false);

        // chair
        float cx = MX(58f, mirrored);
        Box(new Vector3(cx, 0.5f, 3.8f), new Vector3(0.7f, 0.1f, 0.7f), mWoodDark);
        Box(new Vector3(cx + (mirrored ? -0.3f : 0.3f), 1.0f, 3.8f), new Vector3(0.1f, 1f, 0.7f), mWoodDark, false);

        for (int i = 0; i < 4; i++)
        {
            Box(new Vector3(cx + ((i % 2) - 0.5f) * 0.6f, 0.22f, 3.8f + ((i / 2) - 0.5f) * 0.6f), new Vector3(0.08f, 0.44f, 0.08f), mWoodDark, false);
        }

        // a picture frame on the north wall
        Box(new Vector3(MX(55f, mirrored), 2.3f, 5.78f), new Vector3(1.4f, 1.0f, 0.06f), mGold, false);
        Box(new Vector3(MX(55f, mirrored), 2.3f, 5.74f), new Vector3(1.2f, 0.8f, 0.06f), mBlack, false);
    }

    private GameObject glass;
    private Transform glassCracks;
    private Transform reflectLightsRoot;

    private void BuildMirrorRoom()
    {
        // the real room
        Room(48f, 62f, -6f, 6f, 4.2f, mFloor, mStoneDark);
        Wall(new Vector3(48f, 0f, 6f), new Vector3(62f, 0f, 6f), -0.5f, 4.2f, 0.4f, mWall, 4.2f);
        Wall(new Vector3(48f, 0f, -6f), new Vector3(62f, 0f, -6f), -0.5f, 4.2f, 0.4f, mWall, 4.2f);
        Wall(new Vector3(48f, 0f, -6f), new Vector3(48f, 0f, 6f), -0.5f, 4.2f, 0.4f, mWall, 4.2f, new Vector2(3.5f, 8.5f));

        // the reflection room (a mirror image of the real one)
        Room(62f, 76f, -6f, 6f, 4.2f, mFloor, mStoneDark);
        Wall(new Vector3(62f, 0f, 6f), new Vector3(76f, 0f, 6f), -0.5f, 4.2f, 0.4f, mWall, 4.2f);
        Wall(new Vector3(62f, 0f, -6f), new Vector3(76f, 0f, -6f), -0.5f, 4.2f, 0.4f, mWall, 4.2f);

        // the mirror wall: solid sides, a frame, and a pane of glass
        Wall(new Vector3(62f, 0f, -6f), new Vector3(62f, 0f, 6f), -0.5f, 4.2f, 0.5f, mWall, 4.2f, new Vector2(3f, 9f));
        Box(new Vector3(62f, 0.25f, 0f), new Vector3(0.5f, 0.5f, 6f), mWall);
        Box(new Vector3(62f, 4.0f, 0f), new Vector3(0.5f, 0.4f, 6f), mWall);

        Box(new Vector3(61.8f, 0.55f, 0f), new Vector3(0.2f, 0.12f, 6.2f), mGold, false);
        Box(new Vector3(61.8f, 3.78f, 0f), new Vector3(0.2f, 0.12f, 6.2f), mGold, false);
        Box(new Vector3(61.8f, 2.15f, -3.05f), new Vector3(0.2f, 3.3f, 0.12f), mGold, false);
        Box(new Vector3(61.8f, 2.15f, 3.05f), new Vector3(0.2f, 3.3f, 0.12f), mGold, false);

        glass = Box(new Vector3(62f, 2.15f, 0f), new Vector3(0.06f, 3.25f, 6f), mGlass, true);

        GameObject cr = new GameObject("Cracks");
        cr.transform.SetParent(root, false);
        cr.transform.localPosition = new Vector3(61.9f, 2.15f, 0f);
        glassCracks = cr.transform;

        Furnish(false);
        Furnish(true);

        // page 4 on a little table
        Box(new Vector3(50.5f, 0.5f, -5.1f), new Vector3(0.9f, 1f, 0.8f), mWood);
        AddPage(new Vector3(50.5f, 1.04f, -5.1f), 3);
    }

    private void BuildRing()
    {
        float h = 5.2f;
        Room(76f, 118f, -22f, 22f, h, mFloor, mStoneDark);

        // outer walls
        Wall(new Vector3(76f, 0f, -22f), new Vector3(76f, 0f, 22f), -0.5f, h, 0.5f, mWall, h, new Vector2(19.5f, 24.5f));
        Wall(new Vector3(118f, 0f, -22f), new Vector3(118f, 0f, 22f), -0.5f, h, 0.5f, mWall, h, new Vector2(20f, 24f));
        Wall(new Vector3(76f, 0f, 22f), new Vector3(118f, 0f, 22f), -0.5f, h, 0.5f, mWall, h);
        Wall(new Vector3(76f, 0f, -22f), new Vector3(118f, 0f, -22f), -0.5f, h, 0.5f, mWall, h);

        // the big block in the middle
        Box(new Vector3(97f, h * 0.5f, 0f), new Vector3(30f, h + 0.5f, 32f), mStone);

        // closed bedroom doors on the block
        for (int i = 0; i < 4; i++)
        {
            float x = 88f + i * 7f;
            Box(new Vector3(x, 1.2f, 16.08f), new Vector3(1.2f, 2.4f, 0.1f), mWoodDark, false);
            Box(new Vector3(x, 1.2f, 16.14f), new Vector3(1.0f, 0.04f, 0.04f), mRed, false);
            Box(new Vector3(x, 1.2f, -16.08f), new Vector3(1.2f, 2.4f, 0.1f), mWoodDark, false);
        }

        // corridor lights
        Vector3[] nodes = NodePoints();

        for (int i = 0; i < nodes.Length; i++)
        {
            AddLight(new Vector3(nodes[i].x, 4.5f, nodes[i].z), new Color(1f, 0.5f, 0.25f), 1.1f, 13f, "ring");
            Prim(PrimitiveType.Sphere, new Vector3(nodes[i].x, 4.8f, nodes[i].z), new Vector3(0.25f, 0.25f, 0.25f), mFlame);
        }

        // tape recorder on a nightstand + page 5
        Box(new Vector3(77.3f, 0.4f, -8f), new Vector3(0.9f, 0.8f, 0.7f), mWood);
        tapePlayerT = new GameObject("TapePlayer").transform;
        tapePlayerT.SetParent(root, false);
        tapePlayerT.localPosition = new Vector3(77.3f, 0.95f, -8f);
        Box(new Vector3(0f, 0f, 0f), new Vector3(0.5f, 0.2f, 0.34f), mBlack, false, tapePlayerT);
        Prim(PrimitiveType.Cylinder, new Vector3(-0.1f, 0.11f, 0f), new Vector3(0.12f, 0.01f, 0.12f), mWhite, false, tapePlayerT);
        Prim(PrimitiveType.Cylinder, new Vector3(0.1f, 0.11f, 0f), new Vector3(0.12f, 0.01f, 0.12f), mWhite, false, tapePlayerT);
        Prim(PrimitiveType.Sphere, new Vector3(0.2f, 0.1f, 0.14f), new Vector3(0.05f, 0.05f, 0.05f), NewGlow(new Color(1f, 0.1f, 0.05f), 0.8f), false, tapePlayerT);
        AddPage(new Vector3(77.3f, 0.83f, -6.9f), 4);

        AddSpot(new Vector3(77.3f, 0.95f, -8f), "[E] Play the tape", delegate { StartCoroutine(PlayTape()); }, delegate { return !tapePlayed && !tapePlaying; }, 2.6f);

        // hiding places
        AddWardrobe(new Vector3(93f, 0f, 21.5f), 180f, new Vector3(93f, 0f, 19.4f));
        AddBed(new Vector3(86f, 0f, 20.1f), 180f, new Vector3(86f, 0f, 18.4f), false);
        AddBed(new Vector3(106f, 0f, -20.1f), 0f, new Vector3(106f, 0f, -18.4f), true);
        AddWardrobe(new Vector3(88f, 0f, -21.5f), 0f, new Vector3(88f, 0f, -19.4f));
        AddWardrobe(new Vector3(117.4f, 0f, -11f), 270f, new Vector3(115.4f, 0f, -11f));

        // blockers over the exit stairs until the tape has been played
        for (int i = 0; i < 3; i++)
        {
            GameObject b = Box(new Vector3(118.7f, 0.6f + i * 1.0f, 0f), new Vector3(0.3f, 0.3f, 4.2f), mWoodDark);
            b.transform.localRotation = Quaternion.Euler(Random.Range(-8f, 8f), 0f, Random.Range(-6f, 6f));
            chaseBlockers.Add(b);
        }
    }

    private bool tapePlaying;

    private void AddWardrobe(Vector3 pos, float faceYaw, Vector3 outPos)
    {
        GameObject g = new GameObject("Wardrobe");
        g.transform.SetParent(root, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(0f, faceYaw, 0f);

        // local -z... the doors face the corridor: local +z points into the corridor
        Box(new Vector3(0f, 1.4f, 0f), new Vector3(1.9f, 2.8f, 0.9f), mWoodDark, true, g.transform);
        Box(new Vector3(-0.47f, 1.4f, 0.46f), new Vector3(0.9f, 2.6f, 0.04f), mWood, false, g.transform);
        Box(new Vector3(0.47f, 1.4f, 0.46f), new Vector3(0.9f, 2.6f, 0.04f), mWood, false, g.transform);
        Prim(PrimitiveType.Sphere, new Vector3(-0.1f, 1.4f, 0.5f), new Vector3(0.07f, 0.07f, 0.07f), mGold, false, g.transform);
        Prim(PrimitiveType.Sphere, new Vector3(0.1f, 1.4f, 0.5f), new Vector3(0.07f, 0.07f, 0.07f), mGold, false, g.transform);

        HideSpot h = new HideSpot();
        h.camPos = pos + Quaternion.Euler(0f, faceYaw, 0f) * new Vector3(0f, 0f, 0.1f) + new Vector3(0f, 1.55f, 0f);
        h.yaw = faceYaw;
        h.outPos = outPos;
        h.underBed = false;
        hides.Add(h);

        AddSpot(pos + Quaternion.Euler(0f, faceYaw, 0f) * new Vector3(0f, 1f, 1.2f), "[E] Hide in the wardrobe", delegate { EnterHide(h); }, delegate { return CanHide(); }, 2.4f);
    }

    private void AddBed(Vector3 pos, float faceYaw, Vector3 outPos, bool page)
    {
        GameObject g = new GameObject("Bed");
        g.transform.SetParent(root, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(0f, faceYaw, 0f);

        Box(new Vector3(0f, 0.58f, 0f), new Vector3(2.4f, 0.22f, 1.5f), mCream, true, g.transform);
        Box(new Vector3(0f, 0.7f, 0f), new Vector3(2.2f, 0.12f, 1.3f), mRed, false, g.transform);
        Box(new Vector3(-1.2f, 0.9f, 0f), new Vector3(0.1f, 0.9f, 1.5f), mWoodDark, false, g.transform);

        for (int i = 0; i < 4; i++)
        {
            Box(new Vector3(((i % 2) - 0.5f) * 2.2f, 0.24f, ((i / 2) - 0.5f) * 1.3f), new Vector3(0.1f, 0.48f, 0.1f), mWoodDark, false, g.transform);
        }

        HideSpot h = new HideSpot();
        h.camPos = pos + new Vector3(0f, 0.3f, 0f);
        h.yaw = faceYaw;
        h.outPos = outPos;
        h.underBed = true;
        hides.Add(h);

        AddSpot(pos + Quaternion.Euler(0f, faceYaw, 0f) * new Vector3(0f, 0.6f, 1.4f), "[E] Hide under the bed", delegate { EnterHide(h); }, delegate { return CanHide(); }, 2.4f);

        if (page)
        {
            AddPage(pos + new Vector3(0.4f, 0.84f, 0f), 5);
        }
    }

    private bool CanHide()
    {
        return !(monsterOn && mState == MState.Hunt && canSeePlayer);
    }

    private void BuildExitStub()
    {
        Slab(118f, 123f, -2f, 2f, 0f, 0.5f, mFloor);
        Slab(118f, 123f, -2f, 2f, 3.9f, 0.4f, mStoneDark);
        Wall(new Vector3(118f, 0f, 2f), new Vector3(123f, 0f, 2f), -0.5f, 3.5f, 0.4f, mStoneDark, 3.5f);
        Wall(new Vector3(118f, 0f, -2f), new Vector3(123f, 0f, -2f), -0.5f, 3.5f, 0.4f, mStoneDark, 3.5f);
        Box(new Vector3(123f, 1.75f, 0f), new Vector3(0.4f, 3.8f, 4.4f), mStoneDark);

        Material doorGlow = NewGlow(new Color(1f, 0.85f, 0.55f), 0.7f);
        Box(new Vector3(122.7f, 1.2f, 0f), new Vector3(0.1f, 2.4f, 1.6f), doorGlow, false);
        AddLight(new Vector3(121.5f, 2.2f, 0f), new Color(1f, 0.85f, 0.6f), 2.2f, 10f, "ring");

        AddSpot(new Vector3(120f, 1.2f, 0f), "[E] Open the door", delegate { StartCoroutine(ExitWing(true)); }, delegate { return chaseStarted && !caught; }, 3.4f);
    }

    // ------------------------------------------------------------ the tape

    private IEnumerator PlayTape()
    {
        tapePlaying = true;
        sfx.PlayOneShot(cSnap, 0.7f);
        sfx.PlayOneShot(cStatic, 0.5f);
        whisperSrc.PlayOneShot(cStatic, 0.6f);

        for (int i = 0; i < tapeLines.Length; i++)
        {
            Sub(tapeLines[i], tapeTimes[i] + 0.4f);

            if (i == 3 || i == 4)
            {
                whisperSrc.PlayOneShot(cWhisper, 0.6f);
            }

            yield return new WaitForSeconds(tapeTimes[i]);
        }

        tapePlayed = true;
        tapePlaying = false;
        StartCoroutine(StartChase());
    }

    private IEnumerator StartChase()
    {
        // a bell, far away
        sfx.PlayOneShot(cBoom, 0.9f);
        sfx.PlayOneShot(cScreech, 0.7f);
        shake = 0.8f;
        fovKick = 14f;
        SetZone("ring", 0.15f);
        yield return new WaitForSeconds(1.2f);

        // the barricade bursts open
        foreach (GameObject b in chaseBlockers)
        {
            if (b != null)
            {
                Destroy(b);
            }
        }

        chaseBlockers.Clear();
        sfx.PlayOneShot(cThud, 1f);
        SetZone("ring", 1f);
        chaseStarted = true;

        Title("RUN.", 2f);
        Sub("It heard the tape.   Reach the door on the east side.", 5f);

        SpawnMonster(3, MState.Investigate);
        monsterTargetNode = 0;
    }

    // ------------------------------------------------------------ the monster

    private enum MState { Patrol, Investigate, Hunt, Search, Leave }

    private MState mState = MState.Patrol;
    private bool monsterOn, canSeePlayer;
    private Transform mRoot, mArmL, mArmR, mLegL, mLegR, mHead;
    private int mFrom, mTo, monsterTargetNode;
    private float monsterShake, mStepPhase, mWait, mGrowlTimer, loseTrackTimer, listenTimer;
    private Vector3 lastSeenPos;
    private int searchIdx = -1, searchesLeft;
    private bool searchArrived;
    private float mSpeedNow;

    private Vector3[] nodePts;

    private Vector3[] NodePoints()
    {
        if (nodePts == null)
        {
            nodePts = new Vector3[]
            {
                new Vector3(79f, 0f, 0f),
                new Vector3(79f, 0f, 19f),
                new Vector3(97f, 0f, 19f),
                new Vector3(115f, 0f, 19f),
                new Vector3(115f, 0f, 0f),
                new Vector3(115f, 0f, -19f),
                new Vector3(97f, 0f, -19f),
                new Vector3(79f, 0f, -19f)
            };
        }

        return nodePts;
    }

    private int NearestNode(Vector3 p)
    {
        Vector3[] pt = NodePoints();
        int best = 0;
        float bd = 99999f;

        for (int i = 0; i < pt.Length; i++)
        {
            float d = (new Vector3(pt[i].x, 0f, pt[i].z) - new Vector3(p.x, 0f, p.z)).sqrMagnitude;

            if (d < bd)
            {
                bd = d;
                best = i;
            }
        }

        return best;
    }

    private void BuildMonster()
    {
        GameObject g = new GameObject("HollowClaus");
        g.transform.SetParent(root, false);
        mRoot = g.transform;
        mRoot.localScale = Vector3.one * monsterScale;

        Transform t = mRoot;

        // legs
        mLegL = new GameObject("LegL").transform;
        mLegL.SetParent(t, false);
        mLegL.localPosition = new Vector3(-0.22f, 1.05f, 0f);
        Prim(PrimitiveType.Capsule, new Vector3(0f, -0.5f, 0f), new Vector3(0.2f, 0.52f, 0.2f), mRobe, false, mLegL);

        mLegR = new GameObject("LegR").transform;
        mLegR.SetParent(t, false);
        mLegR.localPosition = new Vector3(0.22f, 1.05f, 0f);
        Prim(PrimitiveType.Capsule, new Vector3(0f, -0.5f, 0f), new Vector3(0.2f, 0.52f, 0.2f), mRobe, false, mLegR);

        // long coat / torso
        Prim(PrimitiveType.Capsule, new Vector3(0f, 1.75f, 0f), new Vector3(0.85f, 0.75f, 0.5f), mRobe, false, t);
        Prim(PrimitiveType.Cube, new Vector3(0f, 1.45f, 0.01f), new Vector3(0.9f, 0.14f, 0.55f), mBlack, false, t);
        Prim(PrimitiveType.Cube, new Vector3(0f, 1.9f, 0.26f), new Vector3(0.12f, 0.9f, 0.04f), mWhite, false, t);

        // arms, far too long
        mArmL = new GameObject("ArmL").transform;
        mArmL.SetParent(t, false);
        mArmL.localPosition = new Vector3(-0.5f, 2.25f, 0f);
        Prim(PrimitiveType.Capsule, new Vector3(0f, -0.85f, 0f), new Vector3(0.12f, 0.85f, 0.12f), mRobe, false, mArmL);
        Prim(PrimitiveType.Sphere, new Vector3(0f, -1.75f, 0f), new Vector3(0.2f, 0.28f, 0.2f), mMonSkin, false, mArmL);

        mArmR = new GameObject("ArmR").transform;
        mArmR.SetParent(t, false);
        mArmR.localPosition = new Vector3(0.5f, 2.25f, 0f);
        Prim(PrimitiveType.Capsule, new Vector3(0f, -0.85f, 0f), new Vector3(0.12f, 0.85f, 0.12f), mRobe, false, mArmR);
        Prim(PrimitiveType.Sphere, new Vector3(0f, -1.75f, 0f), new Vector3(0.2f, 0.28f, 0.2f), mMonSkin, false, mArmR);

        // head with a drooping hat and a long beard
        mHead = new GameObject("Head").transform;
        mHead.SetParent(t, false);
        mHead.localPosition = new Vector3(0f, 2.75f, 0.05f);
        Prim(PrimitiveType.Sphere, Vector3.zero, new Vector3(0.46f, 0.52f, 0.46f), mMonSkin, false, mHead);
        Prim(PrimitiveType.Sphere, new Vector3(0f, 0.02f, 0.14f), new Vector3(0.34f, 0.3f, 0.2f), mBlack, false, mHead);
        Prim(PrimitiveType.Sphere, new Vector3(-0.08f, 0.06f, 0.2f), new Vector3(0.055f, 0.055f, 0.04f), mEyeGlow, false, mHead);
        Prim(PrimitiveType.Sphere, new Vector3(0.08f, 0.06f, 0.2f), new Vector3(0.055f, 0.055f, 0.04f), mEyeGlow, false, mHead);
        Box(new Vector3(0f, -0.5f, 0.12f), new Vector3(0.34f, 0.9f, 0.1f), mWhite, false, mHead);

        GameObject hat = Prim(PrimitiveType.Capsule, new Vector3(0f, 0.38f, -0.1f), new Vector3(0.38f, 0.32f, 0.38f), mRed, false, mHead);
        hat.transform.localRotation = Quaternion.Euler(-35f, 0f, 0f);
        Prim(PrimitiveType.Sphere, new Vector3(0f, 0.35f, -0.62f), new Vector3(0.16f, 0.16f, 0.16f), mWhite, false, mHead);

        // sounds
        mAudio = g.AddComponent<AudioSource>();
        mAudio.clip = cPant;
        mAudio.loop = true;
        mAudio.pitch = 0.55f;
        mAudio.volume = 0.8f;
        mAudio.spatialBlend = 1f;
        mAudio.minDistance = 4f;
        mAudio.maxDistance = 40f;
        mAudio.playOnAwake = false;

        GameObject s3 = new GameObject("MonsterSfx");
        s3.transform.SetParent(t, false);
        s3.transform.localPosition = new Vector3(0f, 2f, 0f);
        mSfx = s3.AddComponent<AudioSource>();
        mSfx.spatialBlend = 1f;
        mSfx.minDistance = 5f;
        mSfx.maxDistance = 45f;
        mSfx.playOnAwake = false;

        g.SetActive(false);
    }

    private void SpawnMonster(int node, MState state)
    {
        Vector3[] pt = NodePoints();
        mRoot.gameObject.SetActive(true);
        mRoot.localPosition = pt[node];
        mFrom = node;
        mTo = node;
        mState = state;
        monsterOn = true;
        searchIdx = -1;
        searchArrived = false;
        mWait = 0f;
        mAudio.Play();

        if (state == MState.Investigate)
        {
            mRoot.localRotation = Quaternion.LookRotation(new Vector3(-1f, 0f, 0f));
        }
    }

    private bool MoveToward(Vector3 target, float speed, float dt)
    {
        Vector3 p = mRoot.localPosition;
        Vector3 d = target - p;
        d.y = 0f;
        float dist = d.magnitude;

        if (dist < 0.4f)
        {
            return true;
        }

        float stepLen = Mathf.Min(speed * dt, dist);
        mRoot.localPosition = p + d / dist * stepLen;
        mRoot.localRotation = Quaternion.Slerp(mRoot.localRotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-7f * dt));
        mSpeedNow = speed;
        return false;
    }

    private bool PathTo(int goal, float speed, float dt)
    {
        Vector3[] pt = NodePoints();

        if (mTo < 0 || mTo >= pt.Length)
        {
            mTo = NearestNode(mRoot.localPosition);
        }

        if (MoveToward(pt[mTo], speed, dt))
        {
            mFrom = mTo;

            if (mFrom == goal)
            {
                return true;
            }

            int d = (goal - mFrom + 8) % 8;
            mTo = (mFrom + (d <= 4 ? 1 : 7)) % 8;
        }

        return false;
    }

    private void UpdateMonster(float dt)
    {
        if (!monsterOn || mRoot == null)
        {
            danger = Mathf.MoveTowards(danger, 0f, dt);
            monsterShake = 0f;
            return;
        }

        if (caught)
        {
            danger = 1f;
            return;
        }

        Vector3 pl = LocalFeet();
        Vector3 mp = mRoot.localPosition;
        Vector3 flatTo = new Vector3(pl.x - mp.x, 0f, pl.z - mp.z);
        float dist = flatTo.magnitude;
        mSpeedNow = 0f;

        // can it see me?
        canSeePlayer = false;

        if (!hidden && dist < 22f)
        {
            Vector3 headW = mRoot.position + Vector3.up * (2.8f * monsterScale);
            Vector3 targetW = cam.transform.position;
            Vector3 fwd = mRoot.forward;
            fwd.y = 0f;
            float ang = Vector3.Angle(fwd, flatTo);

            if (ang < 80f || dist < 4f)
            {
                RaycastHit hit;
                bool blocked = Physics.Linecast(headW, targetW, out hit, ~0, QueryTriggerInteraction.Ignore);

                if (blocked && hit.transform.IsChildOf(santa))
                {
                    blocked = false;
                }

                canSeePlayer = !blocked;
            }
        }

        // heard me?
        bool heard = false;

        if (!hidden && playerVel.magnitude > 2.5f && dist < 7f)
        {
            heard = true;
        }

        if (Time.time - noiseTime < 0.5f && Vector3.Distance(mRoot.position, noisePos) < 16f)
        {
            heard = true;
        }

        if (canSeePlayer)
        {
            if (mState != MState.Hunt)
            {
                mState = MState.Hunt;
                mSfx.PlayOneShot(cGrowl, 1f);
                sfx.PlayOneShot(cScreech, 0.5f);
                fovKick = Mathf.Max(fovKick, 12f);
                shake = Mathf.Max(shake, 0.5f);
            }

            loseTrackTimer = 3.5f;
        }

        float huntSpeed = Mathf.Clamp(playerTop * 0.93f, 4.2f, 8.5f);

        switch (mState)
        {
            case MState.Patrol:
                {
                    if (heard)
                    {
                        monsterTargetNode = NearestNode(hidden ? O + curHide.outPos - O : pl);
                        mState = MState.Investigate;
                        break;
                    }

                    if (mWait > 0f)
                    {
                        mWait -= dt;
                        break;
                    }

                    if (PathTo(monsterTargetNode, 2.6f, dt))
                    {
                        mWait = Random.Range(1.5f, 3.5f);
                        monsterTargetNode = (mFrom + Random.Range(2, 7)) % 8;
                    }

                    break;
                }

            case MState.Investigate:
                {
                    if (PathTo(monsterTargetNode, 3.8f, dt))
                    {
                        mState = MState.Patrol;
                        mWait = 2f;
                        monsterTargetNode = (mFrom + Random.Range(2, 7)) % 8;
                    }

                    break;
                }

            case MState.Hunt:
                {
                    if (canSeePlayer)
                    {
                        lastSeenPos = pl;
                        MoveToward(pl, huntSpeed, dt);
                        mTo = NearestNode(mRoot.localPosition);
                        mFrom = mTo;
                    }
                    else
                    {
                        loseTrackTimer -= dt;
                        int goal = NearestNode(lastSeenPos);

                        if (PathTo(goal, huntSpeed * 0.85f, dt) || loseTrackTimer <= 0f)
                        {
                            mState = MState.Investigate;
                            monsterTargetNode = NearestNode(hidden ? curHide.outPos : pl);
                        }
                    }

                    if (!hidden && dist < 1.8f)
                    {
                        StartCoroutine(Caught(false));
                    }

                    break;
                }

            case MState.Search:
                {
                    UpdateSearch(dt, pl);
                    break;
                }

            case MState.Leave:
                {
                    if (PathTo(monsterTargetNode, 2.8f, dt))
                    {
                        mState = MState.Patrol;
                        mWait = 2f;
                        monsterTargetNode = (mFrom + Random.Range(2, 7)) % 8;
                    }

                    break;
                }
        }

        // while hiding: nearby monsters make the player's breath matter
        if (hidden && mState != MState.Search && dist < 18f && mState == MState.Investigate)
        {
            // it is heading for the spot where it last heard you
            Vector3 spotPos = curHide.outPos;

            if ((spotPos - mp).magnitude < 9f)
            {
                BeginSearch(RealSpotIndex());
            }
        }

        // growls
        mGrowlTimer -= dt;

        if (mGrowlTimer <= 0f && mSfx != null)
        {
            mGrowlTimer = Random.Range(6f, 12f);
            mSfx.pitch = Random.Range(0.6f, 0.9f);
            mSfx.PlayOneShot(cGrowl, 0.8f);
        }

        // animation + footsteps
        AnimateMonster(dt, dist);

        // danger for the heartbeat / vignette
        float near = Mathf.Clamp01(1f - dist / 24f);
        float target = near * (mState == MState.Hunt ? 1f : 0.6f);
        danger = Mathf.Lerp(danger, target, 2f * dt);
    }

    private int RealSpotIndex()
    {
        if (curHide == null)
        {
            return 0;
        }

        return hides.IndexOf(curHide);
    }

    private void BeginSearch(int idx)
    {
        searchIdx = Mathf.Clamp(idx, 0, hides.Count - 1);
        searchArrived = false;
        listenTimer = 4.5f;
        searchesLeft = 2;
        mState = MState.Search;
    }

    private void OnPlayerHid()
    {
        if (!monsterOn || mState == MState.Search)
        {
            return;
        }

        if (mState == MState.Hunt || mState == MState.Investigate)
        {
            int real = RealSpotIndex();
            int pick = real;

            if (hides.Count > 1 && Random.value < 0.45f)
            {
                pick = (real + Random.Range(1, hides.Count)) % hides.Count;
            }

            BeginSearch(pick);
        }
    }

    private void UpdateSearch(float dt, Vector3 pl)
    {
        HideSpot h = hides[searchIdx];
        Vector3 spotPos = h.outPos;
        float distToSpot = (new Vector3(spotPos.x, 0f, spotPos.z) - new Vector3(mRoot.localPosition.x, 0f, mRoot.localPosition.z)).magnitude;

        bool playerInThis = hidden && curHide == h;

        // being loud near it gives you away
        if (hidden && !holding && distToSpot < 5f && playerInThis)
        {
            StartCoroutine(Caught(true));
            return;
        }

        if (!searchArrived)
        {
            int goal = NearestNode(spotPos);

            if (PathTo(goal, 3.4f, dt))
            {
                if (MoveToward(spotPos, 3.0f, dt))
                {
                    searchArrived = true;
                    listenTimer = 4.5f;
                    mSfx.PlayOneShot(cGrowl, 0.9f);
                }
            }

            return;
        }

        // listening at the hiding place
        Vector3 look = (O + h.camPos) - mRoot.position;
        look.y = 0f;

        if (look.sqrMagnitude > 0.01f)
        {
            mRoot.rotation = Quaternion.Slerp(mRoot.rotation, Quaternion.LookRotation(look), 1f - Mathf.Exp(-4f * dt));
        }

        listenTimer -= dt;

        if (listenTimer <= 0f)
        {
            searchesLeft--;

            if (searchesLeft > 0 && hidden)
            {
                // it tries another place (the real one if it has not looked there yet)
                int real = RealSpotIndex();
                int next = (searchIdx == real) ? (real + 1) % hides.Count : real;
                searchIdx = next;
                searchArrived = false;
                listenTimer = 4.5f;
            }
            else
            {
                mState = MState.Leave;
                monsterTargetNode = (NearestNode(mRoot.localPosition) + 4) % 8;
            }
        }
    }

    private void AnimateMonster(float dt, float distToPlayer)
    {
        float spd = mSpeedNow;
        mStepPhase += spd * dt / 2.0f;
        float swing = Mathf.Sin(mStepPhase * Mathf.PI * 2f) * Mathf.Clamp01(spd / 4f);

        if (mLegL != null) { mLegL.localRotation = Quaternion.Euler(swing * 35f, 0f, 0f); }
        if (mLegR != null) { mLegR.localRotation = Quaternion.Euler(-swing * 35f, 0f, 0f); }

        float reach = (mState == MState.Hunt && canSeePlayer) ? -70f : 0f;
        float sway = Mathf.Sin(Time.time * 1.3f) * 6f;

        if (mArmL != null) { mArmL.localRotation = Quaternion.Euler(reach - swing * 20f + sway, 0f, -4f); }
        if (mArmR != null) { mArmR.localRotation = Quaternion.Euler(reach + swing * 20f - sway, 0f, 4f); }

        if (mHead != null)
        {
            mHead.localRotation = Quaternion.Euler(8f + Mathf.Sin(Time.time * 0.8f) * 5f, 0f, Mathf.Sin(Time.time * 0.6f) * 7f);
        }

        // thudding footsteps shake the screen when it is close
        int whole = Mathf.FloorToInt(mStepPhase * 2f);

        if (whole != lastStepInt)
        {
            lastStepInt = whole;

            if (spd > 0.5f)
            {
                mSfx.pitch = Random.Range(0.45f, 0.6f);
                mSfx.PlayOneShot(cThud, 1f);

                if (distToPlayer < 16f)
                {
                    monsterKick = Mathf.Clamp01(1f - distToPlayer / 16f) * 0.3f;
                }
            }
        }

        monsterKick = Mathf.MoveTowards(monsterKick, 0f, dt * 1.4f);
        monsterShake = monsterKick;
    }

    private int lastStepInt;
    private float monsterKick;

    // ------------------------------------------------------------ getting caught

    private IEnumerator Caught(bool fromHide)
    {
        if (caught)
        {
            yield break;
        }

        caught = true;

        if (fromHide && curHide != null)
        {
            hidden = false;

            if (cc != null)
            {
                cc.enabled = true;
            }

            Teleport(O + curHide.outPos);
            curHide = null;

            if (lantern != null)
            {
                lantern.enabled = true;
            }
        }

        // it appears right in front of the camera
        Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 pf = Feet();
        mRoot.position = pf + fwd * 1.7f;
        mRoot.rotation = Quaternion.LookRotation(-fwd);
        pitch = -28f;

        sfx.PlayOneShot(cScreech, 1f);
        sfx.PlayOneShot(cBoom, 0.9f);
        mSfx.PlayOneShot(cGrowl, 1f);
        flash = 1f;
        fovKick = 45f;
        shake = 1f;
        tilt = 12f;

        if (mArmL != null) { mArmL.localRotation = Quaternion.Euler(-100f, 0f, -10f); }
        if (mArmR != null) { mArmR.localRotation = Quaternion.Euler(-100f, 0f, 10f); }

        yield return new WaitForSeconds(1.3f);
        yield return Fade(1f, 0.4f);

        GameManager gm = GameManager.Instance;

        if (gm != null)
        {
            gm.LoseHeart();

            if (gm.gameOver)
            {
                caught = false;
                yield return ExitWing(false);
                yield break;
            }
        }

        // back to the start of the ring, the monster starts again
        Teleport(O + new Vector3(79f, 0.05f, 0f));
        yaw = 90f;
        pitch = 0f;
        tilt = 0f;
        lastFeet = Feet();
        SpawnMonster(3, MState.Patrol);
        monsterTargetNode = 5;
        caught = false;
        yield return Fade(0f, 0.8f);
        Sub("It's still hunting you.", 3f);
    }

    // ------------------------------------------------------------ the mirror

    private Transform cloneRoot, cloneArmL, cloneArmR, cloneHead, cloneMouth;
    private Material cloneEyeMat;
    private bool cloneMimic, cloneActive;
    private float mirrorT0;
    private readonly List<Vector4> hist = new List<Vector4>();

    private void BuildClone()
    {
        GameObject g = new GameObject("Reflection");
        g.transform.SetParent(root, false);
        cloneRoot = g.transform;
        Transform t = cloneRoot;

        Prim(PrimitiveType.Cube, new Vector3(-0.15f, 0.4f, 0f), new Vector3(0.24f, 0.8f, 0.26f), mBlack, false, t);
        Prim(PrimitiveType.Cube, new Vector3(0.15f, 0.4f, 0f), new Vector3(0.24f, 0.8f, 0.26f), mBlack, false, t);
        Prim(PrimitiveType.Capsule, new Vector3(0f, 1.2f, 0f), new Vector3(0.62f, 0.5f, 0.42f), mCloneCoat, false, t);
        Prim(PrimitiveType.Cube, new Vector3(0f, 1.0f, 0f), new Vector3(0.66f, 0.1f, 0.46f), mBlack, false, t);

        cloneArmL = new GameObject("ArmL").transform;
        cloneArmL.SetParent(t, false);
        cloneArmL.localPosition = new Vector3(-0.4f, 1.5f, 0f);
        Prim(PrimitiveType.Capsule, new Vector3(0f, -0.3f, 0f), new Vector3(0.14f, 0.32f, 0.14f), mCloneCoat, false, cloneArmL);
        Prim(PrimitiveType.Sphere, new Vector3(0f, -0.66f, 0f), new Vector3(0.14f, 0.14f, 0.14f), mSkin, false, cloneArmL);

        cloneArmR = new GameObject("ArmR").transform;
        cloneArmR.SetParent(t, false);
        cloneArmR.localPosition = new Vector3(0.4f, 1.5f, 0f);
        Prim(PrimitiveType.Capsule, new Vector3(0f, -0.3f, 0f), new Vector3(0.14f, 0.32f, 0.14f), mCloneCoat, false, cloneArmR);
        Prim(PrimitiveType.Sphere, new Vector3(0f, -0.66f, 0f), new Vector3(0.14f, 0.14f, 0.14f), mSkin, false, cloneArmR);

        cloneHead = new GameObject("Head").transform;
        cloneHead.SetParent(t, false);
        cloneHead.localPosition = new Vector3(0f, 1.82f, 0f);
        Prim(PrimitiveType.Sphere, Vector3.zero, new Vector3(0.36f, 0.4f, 0.36f), mSkin, false, cloneHead);
        Box(new Vector3(0f, -0.2f, 0.12f), new Vector3(0.3f, 0.34f, 0.12f), mWhite, false, cloneHead);
        GameObject hat = Prim(PrimitiveType.Capsule, new Vector3(0f, 0.26f, -0.05f), new Vector3(0.32f, 0.2f, 0.32f), mCloneCoat, false, cloneHead);
        hat.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
        Prim(PrimitiveType.Sphere, new Vector3(0f, 0.28f, -0.42f), new Vector3(0.1f, 0.1f, 0.1f), mWhite, false, cloneHead);

        cloneEyeMat = NewGlow(new Color(0.9f, 0.9f, 0.9f), 0.2f);
        Prim(PrimitiveType.Sphere, new Vector3(-0.07f, 0.04f, 0.16f), new Vector3(0.06f, 0.06f, 0.04f), cloneEyeMat, false, cloneHead);
        Prim(PrimitiveType.Sphere, new Vector3(0.07f, 0.04f, 0.16f), new Vector3(0.06f, 0.06f, 0.04f), cloneEyeMat, false, cloneHead);

        cloneMouth = Prim(PrimitiveType.Sphere, new Vector3(0f, -0.08f, 0.17f), new Vector3(0.1f, 0.02f, 0.03f), mBlack, false, cloneHead).transform;

        g.SetActive(false);
    }

    private void UpdateMirrorClone(float dt)
    {
        Vector3 p = LocalFeet();

        if (!cloneActive || cloneRoot == null)
        {
            return;
        }

        bool inRoom = p.x > 49f && p.x < 62f;

        if (cloneRoot.gameObject.activeSelf != (inRoom && !mirrorBroken))
        {
            cloneRoot.gameObject.SetActive(inRoom && !mirrorBroken);
        }

        if (!cloneMimic)
        {
            return;
        }

        hist.Add(new Vector4(Time.time, p.x, p.z, yaw));

        while (hist.Count > 2 && hist[0].x < Time.time - 3f)
        {
            hist.RemoveAt(0);
        }

        float delay = Mathf.Lerp(0.1f, 1.1f, Mathf.Clamp01((Time.time - mirrorT0) / 10f));
        float want = Time.time - delay;
        Vector4 s = hist[0];

        for (int i = hist.Count - 1; i >= 0; i--)
        {
            if (hist[i].x <= want)
            {
                s = hist[i];
                break;
            }
        }

        Vector3 np = new Vector3(124f - s.y, 0f, s.z);
        float moving = (cloneRoot.localPosition - np).magnitude / Mathf.Max(dt, 0.001f);
        cloneRoot.localPosition = np;
        cloneRoot.localRotation = Quaternion.Euler(0f, -s.w, 0f);

        float sw = Mathf.Sin(Time.time * 8f) * Mathf.Clamp01(moving / 4f) * 25f;
        cloneArmL.localRotation = Quaternion.Euler(sw, 0f, 0f);
        cloneArmR.localRotation = Quaternion.Euler(-sw, 0f, 0f);
    }

    private IEnumerator MirrorSequence()
    {
        cloneActive = true;
        cloneMimic = true;
        mirrorT0 = Time.time;
        hist.Clear();
        Sub("Your reflection moves with you...", 3.5f);

        yield return new WaitForSeconds(11f);

        // it stops copying
        cloneMimic = false;
        Sub("...it stopped.", 3f);
        whisperSrc.PlayOneShot(cWhisper, 0.8f);
        yield return new WaitForSeconds(2.5f);

        cloneEyeMat.SetColor("_BaseColor", new Color(1f, 0.05f, 0.03f));
        cloneEyeMat.SetColor("_Color", new Color(1f, 0.05f, 0.03f));
        cloneEyeMat.EnableKeyword("_EMISSION");
        cloneEyeMat.SetColor("_EmissionColor", new Color(1f, 0.05f, 0.02f) * 1.8f);
        cloneMouth.localScale = new Vector3(0.22f, 0.05f, 0.03f);

        // turn to face the real player
        Quaternion from = cloneRoot.localRotation;

        for (float t = 0f; t < 1.8f; t += Time.deltaTime)
        {
            Vector3 pp = LocalFeet();
            Vector3 d = pp - cloneRoot.localPosition;
            d.y = 0f;

            if (d.sqrMagnitude > 0.01f)
            {
                cloneRoot.localRotation = Quaternion.Slerp(from, Quaternion.LookRotation(d), Mathf.SmoothStep(0f, 1f, t / 1.8f));
            }

            cloneHead.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, 18f, t / 1.8f));
            yield return null;
        }

        yield return new WaitForSeconds(0.8f);

        // it walks up to the glass and presses its hands against it
        Vector3 startPos = cloneRoot.localPosition;
        Vector3 endPos = new Vector3(62.45f, 0f, Mathf.Clamp(LocalFeet().z, -2.5f, 2.5f));
        Quaternion faceGlass = Quaternion.Euler(0f, -90f, 0f);
        SetZone("mirror", 0.4f);
        sfx.PlayOneShot(cScreech, 0.3f);
        int cracks = 0;

        for (float t = 0f; t < 4f; t += Time.deltaTime)
        {
            float k = t / 4f;
            cloneRoot.localPosition = Vector3.Lerp(startPos, endPos, Mathf.SmoothStep(0f, 1f, k));
            cloneRoot.localRotation = Quaternion.Slerp(cloneRoot.localRotation, faceGlass, 4f * Time.deltaTime);
            cloneArmL.localRotation = Quaternion.Euler(-90f * k, 0f, 0f);
            cloneArmR.localRotation = Quaternion.Euler(-90f * k, 0f, 0f);
            shake = Mathf.Max(shake, k * 0.25f);

            if (k > 0.5f && cracks < (int)((k - 0.5f) * 16f))
            {
                cracks++;
                AddCrack();
                sfx.PlayOneShot(cSnap, 0.5f);
            }

            yield return null;
        }

        // SMASH
        glass.SetActive(false);
        cloneRoot.gameObject.SetActive(false);
        mirrorBroken = true;
        sfx.PlayOneShot(cBoom, 1f);
        sfx.PlayOneShot(cScreech, 0.8f);
        flash = GameSettings.ReduceFlashing ? 0.35f : 0.9f;
        shake = 1f;
        fovKick = 18f;
        SpawnShards();

        SetZone("mirror", 0f);
        SetZone("reflect", 0f);
        whisperSrc.PlayOneShot(cWhisper, 1f);
        yield return new WaitForSeconds(GameSettings.ReduceFlashing ? 1f : 1.6f);

        SetZone("mirror", 0.7f);
        SetZone("reflect", 0.35f);
        Sub("The glass is gone. The other side is open.", 4f);
    }

    private void AddCrack()
    {
        float len = Random.Range(0.8f, 2.2f);
        GameObject c = Box(new Vector3(0f, Random.Range(-1.3f, 1.3f), Random.Range(-2.7f, 2.7f)), new Vector3(0.03f, len, 0.03f), mBlack, false, glassCracks);
        c.transform.localRotation = Quaternion.Euler(Random.Range(0f, 180f), 0f, 0f);
    }

    private void SpawnShards()
    {
        for (int i = 0; i < 40; i++)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Collider cl = g.GetComponent<Collider>();

            if (cl != null)
            {
                Destroy(cl);
            }

            g.transform.SetParent(root, false);
            g.transform.localPosition = new Vector3(61.9f, Random.Range(0.7f, 3.7f), Random.Range(-2.9f, 2.9f));
            g.transform.localScale = new Vector3(0.02f, Random.Range(0.1f, 0.3f), Random.Range(0.1f, 0.3f));
            g.transform.localRotation = Random.rotation;
            g.GetComponent<Renderer>().sharedMaterial = mShard;

            Shard s = new Shard();
            s.t = g.transform;
            s.v = new Vector3(Random.Range(-4f, 0.5f), Random.Range(0f, 2.5f), Random.Range(-1.5f, 1.5f));
            s.spin = new Vector3(Random.Range(-300f, 300f), Random.Range(-300f, 300f), Random.Range(-300f, 300f));
            shards.Add(s);
        }
    }

    // ------------------------------------------------------------ screen

    private void MakeTextures()
    {
        if (vigTex != null)
        {
            return;
        }

        int n = 128;
        vigTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        vigTex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x - n * 0.5f) / (n * 0.5f);
                float dy = (y - n * 0.5f) / (n * 0.5f);
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.SmoothStep(0.35f, 1.3f, r);
                vigTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        vigTex.Apply();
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

        st.normal.textColor = new Color(0f, 0f, 0f, c.a);
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, st);

        st.normal.textColor = c;
        GUI.Label(r, text, st);
    }

    private void OnGUI()
    {
        bool active = Running && worldReady;

        if (!active && fadeAlpha < 0.002f && Time.time > toastUntil)
        {
            return;
        }

        float W = Screen.width;
        float H = Screen.height;

        if (active)
        {
            MakeTextures();

            // danger vignette
            if (danger > 0.05f)
            {
                GUI.color = new Color(0.55f, 0f, 0f, Mathf.Clamp01(danger) * 0.7f);
                GUI.DrawTexture(new Rect(0, 0, W, H), vigTex);
                GUI.color = Color.white;
            }

            // hiding overlay (a slit to look through)
            if (hidden)
            {
                float top = curHide != null && curHide.underBed ? 0.30f : 0.38f;
                float bot = curHide != null && curHide.underBed ? 0.42f : 0.38f;
                Box2(new Rect(0, 0, W, H * top), new Color(0.01f, 0.01f, 0.01f, 0.97f));
                Box2(new Rect(0, H * (1f - bot), W, H * bot), new Color(0.01f, 0.01f, 0.01f, 0.97f));

                GUI.color = new Color(0f, 0f, 0f, 0.9f);
                GUI.DrawTexture(new Rect(0, 0, W, H), vigTex);
                GUI.color = Color.white;

                // breath bar
                float bw = 280f;
                float bx = (W - bw) * 0.5f;
                float by = H * 0.9f;
                Box2(new Rect(bx - 3, by - 3, bw + 6, 18), new Color(0f, 0f, 0f, 0.6f));
                Color bc = holding ? new Color(0.4f, 0.8f, 1f) : (gaspLock > 0f ? new Color(1f, 0.3f, 0.25f) : new Color(0.7f, 0.7f, 0.7f));
                Box2(new Rect(bx, by, bw * Mathf.Clamp01(breath), 12), bc);
                Label(new Rect(bx - 60, by - 30, bw + 120, 26), holding ? "holding your breath..." : "hold SHIFT to hold your breath", 16, new Color(0.8f, 0.85f, 0.9f), TextAnchor.MiddleCenter);
            }

            // crosshair
            if (!hidden && !reading)
            {
                Box2(new Rect(W * 0.5f - 2, H * 0.5f - 2, 4, 4), new Color(1f, 1f, 1f, 0.55f));
            }

            // prompt
            if (promptText != "" && !reading && !hidden)
            {
                Label(new Rect(W * 0.25f, H * 0.58f, W * 0.5f, 40), promptText, 24, new Color(1f, 0.95f, 0.8f), TextAnchor.MiddleCenter);
            }

            // objective + hearts + pages
            Label(new Rect(20, 16, W * 0.6f, 30), Objective(), 20, new Color(1f, 0.9f, 0.6f), TextAnchor.UpperLeft);
            Label(new Rect(20, 44, 300, 26), "Pages found: " + NotesFound() + " / 6", 17, new Color(0.85f, 0.8f, 0.7f), TextAnchor.UpperLeft);

            GameManager gm = GameManager.Instance;

            if (gm != null)
            {
                for (int i = 0; i < gm.maxHearts; i++)
                {
                    Color hc = i < gm.hearts ? new Color(0.9f, 0.1f, 0.12f) : new Color(0.25f, 0.05f, 0.06f);
                    Box2(new Rect(22 + i * 26, 74, 20, 20), hc);
                }
            }

            // subtitles
            if (Time.time < subUntil && subText != "")
            {
                Box2(new Rect(W * 0.18f, H * 0.78f, W * 0.64f, 56), new Color(0f, 0f, 0f, 0.5f));
                Label(new Rect(W * 0.18f, H * 0.78f, W * 0.64f, 56), subText, 24, new Color(0.95f, 0.92f, 0.85f), TextAnchor.MiddleCenter);
            }

            // title
            if (Time.time < titleUntil)
            {
                float a = Mathf.Clamp01((titleUntil - Time.time) / 0.8f);
                Label(new Rect(0, H * 0.3f, W, 120), titleText, 90, new Color(0.85f, 0.1f, 0.1f, a), TextAnchor.MiddleCenter);
            }

            // reading a page
            if (reading)
            {
                float pw = Mathf.Min(W * 0.6f, 760f);
                float ph = Mathf.Min(H * 0.7f, 520f);
                float px = (W - pw) * 0.5f;
                float py = (H - ph) * 0.5f;

                Box2(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, 0.55f));
                Box2(new Rect(px, py, pw, ph), new Color(0.82f, 0.74f, 0.55f, 0.98f));
                Box2(new Rect(px + 8, py + 8, pw - 16, ph - 16), new Color(0.88f, 0.8f, 0.6f, 1f));

                GUIStyle ts = new GUIStyle(GUI.skin.label);
                ts.fontSize = 26;
                ts.fontStyle = FontStyle.Bold;
                ts.alignment = TextAnchor.UpperCenter;
                ts.normal.textColor = new Color(0.25f, 0.1f, 0.05f);
                GUI.Label(new Rect(px + 20, py + 24, pw - 40, 40), readTitle, ts);

                GUIStyle bs = new GUIStyle(GUI.skin.label);
                bs.fontSize = 22;
                bs.fontStyle = FontStyle.Italic;
                bs.alignment = TextAnchor.UpperLeft;
                bs.wordWrap = true;
                bs.normal.textColor = new Color(0.2f, 0.08f, 0.05f);
                GUI.Label(new Rect(px + 36, py + 80, pw - 72, ph - 140), readText, bs);

                GUIStyle fs = new GUIStyle(GUI.skin.label);
                fs.fontSize = 16;
                fs.alignment = TextAnchor.LowerCenter;
                fs.normal.textColor = new Color(0.35f, 0.2f, 0.1f);
                GUI.Label(new Rect(px, py + ph - 40, pw, 30), "press E to close", fs);
            }

            // damage / scare flash
            if (flash > 0.01f)
            {
                Box2(new Rect(0, 0, W, H), new Color(0.8f, 0f, 0f, Mathf.Clamp01(flash) * 0.7f));
            }
        }

        // toast (also shown right after leaving the wing)
        if (Time.time < toastUntil && toastText != "")
        {
            Label(new Rect(W * 0.2f, H * 0.14f, W * 0.6f, 50), toastText, 28, new Color(1f, 0.92f, 0.7f), TextAnchor.MiddleCenter);
        }

        if (fadeAlpha > 0.002f)
        {
            Box2(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, fadeAlpha));
        }
    }
}