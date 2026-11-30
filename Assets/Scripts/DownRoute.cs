using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DownRoute : MonoBehaviour
{
    public bool endAtStart = true;

    [Header("Drive on to Whoville")]
    public bool driveToWhos = true;
    public string platformName = "Whoville";
    public float insetFromEdge = 8f;   // how far onto the platform the sled stops

    private SledController sled;
    private Vector3 startPos;
    private bool recorded = false;
    private GameManager.GameStage lastStage;
    private Transform holder;

    private IEnumerator Start()
    {
        yield return null;
        yield return null;

        sled = FindAnyObjectByType<SledController>();

        if (sled != null)
        {
            startPos = sled.transform.position;
            recorded = true;
            Build();
        }
    }

    private void Update()
    {
        if (sled == null || GameManager.Instance == null)
        {
            return;
        }

        GameManager.GameStage s = GameManager.Instance.currentStage;

        if (s != lastStage)
        {
            lastStage = s;

            if (s == GameManager.GameStage.LeavingHouse)
            {
                Build();
            }
        }
    }

    private bool FindWhoville(out Vector3 center, out float radius)
    {
        center = Vector3.zero;
        radius = 0f;

        GameObject[] all = FindObjectsByType<GameObject>(FindObjectsInactive.Include);

        foreach (GameObject g in all)
        {
            if (g.name.ToLower() != platformName.ToLower())
            {
                continue;
            }

            Collider col = g.GetComponent<Collider>();
            Renderer rend = g.GetComponent<Renderer>();

            Bounds b;
            if (col != null) b = col.bounds;
            else if (rend != null) b = rend.bounds;
            else continue;

            center = b.center;
            radius = Mathf.Min(b.extents.x, b.extents.z);
            return true;
        }

        // Fall back to the sleeping Whos
        SleepingWho[] sleepers = FindObjectsByType<SleepingWho>();

        if (sleepers.Length > 0)
        {
            Vector3 c = Vector3.zero;
            foreach (SleepingWho w in sleepers) c += w.transform.position;
            center = c / sleepers.Length;
            radius = 40f;
            return true;
        }

        return false;
    }

    private void Build()
    {
        Transform[] up = sled.mountainUpWaypoints;

        if (up == null || up.Length == 0)
        {
            Debug.LogWarning("DownRoute: the sled has no up waypoints to copy.");
            return;
        }

        List<Vector3> pts = new List<Vector3>();

        for (int i = up.Length - 2; i >= 0; i--)
        {
            if (up[i] != null)
            {
                pts.Add(up[i].position);
            }
        }

        if (endAtStart && recorded)
        {
            pts.Add(startPos);
        }

        if (driveToWhos && pts.Count > 0)
        {
            Vector3 c;
            float radius;

            if (FindWhoville(out c, out radius))
            {
                Vector3 last = pts[pts.Count - 1];
                Vector3 away = last - c;
                away.y = 0f;

                float stopDist = Mathf.Max(4f, radius - insetFromEdge);

                if (away.magnitude > stopDist + 4f)
                {
                    Vector3 stop = c + away.normalized * stopDist;
                    stop.y = last.y;
                    pts.Add(stop);

                    Debug.Log("DownRoute: the ride ends at Whoville, at " + stop);
                }
            }
            else
            {
                Debug.Log("DownRoute: Whoville not found, ending at the start.");
            }
        }

        if (pts.Count == 0)
        {
            return;
        }

        if (holder != null)
        {
            Destroy(holder.gameObject);
        }

        holder = new GameObject("DownRoute_Points").transform;

        Transform[] arr = new Transform[pts.Count];

        for (int i = 0; i < pts.Count; i++)
        {
            GameObject g = new GameObject("DownPoint" + (i + 1));
            g.transform.SetParent(holder, false);
            g.transform.position = pts[i];
            arr[i] = g.transform;
        }

        sled.mountainDownWaypoints = arr;

        Debug.Log("DownRoute: built " + arr.Length + " points for the ride down.");
    }
}