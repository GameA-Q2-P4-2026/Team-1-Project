using UnityEngine;

public static class PresentBuilder
{
    private static readonly Color[] wraps =
    {
        new Color(0.85f, 0.10f, 0.15f),
        new Color(0.10f, 0.55f, 0.25f),
        new Color(0.15f, 0.35f, 0.85f),
        new Color(0.55f, 0.25f, 0.75f),
        new Color(0.95f, 0.50f, 0.10f),
        new Color(0.10f, 0.65f, 0.65f),
        new Color(0.95f, 0.45f, 0.65f),
        new Color(0.95f, 0.80f, 0.15f)
    };

    private static readonly Color[] ribbons =
    {
        new Color(1.00f, 0.85f, 0.30f),
        new Color(1.00f, 1.00f, 1.00f),
        new Color(1.00f, 0.85f, 0.30f),
        new Color(0.92f, 0.92f, 0.97f),
        new Color(1.00f, 1.00f, 1.00f),
        new Color(1.00f, 0.95f, 0.80f),
        new Color(1.00f, 1.00f, 1.00f),
        new Color(0.85f, 0.10f, 0.15f)
    };

    public static void DecorateRandom(GameObject present)
    {
        int i = Random.Range(0, wraps.Length);
        Decorate(present, wraps[i], ribbons[i], Random.value < 0.5f);
    }

    public static void Decorate(GameObject present, Color wrap, Color ribbon, bool stripes)
    {
        // Already decorated
        if (present.transform.Find("PresentRibbon") != null)
        {
            return;
        }

        Renderer r = present.GetComponent<Renderer>();
        if (r == null)
        {
            r = present.GetComponentInChildren<Renderer>();
        }

        if (r != null)
        {
            Paint(r, wrap);
        }

        Transform t = present.transform;

        if (stripes)
        {
            Color stripe = Color.Lerp(wrap, Color.white, 0.65f);

            MakePart(t, PrimitiveType.Cube, new Vector3(-0.3f, 0f, 0f),
                     new Vector3(0.1f, 1.015f, 1.015f), Vector3.zero, stripe).name = "PresentStripe";
            MakePart(t, PrimitiveType.Cube, new Vector3(0.3f, 0f, 0f),
                     new Vector3(0.1f, 1.015f, 1.015f), Vector3.zero, stripe).name = "PresentStripe";
        }

        // Ribbon cross
        MakePart(t, PrimitiveType.Cube, Vector3.zero,
                 new Vector3(0.16f, 1.03f, 1.03f), Vector3.zero, ribbon).name = "PresentRibbon";
        MakePart(t, PrimitiveType.Cube, Vector3.zero,
                 new Vector3(1.03f, 1.035f, 0.16f), Vector3.zero, ribbon).name = "PresentRibbon";

        // Bow
        MakePart(t, PrimitiveType.Cube, new Vector3(0f, 0.56f, 0f),
                 new Vector3(0.12f, 0.12f, 0.12f), Vector3.zero, ribbon).name = "PresentBow";
        MakePart(t, PrimitiveType.Cube, new Vector3(0.12f, 0.58f, 0f),
                 new Vector3(0.24f, 0.1f, 0.1f), new Vector3(0f, 0f, 25f), ribbon).name = "PresentBow";
        MakePart(t, PrimitiveType.Cube, new Vector3(-0.12f, 0.58f, 0f),
                 new Vector3(0.24f, 0.1f, 0.1f), new Vector3(0f, 0f, -25f), ribbon).name = "PresentBow";
        MakePart(t, PrimitiveType.Cube, new Vector3(0f, 0.58f, 0.12f),
                 new Vector3(0.1f, 0.1f, 0.24f), new Vector3(-25f, 0f, 0f), ribbon).name = "PresentBow";
        MakePart(t, PrimitiveType.Cube, new Vector3(0f, 0.58f, -0.12f),
                 new Vector3(0.1f, 0.1f, 0.24f), new Vector3(25f, 0f, 0f), ribbon).name = "PresentBow";
    }

    // Shared helper: a coloured primitive with no collider
    public static GameObject MakePart(Transform parent, PrimitiveType type,
                                      Vector3 localPos, Vector3 localScale,
                                      Vector3 localEuler, Color color)
    {
        GameObject go = GameObject.CreatePrimitive(type);

        Collider c = go.GetComponent<Collider>();
        if (c != null)
        {
            Object.Destroy(c);
        }

        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.transform.localRotation = Quaternion.Euler(localEuler);

        Paint(go.GetComponent<Renderer>(), color);
        return go;
    }

    public static void Paint(Renderer r, Color c)
    {
        Material m = r.material;

        if (m.HasProperty("_BaseColor"))
        {
            m.SetColor("_BaseColor", c);
        }

        if (m.HasProperty("_Color"))
        {
            m.SetColor("_Color", c);
        }
    }
}