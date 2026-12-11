using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class MountainBuilder : MonoBehaviour
{
    [Header("Heights and places  (z = forward)")]
    public float topHeight = 20.8f;      // floor height of the ledge and cave
    public float slopeStartZ = 30f;      // where the road starts to climb
    public float slopeEndZ = 90f;        // where the road reaches the ledge
    public float caveFrontZ = 108f;      // the cave entrance wall
    public float caveBackZ = 142f;       // the back of the cave room
    public float caveHalfWidth = 12f;    // inside width / 2
    public float caveHeight = 9f;        // inside height
    public float doorWidth = 6f;
    public float doorHeight = 6f;

    [Header("Extras")]
    public int pineCount = 90;

    private const float WallThick = 2f;
    private const float BlockHeight = 20f;
    private const float MountainCenterZ = 118f;
    private const float MountainRadius = 50f;

    private const float XMin = -70f;
    private const float XMax = 70f;
    private const float ZMin = 24f;
    private const float ZMax = 170f;
    private const float Cell = 2f;

    private Transform root;
    private Transform cave;
    private Transform deco;
    private Transform outside;

    private Material baseMat;
    private Dictionary<Color, Material> matCache = new Dictionary<Color, Material>();

    private Material[] bulbMats;
    private Color[] bulbColors;
    private Material glowOrange;
    private Material glowYellow;
    private Material glowWarm;

    private List<Transform> flames = new List<Transform>();
    private List<Vector3> flameBase = new List<Vector3>();
    private List<Light> flickerLights = new List<Light>();
    private List<float> flickerBase = new List<float>();

    private Texture2D rockTex;
    private Texture2D woodTex;
    private Mesh coneMesh;

    private int groundLayer;
    private Transform[] allTransforms;
    private System.Random rng;

    // ============================================================ start

    private void Awake()
    {
        rng = new System.Random(12345);
        groundLayer = LayerMask.NameToLayer("Ground");
        allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseMat = temp.GetComponent<Renderer>().sharedMaterial;
        Destroy(temp);

        root = new GameObject("MountainGenerated").transform;
        cave = NewGroup("Cave");
        deco = NewGroup("CaveDecorations");
        outside = NewGroup("OutsideDecorations");

        coneMesh = MakeConeMesh(16);
        rockTex = MakeRockTexture();
        woodTex = MakeWoodTexture();

        glowOrange = Glow(new Color(1f, 0.45f, 0.1f), 3f);
        glowYellow = Glow(new Color(1f, 0.85f, 0.2f), 3f);
        glowWarm = Glow(new Color(1f, 0.85f, 0.55f), 2.5f);

        bulbColors = new Color[]
        {
            new Color(1f, 0.15f, 0.15f),
            new Color(0.2f, 1f, 0.3f),
            new Color(1f, 0.85f, 0.2f),
            new Color(0.3f, 0.5f, 1f),
            new Color(1f, 0.4f, 0.9f)
        };

        bulbMats = new Material[bulbColors.Length];

        for (int i = 0; i < bulbColors.Length; i++)
        {
            bulbMats[i] = Glow(bulbColors[i], 2f);
        }

        HideOldStuff();

        // A whole hand-made mountain in the Asset Library? Use it, build nothing.
        // Its Level Markers place the spawns, doors, Grinch and UpPoints.
        if (AssetLibrary.TrySpawnArea("Area.Mountain") != null)
        {
            return;
        }

        BuildTerrain();
        BuildPines();
        BuildCave();
        CaveRocks();
        CaveLighting();
        CaveGarlands();
        CaveFurniture();
        BuildOutside();
        MoveGameObjects();
    }

    private void Update()
    {
        if (bulbMats == null)
        {
            return;
        }

        // Twinkling lights
        for (int k = 0; k < bulbMats.Length; k++)
        {
            float f = Mathf.Max(0.3f, 1.8f + 1.6f * Mathf.Sin(Time.time * 2.2f + k * 1.4f));
            bulbMats[k].SetColor("_EmissionColor", bulbColors[k] * f);
        }

        // Flickering fire
        for (int i = 0; i < flames.Count; i++)
        {
            if (flames[i] == null)
            {
                continue;
            }

            float s = 1f + 0.25f * Mathf.Sin(Time.time * 9f + i * 2f);
            flames[i].localScale = flameBase[i] * s;
        }

        for (int i = 0; i < flickerLights.Count; i++)
        {
            if (flickerLights[i] == null)
            {
                continue;
            }

            float n = Mathf.PerlinNoise(Time.time * 6f, i * 10f);
            flickerLights[i].intensity = flickerBase[i] * (0.8f + 0.4f * n);
        }
    }

    // ============================================================ helpers

    private float Rand(float a, float b)
    {
        return a + (float)rng.NextDouble() * (b - a);
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    private static float SmoothRange(float a, float b, float v)
    {
        return Smooth(Mathf.InverseLerp(a, b, v));
    }

    private Transform NewGroup(string groupName)
    {
        GameObject g = new GameObject(groupName);
        g.transform.SetParent(root, false);
        return g.transform;
    }

    private Transform FindByName(string objName)
    {
        foreach (Transform t in allTransforms)
        {
            if (t != null && t.name == objName)
            {
                return t;
            }
        }

        return null;
    }

    private Material Mat(Color c)
    {
        Material m;

        if (!matCache.TryGetValue(c, out m))
        {
            m = new Material(baseMat);
            m.color = c;
            matCache[c] = m;
        }

        return m;
    }

    private Material Glow(Color c, float strength)
    {
        Material m = new Material(baseMat);
        m.color = c;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * strength);
        return m;
    }

    private Material Textured(Texture2D tex, Color tint, Vector2 tiling)
    {
        Material m = new Material(baseMat);
        m.color = tint;
        m.mainTexture = tex;
        m.mainTextureScale = tiling;
        return m;
    }

    private Material RockMat(Vector3 size)
    {
        return Textured(rockTex, new Color(0.75f, 0.72f, 0.7f),
            new Vector2(Mathf.Max(size.x, size.z) / 6f, size.y / 6f));
    }

    private GameObject Make(PrimitiveType type, string objName, Vector3 pos, Vector3 scale,
                            Material mat, Transform parent, bool collide)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = objName;

        if (!collide)
        {
            Collider c = go.GetComponent<Collider>();

            if (c != null)
            {
                Destroy(c);
            }
        }

        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private GameObject Box(string objName, Vector3 pos, Vector3 size, Material mat, Transform parent)
    {
        return Make(PrimitiveType.Cube, objName, pos, size, mat, parent, false);
    }

    private GameObject Ball(string objName, Vector3 pos, Vector3 scale, Material mat, Transform parent)
    {
        return Make(PrimitiveType.Sphere, objName, pos, scale, mat, parent, false);
    }

    private GameObject Cone(string objName, Vector3 pos, Vector3 scale, Material mat, Transform parent, bool flip)
    {
        GameObject go = new GameObject(objName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;

        if (flip)
        {
            go.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);
        }

        go.AddComponent<MeshFilter>().sharedMesh = coneMesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    private Light AddLight(Vector3 pos, Color color, float intensity, float range, bool flicker, Transform parent)
    {
        GameObject go = new GameObject("CaveLight");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;

        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;

        if (flicker)
        {
            flickerLights.Add(l);
            flickerBase.Add(intensity);
        }

        return l;
    }

    private void Flame(Vector3 pos, Vector3 scale, Material mat, Transform parent)
    {
        GameObject f = Ball("Flame", pos, scale, mat, parent);
        flames.Add(f.transform);
        flameBase.Add(scale);
    }

    // A cone with its base on y=0 (radius 0.5) and its tip at y=1
    private Mesh MakeConeMesh(int seg)
    {
        Vector3[] v = new Vector3[seg + 2];

        for (int i = 0; i < seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            v[i] = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
        }

        v[seg] = new Vector3(0f, 1f, 0f);
        v[seg + 1] = Vector3.zero;

        int[] t = new int[seg * 6];

        for (int i = 0; i < seg; i++)
        {
            int n = (i + 1) % seg;

            t[i * 6 + 0] = i;
            t[i * 6 + 1] = seg;
            t[i * 6 + 2] = n;

            t[i * 6 + 3] = i;
            t[i * 6 + 4] = n;
            t[i * 6 + 5] = seg + 1;
        }

        Mesh m = new Mesh();
        m.vertices = v;
        m.triangles = t;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private Texture2D MakeRockTexture()
    {
        int n = 128;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;

        Color[] px = new Color[n * n];

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float a = Mathf.PerlinNoise(x * 0.06f, y * 0.06f);
                float b = Mathf.PerlinNoise(x * 0.25f + 9f, y * 0.25f + 9f);
                float v = 0.35f + a * 0.35f + b * 0.2f;
                px[y * n + x] = new Color(v, v * 0.97f, v * 0.95f, 1f);
            }
        }

        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    private Texture2D MakeWoodTexture()
    {
        int n = 128;
        int planks = 6;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;

        Color[] px = new Color[n * n];

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float u = (float)x / n * planks;
                int plank = Mathf.FloorToInt(u);
                float f = u - plank;

                float edge = (f < 0.04f || f > 0.96f) ? 0.5f : 1f;
                float shade = 0.8f + 0.25f * Mathf.PerlinNoise(plank * 7.3f, 0.5f);
                float grain = 0.9f + 0.1f * Mathf.PerlinNoise(x * 0.3f, y * 0.02f + plank * 3f);

                float k = shade * grain * edge;
                px[y * n + x] = new Color(0.5f * k, 0.32f * k, 0.18f * k, 1f);
            }
        }

        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    // ============================================================ old objects

    private void HideOldStuff()
    {
        string[] hide = { "Ramp", "Plateau", "BackWall", "LeftWall", "RightWall", "FrontWallL", "FrontWallR" };

        foreach (Transform t in allTransforms)
        {
            if (t != null && System.Array.IndexOf(hide, t.name) >= 0)
            {
                t.gameObject.SetActive(false);
            }
        }
    }

    private void MoveGameObjects()
    {
        float y = topHeight + 1f;

        Transform inside = FindByName("InsideSpawn");

        if (inside != null)
        {
            inside.position = new Vector3(0f, y, caveFrontZ + 12f);
        }

        Transform outsideSpawn = FindByName("OutsideSpawn");

        if (outsideSpawn != null)
        {
            outsideSpawn.position = new Vector3(0f, y, caveFrontZ - 5f);
        }

        PlaceDoor(FindByName("EntranceDoor"), caveFrontZ + 0.4f);
        PlaceDoor(FindByName("ExitDoor"), caveFrontZ + WallThick - 0.3f);

        Transform grinch = FindByName("Grinch");

        if (grinch != null)
        {
            grinch.position = new Vector3(0f, grinch.position.y, caveFrontZ + 19f);
        }

        // The sled road
        float[] zs = { 40f, 58f, 76f, 96f };

        for (int i = 0; i < zs.Length; i++)
        {
            Transform p = FindByName("UpPoint" + (i + 1));

            if (p != null)
            {
                p.position = new Vector3(0f, PathHeight(zs[i]) + 0.63f, zs[i]);
            }
        }
    }

    private void PlaceDoor(Transform door, float z)
    {
        if (door == null)
        {
            return;
        }

        door.rotation = Quaternion.identity;
        door.localScale = new Vector3(doorWidth, doorHeight, 0.4f);
        door.position = new Vector3(0f, topHeight + doorHeight / 2f + 0.03f, z);
    }

    // ============================================================ terrain

    private float PathHeight(float z)
    {
        return topHeight * SmoothRange(slopeStartZ, slopeEndZ, z);
    }

    private float RoadHalfWidth(float z)
    {
        return Mathf.Lerp(7f, 14f, SmoothRange(slopeEndZ - 12f, slopeEndZ, z));
    }

    private float TerrainHeight(float x, float z)
    {
        float ax = Mathf.Abs(x);
        float path = PathHeight(z);

        // The big mountain
        float dz = z - MountainCenterZ;
        float dist = Mathf.Sqrt(x * x + dz * dz);
        float mountain = Mathf.Pow(Mathf.Clamp01(1f - dist / MountainRadius), 1.2f) * (topHeight + 40f);

        // Banks on both sides of the road
        float boost = 6f * SmoothRange(slopeStartZ + 5f, slopeStartZ + 30f, z);
        float banks = (path + boost) * (1f - SmoothRange(12f, 55f, ax));
        banks *= 1f - SmoothRange(slopeEndZ + 20f, slopeEndZ + 55f, z);

        float far = Mathf.Max(mountain, banks);

        // Rocky bumps
        float rough = (Mathf.PerlinNoise(x * 0.12f + 50f, z * 0.12f + 50f) - 0.5f) * 7f
                    + (Mathf.PerlinNoise(x * 0.4f, z * 0.4f) - 0.5f) * 1.5f;

        far += rough * Mathf.Clamp01(far / 6f) * SmoothRange(slopeStartZ, slopeStartZ + 20f, z);
        far = Mathf.Max(0f, far);

        // Carve the road into it
        float halfW = RoadHalfWidth(z);
        float side = SmoothRange(halfW, halfW + 8f, ax);
        float carve = (z <= caveFrontZ) ? 1f : 0f;

        return far + (path - far) * (1f - side) * carve;
    }

    private float RoadMask(float x, float z)
    {
        float halfW = RoadHalfWidth(z);
        float side = SmoothRange(halfW, halfW + 8f, Mathf.Abs(x));
        float carve = (z <= caveFrontZ) ? 1f : 0f;
        float zone = SmoothRange(slopeStartZ - 5f, slopeStartZ + 5f, z);
        return (1f - side) * carve * zone;
    }

    private Texture2D MakeTerrainTexture()
    {
        int n = 400;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] px = new Color[n * n];

        Color snow = new Color(0.94f, 0.96f, 1f);
        Color rock = new Color(0.36f, 0.34f, 0.36f);
        Color road = new Color(0.78f, 0.8f, 0.88f);

        for (int iy = 0; iy < n; iy++)
        {
            for (int ix = 0; ix < n; ix++)
            {
                float x = Mathf.Lerp(XMin, XMax, (ix + 0.5f) / n);
                float z = Mathf.Lerp(ZMin, ZMax, (iy + 0.5f) / n);

                float sx = TerrainHeight(x + 1.5f, z) - TerrainHeight(x - 1.5f, z);
                float sz = TerrainHeight(x, z + 1.5f) - TerrainHeight(x, z - 1.5f);
                float slope = Mathf.Sqrt(sx * sx + sz * sz) / 3f;

                float rockMix = SmoothRange(0.55f, 1.2f, slope);
                Color c = Color.Lerp(snow, rock, rockMix);

                c = Color.Lerp(c, road, RoadMask(x, z) * (1f - rockMix));

                float speck = Mathf.PerlinNoise(x * 0.9f + 20f, z * 0.9f + 20f);
                c *= 0.88f + 0.16f * speck;
                c.a = 1f;

                px[iy * n + ix] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    private void BuildTerrain()
    {
        int nx = Mathf.RoundToInt((XMax - XMin) / Cell) + 1;
        int nz = Mathf.RoundToInt((ZMax - ZMin) / Cell) + 1;

        Vector3[] verts = new Vector3[nx * nz];
        Vector2[] uvs = new Vector2[nx * nz];

        for (int iz = 0; iz < nz; iz++)
        {
            for (int ix = 0; ix < nx; ix++)
            {
                float x = XMin + ix * Cell;
                float z = ZMin + iz * Cell;

                verts[iz * nx + ix] = new Vector3(x, TerrainHeight(x, z) + 0.03f, z);
                uvs[iz * nx + ix] = new Vector2((x - XMin) / (XMax - XMin), (z - ZMin) / (ZMax - ZMin));
            }
        }

        List<int> tris = new List<int>();

        float holeX = caveHalfWidth + WallThick;
        float holeZMax = caveBackZ + WallThick;

        for (int iz = 0; iz < nz - 1; iz++)
        {
            for (int ix = 0; ix < nx - 1; ix++)
            {
                float cx = XMin + (ix + 0.5f) * Cell;
                float cz = ZMin + (iz + 0.5f) * Cell;

                // No ground where the cave room is
                if (Mathf.Abs(cx) < holeX && cz > caveFrontZ && cz < holeZMax)
                {
                    continue;
                }

                int a = iz * nx + ix;
                int b = a + 1;
                int c = a + nx;
                int d = c + 1;

                tris.Add(a);
                tris.Add(c);
                tris.Add(b);

                tris.Add(b);
                tris.Add(c);
                tris.Add(d);
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = "MountainMesh";
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        GameObject terrain = new GameObject("MountainTerrain");
        terrain.transform.SetParent(root, false);

        terrain.AddComponent<MeshFilter>().sharedMesh = mesh;
        terrain.AddComponent<MeshRenderer>().sharedMaterial =
            Textured(MakeTerrainTexture(), Color.white, Vector2.one);
        terrain.AddComponent<MeshCollider>().sharedMesh = mesh;

        if (groundLayer >= 0)
        {
            terrain.layer = groundLayer;
        }
    }

    private void BuildPines()
    {
        Transform pines = NewGroup("Pines");

        Material trunk = Mat(new Color(0.3f, 0.18f, 0.1f));
        Material green = Mat(new Color(0.08f, 0.32f, 0.16f));
        Material snowMat = Mat(new Color(0.95f, 0.97f, 1f));

        int placed = 0;

        for (int tries = 0; tries < pineCount * 8 && placed < pineCount; tries++)
        {
            float x = Rand(-62f, 62f);
            float z = Rand(slopeStartZ + 4f, 160f);

            // keep the road, the ledge and the cave clear
            if (Mathf.Abs(x) < RoadHalfWidth(z) + 4f && z < caveFrontZ + 4f)
            {
                continue;
            }

            if (Mathf.Abs(x) < caveHalfWidth + WallThick + 3f && z > caveFrontZ - 6f && z < caveBackZ + 8f)
            {
                continue;
            }

            float sx = TerrainHeight(x + 1.5f, z) - TerrainHeight(x - 1.5f, z);
            float sz = TerrainHeight(x, z + 1.5f) - TerrainHeight(x, z - 1.5f);

            if (Mathf.Sqrt(sx * sx + sz * sz) / 3f > 0.7f)
            {
                continue;
            }

            float h = TerrainHeight(x, z);
            float s = Rand(0.8f, 1.6f);

            GameObject tree = new GameObject("Pine");
            tree.transform.SetParent(pines, false);
            tree.transform.localPosition = new Vector3(x, h, z);

            Make(PrimitiveType.Cylinder, "Trunk", new Vector3(0f, 0.6f * s, 0f),
                new Vector3(0.4f * s, 0.6f * s, 0.4f * s), trunk, tree.transform, false);

            Cone("Tier1", new Vector3(0f, 0.9f * s, 0f), new Vector3(3.4f * s, 3.0f * s, 3.4f * s), green, tree.transform, false);
            Cone("Tier2", new Vector3(0f, 2.4f * s, 0f), new Vector3(2.7f * s, 2.6f * s, 2.7f * s), green, tree.transform, false);
            Cone("Tier3", new Vector3(0f, 3.8f * s, 0f), new Vector3(1.9f * s, 2.2f * s, 1.9f * s), green, tree.transform, false);
            Cone("Snow", new Vector3(0f, 5.2f * s, 0f), new Vector3(1.0f * s, 1.2f * s, 1.0f * s), snowMat, tree.transform, false);

            placed++;
        }
    }

    // ============================================================ cave shell

    private void BuildCave()
    {
        float floorY = topHeight + 0.03f;
        float hw = caveHalfWidth;
        float outerHalf = hw + WallThick;
        float fz = caveFrontZ;
        float bz = caveBackZ;
        float ow = doorWidth / 2f;
        float wallDepth = (bz + WallThick) - fz;
        float wallMidZ = (fz + bz + WallThick) / 2f;

        // Wooden floor (also runs a little way out of the door)
        float floorLen = bz - (fz - 1f);
        Material floorMat = Textured(woodTex, Color.white, new Vector2(hw * 2f / 6f, floorLen / 6f));

        GameObject floor = Make(PrimitiveType.Cube, "CaveFloor",
            new Vector3(0f, floorY - 0.5f, (fz - 1f + bz) / 2f),
            new Vector3(hw * 2f, 1f, floorLen), floorMat, cave, true);

        if (groundLayer >= 0)
        {
            floor.layer = groundLayer;
        }

        // Side walls
        Vector3 sideSize = new Vector3(WallThick, BlockHeight, wallDepth);

        Make(PrimitiveType.Cube, "CaveWallL",
            new Vector3(-(hw + WallThick / 2f), topHeight + BlockHeight / 2f, wallMidZ),
            sideSize, RockMat(sideSize), cave, true);

        Make(PrimitiveType.Cube, "CaveWallR",
            new Vector3(hw + WallThick / 2f, topHeight + BlockHeight / 2f, wallMidZ),
            sideSize, RockMat(sideSize), cave, true);

        // Back wall
        Vector3 backSize = new Vector3(outerHalf * 2f, BlockHeight, WallThick);

        Make(PrimitiveType.Cube, "CaveWallBack",
            new Vector3(0f, topHeight + BlockHeight / 2f, bz + WallThick / 2f),
            backSize, RockMat(backSize), cave, true);

        // Ceiling
        Vector3 ceilSize = new Vector3(outerHalf * 2f, BlockHeight - caveHeight, bz - fz);

        Make(PrimitiveType.Cube, "CaveCeiling",
            new Vector3(0f, topHeight + caveHeight + (BlockHeight - caveHeight) / 2f, (fz + bz) / 2f + WallThick),
            ceilSize, RockMat(ceilSize), cave, true);

        // Front wall: left and right pieces and the piece above the door
        Vector3 frontSide = new Vector3(outerHalf - ow, BlockHeight, WallThick);
        float frontZ = fz + WallThick / 2f;

        Make(PrimitiveType.Cube, "FrontL",
            new Vector3(-(outerHalf + ow) / 2f, topHeight + BlockHeight / 2f, frontZ),
            frontSide, RockMat(frontSide), cave, true);

        Make(PrimitiveType.Cube, "FrontR",
            new Vector3((outerHalf + ow) / 2f, topHeight + BlockHeight / 2f, frontZ),
            frontSide, RockMat(frontSide), cave, true);

        Vector3 lintel = new Vector3(doorWidth, BlockHeight - doorHeight, WallThick);

        Make(PrimitiveType.Cube, "FrontTop",
            new Vector3(0f, topHeight + doorHeight + (BlockHeight - doorHeight) / 2f, frontZ),
            lintel, RockMat(lintel), cave, true);
    }

    private void CaveRocks()
    {
        float floorY = topHeight + 0.03f;
        float hw = caveHalfWidth;
        float fz = caveFrontZ + WallThick;
        float bz = caveBackZ;
        float ceilY = topHeight + caveHeight;

        Material rockMat = Textured(rockTex, new Color(0.65f, 0.62f, 0.6f), Vector2.one);

        // Boulders sticking out of the inside walls
        for (int i = 0; i < 46; i++)
        {
            float side = (i % 2 == 0) ? -1f : 1f;
            float r = Rand(0.6f, 1.6f);

            Ball("Boulder",
                new Vector3(side * (hw + 0.3f), Rand(floorY - 0.2f, floorY + caveHeight), Rand(fz + 0.5f, bz - 0.5f)),
                new Vector3(r * 2f, r * 1.6f, r * 2f), rockMat, deco);
        }

        for (int i = 0; i < 10; i++)
        {
            float x = Rand(-hw + 1f, hw - 1f);

            if (Mathf.Abs(x) < 5f)
            {
                continue;   // keep the fireplace clear
            }

            float r = Rand(0.6f, 1.4f);

            Ball("Boulder",
                new Vector3(x, Rand(floorY, floorY + caveHeight), bz + 0.3f),
                new Vector3(r * 2f, r * 1.6f, r * 2f), rockMat, deco);
        }

        // Stalactites (hang down) and stalagmites (grow up)
        for (int i = 0; i < 30; i++)
        {
            float r = Rand(0.25f, 0.6f);
            float len = Rand(1f, 3f);

            Cone("Stalactite",
                new Vector3(Rand(-hw + 1f, hw - 1f), ceilY, Rand(fz + 1f, bz - 1f)),
                new Vector3(r * 2f, len, r * 2f), rockMat, deco, true);
        }

        for (int i = 0; i < 16; i++)
        {
            float side = (i % 2 == 0) ? -1f : 1f;
            float r = Rand(0.25f, 0.55f);

            Cone("Stalagmite",
                new Vector3(side * Rand(hw - 3.5f, hw - 0.8f), floorY, Rand(fz + 1f, bz - 2f)),
                new Vector3(r * 2f, Rand(0.8f, 2.2f), r * 2f), rockMat, deco, false);
        }

        // Rocks around the cave mouth, outside
        for (int i = 0; i < 16; i++)
        {
            float side = (i % 2 == 0) ? -1f : 1f;
            float r = Rand(0.8f, 1.3f);

            Ball("MouthRock",
                new Vector3(side * (doorWidth / 2f + Rand(0.8f, 1.6f)), Rand(floorY, floorY + caveHeight), caveFrontZ - 0.3f),
                new Vector3(r * 2f, r * 1.8f, r * 2f), rockMat, outside);
        }
    }

    // ============================================================ cave decorations

    private void CaveLighting()
    {
        float floorY = topHeight + 0.03f;
        float hw = caveHalfWidth;
        float ceilY = topHeight + caveHeight;

        Color warm = new Color(1f, 0.78f, 0.5f);
        Material chain = Mat(new Color(0.15f, 0.15f, 0.15f));

        float[] lampZ = { 116f, 128f, 138f };

        foreach (float lz in lampZ)
        {
            for (int s = 0; s < 2; s++)
            {
                float lx = (s == 0 ? -1f : 1f) * 6f;
                Vector3 lampPos = new Vector3(lx, ceilY - 1.6f, lz);

                Box("Chain", new Vector3(lx, ceilY - 0.8f, lz), new Vector3(0.05f, 1.6f, 0.05f), chain, deco);
                Ball("Lamp", lampPos, Vector3.one * 0.55f, glowWarm, deco);
                AddLight(lampPos, warm, 4f, 22f, false, deco);
            }
        }

        // Wall torches
        float[] torchZ = { 116f, 128f, 138f };

        foreach (float tz in torchZ)
        {
            WallTorch(new Vector3(-(hw - 0.3f), floorY + 3.2f, tz));
            WallTorch(new Vector3(hw - 0.3f, floorY + 3.2f, tz));
        }
    }

    private void WallTorch(Vector3 pos)
    {
        Make(PrimitiveType.Cylinder, "TorchStick", pos, new Vector3(0.18f, 0.55f, 0.18f),
            Mat(new Color(0.3f, 0.18f, 0.1f)), deco, false);

        Flame(pos + Vector3.up * 0.85f, new Vector3(0.45f, 0.75f, 0.45f), glowOrange, deco);
    }

    private void Garland(Vector3 a, Vector3 b, int count, float sag, Transform parent)
    {
        Material green = Mat(new Color(0.05f, 0.3f, 0.12f));

        for (int i = 0; i < count; i++)
        {
            float t = (i + 0.5f) / count;
            Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * sag * 4f * t * (1f - t);
            Ball("Fir", p, Vector3.one * 0.38f, green, parent);

            if (i < count - 1)
            {
                float t2 = (i + 1f) / count;
                Vector3 q = Vector3.Lerp(a, b, t2) + Vector3.down * sag * 4f * t2 * (1f - t2);
                Ball("Bulb", q + Vector3.down * 0.18f, Vector3.one * 0.26f, bulbMats[i % bulbMats.Length], parent);
            }
        }
    }

    private void CaveGarlands()
    {
        float hw = caveHalfWidth;
        float wallY = topHeight + 7.4f;

        // Along both walls
        for (int s = 0; s < 2; s++)
        {
            float wx = (s == 0 ? -1f : 1f) * (hw - 0.4f);

            for (float wz = caveFrontZ + WallThick + 1f; wz < caveBackZ - 3f; wz += 7f)
            {
                Garland(new Vector3(wx, wallY, wz), new Vector3(wx, wallY, wz + 7f), 8, 0.9f, deco);
            }
        }

        // Across the ceiling
        float[] stringZ = { 118f, 128f, 138f };

        foreach (float sz in stringZ)
        {
            Garland(new Vector3(-hw + 0.4f, topHeight + 8.3f, sz),
                    new Vector3(hw - 0.4f, topHeight + 8.3f, sz), 26, 1.6f, deco);
        }
    }

    private void CaveFurniture()
    {
        float floorY = topHeight + 0.03f;
        float hw = caveHalfWidth;
        float bz = caveBackZ;

        // Rug
        Material rugRed = Mat(new Color(0.75f, 0.08f, 0.12f));
        Material rugWhite = Mat(new Color(0.95f, 0.95f, 0.95f));
        Material rugGreen = Mat(new Color(0.1f, 0.5f, 0.2f));

        float rugZ = caveFrontZ + 15f;

        Make(PrimitiveType.Cylinder, "Rug1", new Vector3(0f, floorY + 0.02f, rugZ), new Vector3(12f, 0.02f, 12f), rugRed, deco, false);
        Make(PrimitiveType.Cylinder, "Rug2", new Vector3(0f, floorY + 0.03f, rugZ), new Vector3(10.4f, 0.02f, 10.4f), rugWhite, deco, false);
        Make(PrimitiveType.Cylinder, "Rug3", new Vector3(0f, floorY + 0.04f, rugZ), new Vector3(9f, 0.02f, 9f), rugGreen, deco, false);
        Make(PrimitiveType.Cylinder, "Rug4", new Vector3(0f, floorY + 0.05f, rugZ), new Vector3(2.5f, 0.02f, 2.5f), rugRed, deco, false);

        Fireplace(floorY);

        // Two Christmas trees with presents
        Tree(new Vector3(-8.5f, floorY, bz - 5f), 0.95f);
        Tree(new Vector3(8.5f, floorY, bz - 5f), 0.95f);

        Gift(new Vector3(-7.2f, floorY, bz - 7.6f), new Vector3(1.2f, 0.9f, 1.2f), new Color(0.85f, 0.1f, 0.15f), new Color(1f, 0.9f, 0.3f));
        Gift(new Vector3(-9.6f, floorY, bz - 7.2f), new Vector3(0.9f, 0.7f, 0.9f), new Color(0.2f, 0.4f, 0.9f), new Color(1f, 1f, 1f));
        Gift(new Vector3(-6.3f, floorY, bz - 6.4f), new Vector3(0.7f, 0.6f, 0.7f), new Color(0.2f, 0.7f, 0.3f), new Color(0.9f, 0.1f, 0.1f));
        Gift(new Vector3(7.2f, floorY, bz - 7.6f), new Vector3(1.1f, 1f, 1.1f), new Color(0.6f, 0.2f, 0.8f), new Color(1f, 0.85f, 0.2f));
        Gift(new Vector3(9.6f, floorY, bz - 7.2f), new Vector3(0.9f, 0.7f, 0.9f), new Color(0.9f, 0.5f, 0.1f), new Color(0.2f, 0.5f, 1f));
        Gift(new Vector3(6.3f, floorY, bz - 6.4f), new Vector3(0.7f, 0.6f, 0.7f), new Color(0.85f, 0.1f, 0.15f), new Color(1f, 1f, 1f));

        // Armchair
        Material fabric = Mat(new Color(0.12f, 0.45f, 0.2f));
        float chairZ = caveFrontZ + 18f;

        Box("ChairSeat", new Vector3(hw - 2.7f, floorY + 0.4f, chairZ), new Vector3(2.4f, 0.8f, 2.4f), fabric, deco);
        Box("ChairBack", new Vector3(hw - 1.5f, floorY + 1.3f, chairZ), new Vector3(0.6f, 2.2f, 2.4f), fabric, deco);
        Box("ChairArmA", new Vector3(hw - 2.7f, floorY + 0.7f, chairZ - 1.05f), new Vector3(2.4f, 1.2f, 0.5f), fabric, deco);
        Box("ChairArmB", new Vector3(hw - 2.7f, floorY + 0.7f, chairZ + 1.05f), new Vector3(2.4f, 1.2f, 0.5f), fabric, deco);

        // Sack of stolen toys
        Material sack = Mat(new Color(0.45f, 0.32f, 0.18f));

        Ball("Sack", new Vector3(-(hw - 2.7f), floorY + 1.1f, chairZ), new Vector3(2.6f, 2.4f, 2.6f), sack, deco);
        Make(PrimitiveType.Cylinder, "SackNeck", new Vector3(-(hw - 2.7f), floorY + 2.4f, chairZ), new Vector3(0.8f, 0.3f, 0.8f), sack, deco, false);
        Make(PrimitiveType.Cylinder, "SackTie", new Vector3(-(hw - 2.7f), floorY + 2.2f, chairZ), new Vector3(0.95f, 0.08f, 0.95f), Mat(new Color(0.8f, 0.1f, 0.1f)), deco, false);

        // Welcome mat just inside the door
        Box("DoorMat", new Vector3(0f, floorY + 0.02f, caveFrontZ + WallThick + 1.2f), new Vector3(4f, 0.03f, 1.8f), rugRed, deco);
    }

    private void Fireplace(float floorY)
    {
        float bz = caveBackZ;
        float zc = bz - 0.8f;

        Material stone = Textured(rockTex, new Color(0.6f, 0.55f, 0.5f), new Vector2(1.5f, 1.5f));
        Material wood = Mat(new Color(0.35f, 0.2f, 0.1f));
        Material dark = Mat(new Color(0.04f, 0.03f, 0.03f));
        Material red = Mat(new Color(0.85f, 0.1f, 0.15f));
        Material green = Mat(new Color(0.1f, 0.55f, 0.2f));
        Material white = Mat(Color.white);

        Box("HearthL", new Vector3(-3f, floorY + 2f, zc), new Vector3(1.4f, 4f, 1.6f), stone, deco);
        Box("HearthR", new Vector3(3f, floorY + 2f, zc), new Vector3(1.4f, 4f, 1.6f), stone, deco);
        Box("Mantel", new Vector3(0f, floorY + 4.2f, zc), new Vector3(8.2f, 0.6f, 2f), wood, deco);
        Box("Chimney", new Vector3(0f, floorY + 6.75f, zc), new Vector3(5.5f, 4.5f, 1.6f), stone, deco);
        Box("FireBack", new Vector3(0f, floorY + 1.8f, bz - 0.2f), new Vector3(4.6f, 3.6f, 0.4f), dark, deco);

        // Logs
        GameObject log1 = Make(PrimitiveType.Cylinder, "Log1", new Vector3(0f, floorY + 0.3f, bz - 1.1f), new Vector3(0.5f, 1.5f, 0.5f), wood, deco, false);
        log1.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        GameObject log2 = Make(PrimitiveType.Cylinder, "Log2", new Vector3(0f, floorY + 0.8f, bz - 1.1f), new Vector3(0.45f, 1.3f, 0.45f), wood, deco, false);
        log2.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        // Fire
        float[] fx = { -1.2f, -0.4f, 0.4f, 1.2f };

        for (int i = 0; i < fx.Length; i++)
        {
            Flame(new Vector3(fx[i], floorY + 1.1f, bz - 1.2f), new Vector3(0.7f, 1.3f, 0.7f),
                (i % 2 == 0) ? glowOrange : glowYellow, deco);
        }

        AddLight(new Vector3(0f, floorY + 2f, bz - 3f), new Color(1f, 0.5f, 0.2f), 7f, 20f, true, deco);

        // Stockings
        float[] sx = { -3f, -1.5f, 0f, 1.5f, 3f };

        for (int i = 0; i < sx.Length; i++)
        {
            Box("Stocking", new Vector3(sx[i], floorY + 3.4f, bz - 1.95f), new Vector3(0.5f, 1f, 0.25f), (i % 2 == 0) ? red : green, deco);
            Box("Cuff", new Vector3(sx[i], floorY + 3.9f, bz - 1.95f), new Vector3(0.62f, 0.25f, 0.3f), white, deco);
        }
    }

    private void Tree(Vector3 basePos, float s)
    {
        Material trunk = Mat(new Color(0.3f, 0.18f, 0.1f));
        Material green = Mat(new Color(0.06f, 0.4f, 0.15f));

        Make(PrimitiveType.Cylinder, "Trunk", basePos + Vector3.up * 0.6f * s,
            new Vector3(0.7f * s, 0.6f * s, 0.7f * s), trunk, deco, false);

        float[] tierY = { 0.9f, 2.7f, 4.3f, 5.7f };
        float[] tierR = { 2.6f, 2.1f, 1.6f, 1.1f };
        float[] tierH = { 3.0f, 2.8f, 2.4f, 2.0f };

        for (int i = 0; i < 4; i++)
        {
            Cone("Tier", basePos + Vector3.up * tierY[i] * s,
                new Vector3(tierR[i] * 2f * s, tierH[i] * s, tierR[i] * 2f * s), green, deco, false);
        }

        // Ornaments
        for (int i = 0; i < 22; i++)
        {
            int t = rng.Next(0, 4);
            float h = Rand(0.15f, 0.7f);
            float ang = Rand(0f, 6.28f);
            float rad = tierR[t] * (1f - h) * s * 0.98f;

            Vector3 p = basePos + new Vector3(Mathf.Cos(ang) * rad, (tierY[t] + h * tierH[t]) * s, Mathf.Sin(ang) * rad);
            Ball("Ornament", p, Vector3.one * 0.32f * s, bulbMats[i % bulbMats.Length], deco);
        }

        // Star
        Vector3 starPos = basePos + Vector3.up * 7.9f * s;

        Box("StarA", starPos, new Vector3(0.9f * s, 0.9f * s, 0.2f * s), glowYellow, deco);

        GameObject starB = Box("StarB", starPos, new Vector3(0.9f * s, 0.9f * s, 0.2f * s), glowYellow, deco);
        starB.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        AddLight(basePos + Vector3.up * 4f * s, new Color(1f, 0.9f, 0.6f), 2.5f, 10f, false, deco);
    }

    private void Gift(Vector3 basePos, Vector3 size, Color boxColor, Color ribbonColor)
    {
        Material box = Mat(boxColor);
        Material rib = Mat(ribbonColor);
        Vector3 c = basePos + Vector3.up * size.y / 2f;

        Box("Gift", c, size, box, deco);
        Box("RibbonA", c, new Vector3(size.x * 0.18f, size.y + 0.02f, size.z + 0.02f), rib, deco);
        Box("RibbonB", c, new Vector3(size.x + 0.02f, size.y + 0.02f, size.z * 0.18f), rib, deco);
        Ball("Bow", basePos + Vector3.up * (size.y + 0.1f), new Vector3(size.x * 0.3f, size.y * 0.25f, size.z * 0.3f), rib, deco);
    }

    // ============================================================ outside decorations

    private void BuildOutside()
    {
        float floorY = topHeight + 0.03f;
        float fz = caveFrontZ;
        float ow = doorWidth / 2f;
        float doorTop = topHeight + doorHeight;

        // Sign
        float signY = doorTop + 3f;

        Box("SignBoard", new Vector3(0f, signY, fz - 0.2f), new Vector3(8f, 1.5f, 0.3f),
            Mat(new Color(0.35f, 0.2f, 0.1f)), outside);

        GameObject textObj = new GameObject("SignText");
        textObj.transform.SetParent(outside, false);
        textObj.transform.localPosition = new Vector3(0f, signY, fz - 0.42f);

        TextMeshPro tmp = textObj.AddComponent<TextMeshPro>();
        tmp.text = "GRINCH'S CAVE";
        tmp.fontSize = 8f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(1f, 0.9f, 0.4f);
        tmp.rectTransform.sizeDelta = new Vector2(10f, 2f);

        // Wreath
        Vector3 wc = new Vector3(0f, doorTop + 1f, fz - 0.2f);
        Material wreathGreen = Mat(new Color(0.05f, 0.4f, 0.12f));

        for (int i = 0; i < 18; i++)
        {
            float a = i * Mathf.PI * 2f / 18f;
            Ball("WreathLeaf", wc + new Vector3(Mathf.Cos(a) * 0.85f, Mathf.Sin(a) * 0.85f, 0f), Vector3.one * 0.38f, wreathGreen, outside);
        }

        Box("BowA", wc + new Vector3(-0.25f, -0.85f, -0.1f), new Vector3(0.5f, 0.3f, 0.15f), Mat(new Color(0.9f, 0.1f, 0.15f)), outside);
        Box("BowB", wc + new Vector3(0.25f, -0.85f, -0.1f), new Vector3(0.5f, 0.3f, 0.15f), Mat(new Color(0.9f, 0.1f, 0.15f)), outside);

        // Icicles hanging over the door
        Material ice = Mat(new Color(0.8f, 0.92f, 1f));

        for (int i = 0; i < 14; i++)
        {
            float ix = Mathf.Lerp(-ow, ow, i / 13f);
            Cone("Icicle", new Vector3(ix, doorTop, fz - 0.3f), new Vector3(0.25f, Rand(0.5f, 1.3f), 0.25f), ice, outside, true);
        }

        // Lights around the doorway
        float lx = ow + 0.3f;
        Garland(new Vector3(-lx, floorY + 0.2f, fz - 0.25f), new Vector3(-lx, doorTop + 0.3f, fz - 0.25f), 12, 0f, outside);
        Garland(new Vector3(-lx, doorTop + 0.3f, fz - 0.25f), new Vector3(lx, doorTop + 0.3f, fz - 0.25f), 12, 0f, outside);
        Garland(new Vector3(lx, doorTop + 0.3f, fz - 0.25f), new Vector3(lx, floorY + 0.2f, fz - 0.25f), 12, 0f, outside);

        // Candy canes and torches
        CandyCane(new Vector3(-ow - 1.8f, floorY, fz - 0.8f));
        CandyCane(new Vector3(ow + 1.8f, floorY, fz - 0.8f));

        PostTorch(new Vector3(-ow - 4.5f, floorY, fz - 2f), 3f);
        PostTorch(new Vector3(ow + 4.5f, floorY, fz - 2f), 3f);

        // Welcome mat
        Box("OutsideMat", new Vector3(0f, floorY + 0.02f, fz - 1.6f), new Vector3(4f, 0.03f, 2f), Mat(new Color(0.75f, 0.08f, 0.12f)), outside);

        // Snow piles
        Material snow = Mat(new Color(0.95f, 0.97f, 1f));
        float[] px = { -11f, -9f, 9.5f, 11.5f, -6f, 7f };
        float[] pz = { fz - 3f, fz - 8f, fz - 4f, fz - 9f, fz - 12f, fz - 14f };

        for (int i = 0; i < px.Length; i++)
        {
            float r = Rand(1.4f, 2.4f);
            Ball("SnowPile", new Vector3(px[i], floorY, pz[i]), new Vector3(r * 2f, r * 0.8f, r * 2f), snow, outside);
        }
    }

    private void CandyCane(Vector3 basePos)
    {
        Material red = Mat(new Color(0.9f, 0.1f, 0.15f));
        Material white = Mat(Color.white);

        for (int i = 0; i < 8; i++)
        {
            Make(PrimitiveType.Cylinder, "Cane", basePos + Vector3.up * (0.3f + i * 0.6f),
                new Vector3(0.28f, 0.3f, 0.28f), (i % 2 == 0) ? red : white, outside, false);
        }

        GameObject hook = Make(PrimitiveType.Cylinder, "CaneHook", basePos + new Vector3(0.3f, 4.95f, 0f),
            new Vector3(0.28f, 0.35f, 0.28f), red, outside, false);
        hook.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        Make(PrimitiveType.Cylinder, "CaneTip", basePos + new Vector3(0.6f, 4.6f, 0f),
            new Vector3(0.28f, 0.3f, 0.28f), white, outside, false);
    }

    private void PostTorch(Vector3 basePos, float height)
    {
        Make(PrimitiveType.Cylinder, "PostStick", basePos + Vector3.up * height / 2f,
            new Vector3(0.22f, height / 2f, 0.22f), Mat(new Color(0.3f, 0.18f, 0.1f)), outside, false);

        Flame(basePos + Vector3.up * (height + 0.4f), new Vector3(0.6f, 1f, 0.6f), glowOrange, outside);

        AddLight(basePos + Vector3.up * (height + 0.6f), new Color(1f, 0.6f, 0.25f), 3f, 14f, true, outside);
    }
}