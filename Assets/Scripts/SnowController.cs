using UnityEngine;

public class SnowController : MonoBehaviour
{
    public Transform follow;
    public float height = 15f;
    public float areaSize = 100f;
    public int flakesPerSecond = 800;

    private Transform snow;

    private void Start()
    {
        if (follow == null)
        {
            SantaMovement santa = FindAnyObjectByType<SantaMovement>();
            if (santa != null)
            {
                follow = santa.transform;
            }
        }

        GameObject go = new GameObject("Snow");
        snow = go.transform;

        if (follow != null)
        {
            snow.position = follow.position + Vector3.up * height;
        }

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.duration = 5f;
        main.prewarm = true;
        main.startLifetime = 8f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.25f);
        main.startColor = new Color(1f, 1f, 1f, 0.9f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 20000;

        var emission = ps.emission;
        emission.rateOverTime = flakesPerSecond;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(areaSize, 1f, areaSize);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
        vel.y = new ParticleSystem.MinMaxCurve(-3f, -2f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

        ParticleSystemRenderer rend = go.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Billboard;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        rend.material = MakeMaterial();

        ps.Play();
    }

    private Material MakeMaterial()
    {
        // Soft round flake texture
        Texture2D tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 16f;
                float a = Mathf.Clamp01(1f - d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * 2f));
            }
        }

        tex.Apply();

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        }

        Material mat = new Material(shader);
        mat.mainTexture = tex;
        return mat;
    }

    private void LateUpdate()
    {
        if (follow != null && snow != null)
        {
            snow.position = follow.position + Vector3.up * height;
        }
    }
}