using System.Collections.Generic;
using UnityEngine;

// Burned-Whoville ending only: the credits get scary music, red fog, blood rain and light flickers.
// (The normal ending keeps the happy carol.)
// This script creates itself - you do NOT need to add it to an object.
// It uses BowAudio, which is inside BowBossFight.cs.
public class HorrorCredits : MonoBehaviour
{
    private bool started;
    private float startTime;
    private float nextMute;
    private float nextBlink;
    private float blinkUntil;
    private AudioSource src;
    private Texture2D vig;
    private GameObject rain;

    private readonly List<AudioSource> muted = new List<AudioSource>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (FindAnyObjectByType<HorrorCredits>() == null)
        {
            new GameObject("HorrorCredits").AddComponent<HorrorCredits>();
        }
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;

        if (gm == null || !BurnedWhoville.Active || gm.currentStage != GameManager.GameStage.Completed)
        {
            return;
        }

        if (!started)
        {
            started = true;
            startTime = Time.time;

            src = gameObject.AddComponent<AudioSource>();
            src.clip = BowAudio.Theme(48f);
            src.loop = true;
            src.volume = 0f;
            src.spatialBlend = 0f;
            src.Play();

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.012f;
            RenderSettings.fogColor = new Color(0.16f, 0f, 0f);

            BuildVignette();
            nextBlink = Time.time + 5f;
        }

        float since = Time.time - startTime;

        // fade in the scary music
        if (src != null)
        {
            src.volume = Mathf.Lerp(0f, 0.9f, Mathf.Clamp01(since / 3f));
        }

        // silence the happy carol (and anything else that tries to play)
        if (Time.time >= nextMute)
        {
            nextMute = Time.time + 0.25f;

            foreach (AudioSource a in FindObjectsByType<AudioSource>())
            {
                if (a != null && a != src)
                {
                    a.volume = 0f;
                }
            }
        }

        // blood rain that follows the camera
        Camera cam = Camera.main;

        if (cam != null)
        {
            if (rain == null)
            {
                rain = BuildRain();
            }

            rain.transform.position = cam.transform.position + Vector3.up * 14f;
        }

        // ambient light pulses red, and now and then goes out
        if (Time.time >= nextBlink)
        {
            nextBlink = Time.time + Random.Range(3.5f, 8f);
            blinkUntil = Time.time + (GameSettings.ReduceFlashing ? 0.05f : 0.18f);
        }

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.3f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Time.time < blinkUntil && !GameSettings.ReduceFlashing
            ? new Color(0.01f, 0f, 0f)
            : new Color(0.1f + 0.15f * pulse, 0.01f, 0.015f);
    }

    private GameObject BuildRain()
    {
        GameObject go = new GameObject("CreditsBloodRain");
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule m = ps.main;
        m.loop = true;
        m.startLifetime = 1f;
        m.startSpeed = 22f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0f, 0f, 0.8f), new Color(0.85f, 0.02f, 0.02f, 0.8f));
        m.maxParticles = 2500;
        m.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 600f;

        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(40f, 40f, 1f);

        ParticleSystemRenderer rend = ps.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.lengthScale = 6f;
        rend.sharedMaterial = BurnedWhoville.FxMaterial();

        return go;
    }

    private void BuildVignette()
    {
        vig = new Texture2D(128, 128, TextureFormat.RGBA32, false);

        for (int y = 0; y < 128; y++)
        {
            for (int x = 0; x < 128; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(63.5f, 63.5f)) / 64f;
                vig.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0.3f, 1.05f, d)));
            }
        }

        vig.Apply();
        vig.wrapMode = TextureWrapMode.Clamp;
    }

    private void OnGUI()
    {
        if (!started || vig == null)
        {
            return;
        }

        float a = Mathf.Clamp01((Time.time - startTime) / 3f);
        GUI.color = new Color(0.45f, 0f, 0f, 0.75f * a);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), vig);
        GUI.color = Color.white;
    }
}