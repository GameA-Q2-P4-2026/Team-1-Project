using UnityEngine;

public class WhoController : Interactable
{
    public enum TagMode { Always, NearbyOnly, Off }

    // These are set by WhoSpawner, so you can change them in its Inspector
    public static TagMode Mode = TagMode.Always;
    public static float TagRange = 20f;
    public static float TagHeight = 2.8f;
    public static float TagSize = 0.05f;
    public static Color TagColor = Color.white;

    private Bounds area;
    private float walkSpeed = 2f;
    private Vector3 target;
    private float waitTimer;
    private bool hasPresent;
    private GameObject gift;
    private bool wearsCrown;

    private Transform tagRoot;
    private TextMesh mainText;
    private TextMesh shadowText;

    public void Setup(Bounds walkArea, float speed, string displayName, bool crown)
    {
        area = walkArea;
        walkSpeed = speed;
        waitTimer = Random.Range(0f, 2f);
        wearsCrown = crown;
        gameObject.name = "Who - " + displayName;

        PickTarget();
        BuildNameTag(displayName);

        if (crown)
        {
            BuildCrown();
        }
    }

    // ---------- Name tag ----------

    private void BuildNameTag(string text)
    {
        tagRoot = new GameObject("NameTag").transform;
        tagRoot.SetParent(transform, false);
        tagRoot.localPosition = new Vector3(0f, TagHeight, 0f);

        shadowText = MakeText(tagRoot, text, Color.black, new Vector3(0.02f, -0.02f, 0.02f));
        mainText = MakeText(tagRoot, text, TagColor, Vector3.zero);
    }

    private TextMesh MakeText(Transform parent, string text, Color color, Vector3 offset)
    {
        GameObject go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = offset;

        TextMesh tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 64;
        tm.characterSize = TagSize;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tm.font = font;
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;

        return tm;
    }

    // ---------- Crown ----------

    private void BuildCrown()
    {
        Color gold = new Color(1f, 0.82f, 0.1f);

        GameObject crown = new GameObject("Crown");
        crown.transform.SetParent(transform, false);
        crown.transform.localPosition = new Vector3(0f, 1.4f, 0f);

        PresentBuilder.MakePart(crown.transform, PrimitiveType.Cylinder,
            Vector3.zero, new Vector3(0.5f, 0.06f, 0.5f), Vector3.zero, gold);

        for (int i = 0; i < 6; i++)
        {
            float angle = i * 60f * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Sin(angle) * 0.22f, 0.16f, Mathf.Cos(angle) * 0.22f);

            PresentBuilder.MakePart(crown.transform, PrimitiveType.Cube,
                p, new Vector3(0.1f, 0.2f, 0.1f), Vector3.zero, gold);

            PresentBuilder.MakePart(crown.transform, PrimitiveType.Sphere,
                p + new Vector3(0f, 0.13f, 0f), Vector3.one * 0.09f, Vector3.zero,
                new Color(0.9f, 0.1f, 0.2f));
        }
    }

    // ---------- Walking ----------

    private void PickTarget()
    {
        target = new Vector3(
            Random.Range(area.min.x, area.max.x),
            transform.position.y,
            Random.Range(area.min.z, area.max.z));
    }

    private void Update()
    {
        if (gift != null)
        {
            gift.transform.Rotate(Vector3.up, 90f * Time.deltaTime, Space.World);
        }

        if (waitTimer > 0f)
        {
            waitTimer -= Time.deltaTime;
            return;
        }

        Vector3 to = target - transform.position;
        to.y = 0f;

        if (to.magnitude < 0.3f)
        {
            waitTimer = Random.Range(1f, 3f);
            PickTarget();
            return;
        }

        Vector3 dir = to.normalized;
        float step = walkSpeed * Time.deltaTime;

        // Turn around if something (a house, Santa, another Who) is in the way
        if (Physics.SphereCast(transform.position, 0.4f, dir, out RaycastHit hit,
                               step + 0.3f, ~0, QueryTriggerInteraction.Ignore)
            && !hit.collider.transform.IsChildOf(transform))
        {
            waitTimer = Random.Range(0.3f, 1f);
            PickTarget();
            return;
        }

        transform.position += dir * step;
        transform.rotation = Quaternion.Slerp(
            transform.rotation, Quaternion.LookRotation(dir), 8f * Time.deltaTime);
    }

    private void LateUpdate()
    {
        if (tagRoot == null)
        {
            return;
        }

        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }

        float dist = Vector3.Distance(cam.transform.position, transform.position);

        bool show = Mode == TagMode.Always ||
                    (Mode == TagMode.NearbyOnly && dist <= TagRange);

        tagRoot.gameObject.SetActive(show);

        if (!show)
        {
            return;
        }

        tagRoot.localPosition = new Vector3(0f, TagHeight, 0f);
        tagRoot.rotation = Quaternion.LookRotation(tagRoot.position - cam.transform.position);

        mainText.characterSize = TagSize;
        shadowText.characterSize = TagSize;
        mainText.color = TagColor;
    }

    // ---------- Giving presents ----------

    public override void Interact()
    {
        if (hasPresent)
        {
            return;
        }

        GameManager gm = GameManager.Instance;

        if (gm == null || gm.currentStage != GameManager.GameStage.DeliveringPresents)
        {
            return;
        }

        if (gm.presentsCollected <= gm.presentsDelivered)
        {
            return;
        }

        hasPresent = true;
        gm.DeliverPresent();

        gift = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(gift.GetComponent<Collider>());
        gift.transform.SetParent(transform, false);
        gift.transform.localPosition = new Vector3(0f, wearsCrown ? 2.15f : 1.9f, 0f);
        gift.transform.localScale = Vector3.one * 0.45f;
        PresentBuilder.DecorateRandom(gift);

        waitTimer = 1.5f;
    }
}