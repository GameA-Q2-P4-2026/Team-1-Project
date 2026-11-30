using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// THE BOW BOSS FIGHT (alternate universe only).
// First person, a bow, a dark arena, and a Grinch who will not stop jump scaring you.
// This script creates itself when BurnedWhoville starts the fight - nothing to add to a scene.
[DefaultExecutionOrder(10000)]
public class BowBossFight : MonoBehaviour
{
    public static BowBossFight Instance;
    public static bool Running;

    public static void Begin()
    {
        if (Instance != null)
        {
            return;
        }

        GameObject g = new GameObject("BowBossFight");
        Instance = g.AddComponent<BowBossFight>();
    }

    [Header("Fight numbers")]
    public float grinchMaxHealth = 60f;
    public int playerMaxHealth = 6;
    public float mouseSensitivity = 2.2f;
    public float baseFov = 78f;
    public float garbageSpeed = 17f;
    public float enemyArrowSpeed = 32f;

    // ------------------------------------------------------------ data types

    private class Proj
    {
        public Transform t;
        public Vector3 v;
        public int kind;            // 0 = Santa's arrow, 1 = garbage, 2 = Grinch's arrow
        public float life = 6f;
        public float gravity;
        public float power;
        public Vector3 spin;
        public bool stuck;
        public float stuckTime;
    }

    private class Popup
    {
        public Vector3 pos;
        public string text;
        public float t;
        public Color color;
    }

    private class LensDrop
    {
        public float x, y, size, speed, alpha;
    }

    // ------------------------------------------------------------ state

    private Transform santa;
    private SantaMovement move;
    private CharacterController cc;
    private Camera cam;

    private readonly Vector3 origin = new Vector3(0f, -2200f, 0f);
    private Vector3 returnPos;
    private Quaternion returnRot;

    private float yaw, pitch;
    private bool lookEnabled, shootEnabled, forceLook;
    private Vector3 lookPoint;

    private bool drawing;
    private float charge, cooldown, bowKick;
    private int playerHp;
    private float invuln;
    private bool playerDead;
    private bool showDied;
    private Vector3 lastFeet, playerVel;
    private float bobT;

    private float shake, fovKick, flash, tilt, fadeAlpha;
    private Color flashColor = Color.white;
    private string subText = "", titleText = "";
    private float subUntil, titleUntil;
    private float heartPulse;

    private readonly List<Proj> projs = new List<Proj>();
    private readonly List<Popup> popups = new List<Popup>();
    private readonly List<LensDrop> lens = new List<LensDrop>();
    private float lensRate;
    private static readonly RaycastHit[] rayBuf = new RaycastHit[12];

    private int phase;
    private float nextAttackAt, nextScareAt, meleeCd;
    private float nextAmbient;

    private GameObject hudCanvas;
    private readonly List<AudioSource> dimmed = new List<AudioSource>();
    private readonly List<float> dimmedVol = new List<float>();

    private float endBlackout;      // used by the ending: 1 = black screen

    // ------------------------------------------------------------ flow

    private void Start()
    {
        StartCoroutine(Fight());
    }

    private void FindPlayer()
    {
        move = FindAnyObjectByType<SantaMovement>();

        if (move != null)
        {
            santa = move.transform;
            cc = santa.GetComponent<CharacterController>();
        }

        cam = Camera.main;
    }

    private IEnumerator Fight()
    {
        Running = true;
        FindPlayer();

        if (santa == null || cam == null)
        {
            Debug.LogWarning("BowBossFight: could not find Santa or the main camera.");
            Running = false;
            Instance = null;
            Destroy(gameObject);
            yield break;
        }

        ChristmasEveTimer.Suspended = true;

        returnPos = santa.position;
        returnRot = santa.rotation;

        GameCursor.SetUI(false);

        yield return Fade(1f, 1f);

        hudCanvas = GameObject.Find("HUDCanvas");

        if (hudCanvas != null)
        {
            hudCanvas.SetActive(false);
        }

        DimOtherAudio();
        InitAssets();
        SaveWorld();
        ApplyHorrorWorld();
        BuildArena();
        BuildGrinch();
        BuildBowRig();
        BuildAudioSources();

        playerHp = playerMaxHealth;
        gMaxHp = grinchMaxHealth;
        gHp = gMaxHp;
        gAlive = true;

        foreach (Renderer r in santa.GetComponentsInChildren<Renderer>())
        {
            if (r.enabled)
            {
                hiddenSanta.Add(r);
                r.enabled = false;
            }
        }

        move.canMove = false;
        PlacePlayer();
        lastFeet = Feet();
        worldReady = true;

        yield return null;
        yield return Fade(0f, 1.2f);

        yield return Intro();
        yield return Battle();

        if (!gAlive)
        {
            yield return Ending();
        }
    }

    private readonly List<Renderer> hiddenSanta = new List<Renderer>();
    private bool worldReady;

    private void PlacePlayer()
    {
        Teleport(origin + new Vector3(0f, 0.05f, -17f));
        yaw = 0f;
        pitch = 0f;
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

    private void Title(string text, float seconds)
    {
        titleText = text;
        titleUntil = Time.time + seconds;
    }

    private void Sub(string text, float seconds)
    {
        subText = text;
        subUntil = Time.time + seconds;
    }

    // ------------------------------------------------------------ intro

    private IEnumerator Intro()
    {
        lookEnabled = false;
        shootEnabled = false;
        gVulnerable = false;

        music.clip = cDrone;
        music.loop = true;
        music.volume = 0f;
        music.Play();

        heart.clip = cHeart;
        heart.loop = true;
        heart.volume = 0.3f;
        heart.Play();

        Title("THE GRINCH", 3f);

        float t = 0f;

        while (t < 2f)
        {
            t += Time.deltaTime;
            music.volume = Mathf.Lerp(0f, 0.55f, t / 2f);
            yield return null;
        }

        Sub("...you brought the presents.", 3f);
        yield return new WaitForSeconds(2.6f);

        StartCoroutine(Flicker(3));
        sfx.PlayOneShot(cGrowl, 0.8f);

        float turn = 0f;

        while (turn < 1f)
        {
            turn += Time.deltaTime / 3.5f;
            float e = turn * turn * (3f - 2f * turn);
            grinch.rotation = Quaternion.Euler(0f, Mathf.Lerp(0f, 180f, e), 0f);
            yield return null;
        }

        jawTarget = 1f;
        sfx.PlayOneShot(cScreech, 0.9f);
        flash = 1f;
        flashColor = new Color(1f, 0.1f, 0.05f);
        shake = 1f;
        fovKick = 35f;
        Sub("NOW GIVE THEM BACK.", 2.6f);

        yield return new WaitForSeconds(1.2f);

        jawTarget = 0f;
        lookEnabled = true;
        shootEnabled = true;
        move.canMove = true;
        gVulnerable = true;
        hudOn = true;

        Sub("HOLD LEFT CLICK to draw   -   RELEASE to shoot   -   WASD run   -   SPACE jump", 7f);
    }

    // ------------------------------------------------------------ battle

    private float ScareDelay()
    {
        if (phase == 0) { return Random.Range(16f, 22f); }
        if (phase == 1) { return Random.Range(11f, 16f); }
        return Random.Range(7f, 11f);
    }

    private IEnumerator Battle()
    {
        nextAttackAt = Time.time + 2.5f;
        nextScareAt = Time.time + 14f;
        nextAmbient = Time.time + 6f;
        phase = 0;
        orbitAng = Mathf.PI * 0.5f;
        orbitDir = 1f;

        while (gHp > 0f)
        {
            if (playerDead)
            {
                yield return Retry();
                continue;
            }

            int np = gHp > gMaxHp * 0.66f ? 0 : (gHp > gMaxHp * 0.33f ? 1 : 2);

            if (np != phase)
            {
                phase = np;
                yield return PhaseChange();
            }

            GrinchMove(Time.deltaTime);
            MeleeCheck();
            AmbientHorror();

            if (Time.time >= nextScareAt)
            {
                nextScareAt = Time.time + ScareDelay();
                yield return JumpScare();
                nextAttackAt = Time.time + 1.2f;
            }
            else if (Time.time >= nextAttackAt)
            {
                yield return PickAttack();

                float lo = phase == 0 ? 3f : (phase == 1 ? 2.2f : 1.5f);
                nextAttackAt = Time.time + Random.Range(lo, lo + 1.3f);
            }

            yield return null;
        }

        gAlive = false;
        gVulnerable = false;
    }

    private IEnumerator PhaseChange()
    {
        sfx.PlayOneShot(cScreech, 1f);
        sfx.PlayOneShot(cGrowl, 1f);

        shake = 1.2f;
        fovKick = 30f;
        flash = 0.8f;
        flashColor = new Color(0.9f, 0.05f, 0.05f);

        Title(phase == 1 ? "HE'S ANGRY" : "HE'S FURIOUS", 2.2f);
        Sub(phase == 1 ? "He's throwing everything now..." : "SHOOT HIM! HE'S ALMOST DEAD!", 3f);

        gScale = phase == 1 ? 1.12f : 1.25f;
        RenderSettings.fogColor = phase == 1 ? new Color(0.14f, 0.015f, 0.015f) : new Color(0.22f, 0f, 0f);

        eyeMat.SetColor("_EmissionColor", new Color(1f, 0.15f, 0.05f) * (phase == 1 ? 3f : 5f));

        jawTarget = 1f;
        yield return new WaitForSeconds(0.9f);
        jawTarget = 0f;
    }

    private IEnumerator Retry()
    {
        shootEnabled = false;
        move.canMove = false;
        drawing = false;
        charge = 0f;

        yield return Fade(1f, 0.5f);

        ClearProjectiles();
        showDied = true;
        sfx.PlayOneShot(cThud, 1f);
        yield return new WaitForSeconds(2.2f);

        playerHp = playerMaxHealth;
        playerDead = false;
        invuln = 2f;
        gHp = Mathf.Min(gMaxHp, gHp + gMaxHp * 0.08f);

        PlacePlayer();
        SetLights(true);
        grinch.position = origin + new Vector3(0f, 0f, 16f);
        grinch.rotation = Quaternion.Euler(0f, 180f, 0f);
        gArmLTarget = 0f;
        gArmRTarget = 0f;
        jawTarget = 0f;

        showDied = false;
        yield return Fade(0f, 0.6f);

        move.canMove = true;
        shootEnabled = true;
        nextAttackAt = Time.time + 3f;
        nextScareAt = Time.time + 10f;
    }

    private void ClearProjectiles()
    {
        foreach (Proj p in projs)
        {
            if (p.t != null)
            {
                Destroy(p.t.gameObject);
            }
        }

        projs.Clear();
    }

    private void AmbientHorror()
    {
        if (Time.time < nextAmbient)
        {
            return;
        }

        nextAmbient = Time.time + Random.Range(6f, 12f);

        Vector2 c = Random.insideUnitCircle.normalized * Random.Range(18f, 30f);
        sfx3d.transform.position = origin + new Vector3(c.x, 1.5f, c.y);
        sfx3d.pitch = Random.Range(0.55f, 1.15f);
        sfx3d.PlayOneShot(Random.value < 0.5f ? cScreech : cWhisper, Random.Range(0.35f, 0.7f));

        if (Random.value < 0.4f)
        {
            StartCoroutine(Flicker(2));
        }
    }

    // ------------------------------------------------------------ cleaning up

    private void Cleanup()
    {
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

        if (santa != null)
        {
            Teleport(returnPos);
            santa.rotation = returnRot;
        }

        ClearProjectiles();

        if (arena != null) { Destroy(arena.gameObject); }
        if (grinch != null) { Destroy(grinch.gameObject); }
        if (bowRig != null) { Destroy(bowRig.gameObject); }

        foreach (GameObject w in whos)
        {
            if (w != null) { Destroy(w); }
        }

        whos.Clear();

        if (rainGo != null) { Destroy(rainGo); }

        RestoreWorld();

        for (int i = 0; i < dimmed.Count; i++)
        {
            if (dimmed[i] != null)
            {
                dimmed[i].volume = dimmedVol[i];
            }
        }

        music.Stop();
        heart.Stop();

        if (grinchSrc != null)
        {
            grinchSrc.Stop();
        }

        if (hudCanvas != null)
        {
            hudCanvas.SetActive(true);
        }

        lookEnabled = false;
        shootEnabled = false;
        forceLook = false;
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
            a.volume = 0f;
        }
    }

    // ------------------------------------------------------------ player helpers

    private Vector3 Feet()
    {
        if (cc == null)
        {
            return santa.position - Vector3.up;
        }

        float h = cc.height * Mathf.Abs(santa.lossyScale.y);
        return santa.TransformPoint(cc.center) - Vector3.up * (h * 0.5f);
    }

    private Vector3 Body()
    {
        return cc != null ? santa.TransformPoint(cc.center) : santa.position;
    }

    private float EyeHeight()
    {
        return cc != null ? cc.height * Mathf.Abs(santa.lossyScale.y) * 0.9f : 1.7f;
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

    // ------------------------------------------------------------ per-frame

    private void Update()
    {
        if (!Running || santa == null || cam == null || heart == null)
        {
            return;
        }

        float dt = Time.deltaTime;

        // Look around
        if (lookEnabled && !GameCursor.UIOpen)
        {
            yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
            pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
            pitch = Mathf.Clamp(pitch, -80f, 80f);
        }
        else if (forceLook)
        {
            Vector3 d = lookPoint - cam.transform.position;

            if (d.sqrMagnitude > 0.01f)
            {
                Vector3 e = Quaternion.LookRotation(d.normalized).eulerAngles;
                float tp = e.x > 180f ? e.x - 360f : e.x;
                yaw = Mathf.LerpAngle(yaw, e.y, 3f * dt);
                pitch = Mathf.Lerp(pitch, tp, 3f * dt);
            }
        }

        // How fast is Santa moving?
        Vector3 f = Feet();
        Vector3 raw = (f - lastFeet) / Mathf.Max(dt, 0.0001f);
        raw = Vector3.ClampMagnitude(raw, 20f);
        playerVel = Vector3.Lerp(playerVel, raw, 10f * dt);
        lastFeet = f;

        // The bow
        cooldown -= dt;

        bool canShoot = shootEnabled && !GameCursor.UIOpen && !playerDead;

        if (canShoot)
        {
            if (Input.GetMouseButtonDown(0) && cooldown <= 0f)
            {
                drawing = true;
            }

            if (drawing)
            {
                if (Input.GetMouseButton(0))
                {
                    charge = Mathf.Min(1f, charge + dt / 0.65f);
                }
                else
                {
                    FireArrow(Mathf.Max(0.25f, charge));
                    drawing = false;
                    charge = 0f;
                    cooldown = 0.3f;
                }
            }
        }
        else
        {
            drawing = false;
            charge = 0f;
        }

        // Effects fade out
        shake = Mathf.MoveTowards(shake, 0f, dt * 1.2f);
        fovKick = Mathf.Lerp(fovKick, 0f, 4f * dt);
        tilt = Mathf.Lerp(tilt, 0f, 5f * dt);
        flash = Mathf.MoveTowards(flash, 0f, dt * 2.2f);
        invuln -= dt;
        hitMarker = Mathf.MoveTowards(hitMarker, 0f, dt * 5f);

        float danger = 1f - (float)playerHp / Mathf.Max(1, playerMaxHealth);
        heart.pitch = Mathf.Lerp(0.9f, 1.8f, danger);
        heart.volume = Mathf.Lerp(0.3f, 1f, danger);

        UpdateProjectiles(dt);
        UpdateGrinchVisuals(dt);
        UpdateWhos(dt);
        UpdateWorld(dt);

        for (int i = popups.Count - 1; i >= 0; i--)
        {
            popups[i].t -= dt;

            if (popups[i].t <= 0f)
            {
                popups.RemoveAt(i);
            }
        }

        for (int i = lens.Count - 1; i >= 0; i--)
        {
            LensDrop d = lens[i];
            d.y += d.speed * dt;
            d.speed *= (1f - 0.35f * dt);
            d.alpha -= dt * 0.12f;

            if (d.alpha <= 0f || d.y > 1.2f)
            {
                lens.RemoveAt(i);
            }
        }

        if (lensRate > 0f && Random.value < lensRate * dt * 8f)
        {
            AddLensBlood(1);
        }
    }

    private float hitMarker;

    private void AddLensBlood(int n)
    {
        for (int i = 0; i < n; i++)
        {
            LensDrop d = new LensDrop();
            d.x = Random.value;
            d.y = Random.Range(-0.05f, 0.35f);
            d.size = Random.Range(0.03f, 0.1f);
            d.speed = Random.Range(0.02f, 0.12f);
            d.alpha = Random.Range(0.7f, 1f);
            lens.Add(d);
        }
    }

    private void Hurt(int dmg)
    {
        if (invuln > 0f || playerDead || !gAlive)
        {
            return;
        }

        playerHp -= dmg;
        invuln = 0.9f;
        flash = 0.6f;
        flashColor = new Color(0.8f, 0f, 0f);
        shake = Mathf.Max(shake, 0.9f);
        tilt = Random.Range(-7f, 7f);
        sfx.PlayOneShot(cHurt, 1f);
        AddLensBlood(7);

        if (playerHp <= 0)
        {
            playerHp = 0;
            playerDead = true;
            shootEnabled = false;
            move.canMove = false;
        }
    }

    // ------------------------------------------------------------ arrows

    private void FireArrow(float power)
    {
        Vector3 dir = cam.transform.forward;
        Vector3 start = cam.transform.position + dir * 0.8f + cam.transform.right * 0.15f - cam.transform.up * 0.1f;

        Proj p = SpawnProj(0, MakeArrow(false), start, dir * Mathf.Lerp(26f, 62f, power), Mathf.Lerp(7f, 2f, power));
        p.power = power;

        sfx.PlayOneShot(cTwang, 0.8f);
        sfx.PlayOneShot(cWhoosh, 0.35f);
        bowKick = 1f;
    }

    private GameObject MakeArrow(bool enemy)
    {
        GameObject root = new GameObject(enemy ? "EnemyArrow" : "Arrow");
        Material shaft = Mat(enemy ? new Color(0.05f, 0.03f, 0.03f) : new Color(0.55f, 0.4f, 0.2f));
        Material tip = enemy ? Glow(new Color(1f, 0.1f, 0.05f), 4f) : Mat(new Color(0.7f, 0.7f, 0.75f));
        Material fletch = Mat(enemy ? new Color(0.3f, 0f, 0f) : new Color(0.9f, 0.1f, 0.1f));

        float s = enemy ? 1.6f : 1f;

        GameObject sh = Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0f, 0f), new Vector3(0.025f * s, 0.4f * s, 0.025f * s), shaft);
        sh.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        GameObject tp = Cone(root.transform, new Vector3(0f, 0f, 0.4f * s), 0.07f * s, 0.16f * s, tip);
        tp.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        for (int i = 0; i < 2; i++)
        {
            GameObject fl = Prim(PrimitiveType.Cube, root.transform, new Vector3(0f, 0f, -0.34f * s), new Vector3(0.012f, 0.1f * s, 0.12f * s), fletch);
            fl.transform.localRotation = Quaternion.Euler(0f, 0f, i * 90f);
        }

        return root;
    }

    private Proj SpawnProj(int kind, GameObject visual, Vector3 pos, Vector3 vel, float gravity)
    {
        Proj p = new Proj();
        p.t = visual.transform;
        p.t.position = pos;
        p.v = vel;
        p.kind = kind;
        p.gravity = gravity;

        if (kind != 1)
        {
            p.t.rotation = Quaternion.LookRotation(vel);
        }
        else
        {
            p.spin = Random.insideUnitSphere * 400f;
        }

        projs.Add(p);
        return p;
    }

    private bool WorldRay(Vector3 o, Vector3 d, float len, out RaycastHit best)
    {
        best = new RaycastHit();

        int n = Physics.RaycastNonAlloc(o, d, rayBuf, len, ~0, QueryTriggerInteraction.Ignore);
        float bd = float.MaxValue;
        bool found = false;

        for (int i = 0; i < n; i++)
        {
            RaycastHit h = rayBuf[i];

            if (h.transform == santa || h.transform.IsChildOf(santa))
            {
                continue;
            }

            if (h.distance < bd)
            {
                bd = h.distance;
                best = h;
                found = true;
            }
        }

        return found;
    }

    private float PointSeg(Vector3 p, Vector3 a, Vector3 b)
    {
        return Vector3.Distance(p, ClosestOnSeg(p, a, b));
    }

    private Vector3 ClosestOnSeg(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float l = ab.sqrMagnitude;
        float t = l < 0.000001f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / l);
        return a + ab * t;
    }

    private float DistToPlayer(Vector3 a, Vector3 b)
    {
        Vector3 f = Feet();
        float d1 = PointSeg(f + Vector3.up * 0.35f, a, b);
        float d2 = PointSeg(f + Vector3.up * 1.0f, a, b);
        float d3 = PointSeg(f + Vector3.up * 1.6f, a, b);
        return Mathf.Min(d1, Mathf.Min(d2, d3));
    }

    private bool SegHitsGrinch(Vector3 a, Vector3 b, out Vector3 point, out bool head)
    {
        Vector3 g = grinch.position;
        float s = gScale;

        Vector3[] c = { g + Vector3.up * 4.1f * s, g + Vector3.up * 2.4f * s, g + Vector3.up * 0.8f * s };
        float[] r = { 0.95f * s, 1.5f * s, 0.95f * s };

        head = false;
        point = b;

        for (int i = 0; i < 3; i++)
        {
            if (PointSeg(c[i], a, b) < r[i])
            {
                head = (i == 0);
                point = ClosestOnSeg(c[i], a, b);
                return true;
            }
        }

        return false;
    }

    private void UpdateProjectiles(float dt)
    {
        for (int i = projs.Count - 1; i >= 0; i--)
        {
            Proj p = projs[i];

            if (p.t == null)
            {
                projs.RemoveAt(i);
                continue;
            }

            if (p.stuck)
            {
                p.stuckTime += dt;

                if (p.stuckTime > 10f)
                {
                    Destroy(p.t.gameObject);
                    projs.RemoveAt(i);
                }

                continue;
            }

            p.life -= dt;

            if (p.life <= 0f)
            {
                Destroy(p.t.gameObject);
                projs.RemoveAt(i);
                continue;
            }

            Vector3 from = p.t.position;
            p.v += Vector3.down * p.gravity * dt;

            Vector3 step = p.v * dt;
            float len = step.magnitude;

            if (len < 0.0001f)
            {
                continue;
            }

            Vector3 dir = step / len;

            RaycastHit hit;
            bool wall = WorldRay(from, dir, len, out hit);
            float reach = wall ? hit.distance : len;
            Vector3 to = from + dir * reach;

            if (p.kind == 0)
            {
                Vector3 hp;
                bool head;

                if (gVulnerable && gAlive && SegHitsGrinch(from, to, out hp, out head))
                {
                    DamageGrinch(Mathf.Lerp(1f, 3f, p.power) * (head ? 2f : 1f), hp, head);
                    Destroy(p.t.gameObject);
                    projs.RemoveAt(i);
                    continue;
                }
            }
            else
            {
                float rad = p.kind == 1 ? 0.85f : 0.55f;

                if (DistToPlayer(from, to) < rad)
                {
                    Hurt(1);

                    if (p.kind == 1)
                    {
                        Puff(to, 14);
                        sfx.PlayOneShot(cSplat, 0.8f);
                    }

                    Destroy(p.t.gameObject);
                    projs.RemoveAt(i);
                    continue;
                }
            }

            if (wall)
            {
                if (p.kind == 1)
                {
                    Puff(hit.point, 12);
                    sfx3d.transform.position = hit.point;
                    sfx3d.pitch = 1f;
                    sfx3d.PlayOneShot(cSplat, 0.6f);
                    Destroy(p.t.gameObject);
                    projs.RemoveAt(i);
                }
                else
                {
                    p.stuck = true;
                    p.t.position = hit.point - dir * 0.3f;
                }

                continue;
            }

            p.t.position = to;

            if (p.kind == 1)
            {
                p.t.Rotate(p.spin * dt);
            }
            else if (p.v.sqrMagnitude > 0.01f)
            {
                p.t.rotation = Quaternion.LookRotation(p.v);
            }
        }
    }

    private void Puff(Vector3 p, int count)
    {
        puffPS.transform.position = p;
        puffPS.Emit(count);
    }

    private void Blood(Vector3 p, int count)
    {
        bloodPS.transform.position = p;
        bloodPS.Emit(count);
    }

    private void DamageGrinch(float dmg, Vector3 point, bool head)
    {
        gHp -= dmg;
        gFlash = 0.18f;
        hitMarker = 1f;

        Blood(point, head ? 35 : 16);
        sfx.PlayOneShot(cSplat, 0.8f);

        if (head)
        {
            sfx.PlayOneShot(cHurt, 0.4f);
        }

        Popup pop = new Popup();
        pop.pos = point + Vector3.up * 0.5f;
        pop.text = (head ? "HEADSHOT  -" : "-") + Mathf.RoundToInt(dmg);
        pop.t = 1f;
        pop.color = head ? new Color(1f, 0.9f, 0.2f) : Color.white;
        popups.Add(pop);
    }

    // ------------------------------------------------------------ camera + bow

    private Transform bowRig;
    private readonly Transform[] bowLimb = new Transform[10];
    private Transform bowStrA, bowStrB, bowArrow;
    private readonly Vector3 bowBase = new Vector3(-0.2f, -0.14f, 0.62f);
    private const float BowR = 0.42f;
    private const float BowSpan = 62f;

    private Vector3 BowPoint(float deg)
    {
        float a = deg * Mathf.Deg2Rad;
        return new Vector3(0f, BowR * Mathf.Sin(a), BowR * (Mathf.Cos(a) - 1f));
    }

    private void SegLocal(Transform t, Vector3 a, Vector3 b, float thick)
    {
        Vector3 d = b - a;
        t.localPosition = (a + b) * 0.5f;
        t.localRotation = d.sqrMagnitude > 0.000001f ? Quaternion.FromToRotation(Vector3.up, d) : Quaternion.identity;
        t.localScale = new Vector3(thick, d.magnitude * 0.5f, thick);
    }

    private void SegWorld(Transform t, Vector3 a, Vector3 b, float thick)
    {
        Vector3 d = b - a;
        t.position = (a + b) * 0.5f;
        t.rotation = d.sqrMagnitude > 0.000001f ? Quaternion.FromToRotation(Vector3.up, d) : Quaternion.identity;
        t.localScale = new Vector3(thick, d.magnitude * 0.5f, thick);
    }

    private void BuildBowRig()
    {
        GameObject rig = new GameObject("BowRig");
        rig.transform.SetParent(cam.transform, false);
        rig.transform.localPosition = bowBase;
        rig.transform.localRotation = Quaternion.Euler(0f, 8f, 10f);
        bowRig = rig.transform;

        Material wood = Mat(new Color(0.28f, 0.14f, 0.07f));
        Material grip = Mat(new Color(0.45f, 0.02f, 0.02f));
        Material str = Mat(new Color(0.9f, 0.88f, 0.78f));

        for (int i = 0; i < bowLimb.Length; i++)
        {
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(s.GetComponent<Collider>());
            s.transform.SetParent(rig.transform, false);
            s.GetComponent<Renderer>().sharedMaterial = (i == 4 || i == 5) ? grip : wood;
            bowLimb[i] = s.transform;

            float a0 = Mathf.Lerp(-BowSpan, BowSpan, (float)i / bowLimb.Length);
            float a1 = Mathf.Lerp(-BowSpan, BowSpan, (float)(i + 1) / bowLimb.Length);
            SegLocal(s.transform, BowPoint(a0), BowPoint(a1), (i == 4 || i == 5) ? 0.05f : 0.032f);
        }

        GameObject sa = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(sa.GetComponent<Collider>());
        sa.transform.SetParent(rig.transform, false);
        sa.GetComponent<Renderer>().sharedMaterial = str;
        bowStrA = sa.transform;

        GameObject sb = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(sb.GetComponent<Collider>());
        sb.transform.SetParent(rig.transform, false);
        sb.GetComponent<Renderer>().sharedMaterial = str;
        bowStrB = sb.transform;

        GameObject arrow = MakeArrow(false);
        arrow.transform.SetParent(rig.transform, false);
        bowArrow = arrow.transform;

        foreach (Renderer r in rig.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        UpdateBowRig(0f);
    }

    private void UpdateBowRig(float dt)
    {
        if (bowRig == null)
        {
            return;
        }

        bowKick = Mathf.MoveTowards(bowKick, 0f, dt * 6f);

        float speed = new Vector2(playerVel.x, playerVel.z).magnitude;
        float sway = Mathf.Sin(Time.time * 1.4f) * 0.006f + Mathf.Sin(bobT * 2f) * 0.012f * Mathf.Clamp01(speed / 6f);

        bowRig.localPosition = bowBase + new Vector3(0f, sway, -0.05f * bowKick);

        Vector3 top = BowPoint(BowSpan);
        Vector3 bottom = BowPoint(-BowSpan);
        Vector3 nock = new Vector3(0f, 0f, top.z - 0.3f * charge);

        SegLocal(bowStrA, top, nock, 0.006f);
        SegLocal(bowStrB, nock, bottom, 0.006f);

        bool show = drawing || charge > 0.01f;
        bowArrow.gameObject.SetActive(show);
        bowArrow.localPosition = new Vector3(0f, 0f, nock.z + 0.34f);
        bowArrow.localRotation = Quaternion.identity;
    }

    private void LateUpdate()
    {
        if (!Running || !worldReady || cam == null || santa == null)
        {
            return;
        }

        float dt = Time.deltaTime;

        Vector3 eye = Feet() + Vector3.up * EyeHeight();

        float speed = new Vector2(playerVel.x, playerVel.z).magnitude;
        bobT += speed * dt * 1.3f;
        float bob = (move != null && move.canMove) ? Mathf.Sin(bobT * 2f) * 0.045f * Mathf.Clamp01(speed / 6f) : 0f;

        Vector3 jitter = Random.insideUnitSphere * shake * 0.1f;
        cam.transform.position = eye + Vector3.up * bob + jitter;

        float sk = shake * 2.5f;
        cam.transform.rotation = Quaternion.Euler(pitch + Random.Range(-sk, sk),
                                                  yaw + Random.Range(-sk, sk),
                                                  tilt + Random.Range(-sk, sk) * 1.5f);

        float target = baseFov + phase * 9f - charge * 16f + Mathf.Sin(Time.time * 1.7f) * 1.5f + fovKick;
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, target, 1f - Mathf.Exp(-12f * dt));

        UpdateBowRig(dt);
    }

    // ------------------------------------------------------------ the Grinch

    private Transform grinch, gHead, gJaw, gArmL, gArmR, gLegL, gLegR, gHandL, gHandR, laser;
    private Material gBodyMat, eyeMat;
    private Light gEyeLight;
    private Color gBaseColor = new Color(0.2f, 0.42f, 0.12f);
    private float gHp, gMaxHp, gScale = 1f, gFlash, orbitAng, orbitDir = 1f;
    private float jawTarget, jaw, gArmLTarget, gArmRTarget, gArmLCur, gArmRCur;
    private bool gAlive, gVulnerable, gMoved, lightsLocked;

    private GameObject Part(PrimitiveType type, Transform parent, Vector3 lp, Vector3 scale, Material m)
    {
        return Prim(type, parent, lp, scale, m);
    }

    private void BuildGrinch()
    {
        GameObject root = new GameObject("BowGrinch");
        root.transform.position = origin + new Vector3(0f, 0f, 16f);
        grinch = root.transform;
        Transform r = grinch;

        gBodyMat = NewMat(gBaseColor);
        Material belly = Mat(new Color(0.42f, 0.55f, 0.22f));
        Material dark = Mat(new Color(0.05f, 0.03f, 0.03f));
        Material white = Mat(new Color(0.9f, 0.9f, 0.82f));
        Material red = Mat(new Color(0.55f, 0.04f, 0.05f));
        Material gray = Mat(new Color(0.25f, 0.25f, 0.27f));
        eyeMat = NewGlow(new Color(1f, 0.85f, 0.1f), 3f);

        Part(PrimitiveType.Sphere, r, new Vector3(0f, 2.35f, 0f), new Vector3(1.7f, 2.1f, 1.4f), gBodyMat);
        Part(PrimitiveType.Sphere, r, new Vector3(0f, 2.2f, 0.5f), new Vector3(1.2f, 1.4f, 0.8f), belly);

        for (int i = 0; i < 12; i++)
        {
            Vector3 d = Random.onUnitSphere;
            d.z = Mathf.Abs(d.z) + 0.2f;
            d.Normalize();
            Vector3 p = new Vector3(0f, 2.35f, 0f) + Vector3.Scale(d, new Vector3(0.85f, 1.05f, 0.7f));
            GameObject b = Part(PrimitiveType.Sphere, r, p, new Vector3(Random.Range(0.25f, 0.55f), Random.Range(0.25f, 0.55f), 0.08f), red);
            b.transform.rotation = Quaternion.LookRotation(d);
        }

        GameObject headObj = new GameObject("Head");
        headObj.transform.SetParent(r, false);
        headObj.transform.localPosition = new Vector3(0f, 3.75f, 0.1f);
        gHead = headObj.transform;

        Part(PrimitiveType.Sphere, gHead, new Vector3(0f, 0.3f, 0f), new Vector3(1.25f, 1.15f, 1.15f), gBodyMat);

        for (int s = -1; s <= 1; s += 2)
        {
            Part(PrimitiveType.Sphere, gHead, new Vector3(s * 0.33f, 0.5f, 0.5f), Vector3.one * 0.34f, eyeMat);
            Part(PrimitiveType.Cube, gHead, new Vector3(s * 0.33f, 0.5f, 0.67f), new Vector3(0.05f, 0.26f, 0.05f), dark);

            GameObject brow = Part(PrimitiveType.Cube, gHead, new Vector3(s * 0.34f, 0.82f, 0.52f), new Vector3(0.55f, 0.1f, 0.12f), dark);
            brow.transform.localRotation = Quaternion.Euler(0f, 0f, s * -25f);
        }

        Part(PrimitiveType.Sphere, gHead, new Vector3(0f, 0.22f, 0.6f), new Vector3(0.22f, 0.2f, 0.22f), dark);

        GameObject jawObj = new GameObject("Jaw");
        jawObj.transform.SetParent(gHead, false);
        jawObj.transform.localPosition = new Vector3(0f, 0.02f, 0.28f);
        gJaw = jawObj.transform;

        Part(PrimitiveType.Cube, gJaw, new Vector3(0f, -0.1f, 0.2f), new Vector3(0.8f, 0.18f, 0.6f), red);

        for (int i = 0; i < 7; i++)
        {
            float x = Mathf.Lerp(-0.32f, 0.32f, i / 6f);
            Cone(gJaw, new Vector3(x, -0.01f, 0.42f), 0.07f, 0.17f, white);
            GameObject up = Cone(gHead, new Vector3(x, 0.07f, 0.52f), 0.07f, 0.15f, white);
            up.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);
            up.transform.localPosition = new Vector3(x, 0.14f, 0.52f);
        }

        GameObject hat = Cone(gHead, new Vector3(0f, 0.72f, -0.05f), 1.1f, 0.95f, Mat(new Color(0.65f, 0.04f, 0.05f)));
        hat.transform.localRotation = Quaternion.Euler(-14f, 0f, 14f);
        Part(PrimitiveType.Cylinder, gHead, new Vector3(0f, 0.68f, 0f), new Vector3(1.18f, 0.07f, 1.18f), white);
        Part(PrimitiveType.Sphere, gHead, new Vector3(0.3f, 1.6f, -0.3f), Vector3.one * 0.28f, white);

        for (int i = 0; i < 4; i++)
        {
            Part(PrimitiveType.Sphere, gHead, new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.7f, 1.1f), Random.Range(-0.1f, 0.3f)),
                 new Vector3(0.2f, 0.2f, 0.08f), red);
        }

        GameObject eyeL = new GameObject("EyeLight");
        eyeL.transform.SetParent(gHead, false);
        eyeL.transform.localPosition = new Vector3(0f, 0.5f, 0.9f);
        gEyeLight = eyeL.AddComponent<Light>();
        gEyeLight.type = LightType.Point;
        gEyeLight.color = new Color(1f, 0.3f, 0.1f);
        gEyeLight.range = 9f;
        gEyeLight.intensity = 2.5f;
        gEyeLight.shadows = LightShadows.None;

        for (int s = -1; s <= 1; s += 2)
        {
            GameObject arm = new GameObject(s < 0 ? "ArmL" : "ArmR");
            arm.transform.SetParent(r, false);
            arm.transform.localPosition = new Vector3(s * 1.1f, 3.25f, 0f);

            Part(PrimitiveType.Capsule, arm.transform, new Vector3(0f, -0.65f, 0f), new Vector3(0.4f, 0.7f, 0.4f), gBodyMat);
            GameObject hand = Part(PrimitiveType.Sphere, arm.transform, new Vector3(0f, -1.45f, 0f), Vector3.one * 0.5f, Mat(gBaseColor));
            Part(PrimitiveType.Sphere, arm.transform, new Vector3(0f, -1.5f, 0.12f), new Vector3(0.4f, 0.3f, 0.2f), red);

            for (int c = -1; c <= 1; c++)
            {
                GameObject claw = Cone(arm.transform, new Vector3(c * 0.14f, -1.62f, 0.05f), 0.07f, 0.34f, gray);
                claw.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);
            }

            if (s < 0) { gArmL = arm.transform; gHandL = hand.transform; }
            else { gArmR = arm.transform; gHandR = hand.transform; }
        }

        GameObject bowHolder = new GameObject("GrinchBow");
        bowHolder.transform.SetParent(gHandL, false);
        bowHolder.transform.localPosition = Vector3.zero;
        bowHolder.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        bowHolder.transform.localScale = Vector3.one * 1.6f;

        Material bowWood = Mat(new Color(0.12f, 0.06f, 0.04f));
        Material bowStr = Mat(new Color(0.7f, 0.7f, 0.6f));

        for (int i = 0; i < 8; i++)
        {
            float a0 = Mathf.Lerp(-BowSpan, BowSpan, i / 8f);
            float a1 = Mathf.Lerp(-BowSpan, BowSpan, (i + 1) / 8f);

            GameObject seg = Prim(PrimitiveType.Cylinder, bowHolder.transform, Vector3.zero, Vector3.one, bowWood);
            SegLocal(seg.transform, BowPoint(a0), BowPoint(a1), 0.05f);
        }

        GameObject strG = Prim(PrimitiveType.Cylinder, bowHolder.transform, Vector3.zero, Vector3.one, bowStr);
        SegLocal(strG.transform, BowPoint(BowSpan), BowPoint(-BowSpan), 0.012f);

        for (int s = -1; s <= 1; s += 2)
        {
            GameObject leg = new GameObject(s < 0 ? "LegL" : "LegR");
            leg.transform.SetParent(r, false);
            leg.transform.localPosition = new Vector3(s * 0.55f, 1.5f, 0f);

            Part(PrimitiveType.Cylinder, leg.transform, new Vector3(0f, -0.6f, 0f), new Vector3(0.5f, 0.75f, 0.5f), gBodyMat);
            Part(PrimitiveType.Sphere, leg.transform, new Vector3(0f, -1.38f, 0.25f), new Vector3(0.7f, 0.3f, 1f), dark);

            if (s < 0) { gLegL = leg.transform; } else { gLegR = leg.transform; }
        }

        GameObject lz = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(lz.GetComponent<Collider>());
        lz.GetComponent<Renderer>().sharedMaterial = NewGlow(new Color(1f, 0.05f, 0.05f), 5f);
        lz.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lz.SetActive(false);
        laser = lz.transform;
        laser.SetParent(arena, true);
    }

    private void UpdateGrinchVisuals(float dt)
    {
        if (grinch == null)
        {
            return;
        }

        float k = 1f - Mathf.Exp(-12f * dt);
        gArmLCur = Mathf.Lerp(gArmLCur, gArmLTarget, k);
        gArmRCur = Mathf.Lerp(gArmRCur, gArmRTarget, k);
        gArmL.localRotation = Quaternion.Euler(gArmLCur, 0f, 0f);
        gArmR.localRotation = Quaternion.Euler(gArmRCur, 0f, 0f);

        jaw = Mathf.Lerp(jaw, jawTarget, 1f - Mathf.Exp(-14f * dt));
        gJaw.localRotation = Quaternion.Euler(jaw * 38f, 0f, 0f);

        grinch.localScale = Vector3.one * gScale * (1f + 0.02f * Mathf.Sin(Time.time * 2.2f));

        float sw = gMoved ? Mathf.Sin(Time.time * 7f) * 28f : 0f;
        gLegL.localRotation = Quaternion.Euler(sw - 80f * gKneel, 0f, 0f);
        gLegR.localRotation = Quaternion.Euler(-sw - 80f * gKneel, 0f, 0f);
        gMoved = false;

        gFlash -= dt;
        Color c = gFlash > 0f ? Color.Lerp(gBaseColor, new Color(1f, 0.15f, 0.1f), Mathf.Clamp01(gFlash / 0.18f)) : gBaseColor;
        SetCol(gBodyMat, c);

        if (gEyeLight != null)
        {
            gEyeLight.intensity = 2.5f + Mathf.Sin(Time.time * 9f) * 0.6f;
        }

        if (grinchSrc != null)
        {
            grinchSrc.volume = gAlive ? 0.9f : 0f;
        }
    }

    private void FaceNow()
    {
        Vector3 d = Feet() - grinch.position;
        d.y = 0f;

        if (d.sqrMagnitude > 0.01f)
        {
            grinch.rotation = Quaternion.LookRotation(d.normalized);
        }
    }

    private void FaceSantaFlat(float dt, float rate)
    {
        Vector3 d = Feet() - grinch.position;
        d.y = 0f;

        if (d.sqrMagnitude > 0.01f)
        {
            grinch.rotation = Quaternion.Slerp(grinch.rotation, Quaternion.LookRotation(d.normalized), rate * dt);
        }
    }

    private Vector3 ClampToArena(Vector3 p, float radius)
    {
        Vector3 d = p - origin;
        d.y = 0f;

        if (d.magnitude > radius)
        {
            d = d.normalized * radius;
        }

        return new Vector3(origin.x + d.x, origin.y, origin.z + d.z);
    }

    private void GrinchMove(float dt)
    {
        float spd = 0.3f + 0.1f * phase;

        if (Random.value < 0.004f)
        {
            orbitDir = -orbitDir;
        }

        orbitAng += orbitDir * spd * dt;

        float rad = 17f - phase * 2f + Mathf.Sin(Time.time * 0.6f) * 3f;
        Vector3 target = origin + new Vector3(Mathf.Cos(orbitAng), 0f, Mathf.Sin(orbitAng)) * rad;

        Vector3 cur = grinch.position;
        Vector3 next = Vector3.MoveTowards(cur, target, (6f + phase * 2f) * dt);
        next.y = origin.y;

        gMoved = (next - cur).sqrMagnitude > 0.0001f;
        grinch.position = next;

        FaceSantaFlat(dt, 6f);
    }

    private void ReturnToOrbit()
    {
        Vector3 away = origin - Feet();
        away.y = 0f;

        if (away.sqrMagnitude < 1f)
        {
            away = Vector3.forward;
        }

        Vector3 pos = origin + away.normalized * 15f;
        pos.y = origin.y;
        grinch.position = pos;
        orbitAng = Mathf.Atan2(pos.z - origin.z, pos.x - origin.x);
        FaceNow();
    }

    private void MeleeCheck()
    {
        if (Time.time < meleeCd)
        {
            return;
        }

        Vector3 d = Feet() - grinch.position;
        d.y = 0f;

        if (d.magnitude < 3.6f * gScale)
        {
            meleeCd = Time.time + 1.6f;
            StartCoroutine(Slash());
        }
    }

    private IEnumerator Slash()
    {
        FaceNow();
        sfx.PlayOneShot(cGrowl, 0.7f);
        jawTarget = 1f;
        gArmRTarget = -125f;
        yield return new WaitForSeconds(0.22f);

        Vector3 d = Feet() - grinch.position;
        d.y = 0f;

        if (d.magnitude < 4.6f * gScale && Feet().y < origin.y + 0.7f)
        {
            Hurt(1);
        }

        sfx.PlayOneShot(cWhoosh, 0.8f);
        yield return new WaitForSeconds(0.3f);
        gArmRTarget = 0f;
        jawTarget = 0f;
    }

    // ------------------------------------------------------------ lights

    private void SetLights(bool on)
    {
        foreach (Light l in arenaLights)
        {
            if (l != null)
            {
                l.enabled = on;
            }
        }

        RenderSettings.ambientLight = on ? horrorAmbient : new Color(0.012f, 0f, 0f);
    }

    private IEnumerator Flicker(int n)
    {
        for (int i = 0; i < n; i++)
        {
            if (lightsLocked)
            {
                yield break;
            }

            SetLights(false);
            yield return new WaitForSeconds(Random.Range(0.05f, 0.12f));

            if (!lightsLocked)
            {
                SetLights(true);
            }

            yield return new WaitForSeconds(Random.Range(0.08f, 0.22f));
        }
    }

    // ------------------------------------------------------------ attacks

    private IEnumerator PickAttack()
    {
        float r = Random.value;

        if (phase == 0)
        {
            if (r < 0.55f) { yield return Garbage(1); }
            else { yield return ArrowShot(1); }
        }
        else if (phase == 1)
        {
            if (r < 0.25f) { yield return Garbage(2); }
            else if (r < 0.5f) { yield return ArrowShot(3); }
            else if (r < 0.75f) { yield return GarbageRain(5); }
            else { yield return Haunt(); }
        }
        else
        {
            if (r < 0.22f) { yield return Garbage(3); }
            else if (r < 0.44f) { yield return ArrowShot(5); }
            else if (r < 0.7f) { yield return GarbageRain(8); }
            else { yield return Haunt(); }
        }
    }

    private GameObject MakeGarbage()
    {
        GameObject root = new GameObject("Garbage");
        Transform t = root.transform;
        int k = Random.Range(0, 5);

        if (k == 0)
        {
            Prim(PrimitiveType.Sphere, t, Vector3.zero, new Vector3(0.75f, 0.65f, 0.75f), Mat(new Color(0.04f, 0.09f, 0.04f)));
            Cone(t, new Vector3(0f, 0.3f, 0f), 0.2f, 0.3f, Mat(new Color(0.04f, 0.09f, 0.04f)));
        }
        else if (k == 1)
        {
            Prim(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.32f, 0.25f, 0.32f), Mat(new Color(0.45f, 0.45f, 0.48f)));
            Prim(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.34f, 0.07f, 0.34f), Mat(new Color(0.5f, 0.12f, 0.05f)));
        }
        else if (k == 2)
        {
            Prim(PrimitiveType.Cube, t, Vector3.zero, new Vector3(0.85f, 0.12f, 0.85f), Mat(new Color(0.6f, 0.45f, 0.25f)));
            Prim(PrimitiveType.Sphere, t, new Vector3(0.1f, 0.08f, 0f), new Vector3(0.35f, 0.05f, 0.3f), Mat(new Color(0.6f, 0.05f, 0.03f)));
        }
        else if (k == 3)
        {
            GameObject b = Prim(PrimitiveType.Capsule, t, Vector3.zero, new Vector3(0.16f, 0.4f, 0.16f), Mat(new Color(0.55f, 0.45f, 0.08f)));
            b.transform.localRotation = Quaternion.Euler(0f, 0f, 70f);
            Prim(PrimitiveType.Sphere, t, new Vector3(0.28f, -0.1f, 0f), Vector3.one * 0.12f, Mat(new Color(0.12f, 0.08f, 0.03f)));
        }
        else
        {
            Prim(PrimitiveType.Sphere, t, Vector3.zero, new Vector3(0.6f, 0.2f, 0.2f), Mat(new Color(0.5f, 0.55f, 0.55f)));
            GameObject tail = Cone(t, new Vector3(-0.3f, 0f, 0f), 0.22f, 0.3f, Mat(new Color(0.4f, 0.45f, 0.45f)));
            tail.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Prim(PrimitiveType.Sphere, t, new Vector3(0.22f, 0.04f, 0.08f), Vector3.one * 0.06f, mBone);
        }

        return root;
    }

    private IEnumerator Garbage(int count)
    {
        gArmRTarget = -165f;
        sfx.PlayOneShot(cGrowl, 0.6f);
        yield return new WaitForSeconds(phase == 2 ? 0.45f : 0.7f);

        for (int i = 0; i < count; i++)
        {
            FaceNow();
            gArmRTarget = -40f;
            yield return new WaitForSeconds(0.08f);

            Vector3 hand = gHandR.position;
            float flight = Vector3.Distance(hand, Body()) / garbageSpeed;
            Vector3 aim = Body() + new Vector3(playerVel.x, 0f, playerVel.z) * flight * 0.7f;
            Vector3 vel = (aim - hand).normalized * garbageSpeed;

            if (count > 1)
            {
                vel = Quaternion.AngleAxis(Random.Range(-5f, 5f), Vector3.up) * vel;
            }

            SpawnProj(1, MakeGarbage(), hand, vel, 0f);
            sfx.PlayOneShot(cWhoosh, 0.6f);

            yield return new WaitForSeconds(0.25f);
            gArmRTarget = -165f;
            yield return new WaitForSeconds(0.2f);
        }

        gArmRTarget = 0f;
        yield return new WaitForSeconds(0.2f);
    }

    private IEnumerator ArrowShot(int n)
    {
        gArmLTarget = -88f;
        jawTarget = 0.4f;
        sfx.PlayOneShot(cGrowl, 0.5f);

        laser.gameObject.SetActive(true);

        float t = 0f;
        float tele = phase == 2 ? 0.8f : 1.1f;
        Vector3 frozen = Body();

        while (t < tele)
        {
            t += Time.deltaTime;
            FaceNow();

            if (t < tele - 0.3f)
            {
                frozen = Body();
            }

            SegWorld(laser, gHandL.position, frozen, 0.03f * (0.6f + 0.4f * Mathf.Sin(t * 40f)));
            yield return null;
        }

        laser.gameObject.SetActive(false);

        Vector3 h = gHandL.position;
        Vector3 baseDir = (frozen - h).normalized;

        for (int i = 0; i < n; i++)
        {
            float offset = (i - (n - 1) * 0.5f) * 8f;
            Vector3 dir = Quaternion.AngleAxis(offset, Vector3.up) * baseDir;
            SpawnProj(2, MakeArrow(true), h, dir * enemyArrowSpeed, 0f);
        }

        sfx.PlayOneShot(cTwang, 0.9f);
        sfx.PlayOneShot(cWhoosh, 0.6f);

        yield return new WaitForSeconds(0.45f);
        gArmLTarget = 0f;
        jawTarget = 0f;
        yield return new WaitForSeconds(0.2f);
    }

    private IEnumerator GarbageRain(int n)
    {
        gArmRTarget = -165f;
        gArmLTarget = -165f;
        sfx.PlayOneShot(cGrowl, 0.8f);
        yield return new WaitForSeconds(0.5f);

        for (int i = 0; i < n; i++)
        {
            Vector3 f = Feet();
            Vector2 off = Random.insideUnitCircle * 2.2f;
            Vector3 gp = new Vector3(f.x + playerVel.x * 0.7f + off.x, origin.y, f.z + playerVel.z * 0.7f + off.y);
            gp = ClampToArena(gp, 31f);

            StartCoroutine(RainDrop(gp));
            yield return new WaitForSeconds(phase == 2 ? 0.3f : 0.42f);
        }

        gArmRTarget = 0f;
        gArmLTarget = 0f;
        yield return new WaitForSeconds(1.2f);
    }

    private IEnumerator RainDrop(Vector3 gp)
    {
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(ring.GetComponent<Collider>());
        ring.transform.position = gp + Vector3.up * 0.06f;
        ring.GetComponent<Renderer>().sharedMaterial = ringMat;
        ring.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        float t = 0f;

        while (t < 1f)
        {
            t += Time.deltaTime;
            float pulse = 3.6f + Mathf.Sin(t * 30f) * 0.25f;
            ring.transform.localScale = new Vector3(pulse, 0.02f, pulse);
            yield return null;
        }

        GameObject g = MakeGarbage();
        Vector3 start = gp + Vector3.up * 18f;
        t = 0f;

        while (t < 0.3f)
        {
            t += Time.deltaTime;
            g.transform.position = Vector3.Lerp(start, gp + Vector3.up * 0.4f, t / 0.3f);
            g.transform.Rotate(Vector3.one * 500f * Time.deltaTime);
            yield return null;
        }

        Vector3 f = Feet();
        float hd = Vector2.Distance(new Vector2(f.x, f.z), new Vector2(gp.x, gp.z));

        if (hd < 1.9f && f.y < origin.y + 1f)
        {
            Hurt(1);
        }

        Puff(gp + Vector3.up * 0.3f, 25);
        sfx3d.transform.position = gp;
        sfx3d.pitch = 1f;
        sfx3d.PlayOneShot(cSplat, 0.7f);

        Destroy(g);
        Destroy(ring);
    }

    private IEnumerator Haunt()
    {
        lightsLocked = true;
        sfx.PlayOneShot(cWhisper, 0.8f);

        Vector3 dir = grinch.position - Feet();
        dir.y = 0f;
        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;

        float[] dists = { 13f, 8f, 4.5f };

        for (int i = 0; i < 3; i++)
        {
            SetLights(false);
            sfx.PlayOneShot(cThud, 0.5f);
            yield return new WaitForSeconds(0.35f);

            grinch.position = ClampToArena(Feet() + dir * dists[i], 32f);
            FaceNow();
            gArmLTarget = -60f;
            gArmRTarget = -60f;
            jawTarget = 0.6f;
            gMoved = false;

            SetLights(true);
            yield return new WaitForSeconds(0.45f);
        }

        yield return new WaitForSeconds(0.6f);

        SetLights(false);
        yield return new WaitForSeconds(0.2f);

        gArmLTarget = 0f;
        gArmRTarget = 0f;
        jawTarget = 0f;
        ReturnToOrbit();
        SetLights(true);
        lightsLocked = false;
    }

    private IEnumerator JumpScare()
    {
        lightsLocked = true;
        gArmLTarget = 0f;
        gArmRTarget = 0f;
        sfx.PlayOneShot(cGrowl, 0.9f);

        for (int i = 0; i < 3; i++)
        {
            SetLights(false);
            yield return new WaitForSeconds(0.07f);
            SetLights(true);
            yield return new WaitForSeconds(0.1f);
        }

        SetLights(false);
        yield return new WaitForSeconds(0.25f);

        Vector3 fwd = cam.transform.forward;
        fwd.y = 0f;
        fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;

        Vector3 f = Feet();
        float savedScale = gScale;
        gScale = savedScale * 1.3f;

        grinch.position = new Vector3(f.x, origin.y, f.z) + fwd * 2.4f;
        grinch.rotation = Quaternion.LookRotation(-fwd);
        jawTarget = 1f;
        gMoved = false;

        sfx.PlayOneShot(cScreech, 1f);
        sfx.PlayOneShot(cBoom, 0.9f);
        flash = 1f;
        flashColor = new Color(1f, 0.85f, 0.85f);
        shake = 1.6f;
        tilt = Random.Range(-14f, 14f);
        AddLensBlood(10);

        yield return new WaitForSeconds(0.08f);
        SetLights(true);

        float t = 0f;

        while (t < 0.55f)
        {
            t += Time.deltaTime;
            fovKick = Mathf.Lerp(45f, -22f, t / 0.55f);
            yield return null;
        }

        gArmRTarget = -125f;
        gArmLTarget = -125f;
        sfx.PlayOneShot(cWhoosh, 1f);
        yield return new WaitForSeconds(0.18f);

        Vector3 d = Feet() - grinch.position;
        d.y = 0f;

        if (d.magnitude < 4.4f && Feet().y < origin.y + 0.7f)
        {
            Hurt(1);
            shake = 1.5f;
        }

        yield return new WaitForSeconds(0.4f);

        SetLights(false);
        yield return new WaitForSeconds(0.15f);

        gScale = savedScale;
        jawTarget = 0f;
        gArmLTarget = 0f;
        gArmRTarget = 0f;
        ReturnToOrbit();
        SetLights(true);
        lightsLocked = false;
    }

    // ------------------------------------------------------------ assets + materials

    private Transform arena;
    private readonly List<Light> arenaLights = new List<Light>();
    private readonly List<Light> brazierLights = new List<Light>();
    private Color horrorAmbient = new Color(0.085f, 0.03f, 0.035f);
    private int splatIndex;
    private bool hudOn;

    private Material mBlood, mBone, ringMat, fxBase, decalMat;
    private Texture2D softTex, vigTex;
    private ParticleSystem bloodPS, puffPS;

    private AudioSource music, heart, sfx, sfx3d, grinchSrc;
    private AudioClip cDrone, cHeart, cScreech, cTwang, cWhoosh, cThud, cSplat, cPant, cGrowl, cLaugh, cHurt, cWhisper, cTheme, cBoom;

    private static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();
    private static Mesh coneMesh;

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

    private static Material NewMat(Color c, float smooth = 0.2f)
    {
        Material m = new Material(LitShader());
        SetCol(m, c);
        if (m.HasProperty("_Smoothness")) { m.SetFloat("_Smoothness", smooth); }
        return m;
    }

    private static Material NewGlow(Color c, float power)
    {
        Material m = NewMat(c, 0.1f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * power);
        return m;
    }

    private static Material Mat(Color c, float smooth = 0.2f)
    {
        string key = "m" + c.ToString() + smooth;
        Material m;

        if (matCache.TryGetValue(key, out m) && m != null)
        {
            return m;
        }

        m = NewMat(c, smooth);
        matCache[key] = m;
        return m;
    }

    private static Material Glow(Color c, float power)
    {
        string key = "g" + c.ToString() + power;
        Material m;

        if (matCache.TryGetValue(key, out m) && m != null)
        {
            return m;
        }

        m = NewGlow(c, power);
        matCache[key] = m;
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

    private static GameObject PrimC(PrimitiveType type, Transform parent, Vector3 lp, Vector3 scale, Material m)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    private static GameObject Cone(Transform parent, Vector3 lp, float diameter, float height, Material m)
    {
        if (coneMesh == null)
        {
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
        }

        GameObject g = new GameObject("Cone");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localScale = new Vector3(diameter, height, diameter);
        g.AddComponent<MeshFilter>().sharedMesh = coneMesh;
        g.AddComponent<MeshRenderer>().sharedMaterial = m;
        return g;
    }

    private void InitAssets()
    {
        arena = new GameObject("BowArena").transform;

        softTex = new Texture2D(64, 64, TextureFormat.RGBA32, false);

        for (int y = 0; y < 64; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 32f;
                float a = Mathf.Clamp01(1f - d);
                softTex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        }

        softTex.Apply();

        vigTex = new Texture2D(128, 128, TextureFormat.RGBA32, false);

        for (int y = 0; y < 128; y++)
        {
            for (int x = 0; x < 128; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(63.5f, 63.5f)) / 64f;
                float a = Mathf.SmoothStep(0.3f, 1.05f, d);
                vigTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        vigTex.Apply();
        vigTex.wrapMode = TextureWrapMode.Clamp;

        fxBase = new Material(Shader.Find("Sprites/Default"));
        fxBase.mainTexture = softTex;

        ringMat = new Material(fxBase);
        ringMat.color = new Color(1f, 0.05f, 0.05f, 0.55f);

        decalMat = new Material(fxBase);
        decalMat.color = new Color(0.4f, 0f, 0f, 0.85f);

        mBlood = Mat(new Color(0.32f, 0.01f, 0.02f), 0.9f);
        mBone = Mat(new Color(0.85f, 0.82f, 0.7f));

        bloodPS = MakeBurstSystem("BloodFX", new Color(0.45f, 0f, 0f), new Color(0.95f, 0.05f, 0.05f), 0.6f, 1.6f, 3f, 9f, 0.1f, 0.35f, 1.4f);
        puffPS = MakeBurstSystem("PuffFX", new Color(0.3f, 0.35f, 0.12f), new Color(0.25f, 0.18f, 0.1f), 0.5f, 1f, 2f, 6f, 0.3f, 0.7f, 0.6f);

        cDrone = BowAudio.Drone();
        cHeart = BowAudio.Heart();
        cScreech = BowAudio.Screech(1.1f, 3);
        cTwang = BowAudio.Twang();
        cWhoosh = BowAudio.Whoosh(0.5f);
        cThud = BowAudio.Thud();
        cSplat = BowAudio.Splat();
        cPant = BowAudio.Pant();
        cGrowl = BowAudio.Growl();
        cLaugh = BowAudio.Laugh();
        cHurt = BowAudio.Hurt();
        cWhisper = BowAudio.Whisper();
        cBoom = BowAudio.Boom();
        cTheme = BowAudio.Theme(26f);
    }

    private ParticleSystem MakeBurstSystem(string name, Color a, Color b, float lifeMin, float lifeMax,
                                           float spdMin, float spdMax, float sizeMin, float sizeMax, float gravity)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(arena, false);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule m = ps.main;
        m.loop = true;
        m.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
        m.startSpeed = new ParticleSystem.MinMaxCurve(spdMin, spdMax);
        m.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        m.startColor = new ParticleSystem.MinMaxGradient(a, b);
        m.gravityModifier = gravity;
        m.maxParticles = 3000;
        m.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;

        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.15f;

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);

        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = fxBase;
        return ps;
    }

    private void BuildAudioSources()
    {
        music = gameObject.AddComponent<AudioSource>();
        music.spatialBlend = 0f;
        music.playOnAwake = false;

        heart = gameObject.AddComponent<AudioSource>();
        heart.spatialBlend = 0f;
        heart.playOnAwake = false;

        sfx = gameObject.AddComponent<AudioSource>();
        sfx.spatialBlend = 0f;
        sfx.playOnAwake = false;

        GameObject g3 = new GameObject("Sfx3D");
        g3.transform.SetParent(arena, false);
        sfx3d = g3.AddComponent<AudioSource>();
        sfx3d.spatialBlend = 1f;
        sfx3d.minDistance = 4f;
        sfx3d.maxDistance = 60f;
        sfx3d.playOnAwake = false;

        grinchSrc = grinch.gameObject.AddComponent<AudioSource>();
        grinchSrc.clip = cPant;
        grinchSrc.loop = true;
        grinchSrc.spatialBlend = 1f;
        grinchSrc.minDistance = 4f;
        grinchSrc.maxDistance = 45f;
        grinchSrc.playOnAwake = false;
        grinchSrc.Play();
    }

    // ------------------------------------------------------------ world settings

    private AmbientMode savedAmbientMode;
    private Color savedAmbient, savedFogColor, savedBg;
    private bool savedFog;
    private FogMode savedFogMode;
    private float savedFogDensity;
    private Material savedSkybox;
    private CameraClearFlags savedClear;
    private float savedFov;
    private readonly List<Light> offLights = new List<Light>();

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

    private void ApplyHorrorWorld()
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = horrorAmbient;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.026f;
        RenderSettings.fogColor = new Color(0.09f, 0.008f, 0.01f);
        RenderSettings.skybox = null;

        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0f, 0f);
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

    private void UpdateWorld(float dt)
    {
        for (int i = 0; i < brazierLights.Count; i++)
        {
            if (brazierLights[i] != null)
            {
                float n = Mathf.PerlinNoise(Time.time * 6f, i * 4.7f);
                brazierLights[i].intensity = 3.2f * (0.6f + 0.8f * n);
            }
        }
    }

    // ------------------------------------------------------------ the arena

    private void BuildArena()
    {
        Material stone = Mat(new Color(0.09f, 0.07f, 0.07f), 0.1f);
        Material wall = Mat(new Color(0.05f, 0.04f, 0.045f), 0.05f);
        Material bark = Mat(new Color(0.06f, 0.045f, 0.035f));
        Material rock = Mat(new Color(0.16f, 0.15f, 0.16f));

        PrimC(PrimitiveType.Cube, arena, origin + new Vector3(0f, -0.5f, 0f), new Vector3(76f, 1f, 76f), stone);

        PrimC(PrimitiveType.Cube, arena, origin + new Vector3(0f, 7f, 36f), new Vector3(76f, 14f, 2f), wall);
        PrimC(PrimitiveType.Cube, arena, origin + new Vector3(0f, 7f, -36f), new Vector3(76f, 14f, 2f), wall);
        PrimC(PrimitiveType.Cube, arena, origin + new Vector3(36f, 7f, 0f), new Vector3(2f, 14f, 76f), wall);
        PrimC(PrimitiveType.Cube, arena, origin + new Vector3(-36f, 7f, 0f), new Vector3(2f, 14f, 76f), wall);
        PrimC(PrimitiveType.Cube, arena, origin + new Vector3(0f, 14.5f, 0f), new Vector3(76f, 1f, 76f), wall);

        GameObject moon = new GameObject("RedMoon");
        moon.transform.SetParent(arena, false);
        moon.transform.rotation = Quaternion.Euler(52f, 28f, 0f);
        Light dl = moon.AddComponent<Light>();
        dl.type = LightType.Directional;
        dl.color = new Color(0.65f, 0.12f, 0.14f);
        dl.intensity = 0.35f;
        dl.shadows = LightShadows.None;
        arenaLights.Add(dl);

        Random.State saved = Random.state;
        Random.InitState(1225);

        for (int i = 0; i < 18; i++)
        {
            float a = i * Mathf.PI * 2f / 18f + Random.Range(-0.1f, 0.1f);
            float rad = Random.Range(28f, 33f);
            DeadTree(origin + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rad, Random.Range(5f, 8f), bark);
        }

        for (int i = 0; i < 16; i++)
        {
            Vector2 p = Random.insideUnitCircle * 27f;

            if (p.magnitude < 6f || Vector2.Distance(p, new Vector2(0f, -17f)) < 5f)
            {
                continue;
            }

            Tombstone(origin + new Vector3(p.x, 0f, p.y), rock, Random.value < 0.35f);
        }

        for (int i = 0; i < 7; i++)
        {
            float a = i * Mathf.PI * 2f / 7f + 0.3f;
            Pillar(origin + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 11f, rock);
        }

        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 2f / 8f + 0.2f;
            Brazier(origin + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 25f);
        }

        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.PI * 0.5f + 0.8f;
            Brazier(origin + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 6f);
        }

        for (int i = 0; i < 90; i++)
        {
            Vector2 p = Random.insideUnitCircle * 34f;
            FloorSplat(origin + new Vector3(p.x, 0f, p.y), Random.Range(0.4f, 2.6f), mBlood);
        }

        for (int i = 0; i < 12; i++)
        {
            Vector2 p = Random.insideUnitCircle * 26f;
            FloorSplat(origin + new Vector3(p.x, 0f, p.y), Random.Range(3f, 6f), mBlood);
        }

        for (int i = 0; i < 45; i++)
        {
            WallSplat();
        }

        Random.state = saved;
    }

    private void DeadTree(Vector3 p, float h, Material bark)
    {
        PrimC(PrimitiveType.Cylinder, arena, p + Vector3.up * h * 0.5f, new Vector3(0.55f, h * 0.5f, 0.55f), bark);

        for (int i = 0; i < 5; i++)
        {
            float y = h * Random.Range(0.45f, 0.95f);
            float ang = Random.Range(0f, 360f);
            Vector3 outDir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
            Vector3 dir = (outDir * 0.75f + Vector3.up * 0.65f).normalized;
            float len = Random.Range(1.2f, 2.6f);

            GameObject b = Prim(PrimitiveType.Cylinder, arena, p + Vector3.up * y + dir * len * 0.5f,
                                new Vector3(0.12f, len * 0.5f, 0.12f), bark);
            b.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir);
        }
    }

    private void Tombstone(Vector3 p, Material rock, bool skull)
    {
        float yaw0 = Random.Range(0f, 360f);

        GameObject b = PrimC(PrimitiveType.Cube, arena, p + Vector3.up * 0.75f, new Vector3(1.1f, 1.5f, 0.35f), rock);
        b.transform.rotation = Quaternion.Euler(Random.Range(-4f, 4f), yaw0, Random.Range(-5f, 5f));

        GameObject top = Prim(PrimitiveType.Cylinder, arena, p + Vector3.up * 1.5f, new Vector3(1.1f, 0.175f, 1.1f), rock);
        top.transform.rotation = Quaternion.Euler(90f, yaw0, 0f);

        if (skull)
        {
            Vector3 sp = p + Vector3.up * 1.8f + b.transform.forward * 0.1f;
            Prim(PrimitiveType.Sphere, arena, sp, new Vector3(0.34f, 0.3f, 0.34f), mBone);
            Prim(PrimitiveType.Sphere, arena, sp + b.transform.forward * 0.13f + b.transform.right * 0.08f + Vector3.up * 0.03f, Vector3.one * 0.08f, Mat(Color.black));
            Prim(PrimitiveType.Sphere, arena, sp + b.transform.forward * 0.13f - b.transform.right * 0.08f + Vector3.up * 0.03f, Vector3.one * 0.08f, Mat(Color.black));
        }

        FloorSplat(p + b.transform.forward * 0.6f, Random.Range(1f, 2f), mBlood);
    }

    private void Pillar(Vector3 p, Material rock)
    {
        PrimC(PrimitiveType.Cylinder, arena, p + Vector3.up * 3f, new Vector3(1.8f, 3f, 1.8f), rock);

        for (int i = 0; i < 4; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector3 outDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            GameObject s = Prim(PrimitiveType.Cube, arena, p + outDir * 0.91f + Vector3.up * Random.Range(1.5f, 5f),
                                new Vector3(Random.Range(0.12f, 0.3f), Random.Range(0.8f, 2.4f), 0.04f), mBlood);
            s.transform.rotation = Quaternion.LookRotation(outDir);
        }

        FloorSplat(p + new Vector3(1.2f, 0f, 0.3f), 2.2f, mBlood);
    }

    private void Brazier(Vector3 p)
    {
        Prim(PrimitiveType.Cylinder, arena, p + Vector3.up * 1.4f, new Vector3(0.15f, 1.4f, 0.15f), Mat(new Color(0.05f, 0.04f, 0.04f)));
        Prim(PrimitiveType.Cylinder, arena, p + Vector3.up * 2.85f, new Vector3(0.85f, 0.12f, 0.85f), Mat(new Color(0.07f, 0.05f, 0.05f)));
        BurnedWhoville.MakeFire(arena, p + Vector3.up * 3f, 1.1f);

        GameObject lg = new GameObject("BrazierLight");
        lg.transform.SetParent(arena, false);
        lg.transform.position = p + Vector3.up * 3.6f;

        Light l = lg.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.38f, 0.1f);
        l.range = 20f;
        l.intensity = 3.2f;
        l.shadows = LightShadows.None;

        arenaLights.Add(l);
        brazierLights.Add(l);
    }

    private void FloorSplat(Vector3 p, float size, Material m)
    {
        GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(s.GetComponent<Collider>());

        splatIndex++;
        s.transform.SetParent(arena, true);
        s.transform.position = new Vector3(p.x, origin.y + 0.02f + (splatIndex % 60) * 0.0005f, p.z);
        s.transform.localScale = new Vector3(size, 0.004f, size * Random.Range(0.55f, 1.2f));
        s.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        Renderer r = s.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void WallSplat()
    {
        int w = Random.Range(0, 4);
        float along = Random.Range(-33f, 33f);
        float y = Random.Range(0.6f, 9f);

        Vector3 pos, normal;

        if (w == 0) { pos = new Vector3(along, y, 34.95f); normal = new Vector3(0f, 0f, -1f); }
        else if (w == 1) { pos = new Vector3(along, y, -34.95f); normal = new Vector3(0f, 0f, 1f); }
        else if (w == 2) { pos = new Vector3(34.95f, y, along); normal = new Vector3(-1f, 0f, 0f); }
        else { pos = new Vector3(-34.95f, y, along); normal = new Vector3(1f, 0f, 0f); }

        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(q.GetComponent<Collider>());
        q.transform.SetParent(arena, true);
        q.transform.position = origin + pos;
        q.transform.rotation = Quaternion.LookRotation(-normal);

        float s = Random.Range(0.8f, 3.2f);
        q.transform.localScale = new Vector3(s, s * Random.Range(1f, 3.5f), 1f);

        Renderer r = q.GetComponent<Renderer>();
        r.sharedMaterial = decalMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ------------------------------------------------------------ screen

    private void Box(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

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

    private void OnGUI()
    {
        if (finishing && !Running)
        {
            Box(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, endBlackout));
            return;
        }

        if (!Running)
        {
            return;
        }

        if (vigTex == null)
        {
            Box(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, fadeAlpha));
            return;
        }

        float W = Screen.width;
        float H = Screen.height;

        float danger = 1f - (float)playerHp / Mathf.Max(1, playerMaxHealth);
        float va = Mathf.Clamp01(0.4f + danger * 0.45f + Mathf.Max(0f, Mathf.Sin(Time.time * (2f + danger * 6f))) * danger * 0.25f);

        GUI.color = new Color(0.5f, 0f, 0f, va);
        GUI.DrawTexture(new Rect(0, 0, W, H), vigTex);
        GUI.color = Color.white;

        foreach (LensDrop d in lens)
        {
            float sz = d.size * H;
            GUI.color = new Color(0.45f, 0f, 0f, Mathf.Clamp01(d.alpha));
            GUI.DrawTexture(new Rect(d.x * W - sz * 0.5f, d.y * H - sz * 0.5f, sz, sz * 1.15f), softTex);
            GUI.DrawTexture(new Rect(d.x * W - sz * 0.18f, (d.y - 0.1f) * H, sz * 0.36f, 0.1f * H), softTex);
            GUI.color = Color.white;
        }

        if (flash > 0f)
        {
            Box(new Rect(0, 0, W, H), new Color(flashColor.r, flashColor.g, flashColor.b, Mathf.Clamp01(flash) * 0.75f));
        }

        if (hudOn)
        {
            float cx = W * 0.5f;
            float cy = H * 0.5f;
            float gap = 8f + (1f - charge) * 10f;
            Color cc2 = hitMarker > 0f ? new Color(1f, 0.2f, 0.2f) : new Color(1f, 1f, 1f, 0.85f);

            Box(new Rect(cx - gap - 10f, cy - 1f, 10f, 2f), cc2);
            Box(new Rect(cx + gap, cy - 1f, 10f, 2f), cc2);
            Box(new Rect(cx - 1f, cy - gap - 10f, 2f, 10f), cc2);
            Box(new Rect(cx - 1f, cy + gap, 2f, 10f), cc2);
            Box(new Rect(cx - 1.5f, cy - 1.5f, 3f, 3f), cc2);

            if (charge > 0.01f)
            {
                Box(new Rect(cx - 41f, cy + 42f, 82f, 8f), new Color(0f, 0f, 0f, 0.7f));
                Box(new Rect(cx - 40f, cy + 43f, 80f * charge, 6f), Color.Lerp(new Color(1f, 0.8f, 0.2f), new Color(1f, 0.15f, 0.1f), charge));
            }

            if (gAlive && gHp > 0f)
            {
                float bw = Mathf.Min(560f, W * 0.6f);
                float bx = (W - bw) * 0.5f;

                Box(new Rect(bx - 3, 16, bw + 6, 24), Color.black);
                Box(new Rect(bx, 19, bw * Mathf.Clamp01(gHp / gMaxHp), 18), new Color(0.65f, 0.03f, 0.05f));
                Label(new Rect(bx, 12, bw, 30), phase == 0 ? "THE GRINCH" : (phase == 1 ? "THE GRINCH  (ANGRY)" : "THE GRINCH  (FURIOUS)"), 16, Color.white);
            }

            for (int i = 0; i < playerMaxHealth; i++)
            {
                Box(new Rect(24 + i * 34, H - 52, 28, 22), Color.black);
                Box(new Rect(26 + i * 34, H - 50, 24, 18), i < playerHp ? new Color(0.8f, 0.05f, 0.08f) : new Color(0.2f, 0.05f, 0.05f));
            }

            Label(new Rect(20, H - 80, 200, 26), "SANTA", 14, new Color(1f, 0.8f, 0.8f));
        }

        if (cam != null)
        {
            foreach (Popup p in popups)
            {
                Vector3 sp = cam.WorldToScreenPoint(p.pos);

                if (sp.z > 0f)
                {
                    Color c = p.color;
                    c.a = Mathf.Clamp01(p.t * 2f);
                    Label(new Rect(sp.x - 100f, H - sp.y - (1f - p.t) * 50f - 15f, 200f, 30f), p.text, 22, c);
                }
            }
        }

        if (Time.time < titleUntil)
        {
            Vector2 jit = Random.insideUnitCircle * 3f;
            Label(new Rect(jit.x, H * 0.3f + jit.y, W, 110f), titleText, 76, new Color(0.85f, 0.05f, 0.05f));
        }

        if (Time.time < subUntil)
        {
            Label(new Rect(W * 0.1f, H * 0.8f, W * 0.8f, 60f), subText, 26, new Color(1f, 0.92f, 0.85f));
        }

        if (showDied)
        {
            Box(new Rect(0, 0, W, H), Color.black);
            Label(new Rect(0, H * 0.35f, W, 120f), "YOU DIED", 90, new Color(0.8f, 0.03f, 0.03f));
            Label(new Rect(0, H * 0.35f + 120f, W, 50f), "He's still bleeding. Try again.", 26, new Color(0.8f, 0.7f, 0.7f));
        }

        if (fadeAlpha > 0.001f)
        {
            Box(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, fadeAlpha));
        }

        if (endBlackout > 0.001f)
        {
            Box(new Rect(0, 0, W, H), new Color(0f, 0f, 0f, endBlackout));
        }

        if (endText != "" && endBlackout > 0.5f)
        {
            Label(new Rect(0, H * 0.38f, W, 130f), endText, endTextSize, endTextColor);
        }
    }

    private string endText = "";
    private int endTextSize = 70;
    private Color endTextColor = new Color(0.85f, 0.03f, 0.03f);

    // ------------------------------------------------------------ the ending

    private readonly List<GameObject> whos = new List<GameObject>();
    private GameObject rainGo;
    private bool whosActive;
    private bool finishing;
    private float gKneel;
    private ParticleSystem gorePS;

    private IEnumerator Ending()
    {
        hudOn = false;
        lookEnabled = false;
        shootEnabled = false;
        drawing = false;
        charge = 0f;
        move.canMove = false;
        ClearProjectiles();

        lightsLocked = true;
        SetLights(true);
        jawTarget = 0f;
        gArmLTarget = 0f;
        gArmRTarget = 0f;

        music.Stop();
        grinchSrc.Stop();
        heart.volume = 0.9f;
        heart.pitch = 0.8f;

        forceLook = true;
        Vector3 gp = grinch.position;
        lookPoint = gp + Vector3.up * 3.8f;

        // 1. He staggers and kneels
        Sub("No... not like this...", 3f);
        sfx.PlayOneShot(cHurt, 1f);

        float t = 0f;

        while (t < 2.6f)
        {
            t += Time.deltaTime;
            float k = t / 2.6f;

            gKneel = k;
            grinch.position = new Vector3(gp.x, origin.y - 1f * k, gp.z);
            gHead.localRotation = Quaternion.Euler(35f * k, 0f, 0f);
            lookPoint = grinch.position + Vector3.up * (3.8f - 0.6f * k);

            eyeMat.SetColor("_EmissionColor", new Color(1f, 0.85f, 0.1f) * (1.5f + Mathf.Sin(t * 30f) * 1.5f));
            yield return null;
        }

        // 2. He laughs, and his eyes go black
        sfx.PlayOneShot(cLaugh, 1f);
        Sub("Heh... heh... heh... you think you've won?", 4f);
        yield return new WaitForSeconds(1.2f);

        gHead.localRotation = Quaternion.Euler(-25f, 0f, 0f);
        jawTarget = 1f;
        shake = 0.5f;
        eyeMat.SetColor("_EmissionColor", Color.black);
        gEyeLight.color = new Color(1f, 0f, 0f);
        heart.pitch = 1.3f;

        for (int i = 0; i < 8; i++)
        {
            Blood(gHead.position + gHead.forward * 0.5f + Vector3.up * 0.4f, 25);
            AddLensBlood(1);
            yield return new WaitForSeconds(0.25f);
        }

        Sub("Merry Christmas... Santa.", 3f);

        // 3. He swells up
        t = 0f;
        Color startCol = gBaseColor;

        while (t < 2.4f)
        {
            t += Time.deltaTime;
            float k = t / 2.4f;

            gScale = 1f + 0.7f * k * k;
            gBaseColor = Color.Lerp(startCol, new Color(0.9f, 0.05f, 0.03f), k);
            shake = Mathf.Max(shake, 0.3f + k * 0.9f);
            heart.pitch = 1.3f + k * 0.8f;
            forceLook = true;
            lookPoint = grinch.position + Vector3.up * 3.4f;

            if (Random.value < 0.3f)
            {
                Blood(grinch.position + Vector3.up * 2.5f + Random.insideUnitSphere, 12);
            }

            yield return null;
        }

        // 4. BOOM
        Vector3 c = grinch.position + Vector3.up * 3f;

        sfx.PlayOneShot(cBoom, 1f);
        sfx.PlayOneShot(cScreech, 1f);

        flash = 1f;
        flashColor = Color.white;
        shake = 2f;
        fovKick = 30f;

        Destroy(grinch.gameObject);

        gorePS = MakeBurstSystem("Gore", new Color(0.5f, 0f, 0f), new Color(1f, 0.05f, 0.05f), 2f, 5f, 8f, 30f, 0.3f, 1.2f, 1.3f);
        gorePS.transform.position = c;
        gorePS.Emit(900);
        Blood(c, 400);

        StartCoroutine(GoreChunks(c));
        StartCoroutine(Flood());

        horrorAmbient = new Color(0.32f, 0.015f, 0.015f);
        RenderSettings.ambientLight = horrorAmbient;
        RenderSettings.fogColor = new Color(0.3f, 0f, 0f);
        RenderSettings.fogDensity = 0.04f;

        foreach (Light l in arenaLights)
        {
            if (l != null)
            {
                l.color = l.type == LightType.Directional ? new Color(0.95f, 0.05f, 0.05f) : new Color(1f, 0.04f, 0.03f);

                if (l.type == LightType.Directional)
                {
                    l.intensity = 0.7f;
                }
            }
        }

        BuildRain();
        lensRate = 0.9f;
        AddLensBlood(30);

        yield return new WaitForSeconds(0.4f);
        flashColor = new Color(0.9f, 0f, 0f);
        flash = 0.7f;

        Sub("THE GRINCH IS DEAD.", 3f);
        Title("YOU KILLED HIM", 3.5f);
        yield return new WaitForSeconds(3.6f);

        // 5. The Whos come
        forceLook = false;
        lookEnabled = true;

        music.clip = cTheme;
        music.loop = false;
        music.volume = 0.9f;
        music.Play();

        heart.pitch = 1.1f;
        heart.volume = 0.7f;

        Sub("...do you hear that?", 3f);
        BuildWhos(16);
        whosActive = true;

        yield return new WaitForSeconds(5f);
        Sub("Don't look away.", 3f);
        sfx3d.transform.position = Feet() + Vector3.back * 6f;
        sfx3d.pitch = 0.8f;
        sfx3d.PlayOneShot(cWhisper, 1f);

        yield return new WaitForSeconds(6f);
        Sub("They're so close...", 2.5f);
        heart.pitch = 1.6f;
        heart.volume = 1f;

        yield return new WaitForSeconds(5f);

        // 6. Lights out - they are all around you
        lightsLocked = true;
        SetLights(false);
        sfx.PlayOneShot(cThud, 1f);
        yield return new WaitForSeconds(0.7f);

        Vector3 fp = Feet();

        for (int i = 0; i < whos.Count; i++)
        {
            float a = i * Mathf.PI * 2f / whos.Count;
            Vector3 pos = fp + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (3f + (i % 2) * 0.8f);
            pos.y = origin.y;
            whos[i].transform.position = pos;
        }

        whosActive = false;
        SetLights(true);

        sfx.PlayOneShot(cScreech, 1f);
        sfx.PlayOneShot(cBoom, 1f);
        music.volume = 0f;
        heart.Stop();
        flash = 1f;
        flashColor = new Color(1f, 0.9f, 0.9f);
        shake = 1.8f;
        fovKick = -25f;
        AddLensBlood(20);

        yield return new WaitForSeconds(2.6f);

        // 7. Cut to black
        sfx.PlayOneShot(cScreech, 1f);
        sfx.PlayOneShot(cLaugh, 1f);
        endBlackout = 1f;
        music.Stop();

        yield return new WaitForSeconds(1.3f);

        endText = "MERRY CHRISTMAS.";
        endTextSize = 78;
        endTextColor = new Color(0.8f, 0.02f, 0.02f);
        sfx.PlayOneShot(cThud, 1f);

        yield return new WaitForSeconds(3.5f);

        endTextSize = 40;
        endTextColor = new Color(0.9f, 0.9f, 0.9f);
        endText = "THE END?";

        yield return new WaitForSeconds(2.5f);
        endText = "";

        // 8. Hand over to the credits
        finishing = true;
        Cleanup();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.CompleteGame();
        }

        yield return new WaitForSeconds(1.2f);

        while (endBlackout > 0f)
        {
            endBlackout = Mathf.MoveTowards(endBlackout, 0f, Time.deltaTime * 0.8f);
            yield return null;
        }

        finishing = false;
        Instance = null;
        Destroy(gameObject, 1f);
    }

    private IEnumerator GoreChunks(Vector3 c)
    {
        int n = 30;
        Transform[] pieces = new Transform[n];
        Vector3[] vel = new Vector3[n];
        float[] size = new float[n];
        bool[] landed = new bool[n];

        Material green = Mat(new Color(0.2f, 0.42f, 0.12f));
        Material red = Mat(new Color(0.6f, 0.02f, 0.04f), 0.8f);
        Material white = Mat(new Color(0.9f, 0.9f, 0.85f));

        for (int i = 0; i < n; i++)
        {
            size[i] = Random.Range(0.3f, 1.2f);
            GameObject g = Prim(i % 2 == 0 ? PrimitiveType.Sphere : PrimitiveType.Cube, arena, c + Random.insideUnitSphere,
                                Vector3.one * size[i], i % 3 == 0 ? green : (i % 3 == 1 ? red : white));
            g.transform.rotation = Random.rotation;
            pieces[i] = g.transform;

            Vector3 d = Random.onUnitSphere;
            d.y = Mathf.Abs(d.y) * 0.8f + 0.3f;
            vel[i] = d.normalized * Random.Range(8f, 22f);
        }

        float t = 0f;

        while (t < 4f)
        {
            t += Time.deltaTime;

            for (int i = 0; i < n; i++)
            {
                if (landed[i] || pieces[i] == null)
                {
                    continue;
                }

                vel[i] += Physics.gravity * Time.deltaTime;
                pieces[i].position += vel[i] * Time.deltaTime;
                pieces[i].Rotate(Vector3.one * 220f * Time.deltaTime);

                if (pieces[i].position.y <= origin.y + size[i] * 0.5f)
                {
                    Vector3 p = pieces[i].position;
                    p.y = origin.y + size[i] * 0.5f;
                    pieces[i].position = p;
                    landed[i] = true;
                    FloorSplat(p, Random.Range(1.5f, 3.5f), mBlood);
                }
            }

            yield return null;
        }
    }

    private IEnumerator Flood()
    {
        GameObject pool = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(pool.GetComponent<Collider>());
        pool.transform.SetParent(arena, true);
        pool.GetComponent<Renderer>().sharedMaterial = mBlood;
        pool.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        for (int f = 0; f < 14; f++)
        {
            for (int i = 0; i < 18; i++)
            {
                Vector2 p = Random.insideUnitCircle * 34f;
                FloorSplat(origin + new Vector3(p.x, 0f, p.y), Random.Range(0.6f, 4f), mBlood);
            }

            for (int i = 0; i < 8; i++)
            {
                WallSplat();
            }

            yield return null;
        }

        float t = 0f;

        while (t < 22f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 22f);
            float d = Mathf.Lerp(2f, 90f, 1f - (1f - k) * (1f - k));

            pool.transform.position = origin + new Vector3(0f, 0.04f + 0.3f * k, 0f);
            pool.transform.localScale = new Vector3(d, 0.01f, d);
            yield return null;
        }
    }

    private void BuildRain()
    {
        rainGo = new GameObject("BloodRain");
        rainGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        ParticleSystem ps = rainGo.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule m = ps.main;
        m.loop = true;
        m.startLifetime = 0.75f;
        m.startSpeed = 24f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0f, 0f, 0.8f), new Color(0.85f, 0.02f, 0.02f, 0.8f));
        m.maxParticles = 2500;
        m.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 800f;

        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(50f, 50f, 1f);

        ParticleSystemRenderer rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.lengthScale = 6f;
        rend.sharedMaterial = fxBase;

        rainGo.transform.position = Feet() + Vector3.up * 16f;
    }

    private void BuildWhos(int count)
    {
        Vector3 f = Feet();

        for (int i = 0; i < count; i++)
        {
            float a = i * Mathf.PI * 2f / count + Random.Range(-0.15f, 0.15f);
            float rad = Random.Range(21f, 30f);
            Vector3 pos = origin + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rad;
            pos.y = origin.y;

            if (Vector3.Distance(pos, f) < 12f)
            {
                pos = origin + (pos - origin).normalized * 30f;
                pos.y = origin.y;
            }

            whos.Add(BuildWho(pos));
        }
    }

    private GameObject BuildWho(Vector3 pos)
    {
        GameObject root = new GameObject("BloodyWho");
        root.transform.SetParent(arena, true);
        root.transform.position = pos;

        Transform t = root.transform;
        Material skin = Mat(new Color(0.78f, 0.74f, 0.7f));
        Material tunic = Mat(Color.HSVToRGB(Random.value, 0.3f, 0.25f));
        Material hair = Mat(Color.HSVToRGB(Random.value, 0.2f, 0.3f));
        Material black = Mat(new Color(0.01f, 0.01f, 0.01f));
        Material eye = Glow(new Color(1f, 0.1f, 0.05f), 2f);

        Cone(t, Vector3.zero, 1.1f, 1.5f, tunic);

        for (int i = 0; i < 6; i++)
        {
            float y = Random.Range(0.25f, 1.1f);
            Prim(PrimitiveType.Sphere, t, new Vector3(Random.Range(-0.3f, 0.3f), y, 0.5f * (1f - y / 1.5f) + 0.02f),
                 new Vector3(Random.Range(0.15f, 0.3f), Random.Range(0.15f, 0.3f), 0.06f), mBlood);
        }

        GameObject head = Prim(PrimitiveType.Sphere, t, new Vector3(0f, 1.75f, 0f), new Vector3(0.62f, 0.7f, 0.6f), skin);
        head.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-12f, 12f));

        for (int s = -1; s <= 1; s += 2)
        {
            Prim(PrimitiveType.Sphere, t, new Vector3(s * 0.14f, 1.82f, 0.26f), Vector3.one * 0.16f, black);
            Prim(PrimitiveType.Sphere, t, new Vector3(s * 0.14f, 1.82f, 0.33f), Vector3.one * 0.05f, eye);
            Prim(PrimitiveType.Cube, t, new Vector3(s * 0.14f, 1.62f, 0.3f), new Vector3(0.03f, 0.32f, 0.02f), mBlood);

            GameObject arm = Prim(PrimitiveType.Capsule, t, new Vector3(s * 0.45f, 1.1f, 0.3f), new Vector3(0.14f, 0.4f, 0.14f), tunic);
            arm.transform.localRotation = Quaternion.Euler(-70f, 0f, s * 8f);
            Prim(PrimitiveType.Sphere, t, new Vector3(s * 0.46f, 1.1f, 0.62f), Vector3.one * 0.14f, mBlood);
        }

        Prim(PrimitiveType.Sphere, t, new Vector3(0f, 1.56f, 0.27f), new Vector3(0.28f, 0.36f, 0.12f), mBlood);

        GameObject tuft = Cone(t, new Vector3(0f, 2.05f, 0f), 0.3f, 0.7f, hair);
        tuft.transform.localRotation = Quaternion.Euler(Random.Range(-15f, 15f), 0f, Random.Range(-20f, 20f));

        t.localScale = Vector3.one * Random.Range(1f, 1.2f);
        return root;
    }

    private void UpdateWhos(float dt)
    {
        if (rainGo != null && santa != null)
        {
            rainGo.transform.position = Feet() + Vector3.up * 16f;
        }

        if (!whosActive || cam == null)
        {
            return;
        }

        Vector3 f = Feet();

        foreach (GameObject w in whos)
        {
            if (w == null)
            {
                continue;
            }

            Vector3 to = f - w.transform.position;
            to.y = 0f;
            float dist = to.magnitude;

            if (dist > 0.1f)
            {
                w.transform.rotation = Quaternion.LookRotation(to.normalized);
            }

            Vector3 toW = w.transform.position + Vector3.up * 1.2f - cam.transform.position;
            bool seen = Vector3.Angle(cam.transform.forward, toW) < cam.fieldOfView * 0.8f;

            if (!seen && dist > 3.4f)
            {
                w.transform.position += to.normalized * 2.7f * dt;
            }
        }
    }
}

// ================================================================ procedural audio

public static class BowAudio
{
    private const int SR = 22050;

    private static AudioClip Make(string name, float[] d)
    {
        AudioClip c = AudioClip.Create(name, d.Length, 1, SR, false);
        c.SetData(d, 0);
        return c;
    }

    private static float Noise(System.Random r)
    {
        return (float)(r.NextDouble() * 2.0 - 1.0);
    }

    public static AudioClip Drone()
    {
        int n = SR * 8;
        float[] d = new float[n];
        float tau = 2f * Mathf.PI;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            float trem = 0.75f + 0.25f * Mathf.Sin(tau * 0.5f * t);

            float s = Mathf.Sin(tau * 55f * t) * 0.3f
                    + Mathf.Sin(tau * 58f * t) * 0.22f
                    + Mathf.Sin(tau * 82f * t) * 0.12f
                    + Mathf.Sin(tau * 110f * t) * 0.09f
                    + Mathf.Sin(tau * 117f * t) * 0.07f
                    + Mathf.Sin(tau * 27f * t) * 0.2f;

            s += Mathf.Sin(tau * 220f * t + 2f * Mathf.Sin(tau * 0.25f * t)) * 0.04f * (0.5f + 0.5f * Mathf.Sin(tau * 0.125f * t));

            d[i] = s * trem * 0.8f;
        }

        return Make("drone", d);
    }

    private static float Thump(float t, float start, float amp)
    {
        float tl = t - start;

        if (tl < 0f)
        {
            return 0f;
        }

        return Mathf.Sin(2f * Mathf.PI * (70f - 90f * tl) * tl) * Mathf.Exp(-tl * 13f) * amp * 0.9f;
    }

    public static AudioClip Heart()
    {
        int n = SR;
        float[] d = new float[n];

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            d[i] = Mathf.Clamp(Thump(t, 0f, 1f) + Thump(t, 0.27f, 0.7f), -1f, 1f);
        }

        return Make("heart", d);
    }

    public static AudioClip Screech(float sec, int seed)
    {
        int n = (int)(sec * SR);
        float[] d = new float[n];
        System.Random r = new System.Random(seed);
        float ph = 0f;
        float ph2 = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            float f = 1500f + 900f * Mathf.Sin(2f * Mathf.PI * (6f + seed % 3) * t) + 500f * t / sec;
            ph += f / SR;
            float v = (float)System.Math.Tanh(Mathf.Sin(2f * Mathf.PI * ph) * 3.5f);

            float f2 = 330f * (1f + 0.3f * Mathf.Sin(2f * Mathf.PI * 11f * t));
            ph2 += f2 / SR;
            float low = (ph2 % 1f) * 2f - 1f;

            float env = Mathf.Clamp01(t * 50f) * Mathf.Pow(Mathf.Max(0f, 1f - t / sec), 0.7f);
            d[i] = Mathf.Clamp((v * 0.55f + low * 0.35f + Noise(r) * 0.25f) * env, -1f, 1f);
        }

        return Make("screech", d);
    }

    public static AudioClip Twang()
    {
        int n = (int)(0.5f * SR);
        float[] d = new float[n];
        System.Random r = new System.Random(4);

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            float s = Mathf.Sin(2f * Mathf.PI * 140f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 280f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 434f * t);
            s *= Mathf.Exp(-t * 9f) * 0.4f;
            s += Noise(r) * Mathf.Exp(-t * 60f) * 0.3f;
            d[i] = Mathf.Clamp(s, -1f, 1f);
        }

        return Make("twang", d);
    }

    public static AudioClip Whoosh(float sec)
    {
        int n = (int)(sec * SR);
        float[] d = new float[n];
        System.Random r = new System.Random(8);
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            lp = lp * 0.8f + Noise(r) * 0.2f;
            d[i] = Mathf.Clamp(lp * Mathf.Sin(Mathf.PI * t / sec) * 1.6f, -1f, 1f);
        }

        return Make("whoosh", d);
    }

    public static AudioClip Thud()
    {
        int n = (int)(0.45f * SR);
        float[] d = new float[n];
        System.Random r = new System.Random(9);
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            lp = lp * 0.9f + Noise(r) * 0.1f;
            float s = Mathf.Sin(2f * Mathf.PI * (80f - 100f * t) * t) * Mathf.Exp(-t * 9f) + lp * Mathf.Exp(-t * 20f) * 1.5f;
            d[i] = Mathf.Clamp(s, -1f, 1f);
        }

        return Make("thud", d);
    }

    public static AudioClip Splat()
    {
        int n = (int)(0.35f * SR);
        float[] d = new float[n];
        System.Random r = new System.Random(10);
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            lp = lp * 0.7f + Noise(r) * 0.3f;
            float s = lp * Mathf.Exp(-t * 14f) * 1.2f + Mathf.Sin(2f * Mathf.PI * (180f - 300f * t) * t) * Mathf.Exp(-t * 18f) * 0.5f;
            d[i] = Mathf.Clamp(s, -1f, 1f);
        }

        return Make("splat", d);
    }

    public static AudioClip Pant()
    {
        int n = (int)(1.5f * SR);
        float[] d = new float[n];
        System.Random r = new System.Random(11);
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            float u = (t % 0.75f) / 0.75f;
            float env = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 2f);

            float x = Noise(r);
            lp = lp * 0.6f + x * 0.4f;
            float rasp = x - lp;

            d[i] = Mathf.Clamp(rasp * env * 0.9f + Mathf.Sin(2f * Mathf.PI * 75f * t) * env * 0.12f, -1f, 1f);
        }

        return Make("pant", d);
    }

    public static AudioClip Growl()
    {
        int n = SR;
        float[] d = new float[n];
        System.Random r = new System.Random(12);
        float ph = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            ph += 70f * (1f + 0.06f * Mathf.Sin(2f * Mathf.PI * 18f * t)) / SR;
            float saw = (ph % 1f) * 2f - 1f;
            float env = Mathf.Pow(Mathf.Sin(Mathf.PI * t), 0.6f);
            float s = (float)System.Math.Tanh((saw * 1.2f + Noise(r) * 0.4f) * 2f) * env * 0.7f;
            d[i] = Mathf.Clamp(s, -1f, 1f);
        }

        return Make("growl", d);
    }

    public static AudioClip Laugh()
    {
        int n = (int)(1.8f * SR);
        float[] d = new float[n];
        System.Random r = new System.Random(13);

        for (int b = 0; b < 4; b++)
        {
            float start = b * 0.42f;
            float ph = 0f;

            for (int i = 0; i < (int)(0.3f * SR); i++)
            {
                int idx = (int)(start * SR) + i;

                if (idx >= n)
                {
                    break;
                }

                float t = (float)i / SR;
                ph += (110f - 40f * t) / SR;
                float saw = (ph % 1f) * 2f - 1f;
                float formant = Mathf.Sin(2f * Mathf.PI * 700f * t) * 0.3f;
                float env = Mathf.Sin(Mathf.PI * t / 0.3f);
                d[idx] += (float)System.Math.Tanh((saw + formant + Noise(r) * 0.2f) * 2.5f) * env * 0.6f;
            }
        }

        for (int i = 0; i < n; i++)
        {
            d[i] = Mathf.Clamp(d[i], -1f, 1f);
        }

        return Make("laugh", d);
    }

    public static AudioClip Hurt()
    {
        int n = (int)(0.45f * SR);
        float[] d = new float[n];
        System.Random r = new System.Random(14);

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            float s = Mathf.Sin(2f * Mathf.PI * (120f - 200f * t) * t) * Mathf.Exp(-t * 7f) + Noise(r) * Mathf.Exp(-t * 25f) * 0.5f;
            d[i] = Mathf.Clamp(s, -1f, 1f);
        }

        return Make("hurt", d);
    }

    public static AudioClip Whisper()
    {
        int n = 3 * SR;
        float[] d = new float[n];
        System.Random r = new System.Random(15);
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            float x = Noise(r);
            lp = lp * 0.55f + x * 0.45f;

            float syll = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 3.2f * t);
            float env = Mathf.Pow(Mathf.Sin(Mathf.PI * t / 3f), 2f) * syll;

            float tone = (Mathf.Sin(2f * Mathf.PI * 440f * t) + Mathf.Sin(2f * Mathf.PI * 466f * t)) * 0.04f;
            d[i] = Mathf.Clamp(((lp - 0.5f * x) * 0.9f + tone) * env, -1f, 1f);
        }

        return Make("whisper", d);
    }

    public static AudioClip Boom()
    {
        int n = (int)(1.6f * SR);
        float[] d = new float[n];
        System.Random r = new System.Random(16);
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            lp = lp * 0.85f + Noise(r) * 0.15f;
            float env = Mathf.Exp(-t * 3f);
            float thump = Mathf.Sin(2f * Mathf.PI * 45f * t) * Mathf.Exp(-t * 5f);
            d[i] = Mathf.Clamp((lp * 2f + thump) * env, -1f, 1f);
        }

        return Make("boom", d);
    }

    public static AudioClip Theme(float sec)
    {
        int n = (int)(sec * SR);
        float[] d = new float[n];
        float tau = 2f * Mathf.PI;

        float[] box = { 659.3f, 698.5f, 659.3f, 523.3f, 493.9f, 698.5f, 659.3f, 587.3f };
        float[] pad = { 98f, 103.8f, 146.8f, 155.6f, 220f, 233f };

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            float swell = Mathf.Pow(t / sec, 1.4f);
            float s = 0f;

            for (int j = 0; j < pad.Length; j++)
            {
                s += Mathf.Sin(tau * pad[j] * t + 0.6f * Mathf.Sin(tau * 0.2f * t + j)) * 0.05f * (0.4f + 0.6f * swell);
            }

            float trem = 0.5f + 0.5f * Mathf.Sin(tau * 7.5f * t);
            s += (Mathf.Sin(tau * 880f * t) + Mathf.Sin(tau * 932f * t) + Mathf.Sin(tau * 1318.5f * t)) * 0.018f * swell * trem;

            float step = 0.72f;
            int idx = (int)(t / step);
            float tl = t - idx * step;
            float f = box[idx % box.Length] * (1f - 0.06f * swell * Mathf.Sin(idx * 1.7f)) * (1f - 0.04f * swell);
            s += (Mathf.Sin(tau * f * tl) + 0.4f * Mathf.Sin(tau * 2.01f * f * tl)) * Mathf.Exp(-tl * 3.2f) * 0.11f;

            float bt = t % 4f;
            s += Mathf.Sin(tau * 42f * bt) * Mathf.Exp(-bt * 2.2f) * 0.35f * (0.3f + 0.7f * swell);

            float fade = Mathf.Clamp01(t / 1.5f) * Mathf.Clamp01((sec - t) / 0.8f);
            d[i] = Mathf.Clamp(s * fade, -1f, 1f);
        }

        return Make("theme", d);
    }
}