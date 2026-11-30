using System.Collections;
using UnityEngine;

public class MobController : CombatTarget
{
    public float aggroRange = 4.5f;   // starts attacking when Santa gets this close
    public float leashRange = 10f;    // if Santa runs this far away, the fight resets

    private Transform visual;
    private Renderer[] renderers;
    private Color[] baseColors;
    private float flashTimer;
    private bool flashApplied;
    private float wobblePhase;

    public MobController()
    {
        displayName = "MAZE MONSTER";
        clicksToKill = 20;
        requiredClicks = 5;
        windowSeconds = 1f;
        gracePeriod = 1.5f;
        lungeDistance = 1.2f;
    }

    // Builds a monster from simple shapes
    public static MobController Spawn(Vector3 position, Transform parent, Color bodyColor)
    {
        GameObject root = new GameObject("MazeMob");
        root.transform.SetParent(parent, false);
        root.transform.position = position;

        CapsuleCollider col = root.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 0.9f, 0f);
        col.height = 1.8f;
        col.radius = 0.7f;

        MobController mob = root.AddComponent<MobController>();
        mob.BuildVisual(bodyColor);
        return mob;
    }

    private void BuildVisual(Color body)
    {
        wobblePhase = Random.value * 6.28f;

        GameObject v = new GameObject("Visual");
        v.transform.SetParent(transform, false);
        visual = v.transform;

        Color dark = new Color(0.12f, 0.06f, 0.1f);

        Part(PrimitiveType.Sphere, "Body", new Vector3(0f, 0.85f, 0f), Vector3.one * 1.3f, body);

        Part(PrimitiveType.Sphere, "EyeL", new Vector3(-0.28f, 1.1f, 0.5f), Vector3.one * 0.3f, Color.white);
        Part(PrimitiveType.Sphere, "EyeR", new Vector3(0.28f, 1.1f, 0.5f), Vector3.one * 0.3f, Color.white);
        Part(PrimitiveType.Sphere, "PupilL", new Vector3(-0.28f, 1.1f, 0.65f), Vector3.one * 0.13f, Color.black);
        Part(PrimitiveType.Sphere, "PupilR", new Vector3(0.28f, 1.1f, 0.65f), Vector3.one * 0.13f, Color.black);

        GameObject browL = Part(PrimitiveType.Cube, "BrowL", new Vector3(-0.28f, 1.35f, 0.55f), new Vector3(0.38f, 0.07f, 0.07f), dark);
        browL.transform.localRotation = Quaternion.Euler(0f, 0f, -20f);
        GameObject browR = Part(PrimitiveType.Cube, "BrowR", new Vector3(0.28f, 1.35f, 0.55f), new Vector3(0.38f, 0.07f, 0.07f), dark);
        browR.transform.localRotation = Quaternion.Euler(0f, 0f, 20f);

        Part(PrimitiveType.Cube, "Mouth", new Vector3(0f, 0.7f, 0.6f), new Vector3(0.5f, 0.12f, 0.07f), new Color(0.35f, 0.02f, 0.05f));
        Part(PrimitiveType.Cube, "Tooth", new Vector3(-0.12f, 0.76f, 0.64f), new Vector3(0.08f, 0.1f, 0.05f), Color.white);
        Part(PrimitiveType.Cube, "Tooth", new Vector3(0.12f, 0.76f, 0.64f), new Vector3(0.08f, 0.1f, 0.05f), Color.white);

        GameObject hornL = Part(PrimitiveType.Cube, "HornL", new Vector3(-0.4f, 1.55f, 0f), new Vector3(0.14f, 0.45f, 0.14f), new Color(0.95f, 0.9f, 0.75f));
        hornL.transform.localRotation = Quaternion.Euler(0f, 0f, 25f);
        GameObject hornR = Part(PrimitiveType.Cube, "HornR", new Vector3(0.4f, 1.55f, 0f), new Vector3(0.14f, 0.45f, 0.14f), new Color(0.95f, 0.9f, 0.75f));
        hornR.transform.localRotation = Quaternion.Euler(0f, 0f, -25f);

        Part(PrimitiveType.Sphere, "FootL", new Vector3(-0.3f, 0.12f, 0.1f), new Vector3(0.35f, 0.22f, 0.5f), dark);
        Part(PrimitiveType.Sphere, "FootR", new Vector3(0.3f, 0.12f, 0.1f), new Vector3(0.35f, 0.22f, 0.5f), dark);

        renderers = visual.GetComponentsInChildren<Renderer>();
        baseColors = new Color[renderers.Length];

        for (int i = 0; i < renderers.Length; i++)
        {
            baseColors[i] = renderers[i].material.color;
        }
    }

    private GameObject Part(PrimitiveType type, string partName, Vector3 pos, Vector3 scale, Color color)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = partName;

        Collider c = go.GetComponent<Collider>();
        if (c != null)
        {
            Destroy(c);
        }

        go.transform.SetParent(visual, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().material.color = color;
        return go;
    }

    public override void Interact()
    {
        if (Defeated)
        {
            return;
        }

        if (GameManager.Instance.currentStage != GameManager.GameStage.Maze)
        {
            return;
        }

        if (!InFight && !BeginFight())
        {
            return;
        }

        RegisterClick();
    }

    protected override void IdleTick()
    {
        if (santa == null || visual == null)
        {
            return;
        }

        if (GameManager.Instance.currentStage != GameManager.GameStage.Maze ||
            GameManager.Instance.gameOver)
        {
            return;
        }

        float d = FlatDistanceToSanta();

        // Gentle idle wobble, and watch Santa when he is near
        visual.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 2f + wobblePhase) * 0.05f, 0f);

        if (d < 12f)
        {
            FaceSanta();
        }

        if (d <= aggroRange)
        {
            BeginFight();
        }
    }

    protected override void FightTick()
    {
        if (santa == null || visual == null)
        {
            return;
        }

        FaceSanta();

        // Angry hopping
        visual.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(Time.time * 8f)) * 0.25f, 0f);

        if (FlatDistanceToSanta() > leashRange)
        {
            CancelFight();
        }
    }

    private void FaceSanta()
    {
        if (santa == null)
        {
            return;
        }

        Vector3 d = santa.position - transform.position;
        d.y = 0f;

        if (d.sqrMagnitude < 0.01f)
        {
            return;
        }

        transform.rotation = Quaternion.Slerp(
            transform.rotation, Quaternion.LookRotation(d), 8f * Time.deltaTime);
    }

    protected override void OnFightStarted()
    {
        GameHUD.Say("A monster attacks! 5 clicks every second!", new Color(1f, 0.85f, 0.3f), 2f);
    }

    protected override void OnHit()
    {
        flashTimer = 0.08f;
    }

    protected override void OnAttack()
    {
        GameHUD.Say("THE MONSTER HIT YOU!", new Color(1f, 0.3f, 0.3f), 1.4f);
    }

    protected override void OnFightCancelled()
    {
        if (visual != null)
        {
            visual.localPosition = Vector3.zero;
        }
    }

    protected override void OnDefeated()
    {
        GameHUD.Say("Monster defeated!", new Color(0.4f, 1f, 0.4f), 1.2f);
        Celebration.Burst(transform.position + Vector3.up, 35);
        StartCoroutine(Poof());
    }

    private void LateUpdate()
    {
        if (visual == null || renderers == null)
        {
            return;
        }

        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;

            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].material.color = Color.white;
            }

            flashApplied = true;
        }
        else if (flashApplied)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].material.color = baseColors[i];
            }

            flashApplied = false;
        }

        // The monster shrinks as it gets hurt
        float health = 1f - (float)TotalClicks / clicksToKill;
        visual.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, health);
    }

    private IEnumerator Poof()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.enabled = false;
        }

        float t = 0f;

        while (t < 0.35f)
        {
            t += Time.deltaTime;
            transform.localScale = Vector3.one * Mathf.Lerp(1f, 0f, t / 0.35f);
            yield return null;
        }

        Destroy(gameObject);
    }
}