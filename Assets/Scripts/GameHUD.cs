using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameHUD : MonoBehaviour
{
    public static GameHUD Instance;

    private readonly Color heartFull = new Color(0.95f, 0.15f, 0.2f, 1f);
    private readonly Color heartEmpty = new Color(0.15f, 0.15f, 0.15f, 0.85f);

    private RectTransform canvasRect;
    private Sprite heartSprite;
    private Image[] heartImages;

    private GameObject fightPanel;
    private TextMeshProUGUI fightName;
    private RectTransform hpFill;
    private RectTransform timerFill;
    private Image timerFillImage;
    private TextMeshProUGUI fightInfo;

    private TextMeshProUGUI messageText;
    private float messageTimer;

    private TextMeshProUGUI bannerText;
    private float bannerTimer;

    private Image damageFlash;
    private float flashAmount;

    private GameObject gameOverRoot;
    private bool gameOverShown;
    private int lastHearts = -1;

    // ------------------------------------------------------------ public helpers

    public static void Say(string text, Color color, float seconds)
    {
        if (Instance != null)
        {
            Instance.ShowMessage(text, color, seconds);
        }
    }

    public static void Banner(string text, float seconds)
    {
        if (Instance != null)
        {
            Instance.ShowBanner(text, seconds);
        }
    }

    private void ShowMessage(string text, Color color, float seconds)
    {
        messageText.text = text;
        messageText.color = color;
        messageTimer = seconds;
    }

    private void ShowBanner(string text, float seconds)
    {
        bannerText.text = text;
        bannerTimer = seconds;
    }

    // ------------------------------------------------------------ building the UI

    private void Awake()
    {
        Instance = this;

        GameObject canvasObj = new GameObject("GameHUDCanvas",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasRect = canvasObj.GetComponent<RectTransform>();

        heartSprite = MakeHeartSprite();

        // Red flash when hurt
        RectTransform flashRect = MakeRect("DamageFlash", canvasRect,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        damageFlash = flashRect.gameObject.AddComponent<Image>();
        damageFlash.color = new Color(1f, 0f, 0f, 0f);
        damageFlash.raycastTarget = false;

        BuildFightPanel();

        messageText = MakeText("Message", canvasRect, new Vector2(0.5f, 0.5f),
            new Vector2(0f, 220f), new Vector2(1100f, 80f), "", 46f, Color.white);

        bannerText = MakeText("Banner", canvasRect, new Vector2(0.5f, 0.5f),
            new Vector2(0f, 90f), new Vector2(1700f, 220f), "", 96f, new Color(1f, 0.85f, 0.2f));
        bannerText.fontStyle = FontStyles.Bold;

        BuildGameOver();
    }

    private void BuildFightPanel()
    {
        Vector2 top = new Vector2(0.5f, 1f);

        RectTransform panel = MakeRect("FightPanel", canvasRect, top, top, top,
            new Vector2(0f, -20f), new Vector2(660f, 130f));
        fightPanel = panel.gameObject;

        Image bg = fightPanel.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.6f);
        bg.raycastTarget = false;

        fightName = MakeText("Name", panel, top, new Vector2(0f, -6f),
            new Vector2(620f, 36f), "ENEMY", 30f, Color.white);

        Image hpBg = MakeImage("HpBar", panel, top, new Vector2(0f, -48f),
            new Vector2(620f, 22f), new Color(0.2f, 0.05f, 0.05f, 1f));
        Image hpFillImage;
        hpFill = MakeFill(hpBg.transform, new Color(0.9f, 0.2f, 0.2f), out hpFillImage);

        Image timerBg = MakeImage("TimerBar", panel, top, new Vector2(0f, -78f),
            new Vector2(620f, 14f), new Color(0.1f, 0.1f, 0.1f, 1f));
        timerFill = MakeFill(timerBg.transform, new Color(0.3f, 0.9f, 0.3f), out timerFillImage);

        fightInfo = MakeText("Info", panel, top, new Vector2(0f, -96f),
            new Vector2(620f, 28f), "", 22f, Color.white);

        fightPanel.SetActive(false);
    }

    private void BuildGameOver()
    {
        Vector2 mid = new Vector2(0.5f, 0.5f);

        RectTransform root = MakeRect("GameOver", canvasRect,
            Vector2.zero, Vector2.one, mid, Vector2.zero, Vector2.zero);
        gameOverRoot = root.gameObject;

        Image overlay = gameOverRoot.AddComponent<Image>();
        overlay.color = new Color(0f, 0f, 0f, 0.85f);

        TextMeshProUGUI title = MakeText("Title", root, mid, new Vector2(0f, 80f),
            new Vector2(1400f, 220f), "GAME OVER", 170f, new Color(0.95f, 0.1f, 0.1f));
        title.fontStyle = FontStyles.Bold;

        MakeText("Sub", root, mid, new Vector2(0f, -40f),
            new Vector2(1200f, 60f), "Santa ran out of hearts...", 40f, Color.white);

        RectTransform btnRect = MakeRect("RestartButton", root, mid, mid, mid,
            new Vector2(0f, -150f), new Vector2(360f, 90f));

        Image btnImage = btnRect.gameObject.AddComponent<Image>();
        btnImage.color = new Color(0.92f, 0.92f, 0.92f, 1f);

        Button btn = btnRect.gameObject.AddComponent<Button>();
        btn.targetGraphic = btnImage;
        btn.onClick.AddListener(Restart);

        MakeText("Label", btnRect, mid, Vector2.zero, new Vector2(340f, 80f),
            "RESTART  (R)", 40f, new Color(0.1f, 0.1f, 0.1f));

        gameOverRoot.SetActive(false);
    }

    private void Restart()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.RestartGame();
        }
    }

    private void EnsureHearts(int count)
    {
        if (heartImages != null && heartImages.Length == count)
        {
            return;
        }

        heartImages = new Image[count];

        for (int i = 0; i < count; i++)
        {
            Image h = MakeImage("Heart" + i, canvasRect, new Vector2(0f, 1f),
                new Vector2(30f + i * 70f, -30f), new Vector2(60f, 60f), heartFull);
            h.sprite = heartSprite;
            h.preserveAspect = true;
            heartImages[i] = h;
        }
    }

    // ------------------------------------------------------------ per-frame

    private void Update()
    {
        GameManager gm = GameManager.Instance;

        if (gm == null)
        {
            return;
        }

        EnsureHearts(gm.maxHearts);

        if (lastHearts < 0)
        {
            lastHearts = gm.hearts;
        }

        for (int i = 0; i < heartImages.Length; i++)
        {
            heartImages[i].color = (i < gm.hearts) ? heartFull : heartEmpty;
        }

        if (gm.hearts < lastHearts)
        {
            flashAmount = 0.55f;
        }

        lastHearts = gm.hearts;

        UpdateFlash();
        UpdateFightPanel(gm);
        UpdateMessages();

        if (gm.gameOver)
        {
            if (!gameOverShown)
            {
                gameOverShown = true;
                gameOverRoot.SetActive(true);
                fightPanel.SetActive(false);
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                Restart();
            }
        }
    }

    private void UpdateFlash()
    {
        if (flashAmount <= 0f)
        {
            return;
        }

        flashAmount -= Time.deltaTime * 0.8f;

        Color c = damageFlash.color;
        c.a = Mathf.Max(0f, flashAmount);
        damageFlash.color = c;
    }

    private void UpdateFightPanel(GameManager gm)
    {
        CombatTarget t = CombatTarget.Current;
        bool show = t != null && t.InFight && !gm.gameOver;

        if (fightPanel.activeSelf != show)
        {
            fightPanel.SetActive(show);
        }

        if (!show)
        {
            return;
        }

        fightName.text = t.displayName;

        SetFill(hpFill, 1f - (float)t.TotalClicks / t.clicksToKill);

        float timeRatio = t.WindowLength > 0f ? t.WindowTimeLeft / t.WindowLength : 0f;
        SetFill(timerFill, timeRatio);
        timerFillImage.color = Color.Lerp(
            new Color(0.95f, 0.2f, 0.2f), new Color(0.3f, 0.9f, 0.3f), timeRatio);

        fightInfo.text = "Clicks " + t.WindowClicks + "/" + t.requiredClicks +
                         "   -   it hits you in " + Mathf.Max(0f, t.WindowTimeLeft).ToString("0.0") + "s" +
                         "   -   HP " + (t.clicksToKill - t.TotalClicks);
    }

    private void UpdateMessages()
    {
        if (messageTimer > 0f)
        {
            messageTimer -= Time.deltaTime;

            Color c = messageText.color;
            c.a = Mathf.Clamp01(messageTimer / 0.5f);
            messageText.color = c;

            if (messageTimer <= 0f)
            {
                messageText.text = "";
            }
        }

        if (bannerTimer > 0f)
        {
            bannerTimer -= Time.deltaTime;

            Color c = bannerText.color;
            c.a = Mathf.Clamp01(bannerTimer / 0.8f);
            bannerText.color = c;

            float pulse = 1f + Mathf.Sin(Time.time * 9f) * 0.07f;
            bannerText.rectTransform.localScale = Vector3.one * pulse;

            if (bannerTimer <= 0f)
            {
                bannerText.text = "";
            }
        }
    }

    // ------------------------------------------------------------ UI builders

    private RectTransform MakeRect(string objName, Transform parent, Vector2 anchorMin,
                                   Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        return rt;
    }

    private Image MakeImage(string objName, Transform parent, Vector2 anchor,
                            Vector2 anchoredPos, Vector2 size, Color color)
    {
        RectTransform rt = MakeRect(objName, parent, anchor, anchor, anchor, anchoredPos, size);

        Image img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private TextMeshProUGUI MakeText(string objName, Transform parent, Vector2 anchor,
                                     Vector2 anchoredPos, Vector2 size, string text,
                                     float fontSize, Color color)
    {
        RectTransform rt = MakeRect(objName, parent, anchor, anchor, anchor, anchoredPos, size);

        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        return t;
    }

    private RectTransform MakeFill(Transform parent, Color color, out Image image)
    {
        RectTransform rt = MakeRect("Fill", parent, Vector2.zero, Vector2.one,
            new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);

        image = rt.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rt;
    }

    private void SetFill(RectTransform fill, float ratio)
    {
        fill.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
    }

    private Sprite MakeHeartSprite()
    {
        int n = 64;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color[] px = new Color[n * n];

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 3f - 1.5f;
                float v = (y + 0.5f) / n * 3f - 1.3f;

                float a = u * u + v * v - 1f;
                bool inside = a * a * a - u * u * v * v * v <= 0f;

                px[y * n + x] = inside ? Color.white : new Color(1f, 1f, 1f, 0f);
            }
        }

        tex.SetPixels(px);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }
}