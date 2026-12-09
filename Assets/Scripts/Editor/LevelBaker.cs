using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

// LEVEL BAKER (editor only): turns a code-built area into a real prefab that
// artists can open, edit and swap models into.
//
//   1. Press Play and wait a few seconds for the level to finish building.
//   2. Tools > Level > Save Generated Area > (pick the area).
//   3. The prefab is saved to Assets/LevelArt/<Area>/ with its meshes,
//      materials and textures, and you can put it straight into its
//      Asset Library slot.
//   4. Stop Play, open the prefab, and replace pieces with your own models.
//
// The mountain also gets Level Markers for the spawns, doors, Grinch and sled
// road points, so moving those markers moves the real gameplay objects.

public static class LevelBaker
{
    private const string ArtFolder = "Assets/LevelArt";
    private const string LibraryPath = "Assets/Resources/AssetLibrary.asset";

    private static readonly string[] MountainObjects =
    {
        "InsideSpawn", "OutsideSpawn", "EntranceDoor", "ExitDoor", "Grinch",
        "UpPoint1", "UpPoint2", "UpPoint3", "UpPoint4"
    };

    [MenuItem("Tools/Level/Save Generated Area/Whoville")]
    private static void BakeWhoville() { Bake("Whoville_Generated", "Area.Whoville", "Whoville", false); }

    [MenuItem("Tools/Level/Save Generated Area/Mountain and Cave")]
    private static void BakeMountain() { Bake("MountainGenerated", "Area.Mountain", "Mountain", true); }

    [MenuItem("Tools/Level/Save Generated Area/Outer World")]
    private static void BakeWorld() { Bake("InfiniteWorld_Generated", "Area.World", "World", false); }

    [MenuItem("Tools/Level/Save Generated Area/Spawn Area")]
    private static void BakeSpawn() { Bake("SpawnDecor_Generated", "Area.SpawnArea", "SpawnArea", false); }

    [MenuItem("Tools/Level/Open Asset Library")]
    private static void OpenLibrary()
    {
        Selection.activeObject = GetOrCreateLibrary();
        EditorGUIUtility.PingObject(Selection.activeObject);
    }

    // ------------------------------------------------------------ bake

    private static void Bake(string rootName, string slotKey, string folderName, bool addMountainMarkers)
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Save Generated Area",
                "Press Play first and wait for the level to build, then try again.", "OK");
            return;
        }

        GameObject root = GameObject.Find(rootName);

        if (root == null)
        {
            EditorUtility.DisplayDialog("Save Generated Area",
                "Couldn't find \"" + rootName + "\" in the scene.\n\n" +
                "Wait a few seconds after pressing Play, and make sure that area's builder is turned on " +
                "and its Asset Library slot is empty.", "OK");
            return;
        }

        string folder = MakeFolder(ArtFolder + "/" + folderName);
        string meshFolder = MakeFolder(folder + "/Meshes");
        string matFolder = MakeFolder(folder + "/Materials");
        string texFolder = MakeFolder(folder + "/Textures");

        // Copy it while switched off, so no scripts on the copy wake up
        bool wasActive = root.activeSelf;
        root.SetActive(false);
        GameObject copy = Object.Instantiate(root, root.transform.position, root.transform.rotation);
        root.SetActive(wasActive);
        copy.name = folderName;

        if (addMountainMarkers)
        {
            AddMoveMarkers(copy.transform);
        }

        var saved = new Dictionary<Object, Object>();
        int counter = 0;

        try
        {
            AssetDatabase.StartAssetEditing();

            foreach (Renderer r in copy.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;

                for (int i = 0; i < mats.Length; i++)
                {
                    mats[i] = SaveMaterial(mats[i], matFolder, texFolder, saved, ref counter);
                }

                r.sharedMaterials = mats;
            }

            foreach (MeshFilter mf in copy.GetComponentsInChildren<MeshFilter>(true))
            {
                // TextMeshPro rebuilds its own mesh
                if (mf.GetComponent<TMP_Text>() != null)
                {
                    continue;
                }

                mf.sharedMesh = SaveMesh(mf.sharedMesh, meshFolder, saved, ref counter);
            }

            foreach (MeshCollider mc in copy.GetComponentsInChildren<MeshCollider>(true))
            {
                mc.sharedMesh = SaveMesh(mc.sharedMesh, meshFolder, saved, ref counter);
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        string prefabPath = folder + "/" + folderName + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(copy, prefabPath);
        Object.DestroyImmediate(copy);

        // The copy was saved switched off; switch the prefab on
        GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
        contents.SetActive(true);
        PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
        PrefabUtility.UnloadPrefabContents(contents);

        // One small prefab per house/group keeps editing fast
        SplitIntoParts(prefabPath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        EditorGUIUtility.PingObject(prefab);

        bool useNow = EditorUtility.DisplayDialog("Saved " + folderName,
            "Saved to " + prefabPath + "\n\nPut it in the Asset Library slot \"" + slotKey + "\" now?\n" +
            "(The game will then use this prefab instead of building the area with code.)",
            "Yes, use it", "Not yet");

        if (useNow)
        {
            SetSlot(slotKey, prefab);
        }

        Debug.Log("LevelBaker: saved " + rootName + " to " + prefabPath +
                  (useNow ? " and put it in slot " + slotKey + "." : "."));
    }

    // ------------------------------------------------------------ split into parts

    // A saved area is thousands of objects in one file, so every change in
    // Prefab Mode re-saves all of it (slow). This turns each top-level piece
    // (each house, the plaza, the pines, the terrain...) into its own small
    // prefab in a "Parts" folder. The area prefab just places those parts.
    //   - Edit ONE house: open its prefab in Parts (fast to save).
    //   - Move houses around: open the area prefab (now small, also fast).
    // It also means two students can work on different houses without git conflicts.

    [MenuItem("Tools/Level/Split Selected Area Prefab Into Parts")]
    private static void SplitSelected()
    {
        string path = AssetDatabase.GetAssetPath(Selection.activeObject);

        if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab"))
        {
            EditorUtility.DisplayDialog("Split Into Parts",
                "Click the area prefab in the Project window first (e.g. Assets/LevelArt/Whoville/Whoville).", "OK");
            return;
        }

        int made = SplitIntoParts(path);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Split Into Parts",
            made > 0 ? "Made " + made + " part prefabs in the Parts folder next to it."
                     : "Nothing to split: its pieces are already separate prefabs.", "OK");
    }

    [MenuItem("Tools/Level/Split Selected Area Prefab Into Parts", true)]
    private static bool SplitSelectedValid()
    {
        return !Application.isPlaying && Selection.activeObject is GameObject
            && AssetDatabase.GetAssetPath(Selection.activeObject).EndsWith(".prefab");
    }

    private static int SplitIntoParts(string prefabPath)
    {
        string partsFolder = MakeFolder(Path.GetDirectoryName(prefabPath).Replace('\\', '/') + "/Parts");
        GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
        int made = 0;

        try
        {
            var pieces = new List<Transform>();

            foreach (Transform c in contents.transform)
            {
                pieces.Add(c);
            }

            foreach (Transform c in pieces)
            {
                bool alreadyPrefab = PrefabUtility.IsPartOfPrefabInstance(c.gameObject);
                bool tiny = c.GetComponentsInChildren<Transform>(true).Length < 3;

                // Leave markers loose so they're easy to find and move
                if (alreadyPrefab || tiny || c.name == "GameplayMarkers")
                {
                    continue;
                }

                // e.g. Parts/House_Luke.prefab (never overwrites an existing part)
                string clean = c.name;

                foreach (char bad in Path.GetInvalidFileNameChars())
                {
                    clean = clean.Replace(bad, '_');
                }

                string partPath = AssetDatabase.GenerateUniqueAssetPath(partsFolder + "/" + clean + ".prefab");
                PrefabUtility.SaveAsPrefabAssetAndConnect(c.gameObject, partPath, InteractionMode.AutomatedAction);
                made++;
            }

            if (made > 0)
            {
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        return made;
    }

    // Markers that put the scene's gameplay objects back where the mountain placed them
    private static void AddMoveMarkers(Transform copy)
    {
        Transform group = new GameObject("GameplayMarkers").transform;
        group.SetParent(copy, false);

        foreach (string objName in MountainObjects)
        {
            GameObject live = GameObject.Find(objName);

            if (live == null)
            {
                continue;
            }

            Transform m = new GameObject("Marker_" + objName).transform;
            m.SetParent(group, true);
            m.SetPositionAndRotation(live.transform.position, live.transform.rotation);

            LevelMarker lm = m.gameObject.AddComponent<LevelMarker>();
            lm.role = LevelMarker.Role.MoveSceneObject;
            lm.targetName = objName;
            lm.copyRotation = true;

            if (objName.EndsWith("Door"))
            {
                lm.setScale = live.transform.localScale;
            }
        }
    }

    // ------------------------------------------------------------ saving assets

    private static Material SaveMaterial(Material m, string matFolder, string texFolder,
        Dictionary<Object, Object> saved, ref int counter)
    {
        if (m == null || EditorUtility.IsPersistent(m))
        {
            return m;
        }

        if (saved.TryGetValue(m, out Object done))
        {
            return (Material)done;
        }

        Material copy = new Material(m);

        foreach (int id in m.GetTexturePropertyNameIDs())
        {
            Texture t = m.GetTexture(id);

            if (t == null || EditorUtility.IsPersistent(t))
            {
                continue;
            }

            if (!saved.TryGetValue(t, out Object savedTex))
            {
                Texture tCopy = Object.Instantiate(t);
                AssetDatabase.CreateAsset(tCopy, Unique(texFolder, t.name, "asset", ref counter));
                saved[t] = tCopy;
                savedTex = tCopy;
            }

            copy.SetTexture(id, (Texture)savedTex);
        }

        AssetDatabase.CreateAsset(copy, Unique(matFolder, m.name, "mat", ref counter));
        saved[m] = copy;
        return copy;
    }

    private static Mesh SaveMesh(Mesh mesh, string meshFolder, Dictionary<Object, Object> saved, ref int counter)
    {
        if (mesh == null || EditorUtility.IsPersistent(mesh))
        {
            return mesh;
        }

        if (saved.TryGetValue(mesh, out Object done))
        {
            return (Mesh)done;
        }

        Mesh copy = Object.Instantiate(mesh);
        AssetDatabase.CreateAsset(copy, Unique(meshFolder, mesh.name, "asset", ref counter));
        saved[mesh] = copy;
        return copy;
    }

    // ------------------------------------------------------------ helpers

    private static string Unique(string folder, string baseName, string ext, ref int counter)
    {
        string clean = string.IsNullOrEmpty(baseName) ? "Part" : baseName.Replace(" (Instance)", "");

        foreach (char c in Path.GetInvalidFileNameChars())
        {
            clean = clean.Replace(c, '_');
        }

        counter++;
        return folder + "/" + clean + "_" + counter + "." + ext;
    }

    private static string MakeFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return path;
        }

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        MakeFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        return path;
    }

    private static AssetLibrary GetOrCreateLibrary()
    {
        AssetLibrary lib = AssetDatabase.LoadAssetAtPath<AssetLibrary>(LibraryPath);

        if (lib == null)
        {
            MakeFolder("Assets/Resources");
            lib = ScriptableObject.CreateInstance<AssetLibrary>();
            AssetDatabase.CreateAsset(lib, LibraryPath);
            AssetDatabase.SaveAssets();
        }

        return lib;
    }

    private static void SetSlot(string key, GameObject prefab)
    {
        AssetLibrary lib = GetOrCreateLibrary();
        Undo.RecordObject(lib, "Set Asset Library slot");

        AssetLibrary.Slot slot = lib.slots.Find(s => s != null && s.key == key);

        if (slot == null)
        {
            slot = new AssetLibrary.Slot { key = key };
            lib.slots.Add(slot);
        }

        slot.prefabs = new[] { prefab };
        slot.scale = 1f;
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
    }
}
