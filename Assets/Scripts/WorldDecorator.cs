using System.Collections;
using UnityEngine;

public class WorldDecorator : MonoBehaviour
{
    [Header("Snow and mood")]
    public bool paintSnow = true;
    public bool fog = true;
    public float fogDensity = 0.0035f;
    public Color fogColor = new Color(0.78f, 0.86f, 0.95f);

    [Header("Spawn island decorations")]
    public bool decorateIsland = true;
    public int trees = 45;
    public int candyCanes = 35;
    public int gifts = 20;
    public int snowmen = 6;
    public int lampPosts = 8;
    public int snowDrifts = 50;
    public float scatterRadius = 120f;     // how far from Santa's start things appear
    public float roadHalfWidth = 14f;      // keeps the ramp route clear
    public float keepClearOfStart = 12f;

    [Header("Whoville decorations")]
    public bool decorateWhoville = true;
    [Range(0f, 1f)] public float whovilleAmount = 0.35f;
    public float landingClear = 30f;

    private Vector3 santaStart;
    private Vector2 landing;
    private bool hasLanding;

    private IEnumerator Start()
    {
        SantaMovement santa = FindAnyObjectByType<SantaMovement>();
        santaStart = santa != null ? santa.transform.position : Vector3.zero;

        ApplyFog();

        if (paintSnow)
        {
            PaintSnow();
        }

        Physics.SyncTransforms();

        if (decorateIsland)
        {
            ScatterOn("Ground", 1f, roadHalfWidth, false, santaStart);
        }

        // Let WhoSpawner build its houses and Whos first
        yield return null;
        yield return null;

        if (decorateWhoville)
        {
            GameObject w = GameObject.Find("Whoville");
            Vector3 around = w != null ? w.transform.position : Vector3.zero;
            ScatterOn("Whoville", whovilleAmount, 0f, true, around);
        }
    }

    private void ApplyFog()
    {
        if (!fog)
        {
            return;
        }

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = fogDensity;
        RenderSettings.fogColor = fogColor;
    }

    private void PaintSnow()
    {
        string[] names = { "Ground", "Plateau", "Ramp", "LaunchRamp", "Whoville" };
        Color[] colors =
        {
            new Color(0.92f, 0.95f, 1f),
            new Color(0.95f, 0.97f, 1f),
            new Color(0.80f, 0.90f, 1f),
            new Color(0.80f, 0.90f, 1f),
            new Color(0.94f, 0.96f, 1f)
        };

        for (int i = 0; i < names.Length; i++)
        {
            GameObject go = GameObject.Find(names[i]);

            if (go == null)
            {
                continue;
            }

            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                PresentBuilder.Paint(r, colors[i]);
            }
        }
    }

    // ---------- Scatter ----------

    private void ScatterOn(string objectName, float amount, float road, bool clearLanding, Vector3 around)
    {
        GameObject g = GameObject.Find(objectName);

        if (g == null)
        {
            Debug.LogWarning("WorldDecorator: no object named " + objectName + " found.");
            return;
        }

        Collider col = g.GetComponent<Collider>();
        Renderer rend = g.GetComponent<Renderer>();

        if (col == null || rend == null)
        {
            Debug.LogWarning("WorldDecorator: " + objectName + " needs a Collider and a Renderer.");
            return;
        }

        hasLanding = false;

        if (clearLanding)
        {
            SledController sled = FindAnyObjectByType<SledController>();

            if (sled != null)
            {
                Vector3 cp = col.ClosestPoint(sled.transform.position);
                landing = new Vector2(cp.x, cp.z);
                hasLanding = true;
            }
        }

        Bounds bb = rend.bounds;
        Transform parent = new GameObject("Decor - " + objectName).transform;

        Place(col, bb, around, Scaled(trees, amount), 2.2f, road,
            p => DecorKit.Tree(parent, p, Random.Range(0.9f, 1.7f), true, false));

        Place(col, bb, around, Scaled(snowmen, amount), 1.2f, road,
            p => DecorKit.Snowman(parent, p, Random.Range(1.0f, 1.6f)));

        Place(col, bb, around, Scaled(lampPosts, amount), 0.6f, road,
            p => DecorKit.LampPost(parent, p));

        Place(col, bb, around, Scaled(gifts, amount), 1.0f, road,
            p => DecorKit.GiftStack(parent, p, Random.Range(0.8f, 1.5f)));

        Place(col, bb, around, Scaled(candyCanes, amount), 0.5f, road,
            p => DecorKit.CandyCane(parent, p, Random.Range(0.8f, 1.8f), Random.Range(0f, 360f)));

        Place(col, bb, around, Scaled(snowDrifts, amount), 0.4f, road,
            p => DecorKit.Drift(parent, p + Vector3.up * 0.05f, Random.Range(1.5f, 3.5f)));
    }

    private int Scaled(int count, float amount)
    {
        return Mathf.RoundToInt(count * amount);
    }

    private void Place(Collider ground, Bounds bb, Vector3 around, int count,
                       float clearRadius, float road, System.Action<Vector3> build)
    {
        float minX = Mathf.Max(bb.min.x + 3f, around.x - scatterRadius);
        float maxX = Mathf.Min(bb.max.x - 3f, around.x + scatterRadius);
        float minZ = Mathf.Max(bb.min.z + 3f, around.z - scatterRadius);
        float maxZ = Mathf.Min(bb.max.z - 3f, around.z + scatterRadius);

        if (maxX <= minX || maxZ <= minZ)
        {
            return;
        }

        int placed = 0;

        for (int attempt = 0; attempt < count * 30 && placed < count; attempt++)
        {
            float x = Random.Range(minX, maxX);
            float z = Random.Range(minZ, maxZ);

            if (IsFree(ground, x, z, clearRadius, road, out Vector3 point))
            {
                build(point);
                placed++;
            }
        }
    }

    private bool IsFree(Collider ground, float x, float z, float clearRadius, float road, out Vector3 point)
    {
        point = Vector3.zero;

        if (Mathf.Abs(x) < road)
        {
            return false;
        }

        Vector2 p = new Vector2(x, z);

        if (ground.name == "Ground" &&
            Vector2.Distance(p, new Vector2(santaStart.x, santaStart.z)) < keepClearOfStart)
        {
            return false;
        }

        if (hasLanding && Vector2.Distance(p, landing) < landingClear)
        {
            return false;
        }

        if (!Physics.Raycast(new Vector3(x, 500f, z), Vector3.down, out RaycastHit hit, 1000f,
                             ~0, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        // Something else (a ramp, a house, a Who) is on top here
        if (hit.collider != ground)
        {
            return false;
        }

        point = hit.point;

        Vector3 center = point + Vector3.up * (clearRadius + 0.6f);
        return !Physics.CheckSphere(center, clearRadius, ~0, QueryTriggerInteraction.Ignore);
    }
}