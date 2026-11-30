using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ChristmasEveTimer : MonoBehaviour
{
    public static ChristmasEveTimer Instance;

    [Header("If time runs out, show Game Over (false = just keep playing)")]
    public bool loseOnSunrise = true;

    private float total = 1f, left = 1f;
    private bool running, over, gameOverUp;
    private bool m50, m25, m10, m1;
    private string note = "";
    private float noteUntil, nextGI;

    private bool captured;
    private Light sun;
    private Color origSun, origAmb, origSky, origEq, origGround, origFog;
    private float origSunInt, origAmbInt;
    private Material skyOrig, skyInst;
    private bool hasTint, hasSkyTint, hasExposure;
    private Color origTint, origSkyTint;
    private float origExposure;

    // ---------------------------------------------------------- start it

    public static void StartIt(float minutes)
    {
        if (Instance == null)
        {
            GameObject go = new GameObject("ChristmasEveTimer");
            go.AddComponent<ChristmasEveTimer>();
        }
        Instance.Begin(minutes);
    }

    private void Awake()
    {
        Instance = this;
    }

    private void Begin(float minutes)
    {
        Capture();
        total = Mathf.Max(10f, minutes * 60f);
        left = total;
        running = true;
        over = false;
        gameOverUp = false;
        m50 = m25 = m10 = m1 = false;
        Apply(0f);
        Note("Sunrise in " + Mathf.RoundToInt(minutes) + " minutes!  Deliver every present before the Whos wake up!", 6f);
    }

    private void Capture()
    {
        if (captured) return;
        captured = true;

        sun = RenderSettings.sun;
        if (sun == null)
        {
            foreach (Light l in FindObjectsByType<Light>())
            {
                if (l.type == LightType.Directional && l.enabled)
                {
                    sun = l;
                    break;
                }
            }
        }

        if (sun != null)
        {
            origSun = sun.color;
            origSunInt = sun.intensity;
        }

        origAmb = RenderSettings.ambientLight;
        origSky = RenderSettings.ambientSkyColor;
        origEq = RenderSettings.ambientEquatorColor;
        origGround = RenderSettings.ambientGroundColor;
        origAmbInt = RenderSettings.ambientIntensity;
        origFog = RenderSettings.fogColor;

        skyOrig = RenderSettings.skybox;
        if (skyOrig != null)
        {
            skyInst = new Material(skyOrig);
            hasTint = skyInst.HasProperty("_Tint");
            hasSkyTint = skyInst.HasProperty("_SkyTint");
            hasExposure = skyInst.HasProperty("_Exposure");
            if (hasTint) origTint = skyInst.GetColor("_Tint");
            if (hasSkyTint) origSkyTint = skyInst.GetColor("_SkyTint");
            if (hasExposure) origExposure = skyInst.GetFloat("_Exposure");
            RenderSettings.skybox = skyInst;
        }
    }

    private void OnDestroy()
    {
        Time.timeScale = 1f;
        if (!captured) return;

        if (sun != null)
        {
            sun.color = origSun;
            sun.intensity = origSunInt;
        }

        RenderSettings.ambientLight = origAmb;
        RenderSettings.ambientSkyColor = origSky;
        RenderSettings.ambientEquatorColor = origEq;
        RenderSettings.ambientGroundColor = origGround;
        RenderSettings.ambientIntensity = origAmbInt;
        RenderSettings.fogColor = origFog;
        if (skyOrig != null) RenderSettings.skybox = skyOrig;
    }

    // ---------------------------------------------------------- sky

    private static Color Mul(Color a, Color b)
    {
        return new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a);
    }

    private void Apply(float p)
    {
        Color night = new Color(0.55f, 0.62f, 0.95f);
        Color dawn = new Color(1f, 0.7f, 0.45f);
        Color tint;
        float boost = 1f;

        if (p < 0.75f)
        {
            tint = Color.Lerp(night, Color.white, p / 0.75f);
        }
        else
        {
            float k = (p - 0.75f) / 0.25f;
            tint = Color.Lerp(Color.white, dawn, k);
            boost = 1f + 0.35f * k;
        }

        if (sun != null)
        {
            sun.color = Mul(origSun, tint);
            sun.intensity = origSunInt * boost;
        }

        RenderSettings.ambientLight = Mul(origAmb, tint);
        RenderSettings.ambientSkyColor = Mul(origSky, tint);
        RenderSettings.ambientEquatorColor = Mul(origEq, tint);
        RenderSettings.ambientGroundColor = Mul(origGround, tint);
        RenderSettings.fogColor = Mul(origFog, tint);

        if (skyInst != null)
        {
            if (hasTint) skyInst.SetColor("_Tint", Mul(origTint, tint));
            if (hasSkyTint) skyInst.SetColor("_SkyTint", Mul(origSkyTint, tint));
            if (hasExposure) skyInst.SetFloat("_Exposure", origExposure * (0.8f + 0.3f * p) * boost);
        }

        if (Time.unscaledTime > nextGI)
        {
            nextGI = Time.unscaledTime + 2f;
            DynamicGI.UpdateEnvironment();
        }
    }

    // ---------------------------------------------------------- pause during the Grinch fight

    private bool GetFlag(object o, string field)
    {
        FieldInfo f = o.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (f == null || f.FieldType != typeof(bool)) return false;
        return (bool)f.GetValue(o);
    }

    public static bool Suspended;

    private bool Frozen()
    {
        if (Suspended) return true;

        GiantGrinchGrab g = GiantGrinchGrab.Instance;
        if (g == null) return false;
        return GetFlag(g, "active") || GetFlag(g, "done");
    }

    // ---------------------------------------------------------- update

    private void Update()
    {
        if (!running || over) return;
        if (Frozen()) return;

        left -= Time.deltaTime;
        float frac = Mathf.Clamp01(left / total);
        Apply(1f - frac);

        if (!m50 && frac <= 0.5f) { m50 = true; Note("Halfway to sunrise!  The sky is getting lighter...", 5f); }
        if (!m25 && frac <= 0.25f) { m25 = true; Note("Hurry!  The horizon is turning orange!", 5f); }
        if (!m10 && frac <= 0.1f) { m10 = true; Note("SUNRISE IS ALMOST HERE!!", 5f); }
        if (!m1 && left <= 60f) { m1 = true; Note("ONE MINUTE LEFT!", 4f); }

        if (left <= 0f) Sunrise();
    }

    private void Sunrise()
    {
        left = 0f;
        over = true;
        Apply(1f);

        if (!loseOnSunrise)
        {
            running = false;
            Note("The sun is up!  Finish quickly!", 5f);
            return;
        }

        gameOverUp = true;
        Time.timeScale = 0f;
        GameCursor.SetUI(true);
    }

    private void Note(string s, float seconds)
    {
        note = s;
        noteUntil = Time.unscaledTime + seconds;
    }

    private void Restart()
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
            SceneManager.GetActiveScene().path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
#endif
    }

    private void KeepPlaying()
    {
        gameOverUp = false;
        running = false;
        Time.timeScale = 1f;
        GameCursor.SetUI(false);
        Note("The sun is up... but keep going, Santa!", 5f);
    }

    // ---------------------------------------------------------- screen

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
        if (gameOverUp)
        {
            DrawGameOver();
            return;
        }

        if (Time.unscaledTime < noteUntil && !Frozen())
        {
            Label(new Rect(Screen.width * 0.15f, Screen.height * 0.2f, Screen.width * 0.7f, 80), note, 30,
                  new Color(1f, 0.9f, 0.5f), TextAnchor.UpperCenter);
        }

        if (!running || over || Frozen()) return;

        float frac = Mathf.Clamp01(left / total);
        int mins = (int)(left / 60f);
        int secs = (int)(left % 60f);

        float w = 300f;
        float x = (Screen.width - w) / 2f;
        float y = 10f;

        Box2(new Rect(x - 6, y - 4, w + 12, 74), new Color(0f, 0f, 0f, 0.45f));
        Label(new Rect(x, y, w, 24), "SUNRISE IN", 16, new Color(1f, 0.8f, 0.5f), TextAnchor.UpperCenter);

        Color tc = Color.white;
        if (left < 60f && Mathf.Sin(Time.unscaledTime * 8f) > 0f) tc = new Color(1f, 0.35f, 0.3f);
        Label(new Rect(x, y + 16, w, 40), mins + ":" + secs.ToString("00"), 30, tc, TextAnchor.UpperCenter);

        Box2(new Rect(x, y + 54, w, 10), new Color(0.1f, 0.1f, 0.15f, 0.9f));
        Box2(new Rect(x, y + 54, w * frac, 10), Color.Lerp(new Color(1f, 0.3f, 0.2f), new Color(0.4f, 0.85f, 1f), frac));
    }

    private void DrawGameOver()
    {
        float W = Screen.width, H = Screen.height;
        Box2(new Rect(0, 0, W, H), new Color(0.15f, 0.05f, 0f, 0.85f));

        Label(new Rect(0, H * 0.14f, W, H * 0.16f), "SUNRISE!", (int)(H * 0.12f), new Color(1f, 0.75f, 0.3f), TextAnchor.MiddleCenter);
        Label(new Rect(W * 0.15f, H * 0.32f, W * 0.7f, H * 0.2f),
              "The sun came up and the Whos woke up before Santa finished delivering. Christmas is in trouble!",
              (int)(H * 0.035f), Color.white, TextAnchor.UpperCenter);

        GUIStyle b = new GUIStyle(GUI.skin.button);
        b.fontSize = (int)(H * 0.035f);
        b.fontStyle = FontStyle.Bold;

        float bw = Mathf.Min(W * 0.4f, 520f);
        float bh = H * 0.09f;
        float x = (W - bw) / 2f;

        if (GUI.Button(new Rect(x, H * 0.55f, bw, bh), "TRY AGAIN", b)) Restart();
        if (GUI.Button(new Rect(x, H * 0.55f + bh + 16f, bw, bh), "KEEP PLAYING (no timer)", b)) KeepPlaying();
    }
}