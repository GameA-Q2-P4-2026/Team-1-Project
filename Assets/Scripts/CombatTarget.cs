using UnityEngine;

public abstract class CombatTarget : Interactable
{
    // Only one fight runs at a time
    public static CombatTarget Current;

    [Header("Fight rules")]
    public string displayName = "Enemy";
    public int clicksToKill = 20;
    public int requiredClicks = 5;     // you need this many clicks...
    public float windowSeconds = 1f;   // ...within this many seconds
    public float gracePeriod = 1.5f;   // extra time before the very first attack
    public float lungeDistance = 1.5f;

    public bool InFight { get; private set; }
    public bool Defeated { get; private set; }
    public int TotalClicks { get; private set; }
    public int WindowClicks { get; private set; }
    public float WindowTimeLeft { get; private set; }
    public float WindowLength { get; private set; }

    protected Transform santa;
    protected Vector3 homePosition;

    private bool firstWindow;
    private bool lunging;
    private float lungeTimer;
    private const float LungeDuration = 0.35f;

    // Hooks for the Grinch and monsters
    protected virtual void IdleTick() { }
    protected virtual void FightTick() { }
    protected virtual void OnFightStarted() { }
    protected virtual void OnHit() { }
    protected virtual void OnAttack() { }
    protected virtual void OnFightCancelled() { }
    protected abstract void OnDefeated();

    // NEW: return false to NOT defeat the target yet (for a second phase).
    // If you return false you must call RestartFight(...) first.
    protected virtual bool OnWouldDefeat() { return true; }

    // NEW: starts a fresh health bar with new rules (used for phase 2)
    protected void RestartFight(int newClicksToKill, int newRequiredClicks, float newWindowSeconds, float newGrace)
    {
        clicksToKill = newClicksToKill;
        requiredClicks = newRequiredClicks;
        windowSeconds = newWindowSeconds;
        gracePeriod = newGrace;

        TotalClicks = 0;
        firstWindow = true;
        StartWindow();
    }

    // NOTE: classes that inherit from this must NOT define their own Start() or Update().
    private void Start()
    {
        homePosition = transform.position;

        SantaMovement sm = FindAnyObjectByType<SantaMovement>();
        if (sm != null)
        {
            santa = sm.transform;
        }
    }

    public bool BeginFight()
    {
        if (Defeated)
        {
            return false;
        }

        if (InFight)
        {
            return true;
        }

        if (Current != null && Current != this)
        {
            return false;
        }

        Current = this;
        InFight = true;
        TotalClicks = 0;
        firstWindow = true;
        StartWindow();
        OnFightStarted();
        return true;
    }

    private void StartWindow()
    {
        WindowClicks = 0;
        WindowLength = windowSeconds + (firstWindow ? gracePeriod : 0f);
        WindowTimeLeft = WindowLength;
    }

    protected void RegisterClick()
    {
        if (!InFight || Defeated)
        {
            return;
        }

        if (GameManager.Instance.gameOver)
        {
            return;
        }

        TotalClicks++;
        WindowClicks++;
        OnHit();

        if (TotalClicks >= clicksToKill)
        {
            if (OnWouldDefeat())
            {
                Defeat();
            }

            return;
        }

        if (WindowClicks >= requiredClicks)
        {
            firstWindow = false;
            StartWindow();
        }
    }

    private void Defeat()
    {
        Defeated = true;
        InFight = false;

        if (Current == this)
        {
            Current = null;
        }

        OnDefeated();
    }

    protected void CancelFight()
    {
        if (!InFight)
        {
            return;
        }

        InFight = false;
        TotalClicks = 0;

        if (Current == this)
        {
            Current = null;
        }

        OnFightCancelled();
    }

    private void Attack()
    {
        GameManager.Instance.LoseHeart();
        lunging = true;
        lungeTimer = LungeDuration;
        OnAttack();
    }

    protected float FlatDistanceToSanta()
    {
        if (santa == null)
        {
            return float.MaxValue;
        }

        Vector3 d = santa.position - transform.position;
        d.y = 0f;
        return d.magnitude;
    }

    private void Update()
    {
        UpdateLunge();

        if (Defeated || GameManager.Instance == null)
        {
            return;
        }

        if (!InFight)
        {
            IdleTick();
            return;
        }

        // Pause while a panel is open or after Game Over
        if (GameCursor.UIOpen || GameManager.Instance.gameOver)
        {
            return;
        }

        FightTick();

        if (!InFight)
        {
            return;
        }

        WindowTimeLeft -= Time.deltaTime;

        if (WindowTimeLeft <= 0f)
        {
            Attack();
            firstWindow = false;
            StartWindow();
        }
    }

    private void UpdateLunge()
    {
        if (!lunging)
        {
            return;
        }

        lungeTimer -= Time.deltaTime;

        if (lungeTimer <= 0f)
        {
            lunging = false;
            transform.position = homePosition;
            return;
        }

        float k = Mathf.Sin(Mathf.Clamp01(1f - lungeTimer / LungeDuration) * Mathf.PI);

        Vector3 dir = Vector3.zero;
        if (santa != null)
        {
            dir = santa.position - homePosition;
            dir.y = 0f;
            dir.Normalize();
        }

        transform.position = homePosition + dir * lungeDistance * k;
    }
}