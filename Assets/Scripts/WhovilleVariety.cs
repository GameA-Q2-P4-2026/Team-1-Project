using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WhovilleVariety : MonoBehaviour
{
    public string rootName = "Whoville_Generated";
    public bool changeHouses = true;
    public bool changeWhos = true;

    private class Mover
    {
        public Transform t;
        public int kind;          // 0 spin, 1 bob, 2 sway
        public float speed, amp, phase;
        public Vector3 basePos;
        public Quaternion baseRot;
    }

    private readonly List<Mover> movers = new List<Mover>();
    private readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    private Shader lit;
    private Mesh cone;

    private static readonly Color[] Skins =
    {
        new Color(1f, 0.87f, 0.77f), new Color(0.98f, 0.8f, 0.65f), new Color(0.9f, 0.7f, 0.5f),
        new Color(0.78f, 0.55f, 0.38f), new Color(0.6f, 0.4f, 0.27f), new Color(0.42f, 0.27f, 0.18f),
        new Color(1f, 0.82f, 0.82f), new Color(0.85f, 0.9f, 0.7f)
    };

    private static readonly Color[] Hairs =
    {
        new Color(0.1f, 0.07f, 0.05f), new Color(0.35f, 0.2f, 0.1f), new Color(0.85f, 0.65f, 0.25f),
        new Color(0.8f, 0.25f, 0.1f), new Color(0.9f, 0.9f, 0.92f), new Color(0.3f, 0.5f, 1f),
        new Color(1f, 0.4f, 0.7f), new Color(0.4f, 0.85f, 0.4f), new Color(0.6f, 0.3f, 0.9f)
    };

    private IEnumerator Start()
    {
        for (int i = 0; i < 8; i++) yield return null;

        GameObject r = null;
        float waited = 0f;
        while (r == null && waited < 15f)
        {
            r = GameObject.Find(rootName);
            waited += Time.deltaTime;
            yield return null;
        }

        if (r == null)
        {
            Debug.LogWarning("WhovilleVariety: couldn't find '" + rootName + "'.");
            yield break;
        }

        yield return null;
        yield return null;

        lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");
        cone = MakeCone();

        List<Transform> houses = new List<Transform>();
        foreach (Transform c in r.transform)
        {
            if (c.name.StartsWith("House_")) houses.Add(c);
        }

        for (int i = 0; i < houses.Count; i++)
        {
            Upgrade(houses[i], i);
        }

        Debug.Log("WhovilleVariety: upgraded " + houses.Count + " houses.");
    }

    private void Update()
    {
        foreach (Mover m in movers)
        {
            if (m.t == null) continue;

            if (m.kind == 0)
            {
                m.t.Rotate(0f, 0f, m.speed * Time.deltaTime, Space.Self);
            }
            else if (m.kind == 1)
            {
                m.t.localPosition = m.basePos + Vector3.up * Mathf.Sin(Time.time * m.speed + m.phase) * m.amp;
            }
            else
            {
                m.t.localRotation = m.baseRot * Quaternion.Euler(0f, Mathf.Sin(Time.time * m.speed + m.phase) * m.amp, 0f);
            }
        }
    }

    // ------------------------------------------------------------ one house

    private void Upgrade(Transform h, int index)
    {
        string who = h.name.Replace("House_", "");
        bool king = who.StartsWith("King");

        Transform sleeper = h.Find("Sleeper");
        float bedZ = sleeper != null ? sleeper.localPosition.z - 0.4f : -1.2f;
        float d = 2f * (1.55f - bedZ);
        float w = 6.4f;

        float hue = Mathf.Repeat(index * 0.381966f + 0.2f, 1f);
        Color accent = Color.HSVToRGB(hue, 0.7f, 0.95f);

        if (changeHouses)
        {
            int f1 = index % 10;
            int f2 = (f1 + 3 + index / 10) % 10;
            if (f2 == f1) f2 = (f2 + 1) % 10;

            Feature(h, f1, w, d, accent, index);
            Feature(h, f2, w, d, accent, index + 5);
        }

        if (changeWhos)
        {
            UpgradeWho(h, index, who, king, bedZ);
        }
    }

    private void Feature(Transform h, int kind, float w, float d, Color accent, int index)
    {
        System.Random rng = new System.Random(index * 97 + kind);
        Material mAcc = Mat(accent);
        Material white = Mat(new Color(0.97f, 0.98f, 1f));
        Material wood = Mat(new Color(0.45f, 0.3f, 0.15f));
        Material green = Mat(new Color(0.15f, 0.55f, 0.25f));
        Material red = Mat(new Color(0.85f, 0.1f, 0.12f));
        Material gold = Mat(new Color(0.95f, 0.75f, 0.2f));

        switch (kind)
        {
            case 0: // front porch
                for (int s = -1; s <= 1; s += 2)
                    Prim(PrimitiveType.Cylinder, h, new Vector3(s * 1.5f, 1.5f, d * 0.5f + 1.7f), new Vector3(0.2f, 1.5f, 0.2f), white);
                Prim(PrimitiveType.Cube, h, new Vector3(0f, 3.1f, d * 0.5f + 1.2f), new Vector3(3.8f, 0.2f, 2.8f), mAcc);
                Prim(PrimitiveType.Cube, h, new Vector3(0f, 3.25f, d * 0.5f + 1.2f), new Vector3(3.9f, 0.1f, 2.9f), white);
                break;

            case 1: // round tower with a pointy roof
                {
                    float x = -w * 0.5f - 0.3f;
                    Prim(PrimitiveType.Cylinder, h, new Vector3(x, 3.2f, -d * 0.5f + 0.3f), new Vector3(2.2f, 3.2f, 2.2f), Mat(Color.Lerp(accent, Color.white, 0.5f)));
                    Cone(h, new Vector3(x, 6.4f, -d * 0.5f + 0.3f), 2.8f, 2.4f, mAcc);
                    Prim(PrimitiveType.Sphere, h, new Vector3(x, 8.8f, -d * 0.5f + 0.3f), Vector3.one * 0.3f, gold);
                    Prim(PrimitiveType.Cube, h, new Vector3(x, 4.5f, -d * 0.5f + 1.42f), new Vector3(0.7f, 0.9f, 0.1f), Glow(new Color(1f, 0.85f, 0.4f), 1.8f));
                }
                break;

            case 2: // flower beds
                for (int i = 0; i < 10; i++)
                {
                    float x = -3f + i * 0.66f;
                    if (Mathf.Abs(x) < 1.3f) continue;
                    Prim(PrimitiveType.Cylinder, h, new Vector3(x, 0.45f, d * 0.5f + 2.6f), new Vector3(0.04f, 0.25f, 0.04f), green);
                    Color fc = Color.HSVToRGB((float)rng.NextDouble(), 0.75f, 1f);
                    Prim(PrimitiveType.Sphere, h, new Vector3(x, 0.8f, d * 0.5f + 2.6f), Vector3.one * 0.32f, Mat(fc));
                }
                break;

            case 3: // flagpole with a waving flag
                {
                    float x = -w * 0.5f - 0.9f;
                    Prim(PrimitiveType.Cylinder, h, new Vector3(x, 3f, d * 0.5f + 0.6f), new Vector3(0.08f, 3f, 0.08f), wood);
                    GameObject pivot = new GameObject("FlagPivot");
                    pivot.transform.SetParent(h, false);
                    pivot.transform.localPosition = new Vector3(x, 5.3f, d * 0.5f + 0.6f);
                    Prim(PrimitiveType.Cube, pivot.transform, new Vector3(0.75f, 0f, 0f), new Vector3(1.5f, 0.9f, 0.05f), mAcc);
                    Prim(PrimitiveType.Cube, pivot.transform, new Vector3(0.75f, 0f, 0.04f), new Vector3(1.5f, 0.2f, 0.03f), white);
                    Prim(PrimitiveType.Sphere, h, new Vector3(x, 6.1f, d * 0.5f + 0.6f), Vector3.one * 0.2f, gold);
                    AddMover(pivot.transform, 2, 2f, 14f, index);
                }
                break;

            case 4: // greenhouse out back
                Prim(PrimitiveType.Cube, h, new Vector3(0f, 1.2f, -d * 0.5f - 1.8f), new Vector3(3.4f, 2.4f, 2.4f), Glow(new Color(0.7f, 0.95f, 1f), 0.5f));
                Prim(PrimitiveType.Cube, h, new Vector3(0f, 2.45f, -d * 0.5f - 1.8f), new Vector3(3.5f, 0.1f, 2.5f), white);
                for (int i = 0; i < 5; i++)
                    Prim(PrimitiveType.Sphere, h, new Vector3(-1.2f + i * 0.6f, 0.6f, -d * 0.5f - 1.8f), Vector3.one * 0.6f, green);
                break;

            case 5: // windmill
                {
                    float x = w * 0.5f + 1.4f;
                    Prim(PrimitiveType.Cylinder, h, new Vector3(x, 2.5f, -d * 0.5f), new Vector3(0.35f, 2.5f, 0.35f), wood);
                    GameObject hub = new GameObject("WindmillHub");
                    hub.transform.SetParent(h, false);
                    hub.transform.localPosition = new Vector3(x, 5.2f, -d * 0.5f + 0.4f);
                    Prim(PrimitiveType.Sphere, hub.transform, Vector3.zero, Vector3.one * 0.4f, gold);
                    for (int i = 0; i < 4; i++)
                    {
                        GameObject arm = new GameObject("Blade");
                        arm.transform.SetParent(hub.transform, false);
                        arm.transform.localRotation = Quaternion.Euler(0f, 0f, i * 90f);
                        Prim(PrimitiveType.Cube, arm.transform, new Vector3(0f, 1.1f, 0f), new Vector3(0.45f, 2f, 0.05f), i % 2 == 0 ? red : white);
                    }
                    AddMover(hub.transform, 0, 90f, 0f, index);
                }
                break;

            case 6: // candy-cane gate
                for (int s = -1; s <= 1; s += 2)
                    for (int i = 0; i < 6; i++)
                        Prim(PrimitiveType.Cylinder, h, new Vector3(s * 2.3f, 0.3f + i * 0.55f, d * 0.5f + 3.6f), new Vector3(0.22f, 0.28f, 0.22f), i % 2 == 0 ? red : white);
                for (int i = 0; i < 8; i++)
                    Prim(PrimitiveType.Sphere, h, new Vector3(-2.3f + i * 0.66f, 3.5f - Mathf.Sin(i / 7f * Mathf.PI) * 0.3f, d * 0.5f + 3.6f), Vector3.one * 0.3f, i % 2 == 0 ? red : green);
                break;

            case 7: // lantern post with a bell
                {
                    float x = w * 0.5f + 1f;
                    Prim(PrimitiveType.Cylinder, h, new Vector3(x, 1.6f, d * 0.5f + 1.2f), new Vector3(0.12f, 1.6f, 0.12f), Mat(new Color(0.15f, 0.15f, 0.18f)));
                    Prim(PrimitiveType.Sphere, h, new Vector3(x, 3.4f, d * 0.5f + 1.2f), Vector3.one * 0.55f, Glow(new Color(1f, 0.85f, 0.45f), 2.2f));
                    Prim(PrimitiveType.Sphere, h, new Vector3(x + 0.45f, 2.9f, d * 0.5f + 1.2f), Vector3.one * 0.28f, gold);
                }
                break;

            case 8: // igloo
                {
                    float x = w * 0.5f + 2.2f;
                    Prim(PrimitiveType.Sphere, h, new Vector3(x, 0.2f, -d * 0.5f + 0.5f), new Vector3(3.2f, 2.8f, 3.2f), white);
                    Prim(PrimitiveType.Cube, h, new Vector3(x - 1.5f, 0.7f, -d * 0.5f + 0.5f), new Vector3(0.3f, 1.1f, 1.0f), Mat(new Color(0.1f, 0.12f, 0.2f)));
                }
                break;

            default: // hot-air balloon
                {
                    GameObject b = new GameObject("Balloon");
                    b.transform.SetParent(h, false);
                    b.transform.localPosition = new Vector3(w * 0.5f + 3f, 12f, 0f);
                    Prim(PrimitiveType.Sphere, b.transform, new Vector3(0f, 1.6f, 0f), new Vector3(2.4f, 2.8f, 2.4f), mAcc);
                    Prim(PrimitiveType.Cylinder, b.transform, new Vector3(0f, 1.6f, 0f), new Vector3(2.45f, 0.08f, 2.45f), white);
                    Prim(PrimitiveType.Cube, b.transform, new Vector3(0f, -0.9f, 0f), new Vector3(0.7f, 0.5f, 0.7f), wood);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI * 0.5f + 0.7f;
                        Prim(PrimitiveType.Cylinder, b.transform, new Vector3(Mathf.Cos(a) * 0.45f, 0.3f, Mathf.Sin(a) * 0.45f), new Vector3(0.02f, 0.65f, 0.02f), wood);
                    }
                    AddMover(b.transform, 1, 1.2f, 0.4f, index);
                }
                break;
        }
    }

    // ------------------------------------------------------------ one Who

    private void UpgradeWho(Transform h, int index, string who, bool king, float bedZ)
    {
        float hy = 1.3f;
        float hz = bedZ - 0.78f;

        int hash = 17;
        foreach (char ch in who) hash = hash * 31 + ch;
        System.Random r = new System.Random(hash + index * 17);

        Transform head = null;
        Transform blanket = null;

        foreach (Transform c in h)
        {
            Vector3 p = c.localPosition;

            if (Mathf.Abs(p.x) < 0.02f && Mathf.Abs(p.y - hy) < 0.02f && Mathf.Abs(p.z - hz) < 0.02f &&
                Mathf.Abs(c.localScale.x - 0.62f) < 0.02f && c.GetComponent<MeshFilter>() != null)
            {
                head = c;
            }

            if (c.name == "Cone" && Mathf.Abs(p.z - hz) < 0.02f && p.y > hy + 0.2f && p.y < hy + 0.35f)
            {
                c.gameObject.SetActive(false);   // the old plain tuft
            }

            if (Mathf.Abs(p.y - 1.05f) < 0.02f && Mathf.Abs(p.z - (bedZ + 0.35f)) < 0.02f && Mathf.Abs(c.localScale.x - 1.45f) < 0.02f)
            {
                blanket = c;
            }
        }

        Color skinC = Skins[r.Next(Skins.Length)];
        Color hairC = Hairs[r.Next(Hairs.Length)];

        if (head != null)
        {
            head.GetComponent<Renderer>().sharedMaterial = Mat(skinC, 0f, 0.35f);
            head.localScale = Vector3.one * (0.58f + (float)r.NextDouble() * 0.1f);
        }

        Material hair = Mat(hairC, 0f, 0.3f);
        Material dark = Mat(new Color(0.12f, 0.08f, 0.08f));
        Material white = Mat(Color.white);

        // Hair style
        int style = r.Next(8);

        switch (style)
        {
            case 0: // spiky
                for (int i = 0; i < 7; i++)
                {
                    float a = i * Mathf.PI * 2f / 7f;
                    GameObject c = Cone(h, new Vector3(Mathf.Cos(a) * 0.14f, hy + 0.26f, hz + Mathf.Sin(a) * 0.12f), 0.14f, 0.42f, hair);
                    c.transform.localRotation = Quaternion.Euler(Mathf.Sin(a) * 28f, 0f, -Mathf.Cos(a) * 28f);
                }
                break;
            case 1: // afro
                Prim(PrimitiveType.Sphere, h, new Vector3(0f, hy + 0.2f, hz - 0.03f), new Vector3(0.82f, 0.72f, 0.74f), hair);
                break;
            case 2: // mohawk
                for (int i = 0; i < 5; i++)
                    Cone(h, new Vector3(0f, hy + 0.27f, hz - 0.16f + i * 0.08f), 0.14f, 0.3f + (i == 2 ? 0.2f : 0f), hair);
                break;
            case 3: // bun
                Prim(PrimitiveType.Sphere, h, new Vector3(0f, hy + 0.4f, hz - 0.02f), Vector3.one * 0.3f, hair);
                Prim(PrimitiveType.Sphere, h, new Vector3(0f, hy + 0.24f, hz), new Vector3(0.52f, 0.2f, 0.5f), hair);
                break;
            case 4: // pigtails
                for (int s = -1; s <= 1; s += 2)
                {
                    Prim(PrimitiveType.Sphere, h, new Vector3(s * 0.36f, hy + 0.05f, hz - 0.04f), Vector3.one * 0.22f, hair);
                    Prim(PrimitiveType.Sphere, h, new Vector3(s * 0.4f, hy - 0.12f, hz - 0.04f), Vector3.one * 0.15f, hair);
                }
                Prim(PrimitiveType.Sphere, h, new Vector3(0f, hy + 0.22f, hz), new Vector3(0.5f, 0.2f, 0.5f), hair);
                break;
            case 5: // bald (gets a beard below)
                break;
            case 6: // curly
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI * 2f / 8f;
                    Prim(PrimitiveType.Sphere, h, new Vector3(Mathf.Cos(a) * 0.2f, hy + 0.27f, hz + Mathf.Sin(a) * 0.17f), Vector3.one * 0.2f, hair);
                }
                Prim(PrimitiveType.Sphere, h, new Vector3(0f, hy + 0.33f, hz), Vector3.one * 0.24f, hair);
                break;
            default: // long hair
                Prim(PrimitiveType.Sphere, h, new Vector3(0f, hy + 0.14f, hz - 0.04f), new Vector3(0.7f, 0.5f, 0.6f), hair);
                Prim(PrimitiveType.Sphere, h, new Vector3(0f, hy - 0.1f, hz - 0.2f), new Vector3(0.72f, 0.8f, 0.3f), hair);
                break;
        }

        // Hat
        if (king)
        {
            Material gold = Mat(new Color(1f, 0.82f, 0.15f), 1.2f, 0.7f);
            Prim(PrimitiveType.Cylinder, h, new Vector3(0f, hy + 0.3f, hz), new Vector3(0.5f, 0.07f, 0.5f), gold);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f;
                Cone(h, new Vector3(Mathf.Cos(a) * 0.2f, hy + 0.35f, Mathf.Sin(a) * 0.2f + hz), 0.12f, 0.24f, gold);
            }
            Prim(PrimitiveType.Sphere, h, new Vector3(0f, hy + 0.34f, hz + 0.21f), Vector3.one * 0.1f, Glow(new Color(1f, 0.1f, 0.2f), 2.5f));
        }
        else
        {
            int hat = r.Next(9);
            Color hc = Color.HSVToRGB((float)r.NextDouble(), 0.75f, 0.95f);

            if (hat == 3 || hat == 4)
            {
                GameObject cap = Cone(h, new Vector3(0.05f, hy + 0.3f, hz), 0.46f, 0.7f, Mat(hc));
                cap.transform.localRotation = Quaternion.Euler(0f, 0f, -25f);
                Prim(PrimitiveType.Sphere, h, new Vector3(0.28f, hy + 0.9f, hz), Vector3.one * 0.14f, white);
            }
            else if (hat == 5)
            {
                Prim(PrimitiveType.Sphere, h, new Vector3(0f, hy + 0.2f, hz), new Vector3(0.7f, 0.42f, 0.7f), Mat(hc));
                Prim(PrimitiveType.Sphere, h, new Vector3(0f, hy + 0.42f, hz), Vector3.one * 0.14f, white);
            }
            else if (hat == 6)
            {
                Prim(PrimitiveType.Cube, h, new Vector3(0f, hy + 0.04f, hz + 0.3f), new Vector3(0.5f, 0.13f, 0.05f), Mat(hc));
            }
            else if (hat == 7)
            {
                Prim(PrimitiveType.Cylinder, h, new Vector3(0f, hy + 0.13f, hz), new Vector3(0.64f, 0.025f, 0.64f), Mat(hc));
            }
            else if (hat == 8)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    GameObject b = Cone(h, new Vector3(s * 0.1f, hy + 0.32f, hz), 0.2f, 0.26f, Mat(hc));
                    b.transform.localRotation = Quaternion.Euler(0f, 0f, -s * 80f);
                }
                Prim(PrimitiveType.Sphere, h, new Vector3(0f, hy + 0.32f, hz), Vector3.one * 0.1f, Mat(hc));
            }
        }

        // Face extras
        if (r.NextDouble() < 0.35)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject ring = Prim(PrimitiveType.Cylinder, h, new Vector3(s * 0.14f, hy + 0.03f, hz + 0.3f), new Vector3(0.2f, 0.01f, 0.2f), dark);
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                GameObject lens = Prim(PrimitiveType.Cylinder, h, new Vector3(s * 0.14f, hy + 0.03f, hz + 0.304f), new Vector3(0.15f, 0.01f, 0.15f), Glow(new Color(0.6f, 0.85f, 1f), 0.8f));
                lens.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            Prim(PrimitiveType.Cube, h, new Vector3(0f, hy + 0.04f, hz + 0.31f), new Vector3(0.1f, 0.015f, 0.015f), dark);
        }

        if (r.NextDouble() < 0.28)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject m = Prim(PrimitiveType.Sphere, h, new Vector3(s * 0.08f, hy - 0.11f, hz + 0.3f), new Vector3(0.15f, 0.05f, 0.05f), hair);
                m.transform.localRotation = Quaternion.Euler(0f, 0f, -s * 18f);
            }
        }

        if (style == 5 || r.NextDouble() < 0.2)
        {
            Prim(PrimitiveType.Sphere, h, new Vector3(0f, hy - 0.2f, hz + 0.17f), new Vector3(0.42f, 0.34f, 0.32f), style == 5 ? hair : white);
        }

        if (r.NextDouble() < 0.3)
        {
            for (int i = 0; i < 6; i++)
            {
                float side = i < 3 ? -1f : 1f;
                Prim(PrimitiveType.Sphere, h, new Vector3(side * (0.1f + (i % 3) * 0.05f), hy - 0.03f + (i % 2) * 0.03f, hz + 0.29f), Vector3.one * 0.025f, Mat(new Color(0.55f, 0.3f, 0.2f)));
            }
        }

        // Blanket color and pattern
        Color bc = Color.HSVToRGB((float)r.NextDouble(), 0.5f, 1f);
        if (blanket != null) blanket.GetComponent<Renderer>().sharedMaterial = Mat(bc);

        int pat = r.Next(3);
        float by = 1.23f;
        float bz = bedZ + 0.35f;

        if (pat == 0)
        {
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cube, h, new Vector3(0f, by, bz - 0.5f + i * 0.34f), new Vector3(1.46f, 0.02f, 0.1f), white);
        }
        else if (pat == 1)
        {
            for (int i = 0; i < 8; i++)
                Prim(PrimitiveType.Sphere, h, new Vector3(-0.45f + (i % 4) * 0.3f, by, bz - 0.35f + (i / 4) * 0.7f), new Vector3(0.16f, 0.03f, 0.16f), white);
        }
        else
        {
            Material star = Glow(new Color(1f, 0.9f, 0.3f), 1.2f);
            for (int i = 0; i < 6; i++)
                Prim(PrimitiveType.Sphere, h, new Vector3(-0.5f + (i % 3) * 0.5f, by, bz - 0.4f + (i / 3) * 0.7f), new Vector3(0.14f, 0.03f, 0.14f), star);
        }

        // Plush toy next to the Who
        Vector3 tp = new Vector3(0.58f, 1.2f, bedZ - 0.1f);
        int toy = r.Next(5);

        if (toy == 0) // teddy
        {
            Material br = Mat(new Color(0.55f, 0.35f, 0.2f));
            Prim(PrimitiveType.Sphere, h, tp, Vector3.one * 0.28f, br);
            Prim(PrimitiveType.Sphere, h, tp + new Vector3(0f, 0.2f, 0.02f), Vector3.one * 0.2f, br);
            Prim(PrimitiveType.Sphere, h, tp + new Vector3(0.08f, 0.32f, 0.02f), Vector3.one * 0.08f, br);
            Prim(PrimitiveType.Sphere, h, tp + new Vector3(-0.08f, 0.32f, 0.02f), Vector3.one * 0.08f, br);
        }
        else if (toy == 1) // duck
        {
            Material yl = Mat(new Color(1f, 0.9f, 0.2f));
            Prim(PrimitiveType.Sphere, h, tp, Vector3.one * 0.3f, yl);
            Prim(PrimitiveType.Sphere, h, tp + new Vector3(0f, 0.2f, 0.06f), Vector3.one * 0.18f, yl);
            Prim(PrimitiveType.Cube, h, tp + new Vector3(0f, 0.19f, 0.17f), new Vector3(0.1f, 0.04f, 0.08f), Mat(new Color(1f, 0.5f, 0.1f)));
        }
        else if (toy == 2) // bunny
        {
            Prim(PrimitiveType.Sphere, h, tp, Vector3.one * 0.28f, white);
            Prim(PrimitiveType.Sphere, h, tp + new Vector3(0f, 0.2f, 0f), Vector3.one * 0.18f, white);
            for (int s = -1; s <= 1; s += 2)
                Prim(PrimitiveType.Capsule, h, tp + new Vector3(s * 0.05f, 0.4f, 0f), new Vector3(0.06f, 0.15f, 0.06f), white);
        }
        else if (toy == 3) // robot
        {
            Material gr = Mat(new Color(0.65f, 0.7f, 0.78f), 0f, 0.6f);
            Prim(PrimitiveType.Cube, h, tp, new Vector3(0.24f, 0.26f, 0.2f), gr);
            Prim(PrimitiveType.Cube, h, tp + new Vector3(0f, 0.24f, 0f), new Vector3(0.18f, 0.16f, 0.16f), gr);
            Prim(PrimitiveType.Sphere, h, tp + new Vector3(0f, 0.26f, 0.09f), Vector3.one * 0.05f, Glow(new Color(1f, 0.2f, 0.2f), 2f));
        }
        else // frog
        {
            Material fr = Mat(new Color(0.3f, 0.75f, 0.3f));
            Prim(PrimitiveType.Sphere, h, tp, new Vector3(0.3f, 0.2f, 0.28f), fr);
            for (int s = -1; s <= 1; s += 2)
                Prim(PrimitiveType.Sphere, h, tp + new Vector3(s * 0.07f, 0.14f, 0.06f), Vector3.one * 0.08f, white);
        }

        // Headboard for most beds
        if (r.NextDouble() < 0.65)
        {
            Color hb = Color.HSVToRGB((float)r.NextDouble(), 0.5f, 0.9f);
            Prim(PrimitiveType.Cube, h, new Vector3(0f, 1.2f, bedZ - 1.18f), new Vector3(1.6f, 1.2f, 0.12f), Mat(hb));
            Prim(PrimitiveType.Sphere, h, new Vector3(-0.8f, 1.85f, bedZ - 1.18f), Vector3.one * 0.18f, Mat(new Color(0.95f, 0.75f, 0.2f)));
            Prim(PrimitiveType.Sphere, h, new Vector3(0.8f, 1.85f, bedZ - 1.18f), Vector3.one * 0.18f, Mat(new Color(0.95f, 0.75f, 0.2f)));
        }
    }

    // ------------------------------------------------------------ helpers

    private void AddMover(Transform t, int kind, float speed, float amp, int index)
    {
        Mover m = new Mover();
        m.t = t;
        m.kind = kind;
        m.speed = speed;
        m.amp = amp;
        m.phase = index * 0.7f;
        m.basePos = t.localPosition;
        m.baseRot = t.localRotation;
        movers.Add(m);
    }

    private Material Mat(Color c, float emit = 0f, float smooth = 0.2f)
    {
        string key = c.r.ToString("F2") + c.g.ToString("F2") + c.b.ToString("F2") + emit + smooth;
        Material m;
        if (mats.TryGetValue(key, out m)) return m;

        m = new Material(lit);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);

        if (emit > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emit);
        }

        mats[key] = m;
        return m;
    }

    private Material Glow(Color c, float power)
    {
        return Mat(c, power);
    }

    private GameObject Prim(PrimitiveType type, Transform parent, Vector3 lp, Vector3 scale, Material m)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    private GameObject Cone(Transform parent, Vector3 lp, float dia, float height, Material m)
    {
        GameObject g = new GameObject("VCone");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = lp;
        g.transform.localScale = new Vector3(dia * 2f, height, dia * 2f);
        g.AddComponent<MeshFilter>().sharedMesh = cone;
        g.AddComponent<MeshRenderer>().sharedMaterial = m;
        return g;
    }

    private Mesh MakeCone()
    {
        int n = 14;
        Vector3[] v = new Vector3[n + 2];
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            v[i] = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
        }
        v[n] = new Vector3(0f, 1f, 0f);     // tip
        v[n + 1] = Vector3.zero;            // base centre

        List<int> tri = new List<int>();
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            tri.Add(n); tri.Add(j); tri.Add(i);
            tri.Add(n + 1); tri.Add(i); tri.Add(j);
        }

        Mesh m = new Mesh();
        m.vertices = v;
        m.triangles = tri.ToArray();
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}