using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Celebration : MonoBehaviour
{
    private class Piece
    {
        public Transform t;
        public Vector3 vel;
        public Vector3 spin;
        public Vector3 baseScale;
        public float floorY;
        public float life;
        public float sway;
        public bool landed;
    }

    private static readonly Color[] Palette =
    {
        new Color(1f, 0.2f, 0.25f),
        new Color(0.2f, 0.9f, 0.3f),
        new Color(1f, 0.9f, 0.2f),
        new Color(0.3f, 0.5f, 1f),
        new Color(1f, 0.4f, 0.9f),
        new Color(1f, 0.6f, 0.1f),
        Color.white
    };

    private static Celebration instance;
    private static Material[] mats;

    private readonly List<Piece> pieces = new List<Piece>();

    // ------------------------------------------------------------ public API

    // The big celebration (confetti storm + colored party lights)
    public static void Play(Vector3 center)
    {
        Celebration c = Get();
        c.StartCoroutine(c.BigShow(center));
    }

    // A small puff of confetti
    public static void Burst(Vector3 center, int count)
    {
        Get().SpawnBurst(center, count, 6f);
    }

    // ------------------------------------------------------------ setup

    private static Celebration Get()
    {
        if (instance == null)
        {
            instance = new GameObject("Celebration").AddComponent<Celebration>();
        }

        return instance;
    }

    private static void EnsureMaterials()
    {
        if (mats != null && mats.Length > 0 && mats[0] != null)
        {
            return;
        }

        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Material baseMat = temp.GetComponent<Renderer>().sharedMaterial;
        Destroy(temp);

        mats = new Material[Palette.Length];

        for (int i = 0; i < Palette.Length; i++)
        {
            mats[i] = new Material(baseMat);
            mats[i].color = Palette[i];
        }
    }

    // ------------------------------------------------------------ the show

    private IEnumerator BigShow(Vector3 center)
    {
        EnsureMaterials();

        GameObject lightObj = new GameObject("PartyLight");
        lightObj.transform.position = center + Vector3.up * 5f;

        Light party = lightObj.AddComponent<Light>();
        party.type = LightType.Point;
        party.range = 30f;
        party.intensity = 4f;

        float t = 0f;
        float nextWave = 0f;

        while (t < 8f)
        {
            t += Time.deltaTime;

            party.color = Color.HSVToRGB(Mathf.Repeat(t * 1.2f, 1f), 0.8f, 1f);

            if (t >= nextWave && t < 5f)
            {
                SpawnBurst(center + Vector3.up * 1.5f, 60, 9f);
                SpawnRain(center, 35);
                nextWave += 1f;
            }

            yield return null;
        }

        Destroy(lightObj);
    }

    private void SpawnBurst(Vector3 center, int count, float speed)
    {
        EnsureMaterials();

        float floorY = FindFloor(center);

        for (int i = 0; i < count; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y) + 0.4f;

            SpawnPiece(center, dir.normalized * Random.Range(speed * 0.5f, speed), floorY, 0.18f);
        }
    }

    private void SpawnRain(Vector3 center, int count)
    {
        EnsureMaterials();

        for (int i = 0; i < count; i++)
        {
            Vector2 r = Random.insideUnitCircle * 12f;
            Vector3 pos = new Vector3(center.x + r.x, center.y + 12f, center.z + r.y);

            Vector3 vel = new Vector3(Random.Range(-1f, 1f), Random.Range(-3f, -1f), Random.Range(-1f, 1f));

            SpawnPiece(pos, vel, FindFloor(pos), 0.2f);
        }
    }

    private float FindFloor(Vector3 pos)
    {
        RaycastHit[] hits = Physics.RaycastAll(
            pos + Vector3.up * 2f, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore);

        float best = float.MaxValue;
        float floorY = pos.y - 1.5f;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.GetComponentInParent<Interactable>() != null)
            {
                continue;   // don't land on the Grinch or presents
            }

            if (hit.distance < best)
            {
                best = hit.distance;
                floorY = hit.point.y;
            }
        }

        return floorY;
    }

    private void SpawnPiece(Vector3 pos, Vector3 vel, float floorY, float size)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);

        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            Destroy(col);
        }

        go.transform.SetParent(transform, true);
        go.transform.position = pos;
        go.transform.rotation = Random.rotation;

        Vector3 scale = new Vector3(size, size * 0.12f, size * 0.6f);
        go.transform.localScale = scale;

        go.GetComponent<Renderer>().sharedMaterial = mats[Random.Range(0, mats.Length)];

        Piece p = new Piece();
        p.t = go.transform;
        p.vel = vel;
        p.spin = new Vector3(Random.Range(-360f, 360f), Random.Range(-360f, 360f), Random.Range(-360f, 360f));
        p.baseScale = scale;
        p.floorY = floorY;
        p.life = 7f;
        p.sway = Random.value * 6.28f;

        pieces.Add(p);
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            Piece p = pieces[i];
            p.life -= dt;

            if (p.life <= 0f || p.t == null)
            {
                if (p.t != null)
                {
                    Destroy(p.t.gameObject);
                }

                pieces.RemoveAt(i);
                continue;
            }

            if (!p.landed)
            {
                p.vel.y -= 9f * dt;
                p.vel.y = Mathf.Max(p.vel.y, -2.5f);   // confetti flutters down slowly
                p.vel.x *= 1f - 0.8f * dt;
                p.vel.z *= 1f - 0.8f * dt;

                Vector3 sway = new Vector3(
                    Mathf.Sin(Time.time * 3f + p.sway),
                    0f,
                    Mathf.Cos(Time.time * 3f + p.sway)) * 0.6f;

                p.t.position += (p.vel + sway) * dt;
                p.t.Rotate(p.spin * dt, Space.Self);

                if (p.t.position.y <= p.floorY + 0.02f)
                {
                    Vector3 pos = p.t.position;
                    pos.y = p.floorY + 0.02f;
                    p.t.position = pos;
                    p.landed = true;
                }
            }
            else if (p.life < 1f)
            {
                p.t.localScale = p.baseScale * p.life;
            }
        }
    }
}