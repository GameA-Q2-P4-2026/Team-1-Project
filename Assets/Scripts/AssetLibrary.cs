using System.Collections.Generic;
using UnityEngine;

// ASSET LIBRARY: lets artists swap real models in for the code-built ones.
//
// How artists use it (no coding):
//   1. Make a prefab of your model (drag it from the Hierarchy into a folder).
//      - Put the pivot at the BOTTOM CENTER of the model, facing +Z (blue arrow).
//   2. Open Assets/Resources/AssetLibrary (right-click > Create > Game > Asset Library
//      if it doesn't exist yet; it MUST be in a folder called "Resources").
//   3. Add a slot: type the slot key (see list below) and drag in your prefab.
//      Add several prefabs to one slot and the builder picks between them.
//   4. Press Play. Empty slot = the old code-built version is used.
//
// Slot keys the builders ask for:
//
//   ONE OBJECT (the builder still decides where it goes)
//   House             any Whoville house (outside only; inside + Who stay)
//   House_<Name>      one person's house, e.g. House_Luke (wins over "House")
//   Snowman, Santa
//
//   WHOLE AREAS (your prefab replaces everything that builder makes, and stays
//   exactly where you built it - build it in the scene in the right spot)
//   Area.Whoville     the whole town: houses, plaza, fence, arch
//   Area.Mountain     the climb, pines, the Grinch's cave and its decorations
//   Area.World        the far-away ground, hills, forest and sky dome
//   Area.SpawnArea    trees, lamp posts, snowman, gifts, campfire at the start
//
// Area prefabs need Level Markers (see LevelMarker.cs) for the parts the game
// uses: walkable ground, sleeping Whos, and spawn points / doors.
// Tip: Tools > Level > Save Generated Area As Prefab (in Play mode) gives you
// the current code-built area as a prefab to start editing from.

[CreateAssetMenu(fileName = "AssetLibrary", menuName = "Game/Asset Library")]
public class AssetLibrary : ScriptableObject
{
    [System.Serializable]
    public class Slot
    {
        public string key;
        public GameObject[] prefabs;
        [Tooltip("Extra size multiplier if the model comes in too big or too small.")]
        public float scale = 1f;
        [Tooltip("Turn on if the model is facing the wrong way.")]
        public float yRotation = 0f;
        [Tooltip("Keep the prefab's own colliders. Off = the builder's invisible collider is used.")]
        public bool keepColliders = true;
    }

    public List<Slot> slots = new List<Slot>();

    // ---------------------------------------------------------- static access

    private static AssetLibrary instance;
    private static bool looked;

    // Look again each time Play is pressed (in case the library was just made)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLookup()
    {
        instance = null;
        looked = false;
    }

    public static AssetLibrary Instance
    {
        get
        {
            if (!looked)
            {
                instance = Resources.Load<AssetLibrary>("AssetLibrary");
                looked = true;
            }

            return instance;
        }
    }

    // True if an artist has filled this slot.
    public static bool Has(string key)
    {
        return Find(key) != null;
    }

    // Spawns the artist's prefab if the slot is filled.
    // Returns null when empty, so the builder falls back to the code-built model:
    //
    //   if (AssetLibrary.TrySpawn("Snowman", parent, pos, rot, size) != null) return;
    //
    public static GameObject TrySpawn(string key, Transform parent, Vector3 worldPos,
        Quaternion worldRot, float size = 1f, int variant = -1)
    {
        Slot s = Find(key);

        if (s == null)
        {
            return null;
        }

        int i = variant >= 0 ? variant % s.prefabs.Length : Random.Range(0, s.prefabs.Length);
        GameObject prefab = s.prefabs[i];

        if (prefab == null)
        {
            return null;
        }

        GameObject go = Instantiate(prefab, worldPos, worldRot * Quaternion.Euler(0f, s.yRotation, 0f), parent);
        go.name = key + "_" + prefab.name;
        go.transform.localScale = Vector3.Scale(prefab.transform.localScale, Vector3.one * size * s.scale);

        if (!s.keepColliders)
        {
            foreach (Collider c in go.GetComponentsInChildren<Collider>())
            {
                Destroy(c);
            }
        }

        return go;
    }

    // Spawns a WHOLE AREA (a town, a mountain, the outer world) exactly where
    // the artist built it: the prefab keeps its own position and rotation.
    // Returns null when the slot is empty, so the builder builds as normal.
    public static GameObject TrySpawnArea(string key)
    {
        Slot s = Find(key);

        if (s == null || s.prefabs[0] == null)
        {
            return null;
        }

        GameObject prefab = s.prefabs[0];
        GameObject go = Instantiate(prefab, prefab.transform.position, prefab.transform.rotation);
        go.name = key + "_" + prefab.name;
        go.transform.localScale = prefab.transform.localScale * s.scale;

        Debug.Log("AssetLibrary: using hand-made " + key + " (" + prefab.name + ") instead of the code-built one.");
        return go;
    }

    private static Slot Find(string key)
    {
        AssetLibrary lib = Instance;

        if (lib == null || string.IsNullOrEmpty(key))
        {
            return null;
        }

        foreach (Slot s in lib.slots)
        {
            if (s != null && s.key == key && s.prefabs != null && s.prefabs.Length > 0)
            {
                return s;
            }
        }

        return null;
    }
}
