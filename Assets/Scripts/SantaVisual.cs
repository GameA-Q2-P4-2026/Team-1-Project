using UnityEngine;

// Replaces Santa's grey capsule with a real Santa carrying a sword.
// Santa's CharacterController, collider and scripts are untouched.
public class SantaVisual : MonoBehaviour
{
    public float modelScale = 0.75f;
    public float sitDrop = 0.45f;       // how far Santa sinks when seated in the sled

    private SantaMovement santa;
    private CharacterController cc;

    private Transform root;
    private Transform body;
    private Transform legL;
    private Transform legR;
    private Transform armL;
    private Transform armR;

    private float dropToFeet = 1f;
    private float phase;
    private float swing = 1f;
    private float visualYaw;
    private float hurt;
    private int lastHearts = -1;
    private Vector3 lastPos;

    public float DropToFeet { get { return dropToFeet; } }
    public float HipHeight { get { return 0.9f * modelScale; } }

    // Where Santa's pivot must be so he sits on a bench whose top is at benchTop
    public float SeatPivotHeight(float benchTop)
    {
        return benchTop + 0.05f - HipHeight + dropToFeet + sitDrop;
    }

    private void Awake()
    {
        santa = FindAnyObjectByType<SantaMovement>();

        if (santa == null)
        {
            Debug.LogWarning("SantaVisual: no SantaMovement found in the scene.");
            return;
        }

        cc = santa.GetComponent<CharacterController>();
        dropToFeet = (cc.height * 0.5f - cc.center.y) * santa.transform.lossyScale.y;
    }

    private void Start()
    {
        if (santa == null)
        {
            return;
        }

        foreach (MeshRenderer r in santa.GetComponentsInChildren<MeshRenderer>())
        {
            r.enabled = false;
        }

        Build();
        UseArtistModel();
        lastPos = santa.transform.position;
        visualYaw = santa.transform.eulerAngles.y;
    }

    private void OnDestroy()
    {
        if (root != null)
        {
            Destroy(root.gameObject);
        }
    }

    // ---------- Artist model (optional) ----------

    private Animator artAnimator;
    private bool artHasSpeed;

    // If an artist filled the "Santa" slot in the Asset Library, hide the
    // code-built Santa and show their model. Build the model about 3 units
    // tall with the feet at 0 and facing +Z. The code still moves, turns and
    // seats it. If the model has an Animator with a float called "Speed",
    // it gets Santa's walking speed so walk/idle animations can play.
    private void UseArtistModel()
    {
        GameObject art = AssetLibrary.TrySpawn("Santa", body, body.position, body.rotation);

        if (art == null)
        {
            return;
        }

        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (!r.transform.IsChildOf(art.transform))
            {
                r.enabled = false;
            }
        }

        artAnimator = art.GetComponentInChildren<Animator>();

        if (artAnimator != null)
        {
            foreach (AnimatorControllerParameter p in artAnimator.parameters)
            {
                if (p.name == "Speed" && p.type == AnimatorControllerParameterType.Float)
                {
                    artHasSpeed = true;
                }
            }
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
        Color red = new Color(0.82f, 0.10f, 0.14f);
        Color white = new Color(0.97f, 0.97f, 0.97f);
        Color black = new Color(0.08f, 0.08f, 0.10f);
        Color skin = new Color(1f, 0.80f, 0.68f);
        Color gold = new Color(1f, 0.82f, 0.2f);

        root = new GameObject("SantaModel").transform;
        root.localScale = Vector3.one * modelScale;

        body = new GameObject("Body").transform;
        body.SetParent(root, false);

        // Legs and boots
        legL = MakeLimb(root, new Vector3(-0.2f, 0.9f, 0f), 0.4f, 0.3f, red);
        legR = MakeLimb(root, new Vector3(0.2f, 0.9f, 0f), 0.4f, 0.3f, red);

        PresentBuilder.MakePart(legL, PrimitiveType.Cube, new Vector3(0f, -0.76f, 0.07f),
            new Vector3(0.3f, 0.22f, 0.42f), Vector3.zero, black);
        PresentBuilder.MakePart(legR, PrimitiveType.Cube, new Vector3(0f, -0.76f, 0.07f),
            new Vector3(0.3f, 0.22f, 0.42f), Vector3.zero, black);

        // Coat, belt and buckle
        PresentBuilder.MakePart(body, PrimitiveType.Sphere, new Vector3(0f, 1.35f, 0f),
            new Vector3(1f, 1.15f, 0.85f), Vector3.zero, red);
        PresentBuilder.MakePart(body, PrimitiveType.Cylinder, new Vector3(0f, 0.86f, 0f),
            new Vector3(1.02f, 0.04f, 0.86f), Vector3.zero, white);
        PresentBuilder.MakePart(body, PrimitiveType.Cylinder, new Vector3(0f, 1.12f, 0f),
            new Vector3(0.95f, 0.045f, 0.80f), Vector3.zero, black);
        PresentBuilder.MakePart(body, PrimitiveType.Cube, new Vector3(0f, 1.12f, 0.4f),
            new Vector3(0.22f, 0.2f, 0.05f), Vector3.zero, gold);
        PresentBuilder.MakePart(body, PrimitiveType.Cube, new Vector3(0f, 1.5f, 0.41f),
            new Vector3(0.12f, 0.7f, 0.05f), Vector3.zero, white);

        // Head, beard and face
        PresentBuilder.MakePart(body, PrimitiveType.Sphere, new Vector3(0f, 2.15f, 0f),
            Vector3.one * 0.58f, Vector3.zero, skin);
        PresentBuilder.MakePart(body, PrimitiveType.Sphere, new Vector3(0f, 2.0f, 0.17f),
            new Vector3(0.62f, 0.55f, 0.4f), Vector3.zero, white);

        for (int side = -1; side <= 1; side += 2)
        {
            PresentBuilder.MakePart(body, PrimitiveType.Sphere, new Vector3(side * 0.11f, 2.12f, 0.27f),
                new Vector3(0.26f, 0.14f, 0.14f), Vector3.zero, white);
            PresentBuilder.MakePart(body, PrimitiveType.Sphere, new Vector3(side * 0.10f, 2.25f, 0.25f),
                Vector3.one * 0.06f, Vector3.zero, black);
            PresentBuilder.MakePart(body, PrimitiveType.Cube, new Vector3(side * 0.10f, 2.31f, 0.25f),
                new Vector3(0.12f, 0.03f, 0.03f), Vector3.zero, white);
        }

        PresentBuilder.MakePart(body, PrimitiveType.Sphere, new Vector3(0f, 2.16f, 0.3f),
            Vector3.one * 0.1f, Vector3.zero, new Color(1f, 0.55f, 0.55f));

        // Hat
        DecorKit.Cone(body, new Vector3(0f, 2.38f, 0f), 0.32f, 0.6f, red);
        PresentBuilder.MakePart(body, PrimitiveType.Cylinder, new Vector3(0f, 2.38f, 0f),
            new Vector3(0.66f, 0.05f, 0.66f), Vector3.zero, white);
        PresentBuilder.MakePart(body, PrimitiveType.Sphere, new Vector3(0f, 2.98f, 0f),
            Vector3.one * 0.2f, Vector3.zero, white);

        // Arms: left is empty, right carries the sword
        armL = MakeLimb(body, new Vector3(-0.58f, 1.7f, 0f), 0.32f, 0.22f, red);
        armR = MakeLimb(body, new Vector3(0.58f, 1.7f, 0f), 0.32f, 0.22f, red);

        foreach (Transform arm in new[] { armL, armR })
        {
            PresentBuilder.MakePart(arm, PrimitiveType.Cylinder, new Vector3(0f, -0.6f, 0f),
                new Vector3(0.27f, 0.05f, 0.27f), Vector3.zero, white);
            PresentBuilder.MakePart(arm, PrimitiveType.Sphere, new Vector3(0f, -0.7f, 0f),
                Vector3.one * 0.2f, Vector3.zero, black);
        }

        SwordKit.Build(armR, new Vector3(0f, -0.7f, 0.02f), new Vector3(90f, 0f, 0f), 1f, SwordKit.Style.Santa);
    }

    // ---------- Animation ----------

    private void LateUpdate()
    {
        if (root == null || santa == null)
        {
            return;
        }

        Transform st = santa.transform;
        float dt = Time.deltaTime;

        // Hide the model whenever Santa is hidden
        root.gameObject.SetActive(st.gameObject.activeInHierarchy);

        GameManager gm = GameManager.Instance;
        bool fighting = gm != null && gm.currentStage == GameManager.GameStage.FightingGrinch;
        bool sitting = st.parent != null;   // Santa is only parented while on the sled

        // Flinch when the Grinch hits him (a heart is lost)
        if (gm != null)
        {
            if (lastHearts >= 0 && gm.hearts < lastHearts)
            {
                hurt = 1f;
            }

            lastHearts = gm.hearts;
        }

        hurt = Mathf.MoveTowards(hurt, 0f, dt * 3f);

        // How fast is Santa moving?
        Vector3 delta = st.position - lastPos;
        delta.y = 0f;
        lastPos = st.position;

        float speed = dt > 0f ? delta.magnitude / dt : 0f;

        if (speed > 20f)
        {
            speed = 0f;   // teleport, not walking
        }

        if (artHasSpeed)
        {
            artAnimator.SetFloat("Speed", speed);
        }

        // Face where Santa walks, or face the Grinch during the fight
        float targetYaw = st.eulerAngles.y;

        if (fighting && GrinchVisual.Instance != null)
        {
            Vector3 to = GrinchVisual.Instance.Position - st.position;
            to.y = 0f;

            if (to.sqrMagnitude > 0.01f)
            {
                targetYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            }
        }

        visualYaw = Mathf.LerpAngle(visualYaw, targetYaw, 14f * dt);

        root.position = st.position + Vector3.down * (sitting ? dropToFeet + sitDrop : dropToFeet);
        root.rotation = sitting ? st.rotation : Quaternion.Euler(0f, visualYaw, 0f);

        // Walk cycle
        float walk = sitting ? 0f : Mathf.Clamp01(speed / 5f);
        phase += speed * 1.5f * dt;
        float s = Mathf.Sin(phase) * 38f * walk;

        legL.localRotation = Quaternion.Euler(sitting ? -85f : s, 0f, 0f);
        legR.localRotation = Quaternion.Euler(sitting ? -85f : -s, 0f, 0f);
        armL.localRotation = Quaternion.Euler(sitting ? -50f : -s * 0.8f, 0f, 0f);

        // Sword swing: every click during the fight is a slash
        if (fighting && Input.GetMouseButtonDown(0) && swing >= 1f)
        {
            swing = 0f;
        }

        swing += dt / 0.34f;

        float idle = sitting ? -50f : -75f + Mathf.Sin(Time.time * 2f) * 3f;
        float arm = idle;

        if (swing < 1f)
        {
            arm = swing < 0.3f
                ? Mathf.Lerp(idle, -160f, swing / 0.3f)
                : Mathf.Lerp(-160f, -10f, Mathf.SmoothStep(0f, 1f, (swing - 0.3f) / 0.7f));
        }

        armR.localRotation = Quaternion.Euler(arm, 0f, 0f);

        float lean = swing < 1f ? Mathf.Sin(Mathf.Clamp01(swing) * Mathf.PI) * 12f : 0f;
        body.localRotation = Quaternion.Euler(lean - 25f * hurt, 0f, 0f);
        body.localPosition = new Vector3(0f,
            Mathf.Sin(Time.time * 2f) * 0.01f + Mathf.Abs(Mathf.Sin(phase)) * 0.05f * walk, 0f);
    }
}