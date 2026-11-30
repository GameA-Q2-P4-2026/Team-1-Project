#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

public static class SantaHatMaker
{
    [MenuItem("Tools/Create Santa Hat Sprite")]
    public static void Create()
    {
        int n = 128;
        Color[] fill = new Color[n * n];

        Color clear = new Color(0f, 0f, 0f, 0f);
        Color red = new Color(0.80f, 0.12f, 0.17f, 1f);
        Color white = Color.white;
        Color outline = new Color(0.16f, 0.04f, 0.05f, 1f);

        Vector2 triA = new Vector2(0.16f, 0.24f);
        Vector2 triB = new Vector2(0.84f, 0.24f);
        Vector2 triC = new Vector2(0.70f, 0.80f);

        Vector2 brimA = new Vector2(0.20f, 0.20f);
        Vector2 brimB = new Vector2(0.80f, 0.20f);

        Vector2 pom = new Vector2(0.70f, 0.82f);

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / n, (y + 0.5f) / n);
                Color c = clear;

                if (InTriangle(p, triA, triB, triC)) c = red;
                if (DistToSegment(p, brimA, brimB) <= 0.09f) c = white;
                if (Vector2.Distance(p, pom) <= 0.09f) c = white;

                fill[y * n + x] = c;
            }
        }

        // Dark outline around the shape
        Color[] result = (Color[])fill.Clone();
        int r = 2;

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                if (fill[y * n + x].a > 0.5f) continue;

                bool nearShape = false;

                for (int dy = -r; dy <= r && !nearShape; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int yy = y + dy;
                        int xx = x + dx;

                        if (yy < 0 || yy >= n || xx < 0 || xx >= n) continue;

                        if (fill[yy * n + xx].a > 0.5f)
                        {
                            nearShape = true;
                            break;
                        }
                    }
                }

                if (nearShape) result[y * n + x] = outline;
            }
        }

        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.SetPixels(result);
        tex.Apply();

        string fullPath = Path.Combine(Application.dataPath, "SantaHat.png");
        File.WriteAllBytes(fullPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        string assetPath = "Assets/SantaHat.png";
        AssetDatabase.ImportAsset(assetPath);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();

        Debug.Log("Created " + assetPath);
    }

    private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = Sign(p, a, b);
        float d2 = Sign(p, b, c);
        float d3 = Sign(p, c, a);

        bool hasNeg = d1 < 0 || d2 < 0 || d3 < 0;
        bool hasPos = d1 > 0 || d2 > 0 || d3 > 0;

        return !(hasNeg && hasPos);
    }

    private static float Sign(Vector2 p, Vector2 a, Vector2 b)
    {
        return (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
    }

    private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }
}
#endif