using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class GameExtras : MonoBehaviour
{
    [Header("Turn parts on or off")]
    public bool showCounter = true;
    public bool showEndScreens = true;
    public bool snow = true;
    public bool sounds = true;

    private TextMeshProUGUI counterText;
    private GameObject winPanel;
    private GameObject losePanel;
    private Canvas canvas;

    private AudioSource audioSource;
    private AudioClip pickupClip;
    private AudioClip deliverClip;
    private AudioClip winClip;
    private AudioClip loseClip;

    private Transform snowTransform;

    private int lastCollected = 0;
    private int lastDelivered = 0;
    private bool winShown = false;
    private bool loseShown = false;

    private void Start()
    {
        BuildCanvas();
        BuildSounds();

        if (snow)
        {
            BuildSnow();
        }
    }

    // ---------------------------------------------------------------- UI

    private void BuildCanvas()
    {
        if (FindAnyObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        GameObject c = new GameObject("ExtrasCanvas");
        canvas = c.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;

        CanvasScaler scaler = c.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        c.AddComponent<GraphicRaycaster>();

        // Counter
        GameObject t = new GameObject("PresentCounter", typeof(RectTransform));
        t.transform.SetParent(c.transform, false);

        RectTransform rt = t.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-30f, -30f);
        rt.sizeDelta = new Vector2(500f, 70f);

        counterText = t.AddComponent<TextMeshProUGUI>();
        counterText.fontSize = 44;
        counterText.fontStyle = FontStyles.Bold;
        counterText.alignment = TextAlignmentOptions.TopRight;
        counterText.color = Color.white;
        counterText.raycastTarget = false;
        counterText.text = "";

        // End screens
        winPanel = MakePanel("You saved Christmas!",
                             "Every present was delivered. The Whos will have a merry Christmas!",
                             new Color(0.05f, 0.35f, 0.15f, 0.92f), "Play Again");

        losePanel = MakePanel("Game Over",
                              "The Grinch got you this time. Santa needs another try!",
                              new Color(0.45f, 0.05f, 0.05f, 0.92f), "Try Again");

        winPanel.SetActive(false);
        losePanel.SetActive(false);
    }

    private GameObject MakePanel(string title, string message, Color color, string buttonText)
    {
        GameObject p = new GameObject(title + " Panel", typeof(RectTransform));
        p.transform.SetParent(canvas.transform, false);

        RectTransform pr = p.GetComponent<RectTransform>();
        pr.anchorMin = Vector2.zero;
        pr.anchorMax = Vector2.one;
        pr.offsetMin = Vector2.zero;
        pr.offsetMax = Vector2.zero;

        Image bg = p.AddComponent<Image>();
        bg.color = color;

        MakeText(p.transform, title, 100, new Vector2(0f, 0.55f), new Vector2(1f, 0.8f), FontStyles.Bold);
        MakeText(p.transform, message, 42, new Vector2(0.1f, 0.4f), new Vector2(0.9f, 0.55f), FontStyles.Normal);

        // Button
        GameObject b = new GameObject("Button", typeof(RectTransform));
        b.transform.SetParent(p.transform, false);

        RectTransform br = b.GetComponent<RectTransform>();
        br.anchorMin = new Vector2(0.5f, 0.25f);
        br.anchorMax = new Vector2(0.5f, 0.25f);
        br.sizeDelta = new Vector2(380f, 100f);

        Image bi = b.AddComponent<Image>();
        bi.color = new Color(1f, 1f, 1f, 0.95f);

        Button btn = b.AddComponent<Button>();
        btn.targetGraphic = bi;
        btn.onClick.AddListener(Restart);

        GameObject bt = new GameObject("Text", typeof(RectTransform));
        bt.transform.SetParent(b.transform, false);

        RectTransform btr = bt.GetComponent<RectTransform>();
        btr.anchorMin = Vector2.zero;
        btr.anchorMax = Vector2.one;
        btr.offsetMin = Vector2.zero;
        btr.offsetMax = Vector2.zero;

        TextMeshProUGUI tt = bt.AddComponent<TextMeshProUGUI>();
        tt.text = buttonText;
        tt.fontSize = 48;
        tt.fontStyle = FontStyles.Bold;
        tt.alignment = TextAlignmentOptions.Center;
        tt.color = new Color(0.15f, 0.15f, 0.15f);
        tt.raycastTarget = false;

        return p;
    }

    private void MakeText(Transform parent, string text, float size, Vector2 min, Vector2 max, FontStyles style)
    {
        GameObject g = new GameObject("Text", typeof(RectTransform));
        g.transform.SetParent(parent, false);

        RectTransform r = g.GetComponent<RectTransform>();
        r.anchorMin = min;
        r.anchorMax = max;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;

        TextMeshProUGUI t = g.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
    }

    private void Restart()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.RestartGame();
        }
    }

    // ------------------------------------------------------------- Sounds

    private void BuildSounds()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 0f;
        audioSource.playOnAwake = false;

        pickupClip = MakeTones(new float[] { 880f, 1320f }, 0.25f, 0.35f);
        deliverClip = MakeTones(new float[] { 660f, 880f, 1100f }, 0.45f, 0.35f);
        winClip = MakeTones(new float[] { 523f, 659f, 784f, 1047f, 784f, 1047f }, 1.6f, 0.4f);
        loseClip = MakeTones(new float[] { 330f, 262f, 196f }, 1.2f, 0.4f);
    }

    private AudioClip MakeTones(float[] freqs, float seconds, float volume)
    {
        int rate = 44100;
        int total = (int)(rate * seconds);
        float[] data = new float[total];
        int per = Mathf.Max(1, total / freqs.Length);

        for (int i = 0; i < total; i++)
        {
            int idx = Mathf.Min(i / per, freqs.Length - 1);
            float local = (i - idx * per) / (float)per;
            float env = Mathf.Exp(-3.5f * local);
            data[i] = Mathf.Sin(2f * Mathf.PI * freqs[idx] * i / rate) * env * volume;
        }

        AudioClip clip = AudioClip.Create("tone", total, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private void Play(AudioClip clip)
    {
        if (sounds && clip != null && audioSource != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }

    // --------------------------------------------------------------- Snow

    private void BuildSnow()
    {
        GameObject go = new GameObject("Snow");
        snowTransform = go.transform;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop();

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.startLifetime = 9f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.startColor = Color.white;
        main.maxParticles = 2000;
        main.gravityModifier = 0.07f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 180f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(45f, 1f, 45f);

        ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");

        if (sh == null)
        {
            sh = Shader.Find("Sprites/Default");
        }

        ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();

        if (sh != null)
        {
            pr.material = new Material(sh);
        }

        ps.Play();
    }

    private void LateUpdate()
    {
        if (snowTransform != null && Camera.main != null)
        {
            snowTransform.position = Camera.main.transform.position + Vector3.up * 12f;
        }
    }

    // ------------------------------------------------------------- Update

    private void Update()
    {
        GameManager gm = GameManager.Instance;

        if (gm == null)
        {
            return;
        }

        // Counter
        if (counterText != null)
        {
            if (!showCounter || gm.currentStage == GameManager.GameStage.OpeningLetter)
            {
                counterText.text = "";
            }
            else if (gm.currentStage == GameManager.GameStage.DrivingDownMountain ||
                     gm.currentStage == GameManager.GameStage.DeliveringPresents ||
                     gm.currentStage == GameManager.GameStage.ReturningToSled ||
                     gm.currentStage == GameManager.GameStage.Completed)
            {
                counterText.text = "Delivered: " + gm.presentsDelivered + "/" + gm.totalPresents;
            }
            else
            {
                counterText.text = "Presents: " + gm.presentsCollected + "/" + gm.totalPresents;
            }
        }

        // Sounds for new presents
        if (gm.presentsCollected > lastCollected)
        {
            Play(pickupClip);
        }

        if (gm.presentsDelivered > lastDelivered)
        {
            Play(deliverClip);
        }

        lastCollected = gm.presentsCollected;
        lastDelivered = gm.presentsDelivered;

        // Win
        if (gm.currentStage == GameManager.GameStage.Completed && !winShown)
        {
            winShown = true;
            Play(winClip);

            // If you already made your own victory panel, don't show a second one
            if (showEndScreens && gm.victoryPanel == null)
            {
                winPanel.SetActive(true);
                GameCursor.SetUI(true);
            }
        }

        // Lose
        if (gm.gameOver && !loseShown)
        {
            loseShown = true;
            Play(loseClip);

            if (showEndScreens)
            {
                losePanel.SetActive(true);
                GameCursor.SetUI(true);
            }
        }
    }
}