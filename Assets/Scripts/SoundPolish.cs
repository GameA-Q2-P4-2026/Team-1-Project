using UnityEngine;

// Extra sounds: footsteps (snow, creaky wood, wet blood), landing thuds,
// the bow creaking as you draw it, and fire that crackles louder when you walk near it.
// This script creates itself - you do NOT need to add it to an object.
public class SoundPolish : MonoBehaviour
{
    private const int SR = 22050;

    private Transform santa;
    private SantaMovement move;
    private CharacterController cc;

    private AudioSource steps, bow, fire;
    private AudioClip[] snow = new AudioClip[4];
    private AudioClip[] wood = new AudioClip[4];
    private AudioClip[] wet = new AudioClip[4];
    private AudioClip land, creak, crackle;

    private Vector3 lastPos;
    private float stepTimer;
    private bool wasGrounded = true;
    private float airTime;
    private float nextFireScan;
    private float fireTarget;
    private Light[] fireLights = new Light[0];
    private bool drawingBow;
    private float drawStart;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (FindAnyObjectByType<SoundPolish>() == null)
        {
            GameObject g = new GameObject("SoundPolish");
            g.AddComponent<SoundPolish>();
        }
    }

    private void Start()
    {
        for (int i = 0; i < 4; i++)
        {
            snow[i] = MakeStep(0, i);
            wood[i] = MakeStep(1, i);
            wet[i] = MakeStep(2, i);
        }

        land = MakeLand();
        creak = MakeCreak();
        crackle = MakeCrackle();

        steps = gameObject.AddComponent<AudioSource>();
        steps.spatialBlend = 0f;
        steps.playOnAwake = false;

        bow = gameObject.AddComponent<AudioSource>();
        bow.spatialBlend = 0f;
        bow.playOnAwake = false;
        bow.clip = creak;

        fire = gameObject.AddComponent<AudioSource>();
        fire.spatialBlend = 0f;
        fire.clip = crackle;
        fire.loop = true;
        fire.volume = 0f;
        fire.Play();
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;

        if (gm == null || steps == null)
        {
            return;
        }

        if (gm.currentStage == GameManager.GameStage.Completed)
        {
            fire.volume = 0f;
            return;
        }

        if (santa == null)
        {
            move = FindAnyObjectByType<SantaMovement>();

            if (move != null)
            {
                santa = move.transform;
                cc = santa.GetComponent<CharacterController>();
                lastPos = santa.position;
            }

            return;
        }

        float dt = Time.deltaTime;

        UpdateSteps(gm, dt);
        UpdateBow();
        UpdateFire(dt);
    }

    private bool OnFoot(GameManager gm)
    {
        GameManager.GameStage st = gm.currentStage;

        if (st == GameManager.GameStage.OpeningLetter || st == GameManager.GameStage.DrivingUpMountain ||
            st == GameManager.GameStage.DrivingDownMountain)
        {
            return false;
        }

        return move != null && move.canMove && !GameCursor.UIOpen && cc != null && cc.enabled;
    }

    private void UpdateSteps(GameManager gm, float dt)
    {
        Vector3 delta = santa.position - lastPos;
        lastPos = santa.position;

        Vector3 flat = new Vector3(delta.x, 0f, delta.z);
        float speed = flat.magnitude / Mathf.Max(dt, 0.0001f);

        if (!OnFoot(gm) || speed > 14f)
        {
            stepTimer = 0.2f;
            return;
        }

        bool grounded = cc.isGrounded;

        if (!grounded)
        {
            airTime += dt;
        }

        if (grounded && !wasGrounded && airTime > 0.25f)
        {
            steps.pitch = Random.Range(0.85f, 1f);
            steps.PlayOneShot(land, 0.8f);
        }

        if (grounded)
        {
            airTime = 0f;
        }

        wasGrounded = grounded;

        if (!grounded || speed < 1.5f)
        {
            stepTimer = Mathf.Min(stepTimer, 0.15f);
            return;
        }

        stepTimer -= dt;

        if (stepTimer <= 0f)
        {
            stepTimer = speed > 6.5f ? 0.33f : 0.5f;

            AudioClip[] set = snow;
            float pitch = 1f;

            if (BowBossFight.Running)
            {
                set = wet;
            }
            else if (gm.currentStage == GameManager.GameStage.Maze)
            {
                set = wood;
            }
            else if (BurnedWhoville.Active)
            {
                pitch = 0.8f;
            }

            steps.pitch = pitch * Random.Range(0.9f, 1.1f);
            steps.PlayOneShot(set[Random.Range(0, set.Length)], speed > 6.5f ? 0.55f : 0.4f);
        }
    }

    private void UpdateBow()
    {
        if (!BowBossFight.Running || GameCursor.UIOpen)
        {
            if (drawingBow)
            {
                bow.Stop();
                drawingBow = false;
            }

            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            drawingBow = true;
            drawStart = Time.time;
            bow.pitch = 0.9f;
            bow.volume = 0.55f;
            bow.Play();
        }

        if (drawingBow)
        {
            bow.pitch = 0.9f + Mathf.Clamp01((Time.time - drawStart) / 0.65f) * 0.35f;

            if (!Input.GetMouseButton(0) || Time.time - drawStart > 0.9f)
            {
                bow.Stop();
                drawingBow = false;
            }
        }
    }

    private void UpdateFire(float dt)
    {
        if (Time.time >= nextFireScan)
        {
            nextFireScan = Time.time + 0.75f;

            Light[] all = FindObjectsByType<Light>();
            int count = 0;

            foreach (Light l in all)
            {
                if (l != null && (l.name == "FireLight" || l.name == "PlazaLight" || l.name == "BrazierLight"))
                {
                    count++;
                }
            }

            fireLights = new Light[count];
            int k = 0;

            foreach (Light l in all)
            {
                if (l != null && (l.name == "FireLight" || l.name == "PlazaLight" || l.name == "BrazierLight"))
                {
                    fireLights[k++] = l;
                }
            }
        }

        float best = 999f;
        Vector3 p = santa.position;

        foreach (Light l in fireLights)
        {
            if (l != null && l.gameObject.activeInHierarchy)
            {
                float d = Vector3.Distance(p, l.transform.position);

                if (d < best)
                {
                    best = d;
                }
            }
        }

        fireTarget = Mathf.Clamp01(1f - best / 26f);
        fire.volume = Mathf.Lerp(fire.volume, fireTarget * 0.8f, 4f * dt);
        fire.pitch = 0.9f + fireTarget * 0.2f;
    }

    // ------------------------------------------------------------ clip makers

    private AudioClip Make(string name, float[] d)
    {
        AudioClip c = AudioClip.Create(name, d.Length, 1, SR, false);
        c.SetData(d, 0);
        return c;
    }

    private AudioClip MakeStep(int type, int seed)
    {
        int n = (int)((type == 2 ? 0.28f : 0.2f) * SR);
        float[] d = new float[n];
        System.Random r = new System.Random(seed * 17 + type * 101);
        float lp = 0f;

        bool creakNow = type == 1 && r.NextDouble() < 0.5;
        float creakF = 220f + (float)r.NextDouble() * 120f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            float x = (float)(r.NextDouble() * 2.0 - 1.0);
            lp = lp * 0.85f + x * 0.15f;
            float s;

            if (type == 0)
            {
                float crunch = (x - lp) * (r.NextDouble() < 0.12 ? 1.6f : 0.5f);
                s = crunch * Mathf.Exp(-t * 20f) * 0.9f + lp * Mathf.Exp(-t * 35f) * 0.8f;
            }
            else if (type == 1)
            {
                s = Mathf.Sin(2f * Mathf.PI * (115f - 130f * t) * t) * Mathf.Exp(-t * 28f) * 0.9f + lp * Mathf.Exp(-t * 40f) * 0.5f;

                if (creakNow)
                {
                    s += Mathf.Sin(2f * Mathf.PI * (creakF + 80f * t) * t) * Mathf.Exp(-t * 12f) * 0.18f * (0.6f + 0.4f * x);
                }
            }
            else
            {
                s = lp * Mathf.Exp(-t * 11f) * 0.9f + Mathf.Sin(2f * Mathf.PI * (170f - 330f * t) * t) * Mathf.Exp(-t * 16f) * 0.5f;
            }

            d[i] = Mathf.Clamp(s, -1f, 1f);
        }

        return Make("step", d);
    }

    private AudioClip MakeLand()
    {
        int n = (int)(0.3f * SR);
        float[] d = new float[n];
        System.Random r = new System.Random(77);
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            lp = lp * 0.9f + (float)(r.NextDouble() * 2.0 - 1.0) * 0.1f;
            d[i] = Mathf.Clamp(Mathf.Sin(2f * Mathf.PI * (90f - 120f * t) * t) * Mathf.Exp(-t * 14f) + lp * Mathf.Exp(-t * 18f) * 1.4f, -1f, 1f);
        }

        return Make("land", d);
    }

    private AudioClip MakeCreak()
    {
        int n = (int)(1.0f * SR);
        float[] d = new float[n];
        System.Random r = new System.Random(88);
        float lp = 0f;
        float ph = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            float u = t / 1f;
            ph += (150f + 120f * u + 20f * Mathf.Sin(t * 70f)) / SR;
            float x = (float)(r.NextDouble() * 2.0 - 1.0);
            lp = lp * 0.9f + x * 0.1f;

            float s = Mathf.Sin(2f * Mathf.PI * ph) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 23f * t)) * 0.25f + lp * 0.25f;
            s *= Mathf.Clamp01(t * 12f) * Mathf.Clamp01((1f - t) * 6f);
            d[i] = Mathf.Clamp(s, -1f, 1f);
        }

        return Make("creak", d);
    }

    private AudioClip MakeCrackle()
    {
        int n = 4 * SR;
        float[] d = new float[n];
        System.Random r = new System.Random(99);
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float x = (float)(r.NextDouble() * 2.0 - 1.0);
            lp = lp * 0.9f + x * 0.1f;
            float pop = r.NextDouble() < 0.0015 ? (float)(r.NextDouble() * 2.0 - 1.0) * 0.9f : 0f;
            d[i] = Mathf.Clamp(lp * 0.9f + pop, -1f, 1f);
        }

        return Make("crackle", d);
    }
}