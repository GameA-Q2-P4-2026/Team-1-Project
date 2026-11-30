using System.Reflection;
using UnityEngine;

// Press Esc to pause. Resume, Settings, Restart, Quit.
// This script creates itself - you do NOT need to add it to an object.
public class PauseMenu : MonoBehaviour
{
    private bool paused;
    private int page;                    // 0 = main, 1 = settings
    private float savedScale = 1f;
    private float confirmUntil;
    private float nextApply;

    private MazeController lastMaze;
    private bool lastReduce;
    private float baseMazeMouse = -1f;
    private float lastMouse = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (FindAnyObjectByType<PauseMenu>() == null)
        {
            new GameObject("PauseMenu").AddComponent<PauseMenu>();
        }
    }

    private bool CanPause()
    {
        GameManager gm = GameManager.Instance;

        if (gm == null || gm.gameOver || gm.currentStage == GameManager.GameStage.Completed)
        {
            return false;
        }

        return !GameCursor.UIOpen && Time.timeScale > 0f;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (paused)
            {
                if (page == 1)
                {
                    page = 0;
                    GameSettings.Save();
                }
                else
                {
                    Resume();
                }
            }
            else if (CanPause())
            {
                Pause();
            }
        }

        if (Time.unscaledTime >= nextApply)
        {
            nextApply = Time.unscaledTime + 1f;
            ApplyToOtherScripts();
        }
    }

    private void Pause()
    {
        paused = true;
        page = 0;
        savedScale = Time.timeScale;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        GameCursor.SetUI(true);
    }

    private void Resume()
    {
        paused = false;
        GameSettings.Save();
        Time.timeScale = savedScale <= 0f ? 1f : savedScale;
        AudioListener.pause = false;
        GameCursor.SetUI(false);
    }

    private void Restart()
    {
        paused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        GameCursor.SetUI(false);

        BowBossFight.Running = false;
        ChristmasEveTimer.Suspended = false;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.RestartGame();
        }
    }

    private void Quit()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // Pushes the settings into scripts that have their own numbers
    private void ApplyToOtherScripts()
    {
        MazeController mc = FindAnyObjectByType<MazeController>();

        if (mc == null)
        {
            return;
        }

        FieldInfo mouse = typeof(MazeController).GetField("mouseSensitivity");
        FieldInfo strobe = typeof(MazeController).GetField("strobeEffects");

        if (mc != lastMaze)
        {
            lastMaze = mc;
            lastReduce = !GameSettings.ReduceFlashing;
            lastMouse = -1f;
            baseMazeMouse = mouse != null ? (float)mouse.GetValue(mc) : -1f;
        }

        if (strobe != null && lastReduce != GameSettings.ReduceFlashing)
        {
            lastReduce = GameSettings.ReduceFlashing;
            strobe.SetValue(mc, !GameSettings.ReduceFlashing);
        }

        if (mouse != null && baseMazeMouse > 0f && !Mathf.Approximately(lastMouse, GameSettings.MouseMult))
        {
            lastMouse = GameSettings.MouseMult;
            mouse.SetValue(mc, baseMazeMouse * GameSettings.MouseMult);
        }
    }

    // ------------------------------------------------------------ screen

    private void Label(Rect r, string text, int size, Color c)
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
        if (!paused)
        {
            return;
        }

        float W = Screen.width;
        float H = Screen.height;

        GUI.color = new Color(0f, 0f, 0f, 0.72f);
        GUI.DrawTexture(new Rect(0, 0, W, H), Texture2D.whiteTexture);
        GUI.color = Color.white;

        float bw = 420f;
        float bh = 62f;
        float x = (W - bw) / 2f;
        float y = H * 0.24f;

        if (page == 0)
        {
            Label(new Rect(0, H * 0.1f, W, 80), "PAUSED", 64, new Color(1f, 0.85f, 0.85f));

            if (Button(new Rect(x, y, bw, bh), "RESUME", new Color(0.3f, 0.8f, 0.3f)))
            {
                Resume();
            }

            if (Button(new Rect(x, y + 76, bw, bh), "SETTINGS", new Color(0.4f, 0.6f, 1f)))
            {
                page = 1;
            }

            bool confirming = Time.unscaledTime < confirmUntil;

            if (Button(new Rect(x, y + 152, bw, bh), confirming ? "CLICK AGAIN TO CONFIRM" : "RESTART GAME",
                       new Color(1f, 0.75f, 0.2f)))
            {
                if (confirming)
                {
                    Restart();
                }
                else
                {
                    confirmUntil = Time.unscaledTime + 3f;
                }
            }

            if (Button(new Rect(x, y + 228, bw, bh), "QUIT", new Color(0.95f, 0.25f, 0.2f)))
            {
                Quit();
            }

            Label(new Rect(0, H - 60, W, 40), "Press Esc to resume", 18, new Color(0.8f, 0.8f, 0.8f));
        }
        else
        {
            Label(new Rect(0, H * 0.1f, W, 80), "SETTINGS", 56, Color.white);

            float sx = (W - 560f) / 2f;
            float sy = y;

            Label(new Rect(sx, sy, 560, 30), "Master volume   " + Mathf.RoundToInt(GameSettings.MasterVolume * 100f) + "%", 22, Color.white);
            GameSettings.MasterVolume = GUI.HorizontalSlider(new Rect(sx, sy + 38, 560, 24), GameSettings.MasterVolume, 0f, 1f);

            Label(new Rect(sx, sy + 80, 560, 30), "Mouse sensitivity   " + GameSettings.MouseMult.ToString("0.0") + "x", 22, Color.white);
            GameSettings.MouseMult = GUI.HorizontalSlider(new Rect(sx, sy + 118, 560, 24), GameSettings.MouseMult, 0.3f, 2.5f);

            Label(new Rect(sx, sy + 160, 560, 30), "Screen shake   " + Mathf.RoundToInt(GameSettings.ShakeMult * 100f) + "%", 22, Color.white);
            GameSettings.ShakeMult = GUI.HorizontalSlider(new Rect(sx, sy + 198, 560, 24), GameSettings.ShakeMult, 0f, 1f);

            GUIStyle tog = new GUIStyle(GUI.skin.toggle);
            tog.fontSize = 22;
            tog.fontStyle = FontStyle.Bold;
            tog.normal.textColor = Color.white;
            tog.onNormal.textColor = Color.white;
            tog.hover.textColor = Color.white;
            tog.onHover.textColor = Color.white;

            GameSettings.ReduceFlashing = GUI.Toggle(new Rect(sx, sy + 245, 560, 36), GameSettings.ReduceFlashing,
                                                      "  Reduce flashing and strobing lights", tog);

            if (Button(new Rect(x, sy + 310, bw, bh), "BACK", new Color(0.4f, 0.6f, 1f)))
            {
                page = 0;
                GameSettings.Save();
            }
        }
    }
}