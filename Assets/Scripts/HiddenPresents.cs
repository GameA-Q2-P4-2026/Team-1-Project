using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HiddenPresents : MonoBehaviour
{
    [Header("Search area (inside the Grinch's cave)")]
    public Vector2 xRange = new Vector2(-10f, 10f);
    public Vector2 zRange = new Vector2(111f, 139f);
    public float floorY = 20.8f;
    public int hideCount = 10;
    public float spotSpacing = 4f;

    [Header("Hints")]
    public bool jingleHint = true;
    public float hearDistance = 16f;
    public bool sparkleLights = true;

    private List<PresentController> hidden = new List<PresentController>();
    private List<Light> lights = new List<Light>();

    private bool revealed = false;
    private Transform santa;
    private AudioSource audioSource;
    private AudioClip chime;
    private float chimeTimer = 0f;

    private IEnumerator Start()
    {
        // Wait so the mountain and cave are built first
        yield return null;
        yield return null;

        SetupAudio();
        Hide();
    }

    // ------------------------------------------------------------ Hiding

    private void Hide()
    {
        PresentController[] all = FindObjectsByType<PresentController>(FindObjectsInactive.Include);

        foreach (PresentController pc in all)
        {
            if (pc.source == PresentController.Source.GrinchPile)
            {
                hidden.Add(pc);
            }
        }

        if (hidden.Count == 0)
        {
            Debug.LogWarning("HiddenPresents: no Grinch-pile presents found in the scene.");
            return;
        }

        // Make exactly 'hideCount' presents
        while (hidden.Count < hideCount)
        {
            GameObject clone = Instantiate(hidden[0].gameObject);
            hidden.Add(clone.GetComponent<PresentController>());
        }

        while (hidden.Count > hideCount)
        {
            PresentController extra = hidden[hidden.Count - 1];
            hidden.RemoveAt(hidden.Count - 1);
            extra.gameObject.SetActive(false);
        }

        List<Vector3> spots = PickSpots(hidden.Count);

        for (int i = 0; i < hidden.Count; i++)
        {
            PresentController pc = hidden[i];

            float half = 0.4f;
            Renderer r = pc.GetComponentInChildren<Renderer>();

            if (r != null)
            {
                half = r.bounds.extents.y;
            }

            pc.gameObject.SetActive(true);
            pc.transform.position = spots[i] + Vector3.up * (half + 0.02f);
            pc.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            pc.gameObject.SetActive(false);
        }

        Debug.Log("HiddenPresents: " + hidden.Count + " presents hidden in the cave.");
    }

    private List<Vector3> PickSpots(int count)
    {
        List<Vector3> spots = new List<Vector3>();

        for (int pass = 0; pass < 2 && spots.Count < count; pass++)
        {
            bool needWall = pass == 0;

            for (int tries = 0; tries < 400 && spots.Count < count; tries++)
            {
                float x = Random.Range(xRange.x, xRange.y);
                float z = Random.Range(zRange.x, zRange.y);

                if (needWall)
                {
                    float edge = Mathf.Min(Mathf.Min(x - xRange.x, xRange.y - x),
                                           Mathf.Min(z - zRange.x, zRange.y - z));

                    if (edge > 3.5f)
                    {
                        continue;
                    }
                }

                bool tooClose = false;

                foreach (Vector3 s in spots)
                {
                    if (new Vector2(s.x - x, s.z - z).magnitude < spotSpacing)
                    {
                        tooClose = true;
                        break;
                    }
                }

                if (tooClose)
                {
                    continue;
                }

                RaycastHit hit;

                if (!Physics.Raycast(new Vector3(x, floorY + 5f, z), Vector3.down, out hit, 12f, ~0,
                                     QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                if (Mathf.Abs(hit.point.y - floorY) > 1.2f)
                {
                    continue;
                }

                spots.Add(hit.point);
            }
        }

        // Last resort: if the floor wasn't found, still place them
        while (spots.Count < count)
        {
            spots.Add(new Vector3(Random.Range(xRange.x, xRange.y), floorY,
                                  Random.Range(zRange.x, zRange.y)));
        }

        return spots;
    }

    // ---------------------------------------------------------- Revealing

    private void Update()
    {
        if (GameManager.Instance == null || hidden.Count == 0)
        {
            return;
        }

        bool collecting = GameManager.Instance.currentStage == GameManager.GameStage.CollectingPresents;

        if (!revealed && collecting)
        {
            Reveal();
        }

        if (!revealed)
        {
            return;
        }

        for (int i = 0; i < lights.Count; i++)
        {
            if (lights[i] != null)
            {
                lights[i].intensity = 1.1f + 0.8f * Mathf.Sin(Time.time * 3f + i);
            }
        }

        if (jingleHint && collecting)
        {
            Jingle();
        }
    }

    private void Reveal()
    {
        revealed = true;

        foreach (PresentController pc in hidden)
        {
            if (pc == null)
            {
                continue;
            }

            pc.gameObject.SetActive(true);

            if (sparkleLights)
            {
                GameObject l = new GameObject("Sparkle");
                l.transform.SetParent(pc.transform, false);
                l.transform.localPosition = Vector3.up * 0.8f;

                Light light = l.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.85f, 0.4f);
                light.range = 4f;
                light.intensity = 1.2f;
                light.shadows = LightShadows.None;

                lights.Add(light);
            }
        }

        GameHUD.Say("The Grinch hid the presents! Search the cave - listen for jingling!",
                    new Color(1f, 0.9f, 0.5f), 6f);
    }

    // -------------------------------------------------------------- Hints

    private void SetupAudio()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 0f;
        audioSource.playOnAwake = false;

        int rate = 44100;
        float seconds = 0.3f;
        int total = (int)(rate * seconds);
        float[] data = new float[total];
        int half = total / 2;

        for (int i = 0; i < total; i++)
        {
            float f = i < half ? 1568f : 2093f;
            float local = (i % half) / (float)half;
            data[i] = Mathf.Sin(2f * Mathf.PI * f * i / rate) * Mathf.Exp(-5f * local) * 0.35f;
        }

        chime = AudioClip.Create("chime", total, 1, rate, false);
        chime.SetData(data, 0);
    }

    private void Jingle()
    {
        if (santa == null)
        {
            SantaMovement sm = FindAnyObjectByType<SantaMovement>();

            if (sm == null)
            {
                return;
            }

            santa = sm.transform;
        }

        float best = float.MaxValue;

        foreach (PresentController pc in hidden)
        {
            if (pc != null && pc.gameObject.activeInHierarchy)
            {
                float d = Vector3.Distance(santa.position, pc.transform.position);

                if (d < best)
                {
                    best = d;
                }
            }
        }

        if (best > hearDistance)
        {
            return;
        }

        chimeTimer -= Time.deltaTime;

        if (chimeTimer <= 0f)
        {
            float k = Mathf.Clamp01(best / hearDistance);

            audioSource.PlayOneShot(chime, Mathf.Lerp(1f, 0.25f, k));
            chimeTimer = Mathf.Lerp(0.35f, 2.2f, k);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;

        Vector3 c = new Vector3((xRange.x + xRange.y) * 0.5f, floorY + 1f, (zRange.x + zRange.y) * 0.5f);
        Vector3 s = new Vector3(xRange.y - xRange.x, 2f, zRange.y - zRange.x);

        Gizmos.DrawWireCube(c, s);
    }
}