using System.Reflection;
using UnityEngine;

public class EndScreens : MonoBehaviour
{
    private enum Phase { None, Won, Credits }

    // Old credit-song flag. MusicManager still reads it, but it is never set to true any more,
    // so the old credit song never plays. The Whos sing now (see WhoChoir.cs).
    public static bool CreditsPlaying;

    [Header("Testing only: press this key to jump to the end")]
    public KeyCode testKey = KeyCode.F9;

    private struct Line
    {
        public string text;
        public int size;
        public Color color;
        public float height;
    }

    private readonly string[,] people =
    {
        { "Caleb", "Design" },
        { "Luke", "Design / Developer" },
        { "Izabel", "Writing / Design (light design)" },
        { "Nate", "Writing / Design" },
        { "Ella", "Writing" },
        { "Dillon", "Design" },
        { "Donovan", "Everything" },
        { "Logan", "Programming / Development" }
    };

    private static readonly Color gold = new Color(1f, 0.82f, 0.2f);

    private Phase phase = Phase.None;
    private float phaseStart;
    private Line[] lines;

    private GameObject victoryPanel;
    private float nextFind;

    private void Start()
    {
        CreditsPlaying = false;

        int count = people.GetLength(0);
        lines = new Line[count * 2 + 3];

        int n = 0;
        lines[n++] = new Line { text = "CREDITS", size = 90, color = gold, height = 220f };

        for (int i = 0; i < count; i++)
        {
            lines[n++] = new Line { text = people[i, 0], size = 56, color = Color.white, height = 66f };
            lines[n++] = new Line { text = people[i, 1], size = 34, color = new Color(0.85f, 0.88f, 1f), height = 100f };
        }

        lines[n++] = new Line { text = "", size = 20, color = Color.white, height = 120f };
        lines[n++] = new Line { text = "Thanks for playing!", size = 70, color = gold, height = 100f };
    }

    private void Update()
    {
        if (Input.GetKeyDown(testKey) && GameManager.Instance != null)
        {
            GameManager.Instance.CompleteGame();
        }
    }

    // Hides the old "You saved Christmas! ... Play Again" panel
    private void HideVictoryPanel(GameManager gm)
    {
        if (victoryPanel == null && Time.unscaledTime >= nextFind)
        {
            nextFind = Time.unscaledTime + 0.5f;

            FieldInfo f = typeof(GameManager).GetField("victoryPanel",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            if (f != null && f.FieldType == typeof(GameObject))
            {
                victoryPanel = (GameObject)f.GetValue(gm);
            }

            if (victoryPanel == null)
            {
                victoryPanel = GameObject.Find("You saved Christmas! Panel");
            }
        }

        if (victoryPanel != null && victoryPanel.activeSelf)
        {
            victoryPanel.SetActive(false);
        }
    }

    private void OnGUI()
    {
        GameManager gm = GameManager.Instance;

        if (gm == null || gm.currentStage != GameManager.GameStage.Completed)
        {
            if (phase != Phase.None)
            {
                WhoChoir.Hide();
            }

            phase = Phase.None;
            CreditsPlaying = false;
            return;
        }

        HideVictoryPanel(gm);

        if (phase == Phase.None)
        {
            phase = Phase.Won;
            phaseStart = Time.unscaledTime;
        }

        float u = Screen.height / 1080f;

        if (phase == Phase.Won)
        {
            Fill(new Color(0.03f, 0.05f, 0.14f, 0.82f));
            DrawSnow(u);
            DrawWon(u);
        }
        else
        {
            // The 3D Whos are the background now, so only a light tint and a soft band behind the text
            Fill(new Color(0.02f, 0.03f, 0.10f, 0.12f));

            float bandW = Screen.width * 0.5f;
            FillRect(new Rect((Screen.width - bandW) / 2f, 0f, bandW, Screen.height), new Color(0.02f, 0.03f, 0.10f, 0.35f));

            DrawCredits(u);
        }
    }

    private void Fill(Color c)
    {
        FillRect(new Rect(0f, 0f, Screen.width, Screen.height), c);
    }

    private void FillRect(Rect r, Color c)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    private static float Frac(float v)
    {
        return v - Mathf.Floor(v);
    }

    private void DrawSnow(float u)
    {
        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, 0.8f);

        for (int i = 0; i < 70; i++)
        {
            float seed = i * 12.9898f;
            float x = Frac(Mathf.Sin(seed) * 43758.5453f) * Screen.width;
            float speed = 30f + Frac(Mathf.Sin(seed * 1.7f) * 9631.1f) * 60f;
            float size = (3f + Frac(Mathf.Sin(seed * 2.3f) * 5517.3f) * 5f) * u;
            float y = (Time.unscaledTime * speed * u + Frac(Mathf.Sin(seed * 3.1f) * 2711.7f) * Screen.height) % Screen.height;
            float sway = Mathf.Sin(Time.unscaledTime * 0.8f + seed) * 20f * u;

            GUI.DrawTexture(new Rect(x + sway, y, size, size), Texture2D.whiteTexture);
        }

        GUI.color = old;
    }

    private void Shadowed(Rect r, string text, GUIStyle style)
    {
        Color keep = style.normal.textColor;

        style.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
        GUI.Label(new Rect(r.x + 3f, r.y + 3f, r.width, r.height), text, style);

        style.normal.textColor = keep;
        GUI.Label(r, text, style);
    }

    private void DrawWon(float u)
    {
        float pulse = 1f + Mathf.Sin((Time.unscaledTime - phaseStart) * 3f) * 0.04f;

        GUIStyle title = new GUIStyle(GUI.skin.label);
        title.alignment = TextAnchor.MiddleCenter;
        title.fontStyle = FontStyle.Bold;
        title.fontSize = (int)(150f * u * pulse);
        title.normal.textColor = gold;

        Shadowed(new Rect(0f, Screen.height * 0.5f - 200f * u, Screen.width, 250f * u), "GAME WON!", title);

        GUIStyle sub = new GUIStyle(GUI.skin.label);
        sub.alignment = TextAnchor.MiddleCenter;
        sub.fontSize = (int)(40f * u);
        sub.normal.textColor = Color.white;
        GUI.Label(new Rect(0f, Screen.height * 0.5f + 40f * u, Screen.width, 60f * u),
                  "Santa saved Christmas!", sub);

        GUIStyle button = new GUIStyle(GUI.skin.button);
        button.fontSize = (int)(48f * u);
        button.fontStyle = FontStyle.Bold;

        float w = 380f * u;
        float h = 100f * u;

        if (GUI.Button(new Rect((Screen.width - w) / 2f, Screen.height * 0.5f + 130f * u, w, h),
                       "Continue", button))
        {
            phase = Phase.Credits;
            phaseStart = Time.unscaledTime;

            // Whos holding hands and singing. This replaces the old credit song.
            WhoChoir.Show();
        }
    }

    private void DrawCredits(float u)
    {
        float total = 0f;
        for (int i = 0; i < lines.Length - 1; i++)
        {
            total += lines[i].height * u;
        }

        float maxScroll = Screen.height * 0.5f + total;
        float scroll = Mathf.Min((Time.unscaledTime - phaseStart) * 80f * u, maxScroll);
        float y = Screen.height - scroll;

        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.alignment = TextAnchor.MiddleCenter;
        style.fontStyle = FontStyle.Bold;

        foreach (Line line in lines)
        {
            float h = line.height * u;

            if (y + h > 0f && y < Screen.height)
            {
                style.fontSize = (int)(line.size * u);
                style.normal.textColor = line.color;
                Shadowed(new Rect(0f, y, Screen.width, h), line.text, style);
            }

            y += h;
        }
    }
}