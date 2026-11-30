using UnityEngine;

// Replaces the Grinch's capsule with a green, grumpy Grinch carrying a sword.
// Works with GrinchController: his collider still gets clicked, the white/red hit
// flash is copied onto the new model, and the knock-out spin and fall are followed.
public class GrinchVisual : MonoBehaviour
{
    public static GrinchVisual Instance;

    public string grinchName = "Grinch";
    public float modelScale = 0.8f;

    private Transform target;
    private Transform santa;
    private Collider col;
    private Renderer oldRenderer;
    private Color baseColor = Color.white;

    private Transform root;
    private Transform body;
    private Transform armL;
    private Transform armR;

    private Renderer[] parts;
    private Color[] partColors;
    private int colorId;
    private MaterialPropertyBlock block;
    private bool wasFlashing;

    private float feetDrop = 1f;
    private float yaw;
    private float swing = 1f;
    private float attackTimer = 1.5f;
    private float recoil;

    public Vector3 Position
    {
        get { return target != null ? target.position : Vector3.zero; }
    }

    private void Awake()
    {
        Instance = this;

        GameObject g = GameObject.Find(grinchName);

        if (g == null)
        {
            Debug.LogWarning("GrinchVisual: no object named " + grinchName + " found.");
            return;
        }

        target = g.transform;
    }

    private void Start()
    {
        if (target == null)
        {
            return;
        }

        SantaMovement sm = FindAnyObjectByType<SantaMovement>();
        santa = sm != null ? sm.transform : null;

        col = target.GetComponentInChildren<Collider>();
        float feetY = col != null ? col.bounds.min.y : target.position.y - 1f;
        feetDrop = target.position.y - feetY;
        yaw = target.eulerAngles.y;

        // GrinchController flashes the first renderer it finds. Remember it, so the
        // flash can be copied onto the new model.
        oldRenderer = target.GetComponentInChildren<Renderer>();

        if (oldRenderer != null)
        {
            baseColor = oldRenderer.material.color;
        }

        // Hide the old shape, but keep its collider so he can still be clicked
        foreach (MeshRenderer r in target.GetComponentsInChildren<MeshRenderer>())
        {
            r.enabled = false;
        }

        Build();
        CollectParts();
    }

    private void OnDestroy()
    {
        if (root != null)
        {
            Destroy(root.gameObject);
        }
    }

    // ---------- Model ----------

    private Transform MakeLimb(Transform parent, Vector3 pivotPos, float halfLength, float thick, Color color)
    {
        GameObject pivot = new GameObject("Limb");
        pivot.transform.SetParent(parent, false);
        pivot.transform.localPosition = pivotPos;

        PresentBuilder.MakePart(pivot.transform, PrimitiveType.Cylinder,
            new Vector3(0f, -halfLength, 0f), new Vector3(thick, halfLength, thick), Vector3.zero, color);

        return pivot.transform;
    }

    private void Build()
    {
        Color green = new Color(0.35f, 0.65f, 0.22f);
        Color dark = new Color(0.20f, 0.42f, 0.14f);
        Color belly = new Color(0.62f, 0.78f, 0.42f);
        Color yellow = new Color(0.95f, 0.90f, 0.20f);
        Color redEye = new Color(0.85f, 0.05f, 0.05f);
        Color black = new Color(0.06f, 0.06f, 0.06f);
        Color scarf = new Color(0.80f, 0.10f, 0.14f);

        root = new GameObject("GrinchModel").transform;
        root.localScale = Vector3.one * modelScale;

        body = new GameObject("Body").transform;
        body.SetParent(root, false);

        // Long thin legs and big feet
        for (int side = -1; side <= 1; side += 2)
        {
            Transform leg = MakeLimb(root, new Vector3(side * 0.22f, 1f, 0f), 0.45f, 0.28f, green);
            PresentBuilder.MakePart(leg, PrimitiveType.Sphere, new Vector3(0f, -0.9f, 0.12f),
                new Vector3(0.32f, 0.16f, 0.52f), Vector3.zero, dark);
        }

        // Body
        PresentBuilder.MakePart(body, PrimitiveType.Sphere, new Vector3(0f, 1.65f, 0f),
            new Vector3(0.95f, 1.3f, 0.8f), Vector3.zero, green);
        PresentBuilder.MakePart(body, PrimitiveType.Sphere, new Vector3(0f, 1.5f, 0.22f),
            new Vector3(0.7f, 0.85f, 0.5f), Vector3.zero, belly);

        // Head
        PresentBuilder.MakePart(body, PrimitiveType.Sphere, new Vector3(0f, 2.75f, 0f),
            new Vector3(0.8f, 0.9f, 0.75f), Vector3.zero, green);
        PresentBuilder.MakePart(body, PrimitiveType.Sphere, new Vector3(0f, 2.7f, 0.38f),
            new Vector3(0.14f, 0.18f, 0.16f), Vector3.zero, dark);

        // Wide grin with teeth
        PresentBuilder.MakePart(body, PrimitiveType.Cube, new Vector3(0f, 2.5f, 0.34f),
            new Vector3(0.42f, 0.07f, 0.06f), Vector3.zero, black);
        PresentBuilder.MakePart(body, PrimitiveType.Cube, new Vector3(0.22f, 2.55f, 0.33f),
            new Vector3(0.12f, 0.06f, 0.06f), new Vector3(0f, 0f, 30f), black);
        PresentBuilder.MakePart(body, PrimitiveType.Cube, new Vector3(-0.22f, 2.55f, 0.33f),
            new Vector3(0.12f, 0.06f, 0.06f), new Vector3(0f, 0f, -30f), black);

        for (int i = -1; i <= 1; i++)
        {
            PresentBuilder.MakePart(body, PrimitiveType.Cube, new Vector3(i * 0.1f, 2.47f, 0.345f),
                new Vector3(0.06f, 0.06f, 0.04f), Vector3.zero, Color.white);
        }

        // Yellow eyes with red pupils, angry brows and pointy ears
        for (int side = -1; side <= 1; side += 2)
        {
            PresentBuilder.MakePart(body, PrimitiveType.Sphere, new Vector3(side * 0.18f, 2.88f, 0.3f),
                new Vector3(0.24f, 0.16f, 0.12f), Vector3.zero, yellow);
            PresentBuilder.MakePart(body, PrimitiveType.Sphere, new Vector3(side * 0.18f, 2.88f, 0.36f),
                Vector3.one * 0.08f, Vector3.zero, redEye);
            PresentBuilder.MakePart(body, PrimitiveType.Cube, new Vector3(side * 0.18f, 3.04f, 0.32f),
                new Vector3(0.3f, 0.06f, 0.07f), new Vector3(0f, 0f, side * 25f), dark);

            GameObject ear = DecorKit.Cone(body, new Vector3(side * 0.4f, 2.9f, 0f), 0.1f, 0.38f, green);
            ear.transform.localRotation = Quaternion.Euler(0f, 0f, -side * 65f);
        }

        // Tufts of fur on top
        for (int i = -1; i <= 1; i++)
        {
            DecorKit.Cone(body, new Vector3(i * 0.15f, 3.12f, 0f), 0.08f, 0.3f, dark);
        }

        // Stolen scarf
        PresentBuilder.MakePart(body, PrimitiveType.Cylinder, new Vector3(0f, 2.3f, 0f),
            new Vector3(0.62f, 0.05f, 0.55f), Vector3.zero, scarf);
        PresentBuilder.MakePart(body, PrimitiveType.Cube, new Vector3(0.2f, 2.0f, 0.3f),
            new Vector3(0.2f, 0.6f, 0.08f), Vector3.zero, scarf);

        // Arms: right one holds a sword
        armL = MakeLimb(body, new Vector3(-0.62f, 2.1f, 0f), 0.5f, 0.2f, green);
        armR = MakeLimb(body, new Vector3(0.62f, 2.1f, 0f), 0.5f, 0.2f, green);

        foreach (Transform arm in new[] { armL, armR })
        {
            PresentBuilder.MakePart(arm, PrimitiveType.Sphere, new Vector3(0f, -1.02f, 0f),
                Vector3.one * 0.26f, Vector3.zero, dark);
        }

        SwordKit.Build(armR, new Vector3(0f, -1.02f, 0.02f), new Vector3(90f, 0f, 0f), 1.1f, SwordKit.Style.Grinch);
    }

    // ---------- Hit flash ----------

    private void CollectParts()
    {
        parts = root.GetComponentsInChildren<Renderer>();
        partColors = new Color[parts.Length];
        block = new MaterialPropertyBlock();

        colorId = Shader.PropertyToID("_BaseColor");

        if (parts.Length > 0 && parts[0].sharedMaterial != null &&
            !parts[0].sharedMaterial.HasProperty("_BaseColor"))
        {
            colorId = Shader.PropertyToID("_Color");
        }

        for (int i = 0; i < parts.Length; i++)
        {
            Material m = parts[i].sharedMaterial;
            partColors[i] = (m != null && m.HasProperty(colorId)) ? m.GetColor(colorId) : Color.white;
        }
    }

    private void Tint(Color flash, float amount)
    {
        if (parts == null || partColors == null)
        {
            return;
        }

        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }

        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] == null)
            {
                continue;
            }

            block.Clear();
            block.SetColor(colorId, Color.Lerp(partColors[i], flash, amount));
            parts[i].SetPropertyBlock(block);
        }
    }

    private static bool SameColor(Color a, Color b)
    {
        return Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.03f;
    }

    // ---------- Animation ----------

    private void LateUpdate()
    {
        if (root == null || target == null)
        {
            return;
        }

        float dt = Time.deltaTime;

        // Hide the model whenever the Grinch is hidden
        root.gameObject.SetActive(target.gameObject.activeInHierarchy);

        GameManager gm = GameManager.Instance;
        bool fighting = gm != null && gm.currentStage == GameManager.GameStage.FightingGrinch;
        bool defeated = gm != null && gm.fightWon;

        // Copy GrinchController's flash (white when hit, red when he attacks)
        if (oldRenderer != null)
        {
            Color now = oldRenderer.material.color;

            if (!SameColor(now, baseColor))
            {
                Tint(now, 0.7f);
                wasFlashing = true;
            }
            else if (wasFlashing)
            {
                Tint(Color.white, 0f);
                wasFlashing = false;
            }
        }

        if (defeated)
        {
            // GrinchController spins him and knocks him over: follow its rotation exactly
            root.position = target.position + target.rotation * (Vector3.down * feetDrop);
            root.rotation = target.rotation;
            armR.localRotation = Quaternion.identity;
            armL.localRotation = Quaternion.identity;
            return;
        }

        // Turn to face Santa
        if (santa != null)
        {
            Vector3 to = santa.position - target.position;
            to.y = 0f;

            if (to.sqrMagnitude > 0.01f)
            {
                float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                yaw = Mathf.LerpAngle(yaw, want, 6f * dt);
            }
        }

        // Every click during the fight is a hit: he flinches
        if (fighting && Input.GetMouseButtonDown(0))
        {
            recoil = 1f;
        }

        recoil = Mathf.MoveTowards(recoil, 0f, dt * 4f);

        // He swings back every now and then
        if (fighting)
        {
            attackTimer -= dt;

            if (attackTimer <= 0f)
            {
                swing = 0f;
                attackTimer = Random.Range(1.2f, 2.2f);
            }
        }

        swing += dt / 0.45f;

        Quaternion face = Quaternion.Euler(0f, yaw, 0f);
        Vector3 pos = new Vector3(target.position.x, target.position.y - feetDrop, target.position.z);
        pos -= face * Vector3.forward * (0.35f * recoil);

        root.position = pos;
        root.rotation = face * Quaternion.Euler(-10f * recoil, 0f, 0f);

        // Arms
        float idleR = -70f + Mathf.Sin(Time.time * 1.6f) * 4f;
        float armAngle = idleR;

        if (swing < 1f)
        {
            armAngle = swing < 0.3f
                ? Mathf.Lerp(idleR, -160f, swing / 0.3f)
                : Mathf.Lerp(-160f, -10f, Mathf.SmoothStep(0f, 1f, (swing - 0.3f) / 0.7f));
        }

        armR.localRotation = Quaternion.Euler(armAngle, 0f, 0f);
        armL.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.4f) * 10f, 0f, 0f);

        // A slow, smug bob while he stands there
        body.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 3f) * 0.02f, 0f);
    }
}