using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WhovilleRescue : MonoBehaviour
{
    [Tooltip("Hidden objects whose names contain these words get turned back on")]
    public string[] namesToRescue = { "Whoville" };

    private IEnumerator Start()
    {
        // Wait until the mountain builder has finished
        for (int i = 0; i < 4; i++)
        {
            yield return null;
        }

        GameObject[] all = Resources.FindObjectsOfTypeAll<GameObject>();

        List<string> hiddenRoots = new List<string>();
        List<GameObject> toRescue = new List<GameObject>();
        int foundAny = 0;

        foreach (GameObject go in all)
        {
            // Only objects in the open scene (not prefabs or assets)
            if (!go.scene.IsValid() || !go.scene.isLoaded || go.hideFlags != HideFlags.None)
            {
                continue;
            }

            bool matches = Matches(go.name);

            if (matches)
            {
                foundAny++;
            }

            if (!go.activeInHierarchy)
            {
                if (!go.activeSelf &&
                    (go.transform.parent == null || go.transform.parent.gameObject.activeInHierarchy))
                {
                    hiddenRoots.Add(PathOf(go.transform));
                }

                if (matches && !AncestorMatches(go.transform))
                {
                    toRescue.Add(go);
                }
            }
        }

        foreach (GameObject go in toRescue)
        {
            go.transform.SetParent(null, true);
            go.SetActive(true);
            Debug.Log("WhovilleRescue: turned back on " + go.name + " at " + go.transform.position);
        }

        Debug.Log("WhovilleRescue: objects matching the names (on or off): " + foundAny +
                  ", rescued: " + toRescue.Count);

        if (foundAny == 0)
        {
            Debug.LogWarning("WhovilleRescue: there is NO object with that name in the scene at all. " +
                             "It was probably deleted.");
        }

        Debug.Log("WhovilleRescue: hidden objects in the scene:\n" +
                  (hiddenRoots.Count == 0 ? "(none)" : string.Join("\n", hiddenRoots)));
    }

    private bool Matches(string n)
    {
        foreach (string s in namesToRescue)
        {
            if (!string.IsNullOrEmpty(s) && n.ToLower().Contains(s.ToLower()))
            {
                return true;
            }
        }

        return false;
    }

    private bool AncestorMatches(Transform t)
    {
        Transform p = t.parent;

        while (p != null)
        {
            if (Matches(p.name))
            {
                return true;
            }

            p = p.parent;
        }

        return false;
    }

    private string PathOf(Transform t)
    {
        string path = t.name;

        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }

        return path;
    }
}