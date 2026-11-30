using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DefaultExecutionOrder(10000)]
public class IntroSequence : MonoBehaviour
{
    [Header("Turn the intro on or off")]
    public bool playIntro = true;
    public bool showTitleScreen = true;

    [Header("Where the workshop and house get built (far below the world)")]
    public Vector3 introOrigin = new Vector3(0f, -800f, 0f);

    [Header("Wrapping")]
    public int presentsToWrap = 10;
    public float tapAmount = 0.2f;
    public float decayPerSecond = 0.1f;

    [Header("Sunrise timer (minutes) for Easy / Normal / Hard")]
    public float minutesEasy = 30f;
    public float minutesNormal = 22f;
    public float minutesHard = 15f;

    private class Elf
    {
        public Transform root, arm;
        public TextMeshPro bubble;
        public float bubbleUntil, nextTalk, phase, speed;
        public bool roamer, head;
        public int ringIndex, dir;
    }

    private LetterController letter;
    private SantaMovement santa;
    private CharacterController cc;
    private Vector3 spawnPos;
    private Quaternion spawnRot;
    private Vector3 O;
    private Transform introRoot;
    private Light dawnLight, fireLight;

    private int objective;          // 0 wrap, 1 go sleep, 2 cutscene, 3 read letter, 4 leave house, 5 done
    private int wrapped;
    private bool carrying, letterOpened, controlAllowed = true, camOverride, cinema, busy;
    private bool titleOpen, readingList;
    private int difficulty = 1;     // 0 easy, 1 normal, 2 hard
    private float orbit;
    private string toyName = "";
    private float wrapProgress, fade;
    private Vector3 camPos;
    private Quaternion camRot;
    private string message = "", subtitle = "";
    private float messageUntil;
    private Elf headElf;
    private readonly List<Elf> elves = new List<Elf>();
    private Vector3 exitPoint;

    private readonly Vector3[] ring =
    {
        new Vector3(-27f, 0f, -4.2f), new Vector3(-27f, 0f, 4.2f), new Vector3(-20f, 0f, 4.2f),
        new Vector3(-13f, 0f, 4.2f), new Vector3(-13f, 0f, -4.2f), new Vector3(-20f, 0f, -4.2f)
    };

    private AudioSource src;
    private AudioClip tapClip, chimeClip, thudClip;
    private Shader lit;
    private readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    private Mesh coneMesh;

    private static readonly string[] Toys =
        { "teddy bear", "toy train", "drum", "robot", "doll", "rocking horse", "kite", "puzzle box" };

    private static readonly string[] ElfLines =
    {
        "Ho ho hold on tight!", "Careful with the glue!", "Ten presents for Whoville!",
        "Santa's the best boss!", "More ribbon, please!", "Don't forget the bows!",
        "Only one more sleep till Christmas!", "This one squeaks!", "Wrap it TIGHT, Santa!"
    };

    private static readonly string[] ListLines =
    {
        "Jingles: Let's see who's been NICE this year...",
        "Jingles: Knoblach, Laurie, O Grady, Quay, Mazzia, Vigil, Ms Laurence, Ms White, Teagan and Cocks. Cookies for everybody!",
        "Jingles: And now... the NAUGHTY list. *gasp*",
        "Jingles: Andrew Thompson. Stealing Donovan's chicken nuggets. UNFORGIVABLE!",
        "Jingles: Klebs. Handwritten essays. My poor hand hurts just thinking about it.",
        "Jingles: Gallegos. Math teacher AND failing kids in geometry. That's just not right... angles!",
        "Jingles: Coal for all three! Ho ho ho!"
    };

    // ------------------------------------------------------------ start

    private void Awake()
    {
        if (!playIntro)
        {
            enabled = false;
            return;
        }

        // Hold the letter back until Santa finds it on the nightstand
        letter = FindAnyObjectByType<LetterController>();
        if (letter != null) letter.enabled = false;
    }

    private void Start()
    {
        santa = FindAnyObjectByType<SantaMovement>();

        if (santa == null)
        {
            Debug.LogWarning("IntroSequence: couldn't find Santa, skipping the intro.");
            if (letter != null) letter.enabled = true;
            enabled = false;
            return;
        }

        cc = santa.GetComponent<CharacterController>();
        spawnPos = santa.transform.position;
        spawnRot = santa.transform.rotation;
        O = introOrigin;

        src = gameObject.AddComponent<AudioSource>();
        src.spatialBlend = 0f;
        src.playOnAwake = false;
        tapClip = Tone(700f, 500f, 0.07f, 0f);
        chimeClip = Tone(880f, 1320f, 0.5f, 0f);
        thudClip = Tone(70f, 40f, 0.5f, 0.6f);

        BuildWorld();

        Teleport(O + new Vector3(-3.5f, 1.2f, 0f), Quaternion.Euler(0f, -90f, 0f));

        // The letter panel is switched on in the scene, so hide it until the nightstand
        if (letter != null && letter.letterPanel != null) letter.letterPanel.SetActive(false);

        if (showTitleScreen)
        {
            titleOpen = true;
            controlAllowed = false;
            santa.canMove = false;
            GameCursor.SetUI(true);
        }
        else
        {
            GameCursor.SetUI(false);
            santa.canMove = true;
            Greet();
        }
    }

    private void Greet()
    {
        HeadSay("Welcome back, Santa! We need " + presentsToWrap + " presents wrapped for Whoville!");
        Say("Grab a toy from the TOY BIN, then press E at the WRAPPING TABLE!", 6f);
    }

    private void Teleport(Vector3 p, Quaternion r)
    {
        if (cc != null) cc.enabled = false;
        santa.transform.SetPositionAndRotation(p, r);
        if (cc != null) cc.enabled = true;
    }

    private IEnumerator BeginGame()
    {
        if (busy || !titleOpen) yield break;
        busy = true;

        yield return Fade(1f, 0.6f);

        titleOpen = false;
        GameCursor.SetUI(false);
        controlAllowed = true;
        busy = false;

        yield return Fade(0f, 0.9f);
        Greet();
    }

    // ------------------------------------------------------------ update

    private void Update()
    {
        if (santa == null) return;

        if (titleOpen && !busy)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
                StartCoroutine(BeginGame());

            if (Input.GetKeyDown(KeyCode.Alpha1)) difficulty = 0;
            if (Input.GetKeyDown(KeyCode.Alpha2)) difficulty = 1;
            if (Input.GetKeyDown(KeyCode.Alpha3)) difficulty = 2;
        }

        if (objective < 5) santa.canMove = controlAllowed && !GameCursor.UIOpen;

        if (wrapProgress > 0f && carrying)
        {
            wrapProgress = Mathf.Max(0f, wrapProgress - decayPerSecond * Time.deltaTime);
        }

        if (objective == 3 && letterOpened && GameManager.Instance != null &&
            GameManager.Instance.currentStage == GameManager.GameStage.WalkingToSled)
        {
            objective = 4;
            Say("Now head out the front door!", 5f);
        }

        if (objective == 4 && !busy)
        {
            Vector3 flat = santa.transform.position - (O + exitPoint);
            flat.y = 0f;
            if (flat.magnitude < 1.8f) StartCoroutine(LeaveHouse());
        }

        UpdateElves();

        if (fireLight != null)
        {
            fireLight.intensity = 2.2f + Mathf.Sin(Time.time * 11f) * 0.4f + Mathf.Sin(Time.time * 23f) * 0.2f;
        }
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        if (titleOpen)
        {
            orbit += 7f * Time.deltaTime;
            float a = orbit * Mathf.Deg2Rad;
            Vector3 center = O + new Vector3(4f, 3f, 0f);
            Vector3 p = center + new Vector3(Mathf.Cos(a) * 38f, 10f + Mathf.Sin(a * 0.5f) * 3f, Mathf.Sin(a) * 30f);
            cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(center - p));
            return;
        }

        if (!camOverride) return;
        cam.transform.SetPositionAndRotation(camPos, camRot);
    }

    // ------------------------------------------------------------ interactions

    private void TakeToy()
    {
        if (wrapped >= presentsToWrap) { Say("All the presents are done!", 2f); return; }
        if (carrying) { Say("You already have a " + toyName + "! Take it to the WRAPPING TABLE.", 3f); return; }

        carrying = true;
        toyName = Toys[Random.Range(0, Toys.Length)];
        src.PlayOneShot(tapClip, 0.8f);
        Say("You picked up a " + toyName + "!  Now go to the WRAPPING TABLE.", 4f);
    }

    private void WrapTap()
    {
        if (wrapped >= presentsToWrap) return;
        if (!carrying) { Say("Grab a toy from the TOY BIN first!", 3f); return; }

        wrapProgress += tapAmount;
        src.PlayOneShot(tapClip, 0.7f);

        if (wrapProgress >= 1f)
        {
            wrapped++;
            carrying = false;
            wrapProgress = 0f;
            SpawnPresent(wrapped - 1);
            src.PlayOneShot(chimeClip, 0.8f);

            if (wrapped >= presentsToWrap)
            {
                objective = 1;
                HeadSay("That's all " + presentsToWrap + "! Wonderful, Santa! Go home and get some sleep!");
                Say("All presents wrapped!  Head out the door to your HOUSE and go to bed.", 7f);
            }
            else
            {
                HeadSay(ElfLines[Random.Range(0, ElfLines.Length)]);
                Say("Present wrapped!  " + wrapped + "/" + presentsToWrap, 2f);
            }
        }
    }

    private void UseBed()
    {
        if (busy) return;

        if (objective != 1)
        {
            if (objective == 0) Say("Not yet! Finish wrapping the presents first (" + wrapped + "/" + presentsToWrap + ").", 3f);
            return;
        }

        StartCoroutine(SleepCutscene());
    }

    private void ReadLetter()
    {
        if (objective != 3 || letterOpened) return;

        letterOpened = true;

        if (letter != null)
        {
            letter.enabled = true;          // shows the letter and sets everything up
        }
        else if (GameManager.Instance != null)
        {
            GameManager.Instance.StartWalkingToSled();
        }
    }

    private void ReadList()
    {
        if (readingList || busy || titleOpen) return;
        StartCoroutine(ReadListRoutine());
    }

    private IEnumerator ReadListRoutine()
    {
        readingList = true;

        foreach (string line in ListLines)
        {
            if (busy) break;
            subtitle = line;
            yield return new WaitForSeconds(4f);
        }

        if (!busy) subtitle = "";
        readingList = false;
    }

    // ------------------------------------------------------------ cutscenes

    private IEnumerator SleepCutscene()
    {
        busy = true;
        controlAllowed = false;
        objective = 2;

        yield return Fade(1f, 0.9f);

        // Santa ends up beside the bed
        Teleport(O + new Vector3(31f, 1.2f, -3.2f), Quaternion.Euler(0f, 90f, 0f));

        cinema = true;
        subtitle = "Zzz...  Zzz...  Zzz...";

        Vector3 bedCam = O + new Vector3(34.4f, 1.15f, -5f);
        Vector3 nightstand = O + new Vector3(36.8f, 1.3f, -2.6f);
        camOverride = true;
        camPos = bedCam;
        camRot = Quaternion.Euler(-82f, 90f, 0f);

        yield return new WaitForSeconds(2.8f);

        src.PlayOneShot(thudClip, 1f);
        subtitle = "*THUMP!*";
        yield return new WaitForSeconds(0.8f);

        // Wake up: fade in and sit up
        StartCoroutine(Fade(0f, 1.3f));
        subtitle = "Santa wakes up... A strange glow is coming from the nightstand.";

        Quaternion start = camRot;
        Quaternion end = Quaternion.LookRotation((nightstand - (bedCam + Vector3.up * 0.7f)).normalized);
        float t = 0f;

        while (t < 4f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 4f);
            float e = k * k * (3f - 2f * k);

            camPos = bedCam + Vector3.up * (0.7f * e) + new Vector3(0f, Mathf.Sin(t * 1.2f) * 0.02f, 0f);
            camRot = Quaternion.Slerp(start, end, e);

            if (dawnLight != null) dawnLight.intensity = 3.5f * e;
            yield return null;
        }

        camOverride = false;
        cinema = false;
        subtitle = "";
        controlAllowed = true;
        objective = 3;
        busy = false;
        Say("Go to the NIGHTSTAND and press E to open the letter.", 6f);
    }

    private IEnumerator LeaveHouse()
    {
        busy = true;
        objective = 5;
        controlAllowed = false;
        santa.canMove = false;

        yield return Fade(1f, 0.9f);

        Teleport(spawnPos, spawnRot);
        if (introRoot != null) introRoot.gameObject.SetActive(false);

        santa.canMove = true;
        yield return new WaitForSeconds(0.4f);
        yield return Fade(0f, 1f);

        controlAllowed = true;
        Say("Hop in your sled and drive up the mountain!", 5f);

        float[] mins = { minutesEasy, minutesNormal, minutesHard };
        ChristmasEveTimer.StartIt(mins[Mathf.Clamp(difficulty, 0, 2)]);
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

    // ------------------------------------------------------------ elves

    private void UpdateElves()
    {
        Camera cam = Camera.main;

        foreach (Elf e in elves)
        {
            float t = Time.time + e.phase;

            if (e.roamer)
            {
                Vector3 cur = e.root.localPosition;
                Vector3 to = ring[e.ringIndex] - cur;
                to.y = 0f;

                if (to.magnitude < 0.3f)
                {
                    e.ringIndex = (e.ringIndex + e.dir + ring.Length) % ring.Length;
                }
                else
                {
                    Vector3 np = cur + to.normalized * e.speed * Time.deltaTime;
                    np.y = Mathf.Abs(Mathf.Sin(t * 6f)) * 0.06f;
                    e.root.localPosition = np;
                    e.root.localRotation = Quaternion.Slerp(e.root.localRotation, Quaternion.LookRotation(to.normalized), 6f * Time.deltaTime);
                }
            }
            else if (e.arm != null)
            {
                e.arm.localRotation = Quaternion.Euler(Mathf.Sin(t * e.speed) * 50f - 40f, 0f, 0f);
            }

            float dist = (santa.transform.position - e.root.position).magnitude;

            if (e.head && dist < 12f)
            {
                Vector3 look = santa.transform.position - e.root.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                    e.root.rotation = Quaternion.Slerp(e.root.rotation, Quaternion.LookRotation(look.normalized), 4f * Time.deltaTime);
            }

            if (!e.head && dist < 12f && Time.time > e.nextTalk)
            {
                e.nextTalk = Time.time + Random.Range(7f, 14f);
                ShowBubble(e, ElfLines[Random.Range(0, ElfLines.Length)], 3.5f);
            }

            if (e.bubble != null)
            {
                bool on = Time.time < e.bubbleUntil;
                if (e.bubble.gameObject.activeSelf != on) e.bubble.gameObject.SetActive(on);

                if (on && cam != null)
                {
                    Vector3 away = e.bubble.transform.position - cam.transform.position;
                    if (away.sqrMagnitude > 0.01f) e.bubble.transform.rotation = Quaternion.LookRotation(away);
                }
            }
        }
    }

    private void ShowBubble(Elf e, string text, float seconds)
    {
        if (e == null || e.bubble == null) return;
        e.bubble.text = text;
        e.bubbleUntil = Time.time + seconds;
    }

    private void HeadSay(string text)
    {
        ShowBubble(headElf, text, 5f);
        Say("Jingles the Elf: " + text, 5f);
    }

    private Elf MakeElf(Vector3 lp, Color suit, Color hat, bool roamer, float yaw, bool head, float swingSpeed)
    {
        GameObject r = new GameObject(head ? "HeadElf" : "Elf");
        r.transform.SetParent(introRoot, false);
        r.transform.localPosition = lp;
        r.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        r.transform.localScale = Vector3.one * 0.55f;
        Transform t = r.transform;

        Material mSuit = Mat(suit);
        Material mHat = Mat(hat);
        Material skin = Mat(new Color(1f, 0.82f, 0.7f));
        Material dark = Mat(new Color(0.1f, 0.07f, 0.05f));
        Material white = Mat(Color.white);

        Prim(PrimitiveType.Capsule, t, new Vector3(0f, 1f, 0f), new Vector3(0.75f, 0.6f, 0.75f), mSuit);
        Prim(PrimitiveType.Cylinder, t, new Vector3(0f, 0.95f, 0f), new Vector3(0.78f, 0.05f, 0.78f), dark);
        Prim(PrimitiveType.Sphere, t, new Vector3(0f, 1.95f, 0f), Vector3.one * 0.7f, skin);
        Cone(t, new Vector3(0f, 2.2f, 0f), 0.65f, 0.9f, mHat);
        Prim(PrimitiveType.Sphere, t, new Vector3(0f, 3.1f, 0f), Vector3.one * 0.22f, white);

        for (int s = -1; s <= 1; s += 2)
        {
            Prim(PrimitiveType.Sphere, t, new Vector3(s * 0.38f, 1.95f, 0f), new Vector3(0.12f, 0.28f, 0.12f), skin);
            Prim(PrimitiveType.Sphere, t, new Vector3(s * 0.14f, 2.0f, 0.32f), Vector3.one * 0.08f, dark);
            Prim(PrimitiveType.Sphere, t, new Vector3(s * 0.2f, 0.2f, 0.1f), new Vector3(0.28f, 0.2f, 0.4f), dark);
        }
        Prim(PrimitiveType.Cube, t, new Vector3(0f, 1.82f, 0.33f), new Vector3(0.18f, 0.03f, 0.03f), dark);

        Elf e = new Elf();
        e.root = t;
        e.roamer = roamer;
        e.head = head;
        e.phase = Random.Range(0f, 6f);
        e.speed = roamer ? 1.5f : swingSpeed;
        e.nextTalk = Time.time + Random.Range(3f, 9f);

        for (int s = -1; s <= 1; s += 2)
        {
            GameObject pivot = new GameObject("ArmPivot");
            pivot.transform.SetParent(t, false);
            pivot.transform.localPosition = new Vector3(s * 0.45f, 1.45f, 0f);
            Prim(PrimitiveType.Capsule, pivot.transform, new Vector3(0f, -0.3f, 0f), new Vector3(0.18f, 0.3f, 0.18f), mSuit);
            Prim(PrimitiveType.Sphere, pivot.transform, new Vector3(0f, -0.62f, 0f), Vector3.one * 0.16f, skin);

            if (s == 1) e.arm = pivot.transform;
            if (roamer) pivot.transform.localRotation = Quaternion.Euler(-70f, 0f, 0f);
        }

        if (roamer)
        {
            Prim(PrimitiveType.Cube, t, new Vector3(0f, 1.2f, 0.65f), new Vector3(0.6f, 0.5f, 0.5f), Mat(Color.HSVToRGB(Random.value, 0.7f, 0.9f)));
        }

        e.bubble = MakeText(t, new Vector3(0f, 4.3f, 0f), "", 4.5f, new Color(1f, 0.95f, 0.5f));
        e.bubble.gameObject.SetActive(false);

        elves.Add(e);
        return e;
    }

    // ------------------------------------------------------------ build the world

    private void BuildWorld()
    {
        lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");
        coneMesh = MakeConeMesh();

        introRoot = new GameObject("IntroWorld").transform;
        introRoot.position = O;
        Transform r = introRoot;

        Material snow = Mat(new Color(0.95f, 0.97f, 1f));
        Material wood = Mat(new Color(0.5f, 0.33f, 0.18f));
        Material darkWood = Mat(new Color(0.3f, 0.19f, 0.1f));
        Material wallW = Mat(new Color(0.85f, 0.25f, 0.22f));
        Material wallH = Mat(new Color(0.9f, 0.82f, 0.62f));
        Material roofM = Mat(new Color(0.55f, 0.1f, 0.12f));
        Material red = Mat(new Color(0.85f, 0.1f, 0.12f));
        Material white = Mat(Color.white);
        Material green = Mat(new Color(0.1f, 0.45f, 0.2f));
        Material gold = Mat(new Color(0.95f, 0.75f, 0.2f), 1f);
        Material glass = Mat(new Color(1f, 0.85f, 0.45f), 1.8f);
        Material path = Mat(new Color(0.7f, 0.72f, 0.78f));

        // Ground and invisible edge walls
        Box(r, new Vector3(0f, -1f, 0f), new Vector3(140f, 2f, 100f), snow, true);
        Fence(r, new Vector3(-70f, 5f, 0f), new Vector3(1f, 10f, 100f));
        Fence(r, new Vector3(70f, 5f, 0f), new Vector3(1f, 10f, 100f));
        Fence(r, new Vector3(0f, 5f, -50f), new Vector3(140f, 10f, 1f));
        Fence(r, new Vector3(0f, 5f, 50f), new Vector3(140f, 10f, 1f));

        // Path between the buildings
        Box(r, new Vector3(7.5f, 0.02f, 0f), new Vector3(33f, 0.04f, 4f), path, false);

        // ===== WORKSHOP shell (x -32..-8, z -9..9)
        Box(r, new Vector3(-20f, 0.05f, 0f), new Vector3(24f, 0.1f, 18f), wood, true);
        Box(r, new Vector3(-20f, 3.5f, 9f), new Vector3(24f, 7f, 0.5f), wallW, true);
        Box(r, new Vector3(-20f, 3.5f, -9f), new Vector3(24f, 7f, 0.5f), wallW, true);
        Box(r, new Vector3(-32f, 3.5f, 0f), new Vector3(0.5f, 7f, 18f), wallW, true);
        Box(r, new Vector3(-8f, 3.5f, 5.5f), new Vector3(0.5f, 7f, 7f), wallW, true);
        Box(r, new Vector3(-8f, 3.5f, -5.5f), new Vector3(0.5f, 7f, 7f), wallW, true);
        Box(r, new Vector3(-8f, 5.3f, 0f), new Vector3(0.5f, 3.4f, 4f), wallW, true);
        Box(r, new Vector3(-20f, 7.25f, 0f), new Vector3(25f, 0.5f, 19.5f), roofM, true);
        Box(r, new Vector3(-20f, 7.65f, 0f), new Vector3(25.4f, 0.3f, 19.9f), white, false);
        Box(r, new Vector3(-8f, 3.7f, 0f), new Vector3(0.7f, 0.25f, 4.6f), gold, false);

        for (int i = 0; i < 4; i++)
        {
            float x = -28f + i * 6f;
            Box(r, new Vector3(x, 3.8f, 8.72f), new Vector3(2.2f, 1.6f, 0.1f), glass, false);
            Box(r, new Vector3(x, 3.8f, -8.72f), new Vector3(2.2f, 1.6f, 0.1f), glass, false);
        }

        Box(r, new Vector3(-26f, 9f, 5f), new Vector3(1.6f, 3f, 1.6f), Mat(new Color(0.55f, 0.3f, 0.25f)), false);
        Box(r, new Vector3(-26f, 10.7f, 5f), new Vector3(2f, 0.4f, 2f), white, false);

        MakeText(r, new Vector3(-7.4f, 6.1f, 0f), "SANTA'S WORKSHOP", 14f, Color.white).transform.rotation = Quaternion.LookRotation(Vector3.left);

        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 7; i++)
                Prim(PrimitiveType.Cylinder, r, new Vector3(-7.4f, 0.35f + i * 0.5f, s * 2.5f), new Vector3(0.45f, 0.26f, 0.45f), i % 2 == 0 ? red : white);

        AddLight(r, new Vector3(-20f, 6f, -4f), new Color(1f, 0.85f, 0.6f), 22f, 2.2f);
        AddLight(r, new Vector3(-20f, 6f, 4f), new Color(1f, 0.85f, 0.6f), 22f, 2.2f);
        AddLight(r, new Vector3(-28f, 5f, 0f), new Color(1f, 0.8f, 0.55f), 16f, 1.8f);

        // ===== Workshop furniture
        Material tableM = Mat(new Color(0.65f, 0.45f, 0.25f));

        GameObject table = Box(r, new Vector3(-20f, 0.55f, 0f), new Vector3(4f, 1.1f, 2f), tableM, true);
        table.name = "WrappingTable";
        Box(r, new Vector3(-20f, 1.15f, 0f), new Vector3(4.1f, 0.1f, 2.1f), Mat(new Color(0.9f, 0.85f, 0.7f)), false);
        Prim(PrimitiveType.Cylinder, r, new Vector3(-19f, 1.45f, 0.4f), new Vector3(0.3f, 0.5f, 0.3f), Mat(new Color(0.2f, 0.5f, 0.9f))).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Prim(PrimitiveType.Sphere, r, new Vector3(-21f, 1.3f, -0.3f), Vector3.one * 0.35f, red);
        Prim(PrimitiveType.Cube, r, new Vector3(-20.2f, 1.25f, 0.2f), new Vector3(0.9f, 0.1f, 0.7f), Mat(new Color(0.2f, 0.7f, 0.35f)));
        MakeInteractable(table, WrapTap);
        MakeText(r, new Vector3(-20f, 2.6f, 0f), "WRAPPING TABLE", 4f, Color.white).transform.rotation = Quaternion.LookRotation(Vector3.back);

        GameObject bin = Box(r, new Vector3(-29f, 0.6f, -6f), new Vector3(2.4f, 1.2f, 2.4f), wood, true);
        bin.name = "ToyBin";
        for (int i = 0; i < 9; i++)
        {
            Color tc = Color.HSVToRGB(Random.value, 0.8f, 1f);
            Prim(i % 2 == 0 ? PrimitiveType.Sphere : PrimitiveType.Cube, r,
                 new Vector3(-29.8f + (i % 3) * 0.8f, 1.35f, -6.8f + (i / 3) * 0.8f), Vector3.one * 0.5f, Mat(tc));
        }
        MakeInteractable(bin, TakeToy);
        MakeText(r, new Vector3(-29f, 2.8f, -6f), "TOY BIN", 4f, Color.white).transform.rotation = Quaternion.LookRotation(Vector3.right);

        Box(r, new Vector3(-30.9f, 1f, 0f), new Vector3(1.2f, 0.15f, 16.5f), darkWood, false);
        for (int i = 0; i < 4; i++)
            Box(r, new Vector3(-30.9f, 0.5f, -7f + i * 4.7f), new Vector3(1f, 1f, 0.2f), darkWood, false);
        MakeText(r, new Vector3(-30.6f, 3.2f, 0f), "READY PRESENTS", 5f, new Color(1f, 0.9f, 0.4f)).transform.rotation = Quaternion.LookRotation(Vector3.left);

        // Benches with working elves
        Vector3[] benchPos = { new Vector3(-26f, 0f, 8.2f), new Vector3(-16f, 0f, 8.2f), new Vector3(-24f, 0f, -8.2f), new Vector3(-14f, 0f, -8.2f) };
        float[] benchYaw = { 180f, 180f, 0f, 0f };
        float[] benchOff = { -1.3f, -1.3f, 1.3f, 1.3f };

        for (int i = 0; i < 4; i++)
        {
            Box(r, benchPos[i] + new Vector3(0f, 0.5f, 0f), new Vector3(3.2f, 1f, 1.2f), wood, true);
            Box(r, benchPos[i] + new Vector3(0f, 1.05f, 0f), new Vector3(3.3f, 0.1f, 1.3f), darkWood, false);
            Prim(PrimitiveType.Cube, r, benchPos[i] + new Vector3(-0.8f, 1.3f, 0f), new Vector3(0.5f, 0.4f, 0.5f), Mat(Color.HSVToRGB(i * 0.25f, 0.7f, 0.9f)));
            Prim(PrimitiveType.Sphere, r, benchPos[i] + new Vector3(0.7f, 1.3f, 0f), Vector3.one * 0.4f, Mat(Color.HSVToRGB(i * 0.25f + 0.5f, 0.7f, 0.9f)));

            MakeElf(benchPos[i] + new Vector3(0f, 0f, benchOff[i]),
                    i % 2 == 0 ? new Color(0.1f, 0.6f, 0.25f) : new Color(0.85f, 0.15f, 0.15f),
                    i % 2 == 0 ? new Color(0.85f, 0.15f, 0.15f) : new Color(0.1f, 0.6f, 0.25f),
                    false, benchYaw[i], false, 6f + i * 2f);
        }

        for (int i = 0; i < 3; i++)
        {
            Elf e = MakeElf(ring[(i * 2) % ring.Length], i % 2 == 0 ? new Color(0.1f, 0.6f, 0.25f) : new Color(0.2f, 0.4f, 0.9f),
                            new Color(0.85f, 0.15f, 0.15f), true, 0f, false, 0f);
            e.ringIndex = (i * 2 + 1) % ring.Length;
            e.dir = i % 2 == 0 ? 1 : -1;
        }

        headElf = MakeElf(new Vector3(-11f, 0f, -3.2f), new Color(0.85f, 0.15f, 0.15f), new Color(0.95f, 0.75f, 0.2f), false, 90f, true, 0f);

        // Workshop tree and rug
        MakeTree(r, new Vector3(-30f, 0f, 7f), 5f);
        Prim(PrimitiveType.Cylinder, r, new Vector3(-20f, 0.12f, 0f), new Vector3(8f, 0.02f, 7f), Mat(new Color(0.55f, 0.1f, 0.15f)));

        // ===== SANTA'S HOUSE (x 23..39, z -7..7)
        Box(r, new Vector3(31f, 0.05f, 0f), new Vector3(16f, 0.1f, 14f), wood, true);
        Box(r, new Vector3(31f, 2.5f, 7f), new Vector3(16f, 5f, 0.5f), wallH, true);
        Box(r, new Vector3(31f, 2.5f, -7f), new Vector3(16f, 5f, 0.5f), wallH, true);
        Box(r, new Vector3(39f, 2.5f, 0f), new Vector3(0.5f, 5f, 14f), wallH, true);
        Box(r, new Vector3(23f, 2.5f, 4.1f), new Vector3(0.5f, 5f, 5.8f), wallH, true);
        Box(r, new Vector3(23f, 2.5f, -4.1f), new Vector3(0.5f, 5f, 5.8f), wallH, true);
        Box(r, new Vector3(23f, 4.1f, 0f), new Vector3(0.5f, 1.8f, 2.4f), wallH, true);
        Box(r, new Vector3(31f, 5.25f, 0f), new Vector3(17f, 0.5f, 15f), roofM, true);
        Box(r, new Vector3(31f, 5.65f, 0f), new Vector3(17.4f, 0.3f, 15.4f), white, false);
        Box(r, new Vector3(35f, 7f, 3f), new Vector3(1.6f, 3f, 1.6f), Mat(new Color(0.55f, 0.3f, 0.25f)), false);
        Box(r, new Vector3(35f, 8.6f, 3f), new Vector3(2f, 0.4f, 2f), white, false);

        MakeText(r, new Vector3(22.4f, 4.6f, 0f), "SANTA'S HOUSE", 8f, Color.white).transform.rotation = Quaternion.LookRotation(Vector3.right);

        Box(r, new Vector3(31f, 3f, 6.72f), new Vector3(2.4f, 1.6f, 0.1f), glass, false);
        Box(r, new Vector3(28f, 3f, -6.72f), new Vector3(2.4f, 1.6f, 0.1f), glass, false);

        // Naughty or Nice list on the back wall
        BuildNaughtyNiceList(r);

        AddLight(r, new Vector3(30f, 4.3f, 0f), new Color(1f, 0.85f, 0.6f), 18f, 2f);
        dawnLight = AddLight(r, new Vector3(32f, 3f, -6f), new Color(1f, 0.6f, 0.3f), 14f, 0f);

        // Fireplace
        Box(r, new Vector3(38.3f, 1.2f, 0f), new Vector3(1.4f, 2.4f, 3.4f), Mat(new Color(0.45f, 0.4f, 0.4f)), true);
        Prim(PrimitiveType.Sphere, r, new Vector3(37.5f, 0.6f, 0f), new Vector3(0.7f, 0.9f, 1.2f), Mat(new Color(1f, 0.5f, 0.1f), 3f));
        fireLight = AddLight(r, new Vector3(37f, 1f, 0f), new Color(1f, 0.55f, 0.2f), 14f, 2.2f);
        for (int i = 0; i < 3; i++)
            Prim(PrimitiveType.Cylinder, r, new Vector3(37.4f, 2.1f, -1f + i * 1f), new Vector3(0.18f, 0.25f, 0.18f), i % 2 == 0 ? red : green);

        // Rug, tree, wardrobe
        Prim(PrimitiveType.Cylinder, r, new Vector3(31f, 0.12f, 1f), new Vector3(7f, 0.02f, 6f), Mat(new Color(0.1f, 0.4f, 0.25f)));
        MakeTree(r, new Vector3(36f, 0f, 5.2f), 4.2f);
        Box(r, new Vector3(25f, 1.4f, 6.2f), new Vector3(2.4f, 2.8f, 1.2f), darkWood, true);

        // Bed
        GameObject bed = Box(r, new Vector3(33.5f, 0.45f, -5f), new Vector3(4.6f, 0.9f, 2.6f), darkWood, true);
        bed.name = "SantaBed";
        Box(r, new Vector3(33.7f, 1f, -5f), new Vector3(4.2f, 0.3f, 2.4f), Mat(new Color(0.85f, 0.15f, 0.2f)), false);
        Box(r, new Vector3(35.4f, 1.3f, -5f), new Vector3(1f, 0.3f, 1.6f), white, false);
        Box(r, new Vector3(36f, 1.3f, -5f), new Vector3(0.2f, 2.2f, 2.6f), darkWood, false);
        MakeInteractable(bed, UseBed);

        // Nightstand and the letter
        GameObject ns = Box(r, new Vector3(36.8f, 0.5f, -2.6f), new Vector3(1.4f, 1f, 1.2f), wood, true);
        ns.name = "Nightstand";
        Prim(PrimitiveType.Cylinder, r, new Vector3(36.8f, 1.2f, -2.9f), new Vector3(0.15f, 0.2f, 0.15f), gold);
        Prim(PrimitiveType.Sphere, r, new Vector3(36.8f, 1.55f, -2.9f), Vector3.one * 0.35f, glass);
        GameObject letterObj = Prim(PrimitiveType.Cube, r, new Vector3(36.7f, 1.06f, -2.35f), new Vector3(0.6f, 0.02f, 0.4f), Mat(new Color(1f, 0.97f, 0.85f), 1.5f));
        letterObj.transform.localRotation = Quaternion.Euler(0f, 20f, 0f);
        Prim(PrimitiveType.Sphere, r, new Vector3(36.7f, 1.1f, -2.35f), Vector3.one * 0.14f, Mat(new Color(0.9f, 0.1f, 0.1f), 2f));
        AddLight(r, new Vector3(36.6f, 1.8f, -2.4f), new Color(1f, 0.9f, 0.6f), 5f, 1.2f);
        MakeInteractable(ns, ReadLetter);

        exitPoint = new Vector3(22.6f, 0f, 0f);

        // ===== Outdoors: lamp posts, trees, snowmen
        for (int i = 0; i < 6; i++)
        {
            float x = -5f + i * 5.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                Prim(PrimitiveType.Cylinder, r, new Vector3(x, 1.5f, s * 3f), new Vector3(0.12f, 1.5f, 0.12f), Mat(new Color(0.15f, 0.15f, 0.18f)));
                Prim(PrimitiveType.Sphere, r, new Vector3(x, 3.1f, s * 3f), Vector3.one * 0.5f, Mat(new Color(1f, 0.85f, 0.45f), 2.2f));
            }
            if (i % 2 == 0) AddLight(r, new Vector3(x, 3.2f, 0f), new Color(1f, 0.85f, 0.5f), 12f, 1.5f);
        }

        for (int i = 0; i < 16; i++)
        {
            float a = i * 0.9f;
            Vector3 p = new Vector3(Mathf.Cos(a) * (20f + (i % 4) * 7f), 0f, Mathf.Sin(a) * 14f + (i % 2 == 0 ? 17f : -17f));
            if (p.x > -34f && p.x < 41f && Mathf.Abs(p.z) < 11f) continue;
            MakeTree(r, p, 4f + (i % 3));
        }

        for (int i = 0; i < 2; i++)
        {
            Vector3 p = new Vector3(8f + i * 8f, 0f, 6f - i * 12f);
            Prim(PrimitiveType.Sphere, r, p + new Vector3(0f, 0.7f, 0f), Vector3.one * 1.5f, white);
            Prim(PrimitiveType.Sphere, r, p + new Vector3(0f, 1.8f, 0f), Vector3.one * 1.1f, white);
            Prim(PrimitiveType.Sphere, r, p + new Vector3(0f, 2.7f, 0f), Vector3.one * 0.8f, white);
            Prim(PrimitiveType.Sphere, r, p + new Vector3(0f, 2.75f, 0.35f), Vector3.one * 0.12f, Mat(new Color(1f, 0.5f, 0.1f)));
            Prim(PrimitiveType.Cylinder, r, p + new Vector3(0f, 3.15f, 0f), new Vector3(0.7f, 0.25f, 0.7f), Mat(new Color(0.1f, 0.1f, 0.12f)));
        }

        MakeText(r, new Vector3(7f, 2.2f, -3.4f), "SANTA'S HOUSE  >>", 4f, Color.white).transform.rotation = Quaternion.LookRotation(Vector3.right);

        BuildSnow(r);
    }

    // ------------------------------------------------------------ falling snow

    private void BuildSnow(Transform r)
    {
        GameObject g = new GameObject("IntroSnow");
        g.transform.SetParent(r, false);
        g.transform.localPosition = new Vector3(4f, 24f, 0f);

        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop();

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = 11f;
        main.startSpeed = 0f;
        main.startSize = 0.16f;
        main.startColor = new Color(1f, 1f, 1f, 0.9f);
        main.maxParticles = 5000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 320f;

        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(110f, 1f, 80f);

        ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0f);
        vel.y = new ParticleSystem.MinMaxCurve(-2.2f);
        vel.z = new ParticleSystem.MinMaxCurve(0f);

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.5f;
        noise.frequency = 0.3f;

        ParticleSystemRenderer pr = g.GetComponent<ParticleSystemRenderer>();
        Shader sp = Shader.Find("Sprites/Default");
        if (sp != null && pr != null) pr.material = new Material(sp);

        ps.Play();
    }

    // ------------------------------------------------------------ naughty or nice list

    private void BuildNaughtyNiceList(Transform r)
    {
        float cx = 31.2f, cy = 2.9f;

        // frame + parchment board (covers the back window)
        Box(r, new Vector3(cx, cy, 6.66f), new Vector3(8.8f, 3.6f, 0.12f), Mat(new Color(0.3f, 0.19f, 0.1f)), false);

        GameObject board = Box(r, new Vector3(cx, cy, 6.6f), new Vector3(8.4f, 3.2f, 0.1f), Mat(new Color(0.96f, 0.91f, 0.76f)), true);
        board.name = "NaughtyNiceList";
        MakeInteractable(board, ReadList);

        // colored halves
        Box(r, new Vector3(cx - 2.1f, cy - 0.2f, 6.54f), new Vector3(4.0f, 2.5f, 0.02f), Mat(new Color(0.8f, 0.93f, 0.8f)), false);
        Box(r, new Vector3(cx + 2.1f, cy - 0.2f, 6.54f), new Vector3(4.0f, 2.5f, 0.02f), Mat(new Color(0.96f, 0.8f, 0.8f)), false);

        // title
        TextMeshPro title = MakeText(r, new Vector3(cx, cy + 1.3f, 6.5f), "NAUGHTY OR NICE LIST", 3.2f, new Color(0.55f, 0.08f, 0.1f));
        title.rectTransform.sizeDelta = new Vector2(8f, 0.8f);

        string nice =
            "<b><color=#1B7A2E>NICE</color></b>\n" +
            "Knoblach\nLaurie\nO Grady\nQuay\nMazzia\nVigil\nMs Laurence\nMs White\nTeagan\nCocks";

        string naughty =
            "<b><color=#B3141C>NAUGHTY</color></b>\n" +
            "<b>Andrew Thompson</b>\n<size=75%>Reason: Stealing Donovan's chicken nuggets</size>\n" +
            "<b>Klebs</b>\n<size=75%>Reason: Handwritten essays</size>\n" +
            "<b>Gallegos</b>\n<size=75%>Reason: Math teacher + failing kids in geometry</size>";

        MakeColumn(r, new Vector3(cx - 2.1f, 2.7f, 6.5f), nice);
        MakeColumn(r, new Vector3(cx + 2.1f, 2.7f, 6.5f), naughty);

        TextMeshPro hint = MakeText(r, new Vector3(cx, 0.85f, 6.4f), "[E]  READ THE LIST", 2.2f, new Color(1f, 0.9f, 0.4f));
        hint.rectTransform.sizeDelta = new Vector2(8f, 0.6f);

        AddLight(r, new Vector3(cx, 3.8f, 5.0f), new Color(1f, 0.95f, 0.8f), 7f, 1.3f);
    }

    private void MakeColumn(Transform r, Vector3 lp, string text)
    {
        TextMeshPro t = MakeText(r, lp, text, 1.7f, new Color(0.15f, 0.1f, 0.08f));
        t.richText = true;
        t.fontStyle = FontStyles.Normal;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.alignment = TextAlignmentOptions.TopLeft;
        t.rectTransform.sizeDelta = new Vector2(3.6f, 2.3f);
    }

    private void SpawnPresent(int i)
    {
        Color c = Color.HSVToRGB(Random.value, 0.8f, 0.95f);
        Vector3 p = new Vector3(-30.9f, 1.5f, -7.2f + i * 1.6f);

        GameObject box = Box(introRoot, p, new Vector3(0.9f, 0.8f, 0.9f), Mat(c), false);
        Box(box.transform, Vector3.zero, new Vector3(0.2f, 1.04f, 1.04f), Mat(Color.white), false);
        Box(box.transform, Vector3.zero, new Vector3(1.04f, 1.04f, 0.2f), Mat(Color.white), false);
        Prim(PrimitiveType.Sphere, box.transform, new Vector3(0f, 0.6f, 0f), Vector3.one * 0.3f, Mat(Color.white));
    }

    private void MakeTree(Transform parent, Vector3 pos, float h)
    {
        Prim(PrimitiveType.Cylinder, parent, pos + new Vector3(0f, h * 0.1f, 0f), new Vector3(h * 0.12f, h * 0.1f, h * 0.12f), Mat(new Color(0.35f, 0.2f, 0.1f)));
        Material green = Mat(new Color(0.1f, 0.45f, 0.2f));

        for (int i = 0; i < 3; i++)
        {
            float w = h * (0.55f - i * 0.13f);
            Cone(parent, pos + new Vector3(0f, h * (0.18f + i * 0.25f), 0f), w, h * 0.42f, green);
        }

        Prim(PrimitiveType.Sphere, parent, pos + new Vector3(0f, h * 0.98f, 0f), Vector3.one * h * 0.08f, Mat(new Color(1f, 0.9f, 0.3f), 2f));

        for (int i = 0; i < 6; i++)
        {
            float a = i * 1.1f;
            float y = h * (0.25f + (i % 3) * 0.2f);
            float rr = h * (0.2f - (i % 3) * 0.05f);
            Prim(PrimitiveType.Sphere, parent, pos + new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr), Vector3.one * h * 0.05f,
                 Mat(Color.HSVToRGB(i * 0.17f, 0.8f, 1f), 1.2f));
        }
    }

    // ------------------------------------------------------------ small helpers

    private void MakeInteractable(GameObject go, System.Action a)
    {
        IntroInteractable ii = go.AddComponent<IntroInteractable>();
        ii.onInteract = a;
    }

    private Light AddLight(Transform parent, Vector3 lp, Color c, float range, float intensity)
    {
        GameObject g = new GameObject("IntroLight");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        Light l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.range = range;
        l.intensity = intensity;
        return l;
    }

    private void Fence(Transform parent, Vector3 lp, Vector3 size)
    {
        GameObject g = new GameObject("EdgeWall");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        BoxCollider bc = g.AddComponent<BoxCollider>();
        bc.size = size;
    }

    private TextMeshPro MakeText(Transform parent, Vector3 lp, string s, float size, Color c)
    {
        GameObject g = new GameObject("Text");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;

        TextMeshPro t = g.AddComponent<TextMeshPro>();
        t.text = s;
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = c;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(30f, 6f);
        return t;
    }

    private Material Mat(Color c, float emit = 0f)
    {
        string key = c.r.ToString("F2") + c.g.ToString("F2") + c.b.ToString("F2") + emit;
        Material m;
        if (mats.TryGetValue(key, out m)) return m;

        m = new Material(lit);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.2f);

        if (emit > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emit);
        }

        mats[key] = m;
        return m;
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

    private GameObject Box(Transform parent, Vector3 lp, Vector3 size, Material m, bool collider)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        if (!collider) Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    private GameObject Cone(Transform parent, Vector3 lp, float dia, float height, Material m)
    {
        GameObject g = new GameObject("Cone");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localScale = new Vector3(dia * 2f, height, dia * 2f);
        g.AddComponent<MeshFilter>().sharedMesh = coneMesh;
        g.AddComponent<MeshRenderer>().sharedMaterial = m;
        return g;
    }

    private Mesh MakeConeMesh()
    {
        int n = 14;
        Vector3[] v = new Vector3[n + 2];

        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            v[i] = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
        }

        v[n] = new Vector3(0f, 1f, 0f);   // tip
        v[n + 1] = Vector3.zero;          // base centre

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

    private AudioClip Tone(float f1, float f2, float dur, float noise)
    {
        int sr = 22050;
        int n = (int)(dur * sr);
        float[] d = new float[n];
        System.Random rnd = new System.Random(11);
        float phase = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float f = Mathf.Lerp(f1, f2, t);
            phase += 2f * Mathf.PI * f / sr;

            float s = Mathf.Sin(phase) * (1f - noise) + ((float)rnd.NextDouble() * 2f - 1f) * noise;
            d[i] = s * Mathf.Exp(-t * 6f) * 0.6f;
        }

        AudioClip clip = AudioClip.Create("Tone", n, 1, sr, false);
        clip.SetData(d, 0);
        return clip;
    }

    // ------------------------------------------------------------ screen

    private void Say(string text, float seconds)
    {
        message = text;
        messageUntil = Time.time + seconds;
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

    private void DrawTitle()
    {
        float W = Screen.width, H = Screen.height;

        Box2(new Rect(0, 0, W, H), new Color(0f, 0.02f, 0.1f, 0.3f));
        Box2(new Rect(0, H * 0.07f, W, H * 0.27f), new Color(0f, 0f, 0f, 0.45f));

        Label(new Rect(0, H * 0.09f, W, H * 0.16f), "SANTA  vs  GRINCH", (int)(H * 0.11f), new Color(1f, 0.85f, 0.3f), TextAnchor.MiddleCenter);
        Label(new Rect(0, H * 0.25f, W, H * 0.07f), "A Christmas Eve in Whoville", (int)(H * 0.04f), Color.white, TextAnchor.MiddleCenter);

        GUIStyle b = new GUIStyle(GUI.skin.button);
        b.fontSize = (int)(H * 0.034f);
        b.fontStyle = FontStyle.Bold;

        float bw = Mathf.Min(W * 0.38f, 480f);
        float bh = H * 0.085f;
        float x = (W - bw) / 2f;
        float y = H * 0.42f;

        Color old = GUI.backgroundColor;

        GUI.backgroundColor = new Color(0.35f, 0.95f, 0.4f);
        if (GUI.Button(new Rect(x, y, bw, bh), "PLAY", b) && !busy) StartCoroutine(BeginGame());

        // difficulty row
        string[] names = { "EASY", "NORMAL", "HARD" };
        float gap = 8f;
        float dw = (bw - gap * 2f) / 3f;
        float dy = y + bh + 18f;

        for (int i = 0; i < 3; i++)
        {
            GUI.backgroundColor = (i == difficulty) ? new Color(1f, 0.85f, 0.25f) : new Color(0.55f, 0.55f, 0.6f);
            if (GUI.Button(new Rect(x + i * (dw + gap), dy, dw, bh * 0.8f), names[i], b)) difficulty = i;
        }

        float[] mins = { minutesEasy, minutesNormal, minutesHard };
        Label(new Rect(W * 0.2f, dy + bh * 0.8f + 10f, W * 0.6f, H * 0.12f),
              "Sunrise in " + Mathf.RoundToInt(mins[Mathf.Clamp(difficulty, 0, 2)]) + " minutes. Deliver every present before the Whos wake up!",
              (int)(H * 0.028f), Color.white, TextAnchor.UpperCenter);

        GUI.backgroundColor = new Color(0.9f, 0.4f, 0.4f);
        if (GUI.Button(new Rect(x, H * 0.80f, bw, bh * 0.8f), "QUIT", b))
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        GUI.backgroundColor = old;

        Label(new Rect(0, H * 0.93f, W, H * 0.05f), "ENTER = Play      1 / 2 / 3 = Difficulty", (int)(H * 0.025f),
              new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter);
    }

    private void OnGUI()
    {
        if (titleOpen)
        {
            DrawTitle();
            if (fade > 0.001f) Box2(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, fade));
            return;
        }

        if (cinema)
        {
            float bar = Screen.height * 0.12f;
            Box2(new Rect(0, 0, Screen.width, bar), Color.black);
            Box2(new Rect(0, Screen.height - bar, Screen.width, bar), Color.black);
        }

        if (objective < 5)
        {
            string[] objs =
            {
                "Wrap " + presentsToWrap + " presents  (" + wrapped + "/" + presentsToWrap + ")",
                "Walk to Santa's house and go to bed",
                "Sleeping...",
                "Open the letter on the nightstand",
                "Leave your house"
            };

            Label(new Rect(20, 20, 520, 36), "OBJECTIVE", 18, new Color(1f, 0.85f, 0.3f), TextAnchor.UpperLeft);
            Label(new Rect(20, 44, 560, 60), objs[Mathf.Clamp(objective, 0, 4)], 24, Color.white, TextAnchor.UpperLeft);

            if (objective == 0 && carrying)
            {
                Label(new Rect(20, 100, 560, 36), "Carrying: " + toyName + "  ->  take it to the WRAPPING TABLE", 18,
                      new Color(0.6f, 1f, 0.6f), TextAnchor.UpperLeft);
            }
        }

        if (objective == 0 && carrying && wrapProgress > 0.001f)
        {
            float w = 380f;
            float x = (Screen.width - w) / 2f;
            float y = Screen.height - 110f;

            Box2(new Rect(x - 3, y - 3, w + 6, 28), Color.black);
            Box2(new Rect(x, y, w * Mathf.Clamp01(wrapProgress), 22), new Color(0.95f, 0.3f, 0.3f));
            Label(new Rect(x, y - 36, w, 30), "WRAPPING!  Tap E fast!", 22, Color.white, TextAnchor.MiddleCenter);
        }

        if (Time.time < messageUntil)
        {
            Label(new Rect(Screen.width * 0.15f, Screen.height * 0.14f, Screen.width * 0.7f, 90), message, 28,
                  new Color(1f, 0.95f, 0.6f), TextAnchor.UpperCenter);
        }

        if (subtitle != "")
        {
            Label(new Rect(Screen.width * 0.1f, Screen.height * 0.78f, Screen.width * 0.8f, 80), subtitle, 32,
                  Color.white, TextAnchor.MiddleCenter);
        }

        if (fade > 0.001f)
        {
            Box2(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, fade));
        }
    }
}