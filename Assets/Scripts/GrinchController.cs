using System.Collections;
using UnityEngine;

public class GrinchController : CombatTarget
{
    public DialogueManager dialogueManager;

    [Header("Phase 1 difficulty")]
    public int fightClicks = 70;
    public int fightRequiredClicks = 12;
    public float fightWindow = 4f;
    public float fightGrace = 1.5f;
    public float strafeSpeed = 1.3f;       // 0 = he stands still
    public float strafeDistance = 2.2f;

    [Header("Phase 2 (the Grinch gets angry)")]
    public bool secondPhase = true;
    public int phase2Clicks = 100;
    public int phase2RequiredClicks = 16;
    public float phase2Window = 4.5f;
    public float phase2Grace = 3f;
    public float phase2Scale = 1.25f;
    public float phase2StrafeSpeed = 2.2f;
    public float phase2StrafeDistance = 3.2f;
    public Color phase2Color = new Color(0.95f, 0.3f, 0.25f);

    private bool dialogueStarted = false;
    private bool inPhase2 = false;

    private Renderer rend;
    private Color baseColor = Color.white;
    private Color flashColor = Color.white;
    private float flashTimer;

    private Vector3 baseHome;
    private bool baseSet = false;
    private float strafeTime = 0f;

    public GrinchController()
    {
        displayName = "THE GRINCH";
        clicksToKill = 70;
        requiredClicks = 12;
        windowSeconds = 4f;
        gracePeriod = 1.5f;
        lungeDistance = 2f;
    }

    private void Awake()
    {
        rend = GetComponentInChildren<Renderer>();

        if (rend != null)
        {
            baseColor = rend.material.color;
        }

        // These override any old numbers saved in the scene
        clicksToKill = fightClicks;
        requiredClicks = fightRequiredClicks;
        windowSeconds = fightWindow;
        gracePeriod = fightGrace;
    }

    public override void Interact()
    {
        if (Defeated)
        {
            return;
        }

        GameManager.GameStage stage = GameManager.Instance.currentStage;

        if (stage == GameManager.GameStage.ChoosingPath)
        {
            if (!dialogueStarted)
            {
                dialogueStarted = true;
                dialogueManager.StartGrinchDialogue();
            }
        }
        else if (stage == GameManager.GameStage.FightingGrinch)
        {
            RegisterClick();
        }
    }

    // Called by the Fight button
    public void StartFight()
    {
        GameManager.Instance.StartFight();
        BeginFight();
    }

    // Called by the Maze button
    public void ChooseMaze()
    {
        GameManager.Instance.StartMaze();
        dialogueManager.CloseDialogue();
    }

    protected override void OnFightStarted()
    {
        baseHome = homePosition;
        baseSet = true;
        strafeTime = 0f;

        GameHUD.Say("Click the Grinch! " + requiredClicks + " clicks every " +
                    Mathf.RoundToInt(windowSeconds) + " seconds - and he moves!", Color.white, 3.5f);
    }

    // The Grinch dodges from side to side while you fight
    protected override void FightTick()
    {
        if (!baseSet)
        {
            baseHome = homePosition;
            baseSet = true;
        }

        float speed = inPhase2 ? phase2StrafeSpeed : strafeSpeed;
        float dist = inPhase2 ? phase2StrafeDistance : strafeDistance;

        if (speed <= 0f || dist <= 0f)
        {
            return;
        }

        strafeTime += Time.deltaTime * speed;

        Vector3 toSanta = santa != null ? santa.position - baseHome : Vector3.forward;
        toSanta.y = 0f;

        if (toSanta.sqrMagnitude < 0.01f)
        {
            toSanta = Vector3.forward;
        }

        Vector3 side = Vector3.Cross(Vector3.up, toSanta.normalized);
        Vector3 newHome = baseHome + side * Mathf.Sin(strafeTime) * dist;

        Vector3 delta = newHome - homePosition;
        homePosition = newHome;
        transform.position += delta;
    }

    protected override void OnHit()
    {
        flashColor = Color.white;
        flashTimer = 0.08f;
    }

    protected override void OnAttack()
    {
        GameHUD.Say("THE GRINCH HIT YOU!", new Color(1f, 0.3f, 0.3f), 1.6f);
        flashColor = new Color(1f, 0.2f, 0.2f);
        flashTimer = 0.35f;
    }

    // The first time his health runs out, he gets angry instead of losing
    protected override bool OnWouldDefeat()
    {
        if (!secondPhase || inPhase2)
        {
            return true;
        }

        inPhase2 = true;

        displayName = "THE GRINCH (ENRAGED)";
        baseColor = phase2Color;

        RestartFight(phase2Clicks, phase2RequiredClicks, phase2Window, phase2Grace);

        GameHUD.Banner("THE GRINCH IS ANGRY!", 3f);
        GameHUD.Say("Phase 2! " + phase2RequiredClicks + " clicks every " +
                    Mathf.RoundToInt(phase2Window) + " seconds!", new Color(1f, 0.4f, 0.4f), 4f);

        StartCoroutine(Enrage());

        return false;
    }

    private IEnumerator Enrage()
    {
        Vector3 from = transform.localScale;
        Vector3 to = from * phase2Scale;

        float t = 0f;

        while (t < 0.6f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 0.6f);

            transform.localScale = Vector3.Lerp(from, to, k);
            transform.position += Random.insideUnitSphere * 0.05f * (1f - k);

            yield return null;
        }
    }

    protected override void OnDefeated()
    {
        flashTimer = 0f;

        GameManager.Instance.WinFight();

        GameHUD.Banner("YOU DEFEATED THE GRINCH!", 6f);
        Celebration.Play(transform.position);

        StartCoroutine(KnockedOut());
        Invoke(nameof(ShowVictory), 4f);
    }

    private void ShowVictory()
    {
        if (dialogueManager != null)
        {
            dialogueManager.ShowVictoryDialogue();
        }
    }

    private void LateUpdate()
    {
        if (rend == null)
        {
            return;
        }

        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            rend.material.color = flashColor;
        }
        else
        {
            rend.material.color = baseColor;
        }
    }

    private IEnumerator KnockedOut()
    {
        // Spin and hop
        float t = 0f;

        while (t < 1.2f)
        {
            t += Time.deltaTime;
            transform.Rotate(0f, 720f * Time.deltaTime, 0f);

            Vector3 p = homePosition;
            p.y += Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2f)) * 0.8f;
            transform.position = p;

            yield return null;
        }

        // Fall over onto his back
        Quaternion from = transform.rotation;
        Quaternion to = Quaternion.Euler(-90f, transform.eulerAngles.y, 0f);
        Vector3 startPos = homePosition;
        Vector3 endPos = homePosition + Vector3.down * 0.9f;

        t = 0f;

        while (t < 0.6f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 0.6f);

            transform.rotation = Quaternion.Slerp(from, to, k);
            transform.position = Vector3.Lerp(startPos, endPos, k);

            yield return null;
        }
    }
}