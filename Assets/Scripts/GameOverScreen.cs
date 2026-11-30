using UnityEngine;

// A bloody YOU DIED screen for when Santa runs out of hearts.
// This script creates itself - you do NOT need to add it to an object.
// It uses BowAudio, which is inside BowBossFight.cs.
//
// NOTE: if you already had your own game over panel, delete it or this one will draw on top of it.
public class GameOverScreen : MonoBehaviour
{
    private bool shown;
    private float t0;
    private int deaths;
    private string line = "";
    private AudioSource src;
    private AudioClip scream, thud;
    private Texture2D soft;
    private float[] dripX;
    private float[] dripSpeed;
    private float[] dripWidth;

    private static readonly string[] lines =
    {
        "The Grinch got you.",
        "Merry Christmas... not.",
        "The Whos will never know.",
        "Christmas is cancelled.",
        "Santa never came home.",
        "He's still out there."
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (FindAnyObjectByType<GameOverScreen>() == null)
        {
            new GameObject("GameOverScreen").AddComponent<GameOverScreen>();
        }
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;

        if (gm == null)
        {
            return;
        }

        if (gm.gameOver && !shown)
        {
            Show();
        }
        else if (!gm.gameOver && shown)
        {
            shown = false;
        }
    }

    private void Show()
    {
        shown = true;
        t0 = Time.unscaledTime;

        deaths = PlayerPrefs.GetInt("deaths", 0) + 1;
        PlayerPrefs.SetInt("deaths", deaths);
        PlayerPrefs.Save();

        line = lines[Random.Range(0, lines.Length)];

        if (soft == null)
        {
            soft = new Texture2D(32, 32, TextureFormat.RGBA32, false);

            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 16f;
                    float a = Mathf.Clamp01(1f - d);
                    soft.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Sqrt(a)));
                }
            }

            soft.Apply();

            int n = 18;
            dripX = new float[n];
            dripSpeed = new float[n];
            dripWidth = new float[n];

            for (int i = 0; i < n; i++)
            {
                dripX[i] = Random.value;
                dripSpeed[i] = Random.Range(0.05f, 0.2f);
                dripWidth[i] = Random.Range(8f, 22f);
            }
        }

        if (src == null)
        {
            src = gameObject.AddComponent<AudioSource>();
            src.spatialBlend = 0f;
            src.ignoreListenerPause = true;
            scream = BowAudio.Screech(0.9f, 5);
            thud = BowAudio.Thud();
        }

        src.PlayOneShot(scream, 0.9f);
        src.PlayOneShot(thud, 1f);
    }

    private void Label(Rect r, string text, int size, Color c)
    {
        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.fontSize = size;
        st.fontStyle = FontStyle.Bold;
        st.alignment = TextAnchor.MiddleCenter;

        st.normal.textColor = Color.black;
        GUI.Label(new Rect(r.x + 3, r.y + 3, r.width, r.height), text, st);

        st.normal.textColor = c;
        GUI.Label(r, text, st);
    }

    private bool Button(Rect r, string text, Color c)
    {
        GUIStyle st = new GUIStyle(GUI.skin.button);
        st.fontSize = 26;
        st.fontStyle = FontStyle.Bold;

        GUI.backgroundColor = c;
        bool hit = GUI.Button(r, text, st);
        GUI.backgroundColor = Color.white;
        return hit;
    }

    private void OnGUI()
    {
        if (!shown)
        {
            return;
        }

        float t = Time.unscaledTime - t0;
        float W = Screen.width;
        float H = Screen.height;

        GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(t / 0.9f) * 0.94f);
        GUI.DrawTexture(new Rect(0, 0, W, H), Texture2D.whiteTexture);

        if (t < 0.35f)
        {
            GUI.color = new Color(0.8f, 0f, 0f, 1f - t / 0.35f);
            GUI.DrawTexture(new Rect(0, 0, W, H), Texture2D.whiteTexture);
        }

        for (int i = 0; i < dripX.Length; i++)
        {
            float len = Mathf.Min(H * 0.85f, t * dripSpeed[i] * H);
            float w = dripWidth[i];
            float x = dripX[i] * W;

            GUI.color = new Color(0.5f, 0f, 0.02f, 0.9f);
            GUI.DrawTexture(new Rect(x - w * 0.5f, -10f, w, len + 10f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x - w * 0.8f, len - w * 0.6f, w * 1.6f, w * 1.6f), soft);
        }

        GUI.color = Color.white;

        Vector2 jit = t < 1f ? Random.insideUnitCircle * (1f - t) * 8f : Vector2.zero;
        Label(new Rect(jit.x, H * 0.22f + jit.y, W, 150), "YOU DIED", 120, new Color(0.8f, 0.02f, 0.03f));

        if (t > 0.8f)
        {
            Label(new Rect(0, H * 0.22f + 150f, W, 50), line, 28, new Color(0.85f, 0.75f, 0.75f));
            Label(new Rect(0, H * 0.22f + 195f, W, 40), "Deaths: " + deaths, 20, new Color(0.7f, 0.5f, 0.5f));
        }

        if (t > 1.5f)
        {
            float bw = 420f;
            float bh = 62f;
            float x = (W - bw) / 2f;
            float y = H * 0.62f;

            if (Button(new Rect(x, y, bw, bh), "KEEP GOING (full hearts)", new Color(0.3f, 0.8f, 0.3f)))
            {
                GameManager gm = GameManager.Instance;
                gm.hearts = gm.maxHearts;
                gm.gameOver = false;
                shown = false;
                GameCursor.SetUI(false);
            }

            if (Button(new Rect(x, y + 76f, bw, bh), "RESTART GAME", new Color(1f, 0.75f, 0.2f)))
            {
                shown = false;
                Time.timeScale = 1f;
                AudioListener.pause = false;
                BowBossFight.Running = false;
                ChristmasEveTimer.Suspended = false;
                GameCursor.SetUI(false);
                GameManager.Instance.RestartGame();
            }
        }
    }
}