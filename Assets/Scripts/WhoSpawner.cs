using System.Collections.Generic;
using UnityEngine;

public class WhoSpawner : MonoBehaviour
{
    [Header("Assign in the Inspector")]
    public Collider platform;

    [Header("Houses")]
    public int houseCount = 8;
    public float houseGap = 4f;
    public float landingClearRadius = 25f;

    [Header("Whos")]
    public float walkSpeed = 2f;
    public float edgeMargin = 3f;

    [Header("Name tag options")]
    public WhoController.TagMode nameTags = WhoController.TagMode.Always;
    public KeyCode toggleKey = KeyCode.N;      // press in game to cycle the mode
    public float nameTagRange = 20f;           // used by NearbyOnly
    public float nameTagHeight = 2.8f;
    public float nameTagSize = 0.05f;
    public Color nameTagColor = Color.white;

    // One Who per name. Chance keeps his full name and gets a crown.
    private readonly string[] whoNames =
    {
        "Chance Mazzia",
        "Liam", "Josiah", "Elijah", "Brycen", "Hannah", "Sabastian", "Logan",
        "Caleb", "Tobias", "Dillon", "Aiden", "Jessica", "Lakoda", "Hung",
        "Ken", "Izabel", "Nathanael", "Aaron", "Ella", "Brennan", "Kanaiela",
        "Caleb", "Camden", "Luke", "Samuel", "Donovan"
    };

    private struct HouseSpot
    {
        public Vector3 position;
        public float radius;
    }

    private readonly List<HouseSpot> houses = new List<HouseSpot>();
    private Vector3 landingPoint;
    private bool hasLandingPoint;

    private readonly Color[] whoColors =
    {
        new Color(0.95f, 0.55f, 0.75f),
        new Color(0.55f, 0.75f, 0.95f),
        new Color(0.98f, 0.75f, 0.4f),
        new Color(0.6f, 0.9f, 0.6f),
        new Color(0.8f, 0.65f, 0.95f)
    };

    private readonly Color[] houseColors =
    {
        new Color(0.95f, 0.8f, 0.8f),
        new Color(0.8f, 0.9f, 0.95f),
        new Color(0.95f, 0.92f, 0.7f),
        new Color(0.8f, 0.95f, 0.8f),
        new Color(0.92f, 0.8f, 0.95f),
        new Color(0.97f, 0.85f, 0.7f)
    };

    private readonly Color[] roofColors =
    {
        new Color(0.7f, 0.15f, 0.2f),
        new Color(0.2f, 0.35f, 0.6f),
        new Color(0.2f, 0.5f, 0.3f),
        new Color(0.5f, 0.3f, 0.6f)
    };

    private void Start()
    {
        ApplyTagOptions();

        if (platform == null)
        {
            Debug.LogError("WhoSpawner: drag the Whoville platform into the Platform slot!");
            return;
        }

        SledController sled = FindAnyObjectByType<SledController>();
        if (sled != null)
        {
            landingPoint = platform.ClosestPoint(sled.transform.position);
            hasLandingPoint = true;
        }

        BuildHouses();
        Physics.SyncTransforms();
        SpawnWhos();
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            nameTags = (WhoController.TagMode)(((int)nameTags + 1) % 3);
        }

        ApplyTagOptions();
    }

    private void ApplyTagOptions()
    {
        WhoController.Mode = nameTags;
        WhoController.TagRange = nameTagRange;
        WhoController.TagHeight = nameTagHeight;
        WhoController.TagSize = nameTagSize;
        WhoController.TagColor = nameTagColor;
    }

    // ---------- Houses ----------

    private void BuildHouses()
    {
        Bounds b = platform.bounds;
        float margin = edgeMargin + 8f;

        for (int i = 0; i < houseCount; i++)
        {
            float w = Random.Range(6f, 9f);
            float h = Random.Range(4f, 6f);
            float d = Random.Range(6f, 9f);
            float radius = Mathf.Max(w, d) * 0.75f;

            bool placed = false;

            for (int tries = 0; tries < 80 && !placed; tries++)
            {
                Vector3 pos = new Vector3(
                    Random.Range(b.min.x + margin, b.max.x - margin),
                    b.max.y,
                    Random.Range(b.min.z + margin, b.max.z - margin));

                if (IsHouseSpotFree(pos, radius))
                {
                    houses.Add(new HouseSpot { position = pos, radius = radius });
                    BuildHouse(pos, w, h, d);
                    placed = true;
                }
            }
        }
    }

    private bool IsHouseSpotFree(Vector3 pos, float radius)
    {
        if (hasLandingPoint)
        {
            Vector2 a = new Vector2(pos.x, pos.z);
            Vector2 l = new Vector2(landingPoint.x, landingPoint.z);

            if (Vector2.Distance(a, l) < landingClearRadius + radius)
            {
                return false;
            }
        }

        foreach (HouseSpot other in houses)
        {
            Vector2 a = new Vector2(pos.x, pos.z);
            Vector2 o = new Vector2(other.position.x, other.position.z);

            if (Vector2.Distance(a, o) < radius + other.radius + houseGap)
            {
                return false;
            }
        }

        return true;
    }

    private void BuildHouse(Vector3 groundPos, float w, float h, float d)
    {
        GameObject root = new GameObject("House");
        root.transform.SetParent(transform, false);
        root.transform.position = groundPos;
        root.transform.rotation = Quaternion.Euler(0f, Random.Range(0, 4) * 90f, 0f);

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Walls";
        body.transform.SetParent(root.transform, false);
        body.transform.localScale = new Vector3(w, h, d);
        body.transform.localPosition = new Vector3(0f, h / 2f, 0f);
        PresentBuilder.Paint(body.GetComponent<Renderer>(), houseColors[Random.Range(0, houseColors.Length)]);

        GameObject roof = PresentBuilder.MakePart(root.transform, PrimitiveType.Cube,
            new Vector3(0f, h, 0f), new Vector3(w * 0.72f, w * 0.72f, d * 1.1f),
            new Vector3(0f, 0f, 45f), roofColors[Random.Range(0, roofColors.Length)]);
        roof.name = "Roof";

        PresentBuilder.MakePart(root.transform, PrimitiveType.Cube,
            new Vector3(0f, 1.1f, d / 2f + 0.05f), new Vector3(1.3f, 2.2f, 0.15f),
            Vector3.zero, new Color(0.4f, 0.25f, 0.15f)).name = "Door";

        for (int side = -1; side <= 1; side += 2)
        {
            PresentBuilder.MakePart(root.transform, PrimitiveType.Cube,
                new Vector3(side * w * 0.3f, h * 0.6f, d / 2f + 0.05f),
                new Vector3(1.2f, 1.2f, 0.15f), Vector3.zero,
                new Color(1f, 0.95f, 0.55f)).name = "Window";
        }
    }

    // ---------- Whos ----------

    private void SpawnWhos()
    {
        Bounds b = platform.bounds;

        Bounds walk = new Bounds(
            b.center,
            new Vector3(b.size.x - edgeMargin * 2f, b.size.y, b.size.z - edgeMargin * 2f));

        foreach (string whoName in whoNames)
        {
            for (int tries = 0; tries < 60; tries++)
            {
                Vector3 pos = new Vector3(
                    Random.Range(walk.min.x, walk.max.x),
                    b.max.y + 1f,
                    Random.Range(walk.min.z, walk.max.z));

                if (InsideAnyHouse(pos) ||
                    Physics.CheckSphere(pos, 0.8f, ~0, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                SpawnWho(pos, walk, whoName);
                Physics.SyncTransforms();
                break;
            }
        }
    }

    private bool InsideAnyHouse(Vector3 pos)
    {
        Vector2 a = new Vector2(pos.x, pos.z);

        foreach (HouseSpot house in houses)
        {
            Vector2 o = new Vector2(house.position.x, house.position.z);

            if (Vector2.Distance(a, o) < house.radius + 1f)
            {
                return true;
            }
        }

        return false;
    }

    private void SpawnWho(Vector3 pos, Bounds walk, string whoName)
    {
        GameObject who = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        who.transform.position = pos;
        who.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        PresentBuilder.Paint(who.GetComponent<Renderer>(), whoColors[Random.Range(0, whoColors.Length)]);

        PresentBuilder.MakePart(who.transform, PrimitiveType.Sphere,
            new Vector3(0f, 1.1f, 0f), Vector3.one * 0.7f, Vector3.zero,
            new Color(1f, 0.85f, 0.75f));

        WhoController wc = who.AddComponent<WhoController>();
        wc.Setup(walk, walkSpeed, whoName, whoName == "Chance Mazzia");
    }

    // ---------- On-screen counter ----------

    private void OnGUI()
    {
        GameManager gm = GameManager.Instance;

        if (gm == null)
        {
            return;
        }

        string text = null;

        if (gm.currentStage == GameManager.GameStage.DeliveringPresents)
        {
            text = "Presents delivered: " + gm.presentsDelivered + "/" + gm.totalPresents +
                   "   (stand next to a Who and press E)";
        }
        else if (gm.currentStage == GameManager.GameStage.ReturningToSled)
        {
            text = "All presents delivered! Press E on the sled to finish.";
        }

        if (text == null)
        {
            return;
        }

        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = 22;
        style.normal.textColor = Color.white;

        GUI.Label(new Rect(20f, 20f, 900f, 40f), text, style);
    }
}