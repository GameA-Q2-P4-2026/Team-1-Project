using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Credits background: Whos holding hands in a ring around a glowing tree, singing a song.
// Everything (Whos, tree, snow, song) is built in code. Nothing to place by hand.
[DefaultExecutionOrder(10000)]
public class WhoChoir : MonoBehaviour
{
    public static WhoChoir Instance;

    public static void Show()
    {
        if (Instance == null)
        {
            new GameObject("WhoChoir").AddComponent<WhoChoir>();
        }
        Instance.Begin();
    }

    public static void Hide()
    {
        if (Instance != null) Instance.End();
    }

    // ------------------------------------------------------------ the song (original tune)

    private const float Bpm = 96f;
    private const int Rate = 22050;

    private static readonly int[] Pitch =
    {
        64, 64, 67, 67,   69, 67, 64,   62, 62, 65, 65,   67, 65, 62,
        64, 67, 72,       71, 69, 67,   69, 67, 65, 62,   60,
        67, 67, 72, 72,   74, 72, 67,   65, 65, 69, 69,   72, 69, 65,
        64, 67, 72, 76,   74, 72, 71, 69,   67, 65, 62, 71,   72
    };

    private static readonly float[] Len =
    {
        1, 1, 1, 1,   1, 1, 2,   1, 1, 1, 1,   1, 1, 2,
        1, 1, 2,      1, 1, 2,   1, 1, 1, 1,   4,
        1, 1, 1, 1,   1, 1, 2,   1, 1, 1, 1,   1, 1, 2,
        1, 1, 1, 1,   1, 1, 1, 1,   1, 1, 1, 1,   4
    };

    private static readonly int[] Chord = { 48, 48, 43, 43, 48, 48, 43, 48, 48, 48, 53, 53, 48, 43, 43, 48 };

    private float[] starts;

    // ------------------------------------------------------------ stage

    private class Who
    {
        public Transform root, shoulderL, shoulderR, mouth;
        public Vector3 basePos;
        public Quaternion baseRot;
        public float phase;
    }

    private class Orb
    {
        public Transform t;
        public float life, max;
        public Vector3 vel;
        public float sway;
    }

    private const int WhoCount = 12;
    private const float RingRadius = 6f;

    private Transform stage;
    private Shader lit;
    private Mesh coneMesh;
    private readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    private readonly List<Who> whos = new List<Who>();
    private readonly List<Transform> armsR = new List<Transform>();
    private readonly List<Transform> armsL = new List<Transform>();
    private readonly List<Transform> hands = new List<Transform>();
    private readonly List<Transform> ornaments = new List<Transform>();
    private readonly List<Orb> orbs = new List<Orb>();
    private Light centerLight;
    private Light[] partyLights;
    private Material[] orbMats;

    private AudioSource src;
    private AudioClip clip;
    private bool active;
    private float startTime;
    private int lastBeat = -1;

    private static readonly Color[] Skins =
    {
        new Color(1f, 0.8f, 0.75f), new Color(0.95f, 0.7f, 0.6f), new Color(0.8f, 0.55f, 0.45f),
        new Color(1f, 0.85f, 0.7f), new Color(0.6f, 0.4f, 0.3f), new Color(1f, 0.75f, 0.85f)
    };

    private void Awake()
    {
        Instance = this;

        float spb = 60f / Bpm;
        starts = new float[Pitch.Length];
        float acc = 0f;
        for (int i = 0; i < Pitch.Length; i++)
        {
            starts[i] = acc;
            acc += Len[i];
        }
    }

    // ------------------------------------------------------------ start / stop

    private void Begin()
    {
        if (active) return;
        active = true;
        startTime = Time.unscaledTime;

        SilenceGame();

        if (stage == null) BuildStage();
        stage.gameObject.SetActive(true);

        if (src == null)
        {
            src = gameObject.AddComponent<AudioSource>();
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 0.85f;
            src.playOnAwake = false;
        }

        if (clip == null) StartCoroutine(BuildSong());
        else src.Play();
    }

    private void End()
    {
        active = false;
        if (src != null) src.Stop();
        if (stage != null) stage.gameObject.SetActive(false);
    }

    private void SilenceGame()
    {
        // No more credit song or game music: only the Whos sing
        MusicManager mm = FindAnyObjectByType<MusicManager>();
        if (mm != null) mm.enabled = false;

        foreach (AudioSource a in FindObjectsByType<AudioSource>())
        {
            if (a != src) a.Stop();
        }

        GameObject hud = GameObject.Find("HUDCanvas");
        if (hud != null) hud.SetActive(false);
    }

    // ------------------------------------------------------------ song synthesis

    private static float Freq(float midi)
    {
        return 440f * Mathf.Pow(2f, (midi - 69f) / 12f);
    }

    private static void Weights(float f0, float[] w)
    {
        float sum = 0f;
        for (int h = 1; h <= 8; h++)
        {
            float fr = f0 * h;
            float x1 = (fr - 800f) / 350f;
            float x2 = (fr - 1250f) / 450f;
            w[h - 1] = Mathf.Exp(-x1 * x1) + 0.7f * Mathf.Exp(-x2 * x2) + 0.4f / (h * h);
            sum += w[h - 1];
        }
        for (int h = 0; h < 8; h++) w[h] /= sum;
    }

    private IEnumerator BuildSong()
    {
        float spb = 60f / Bpm;
        int total = Mathf.RoundToInt(64f * spb * Rate);
        float[] data = new float[total];
        float[] w = new float[8];
        float[] ph = new float[3];
        float[] det = { 0.996f, 1f, 1.004f };
        System.Random rnd = new System.Random(5);

        int ni = -1;
        float f0 = 440f;
        int perFrame = Mathf.RoundToInt(4f * spb * Rate);
        int i = 0;

        while (i < total)
        {
            int end = Mathf.Min(total, i + perFrame);

            for (; i < end; i++)
            {
                float t = (float)i / Rate;
                float beat = t / spb;

                while (ni + 1 < starts.Length && beat >= starts[ni + 1])
                {
                    ni++;
                    f0 = Freq(Pitch[ni]);
                    Weights(f0, w);
                    ph[0] = ph[1] = ph[2] = 0f;
                }

                // the singing voice ("ah", three slightly detuned voices = a little choir)
                float noteT = (beat - starts[ni]) * spb;
                float len = Len[ni] * spb - 0.05f;
                float env = Mathf.Clamp01(noteT / 0.05f);
                if (noteT > len) env *= Mathf.Clamp01(1f - (noteT - len) / 0.05f);

                float vib = 1f + 0.004f * Mathf.Sin(2f * Mathf.PI * 5.5f * t) * Mathf.Clamp01(noteT * 3f);
                float voice = 0f;

                for (int v = 0; v < 3; v++)
                {
                    ph[v] += 2f * Mathf.PI * f0 * det[v] * vib / Rate;
                    if (ph[v] > 6.2831853f) ph[v] -= 6.2831853f;

                    float s = 0f;
                    for (int h = 1; h <= 8; h++) s += w[h - 1] * Mathf.Sin(h * ph[v]);
                    voice += s;
                }
                voice = voice / 3f * env * 0.55f;

                // soft pad chords
                int bar = Mathf.Min(15, (int)(beat / 4f));
                float barPos = (beat - bar * 4f) * spb;
                float barLen = 4f * spb;
                float pe = Mathf.Clamp01(barPos / 0.08f) * Mathf.Clamp01((barLen - barPos) / 0.08f);
                double root = Freq(Chord[bar]);
                double td = (double)i / Rate;
                float pad = (float)(System.Math.Sin(2.0 * System.Math.PI * root * 2.0 * td)
                                  + System.Math.Sin(2.0 * System.Math.PI * root * 2.52 * td)
                                  + System.Math.Sin(2.0 * System.Math.PI * root * 3.0 * td)) * 0.04f * pe;

                // bass on every second beat
                float bt = (beat % 2f) * spb;
                float bass = (float)System.Math.Sin(2.0 * System.Math.PI * root * td) * Mathf.Exp(-bt * 3f) * 0.16f;

                // sleigh bells every beat and a high ping on the first beat of each bar
                float bp = (beat % 1f) * spb;
                float bell = ((float)rnd.NextDouble() * 2f - 1f) * Mathf.Exp(-bp * 55f) * 0.05f;
                float ping = 0f;
                if ((beat % 4f) < 1f)
                    ping = (float)System.Math.Sin(2.0 * System.Math.PI * 1568.0 * td) * Mathf.Exp(-bp * 8f) * 0.04f;

                data[i] = Mathf.Clamp((voice + pad + bass + bell + ping) * 0.8f, -0.95f, 0.95f);
            }

            yield return null;
        }

        clip = AudioClip.Create("WhoSong", total, 1, Rate, false);
        clip.SetData(data, 0);
        src.clip = clip;
        if (active) src.Play();
    }

    // How open the mouth should be at this moment of the song
    private void NoteInfo(float beat, out float env, out float pitchFactor)
    {
        env = 0f;
        pitchFactor = 0.5f;
        float spb = 60f / Bpm;

        for (int k = Pitch.Length - 1; k >= 0; k--)
        {
            if (beat >= starts[k])
            {
                float pos = (beat - starts[k]) * spb;
                float len = Len[k] * spb - 0.05f;
                float a = Mathf.Clamp01(pos / 0.05f);
                float r = pos > len ? Mathf.Clamp01(1f - (pos - len) / 0.05f) : 1f;
                env = a * r;
                pitchFactor = Mathf.InverseLerp(60f, 76f, Pitch[k]);
                return;
            }
        }
    }

    // ------------------------------------------------------------ animation

    private void Update()
    {
        if (!active || stage == null) return;

        float spb = 60f / Bpm;
        bool singing = src != null && src.isPlaying;
        float beat = singing ? src.time / spb : ((Time.unscaledTime - startTime) * Bpm / 60f);
        beat = beat % 64f;

        float env, pf;
        NoteInfo(beat, out env, out pf);

        float bounce = singing ? Mathf.Abs(Mathf.Sin(Mathf.PI * beat)) : 0f;
        float swayAngle = Mathf.Sin(beat * Mathf.PI * 0.5f) * 7f;

        int n = whos.Count;

        for (int i = 0; i < n; i++)
        {
            Who w = whos[i];

            float lift = bounce * 0.12f * (0.8f + 0.2f * Mathf.Sin(w.phase));
            w.root.localPosition = w.basePos + Vector3.up * lift;
            w.root.localRotation = w.baseRot * Quaternion.Euler(0f, 0f, swayAngle);

            float open = singing
                ? env * (0.45f + 0.55f * pf) * (0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 11f + w.phase))
                : 0.05f;
            w.mouth.localScale = new Vector3(0.3f, 0.05f + 0.22f * open, 0.1f);
        }

        // linked hands, they swing up and down together
        float hh = 1.25f + 0.3f * Mathf.Sin(beat * Mathf.PI * 0.5f);
        Vector3[] hold = new Vector3[n];

        for (int i = 0; i < n; i++)
        {
            Vector3 mid = (whos[i].root.position + whos[(i + 1) % n].root.position) * 0.5f;
            mid.y = stage.position.y + hh;
            hold[i] = mid;
            hands[i].position = mid;
        }

        for (int i = 0; i < n; i++)
        {
            Reach(armsR[i], whos[i].shoulderR.position, hold[i]);
            Reach(armsL[i], whos[i].shoulderL.position, hold[(i - 1 + n) % n]);
        }

        // party lights follow the beat
        if (centerLight != null) centerLight.intensity = 3f + (singing ? bounce * 1.5f : 0f);
        for (int k = 0; k < partyLights.Length; k++)
        {
            float hue = Mathf.Repeat(beat * 0.05f + k * 0.25f, 1f);
            partyLights[k].color = Color.HSVToRGB(hue, 0.7f, 1f);
            partyLights[k].intensity = 1.5f + (singing ? bounce * 2f : 0f);
        }

        // twinkling ornaments
        for (int k = 0; k < ornaments.Count; k++)
        {
            float s = 0.3f * (1f + 0.35f * Mathf.Sin(Time.unscaledTime * 4f + k * 1.7f));
            ornaments[k].localScale = Vector3.one * s;
        }

        // glowing orbs float up out of the singing mouths
        int bi = (int)beat;
        if (singing && bi != lastBeat)
        {
            lastBeat = bi;
            for (int k = 0; k < 2; k++) SpawnOrb(whos[Random.Range(0, n)]);
        }

        for (int k = orbs.Count - 1; k >= 0; k--)
        {
            Orb o = orbs[k];
            o.life -= Time.unscaledDeltaTime;

            if (o.life <= 0f)
            {
                Destroy(o.t.gameObject);
                orbs.RemoveAt(k);
                continue;
            }

            Vector3 sway = new Vector3(Mathf.Sin(Time.unscaledTime * 2f + o.sway), 0f, Mathf.Cos(Time.unscaledTime * 2f + o.sway)) * 0.4f;
            o.t.position += (o.vel + sway) * Time.unscaledDeltaTime;
            o.t.localScale = Vector3.one * 0.3f * Mathf.Clamp01(o.life / o.max);
        }
    }

    private void LateUpdate()
    {
        if (!active || stage == null) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        float t = Time.unscaledTime - startTime;
        float a = t * 0.09f;
        float rad = 11f + 2.5f * Mathf.Sin(t * 0.11f);

        Vector3 c = stage.position;
        Vector3 p = c + new Vector3(Mathf.Cos(a) * rad, 4.6f + Mathf.Sin(t * 0.17f) * 0.8f, Mathf.Sin(a) * rad);
        Vector3 target = c + new Vector3(0f, 2.3f, 0f);

        cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(target - p));
    }

    private static void Reach(Transform arm, Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 0.001f) return;

        arm.position = (a + b) * 0.5f;
        arm.rotation = Quaternion.FromToRotation(Vector3.up, d / len);
        arm.localScale = new Vector3(0.17f, len * 0.5f, 0.17f);
    }

    private void SpawnOrb(Who w)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(stage, true);
        g.transform.position = w.mouth.position + Vector3.up * 0.1f;
        g.transform.localScale = Vector3.one * 0.3f;
        g.GetComponent<Renderer>().sharedMaterial = orbMats[Random.Range(0, orbMats.Length)];

        Orb o = new Orb();
        o.t = g.transform;
        o.max = 2.4f;
        o.life = o.max;
        o.vel = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1.2f, 1.8f), Random.Range(-0.3f, 0.3f));
        o.sway = Random.value * 6.28f;
        orbs.Add(o);
    }

    // ------------------------------------------------------------ build the stage

    private void BuildStage()
    {
        lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");
        coneMesh = MakeConeMesh();

        stage = new GameObject("WhoChoirStage").transform;
        stage.position = new Vector3(0f, -1500f, 0f);

        orbMats = new Material[]
        {
            Mat(new Color(1f, 0.4f, 0.4f), 3f), Mat(new Color(0.4f, 1f, 0.5f), 3f),
            Mat(new Color(1f, 0.9f, 0.3f), 3f), Mat(new Color(0.5f, 0.7f, 1f), 3f)
        };

        // snowy ground and a lighter circle for the dancers
        Prim(PrimitiveType.Cylinder, stage, new Vector3(0f, -0.2f, 0f), new Vector3(70f, 0.2f, 70f), Mat(new Color(0.95f, 0.97f, 1f)));
        Prim(PrimitiveType.Cylinder, stage, new Vector3(0f, 0.01f, 0f), new Vector3(14.5f, 0.02f, 14.5f), Mat(new Color(0.8f, 0.88f, 1f)));

        // the big Christmas tree in the middle
        BuildCenterTree();

        // the ring of Whos
        for (int i = 0; i < WhoCount; i++)
        {
            float a = i * Mathf.PI * 2f / WhoCount;
            Vector3 pos = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * RingRadius;
            Quaternion rot = Quaternion.LookRotation(-pos.normalized, Vector3.up);
            whos.Add(MakeWho(i, pos, rot));
        }

        // arms + hands that link everybody
        for (int i = 0; i < WhoCount; i++)
        {
            Color coat = Color.HSVToRGB((i * 0.137f) % 1f, 0.75f, 0.9f);
            armsR.Add(Prim(PrimitiveType.Cylinder, stage, Vector3.zero, Vector3.one, Mat(coat)).transform);
            armsL.Add(Prim(PrimitiveType.Cylinder, stage, Vector3.zero, Vector3.one, Mat(coat)).transform);
            hands.Add(Prim(PrimitiveType.Sphere, stage, Vector3.zero, Vector3.one * 0.3f, Mat(Skins[i % Skins.Length])).transform);
        }

        // forest in the background
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI * 2f / 16f + 0.2f;
            float r = 22f + (i % 3) * 4f;
            MakeTree(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), 7f + (i % 4), false);
        }

        // lights
        GameObject cl = new GameObject("CenterLight");
        cl.transform.SetParent(stage, false);
        cl.transform.localPosition = new Vector3(0f, 4f, 0f);
        centerLight = cl.AddComponent<Light>();
        centerLight.type = LightType.Point;
        centerLight.color = new Color(1f, 0.85f, 0.6f);
        centerLight.range = 28f;
        centerLight.intensity = 3f;

        partyLights = new Light[4];
        for (int k = 0; k < 4; k++)
        {
            float a = k * Mathf.PI * 0.5f + 0.4f;
            GameObject g = new GameObject("PartyLight");
            g.transform.SetParent(stage, false);
            g.transform.localPosition = new Vector3(Mathf.Cos(a) * 4f, 3f, Mathf.Sin(a) * 4f);
            Light l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 14f;
            partyLights[k] = l;
        }

        BuildSnow();
    }

    private void BuildCenterTree()
    {
        MakeTree(Vector3.zero, 7f, true);
    }

    private void MakeTree(Vector3 pos, float h, bool decorate)
    {
        Material trunk = Mat(new Color(0.35f, 0.2f, 0.1f));
        Material green = Mat(new Color(0.1f, 0.45f, 0.2f));

        Prim(PrimitiveType.Cylinder, stage, pos + new Vector3(0f, h * 0.1f, 0f), new Vector3(h * 0.12f, h * 0.1f, h * 0.12f), trunk);

        for (int i = 0; i < 4; i++)
        {
            float d = h * (0.62f - i * 0.12f);
            Cone(stage, pos + new Vector3(0f, h * (0.15f + i * 0.2f), 0f), d, h * 0.38f, green);
        }

        if (!decorate) return;

        Prim(PrimitiveType.Sphere, stage, pos + new Vector3(0f, h * 0.98f, 0f), Vector3.one * 0.7f, Mat(new Color(1f, 0.9f, 0.3f), 4f));

        for (int i = 0; i < 18; i++)
        {
            float a = i * 2.4f;
            float y = h * (0.2f + (i % 6) * 0.11f);
            float rr = h * (0.28f - (i % 6) * 0.04f);
            Color c = Color.HSVToRGB((i * 0.17f) % 1f, 0.8f, 1f);
            Transform t = Prim(PrimitiveType.Sphere, stage, pos + new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr), Vector3.one * 0.3f, Mat(c, 2f)).transform;
            ornaments.Add(t);
        }
    }

    private Who MakeWho(int i, Vector3 pos, Quaternion rot)
    {
        GameObject r = new GameObject("Who" + i);
        r.transform.SetParent(stage, false);
        r.transform.localPosition = pos;
        r.transform.localRotation = rot;
        Transform t = r.transform;

        Color coatC = Color.HSVToRGB((i * 0.137f) % 1f, 0.75f, 0.9f);
        Color scarfC = Color.HSVToRGB(((i * 0.137f) + 0.5f) % 1f, 0.8f, 1f);
        Color hairC = Color.HSVToRGB((i * 0.23f) % 1f, 0.55f, 0.95f);
        Color skinC = Skins[i % Skins.Length];

        Material coat = Mat(coatC);
        Material skin = Mat(skinC);
        Material dark = Mat(new Color(0.12f, 0.08f, 0.06f));
        Material white = Mat(Color.white);

        // legs, body, scarf
        Prim(PrimitiveType.Cylinder, t, new Vector3(-0.2f, 0.35f, 0f), new Vector3(0.22f, 0.35f, 0.22f), dark);
        Prim(PrimitiveType.Cylinder, t, new Vector3(0.2f, 0.35f, 0f), new Vector3(0.22f, 0.35f, 0.22f), dark);
        Prim(PrimitiveType.Capsule, t, new Vector3(0f, 1.0f, 0f), new Vector3(0.95f, 0.62f, 0.8f), coat);
        Prim(PrimitiveType.Sphere, t, new Vector3(0f, 1.55f, 0f), new Vector3(0.75f, 0.16f, 0.65f), Mat(scarfC));

        // head and face
        Prim(PrimitiveType.Sphere, t, new Vector3(0f, 2.05f, 0f), Vector3.one * 0.9f, skin);
        for (int s = -1; s <= 1; s += 2)
        {
            Prim(PrimitiveType.Sphere, t, new Vector3(s * 0.17f, 2.12f, 0.37f), Vector3.one * 0.2f, white);
            Prim(PrimitiveType.Sphere, t, new Vector3(s * 0.17f, 2.12f, 0.46f), Vector3.one * 0.09f, dark);
            Prim(PrimitiveType.Sphere, t, new Vector3(s * 0.3f, 1.95f, 0.3f), Vector3.one * 0.12f, Mat(new Color(1f, 0.55f, 0.6f)));
        }
        Prim(PrimitiveType.Sphere, t, new Vector3(0f, 2.0f, 0.44f), Vector3.one * 0.14f, Mat(new Color(0.95f, 0.35f, 0.4f)));

        Transform mouth = Prim(PrimitiveType.Sphere, t, new Vector3(0f, 1.86f, 0.4f), new Vector3(0.3f, 0.05f, 0.1f), Mat(new Color(0.45f, 0.05f, 0.08f))).transform;

        // hair or hat, a different look for each style
        switch (i % 4)
        {
            case 0:
                Cone(t, new Vector3(0f, 2.42f, 0f), 0.5f, 0.9f, Mat(hairC));
                break;
            case 1:
                Cone(t, new Vector3(0f, 2.38f, 0f), 0.75f, 1.0f, Mat(new Color(0.85f, 0.12f, 0.15f)));
                Prim(PrimitiveType.Cylinder, t, new Vector3(0f, 2.4f, 0f), new Vector3(0.8f, 0.06f, 0.8f), white);
                Prim(PrimitiveType.Sphere, t, new Vector3(0f, 3.4f, 0f), Vector3.one * 0.22f, white);
                break;
            case 2:
                Prim(PrimitiveType.Sphere, t, new Vector3(0f, 2.5f, 0f), Vector3.one * 0.4f, Mat(hairC));
                Prim(PrimitiveType.Sphere, t, new Vector3(-0.25f, 2.45f, 0f), Vector3.one * 0.3f, Mat(hairC));
                Prim(PrimitiveType.Sphere, t, new Vector3(0.25f, 2.45f, 0f), Vector3.one * 0.3f, Mat(hairC));
                break;
            default:
                Material brown = Mat(new Color(0.45f, 0.3f, 0.15f));
                GameObject a1 = Prim(PrimitiveType.Cylinder, t, new Vector3(-0.25f, 2.55f, 0f), new Vector3(0.07f, 0.3f, 0.07f), brown);
                a1.transform.localRotation = Quaternion.Euler(0f, 0f, 25f);
                GameObject a2 = Prim(PrimitiveType.Cylinder, t, new Vector3(0.25f, 2.55f, 0f), new Vector3(0.07f, 0.3f, 0.07f), brown);
                a2.transform.localRotation = Quaternion.Euler(0f, 0f, -25f);
                break;
        }

        // shoulder anchors for the arms
        GameObject sl = new GameObject("ShoulderL");
        sl.transform.SetParent(t, false);
        sl.transform.localPosition = new Vector3(-0.48f, 1.45f, 0f);

        GameObject sr = new GameObject("ShoulderR");
        sr.transform.SetParent(t, false);
        sr.transform.localPosition = new Vector3(0.48f, 1.45f, 0f);

        Who w = new Who();
        w.root = t;
        w.shoulderL = sl.transform;
        w.shoulderR = sr.transform;
        w.mouth = mouth;
        w.basePos = pos;
        w.baseRot = rot;
        w.phase = i * 0.9f;
        return w;
    }

    private void BuildSnow()
    {
        GameObject g = new GameObject("ChoirSnow");
        g.transform.SetParent(stage, false);
        g.transform.localPosition = new Vector3(0f, 20f, 0f);

        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop();

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = 11f;
        main.startSpeed = 0f;
        main.startSize = 0.14f;
        main.startColor = new Color(1f, 1f, 1f, 0.9f);
        main.maxParticles = 4000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 260f;

        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(60f, 1f, 60f);

        ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0f);
        vel.y = new ParticleSystem.MinMaxCurve(-1.8f);
        vel.z = new ParticleSystem.MinMaxCurve(0f);

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.4f;
        noise.frequency = 0.3f;

        ParticleSystemRenderer pr = g.GetComponent<ParticleSystemRenderer>();
        Shader sp = Shader.Find("Sprites/Default");
        if (sp != null && pr != null) pr.material = new Material(sp);

        ps.Play();
    }

    // ------------------------------------------------------------ helpers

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

    private GameObject Cone(Transform parent, Vector3 lp, float diameter, float height, Material m)
    {
        GameObject g = new GameObject("Cone");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localScale = new Vector3(diameter, height, diameter);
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
}