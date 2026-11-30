using TMPro;
using UnityEngine;

public class GameClock : MonoBehaviour
{
    public bool enableClock = true;
    public float minutes = 15f;
    public float bonusSecondsForFight = 60f;

    private float timeLeft;
    private bool ended = false;
    private bool warned = false;
    private bool first = true;
    private GameManager.GameStage lastStage;
    private TextMeshProUGUI text;

    private void Start()
    {
        timeLeft = minutes * 60f;
        BuildUI();
    }

    private void BuildUI()
    {
        GameObject c = new GameObject("ClockCanvas");
        Canvas canvas = c.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 190;

        UnityEngine.UI.CanvasScaler scaler = c.AddComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject t = new GameObject("ClockText", typeof(RectTransform));
        t.transform.SetParent(c.transform, false);

        RectTransform rt = t.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -25f);
        rt.sizeDelta = new Vector2(500f, 70f);

        text = t.AddComponent<TextMeshProUGUI>();
        text.fontSize = 48;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.text = "";
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;

        if (gm == null || !enableClock || text == null)
        {
            return;
        }

        GameManager.GameStage stage = gm.currentStage;

        if (first)
        {
            first = false;
            lastStage = stage;
        }

        // The clock starts after the letter is closed
        if (stage == GameManager.GameStage.OpeningLetter)
        {
            text.text = "";
            lastStage = stage;
            return;
        }

        if (stage == GameManager.GameStage.Completed || gm.gameOver || ended)
        {
            ShowTime();
            return;
        }

        // Bonus time for beating the Grinch
        if (stage != lastStage)
        {
            if (stage == GameManager.GameStage.CollectingPresents)
            {
                timeLeft += bonusSecondsForFight;
                GameHUD.Say("Grinch beaten! +" + Mathf.RoundToInt(bonusSecondsForFight) + " seconds!",
                            new Color(0.6f, 1f, 0.6f), 3f);
            }

            lastStage = stage;
        }

        // Pause while a menu or dialogue is open
        if (!GameCursor.UIOpen)
        {
            timeLeft -= Time.deltaTime;
        }

        if (!warned && timeLeft <= 60f)
        {
            warned = true;
            GameHUD.Say("1 minute left!", new Color(1f, 0.4f, 0.4f), 3f);
        }

        if (timeLeft <= 0f)
        {
            timeLeft = 0f;
            ended = true;
            gm.gameOver = true;
            GameCursor.SetUI(true);
            GameHUD.Say("Time's up! Christmas is ruined!", new Color(1f, 0.4f, 0.4f), 5f);
            Debug.Log("OUT OF TIME - GAME OVER");
        }

        ShowTime();
    }

    private void ShowTime()
    {
        int total = Mathf.CeilToInt(timeLeft);
        int m = total / 60;
        int s = total % 60;

        text.text = "Time: " + m + ":" + s.ToString("00");

        if (timeLeft <= 60f)
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 6f);
            text.color = new Color(1f, 0.25f, 0.25f) * pulse + new Color(0f, 0f, 0f, 1f);
        }
        else if (timeLeft <= 120f)
        {
            text.color = new Color(1f, 0.85f, 0.3f);
        }
        else
        {
            text.color = Color.white;
        }
    }
}