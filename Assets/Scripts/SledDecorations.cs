using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SledController))]
public class SledDecorations : MonoBehaviour
{
    [Header("Reindeer layout")]
    public float firstRowDistance = 5.5f;
    public float rowSpacing = 3.2f;
    public float sideOffset = 1.0f;

    private class Bulb
    {
        public Renderer renderer;
        public Color color;
        public bool groupA;
    }

    private class Reindeer
    {
        public Transform root;
        public Transform model;
        public Transform[] legs;
        public Light noseLight;
        public float offsetForward;
        public float offsetSide;
        public float phase;
        public bool placed;
    }

    private SledController sled;
    private Transform decorRoot;
    private Transform reindeerRoot;

    private readonly List<Bulb> bulbs = new List<Bulb>();
    private readonly List<Reindeer> reindeer = new List<Reindeer>();

    private Vector3 lastPosition;
    private float speed;
    private float gaitTime;

    private void Start()
    {
        sled = GetComponent<SledController>();

        decorRoot = new GameObject("SledDecorations").transform;
        reindeerRoot = new GameObject("Reindeer").transform;

        lastPosition = transform.position;
        decorRoot.SetPositionAndRotation(transform.position, transform.rotation);

        BuildSled();
        BuildReindeer();
    }

    private void LateUpdate()
    {
        // Measure how fast the sled is moving
        Vector3 delta = transform.position - lastPosition;
        delta.y = 0f;

        float instant = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
        speed = Mathf.Lerp(speed, instant, 10f * Time.deltaTime);
        lastPosition = transform.position;

        // Decorations follow the sled (a separate object, so the sled's squashed scale doesn't distort them)
        decorRoot.SetPositionAndRotation(transform.position, transform.rotation);

        UpdateLights();
        UpdateReindeer();
    }

    // ---------------------------------------------------------------- helpers

    private GameObject Make(PrimitiveType type, Transform parent, string objName,
                            Vector3 localPos, Vector3 localScale, Color color)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = objName;

        Collider col = go.GetComponent<Collider>();
        if (col != null)
        {
            Destroy(col);   // decorations must never block Santa, the camera, or clicks
        }

        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.GetComponent<Renderer>().material.color = color;

        return go;
    }

    // ---------------------------------------------------------------- sled

    private void BuildSled()
    {
        Color red = new Color(0.75f, 0.08f, 0.12f);
        Color darkRed = new Color(0.5f, 0.04f, 0.08f);
        Color gold = new Color(0.95f, 0.75f, 0.2f);
        Color wood = new Color(0.3f, 0.18f, 0.1f);

        Renderer own = GetComponent<Renderer>();
        if (own != null)
        {
            own.material.color = red;
        }

        for (int s = -1; s <= 1; s += 2)
        {
            float x = s * 0.8f;

            // Runners with upturned tips
            Make(PrimitiveType.Cube, decorRoot, "Runner",
                 new Vector3(x, -0.5f, -0.1f), new Vector3(0.12f, 0.1f, 3.4f), gold);

            GameObject tip = Make(PrimitiveType.Cube, decorRoot, "RunnerTip",
                 new Vector3(x, -0.42f, 1.78f), new Vector3(0.12f, 0.1f, 0.8f), gold);
            tip.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);

            Make(PrimitiveType.Cube, decorRoot, "Support",
                 new Vector3(x, -0.375f, -1.0f), new Vector3(0.1f, 0.25f, 0.1f), wood);
            Make(PrimitiveType.Cube, decorRoot, "Support",
                 new Vector3(x, -0.375f, 1.0f), new Vector3(0.1f, 0.25f, 0.1f), wood);

            // Side trim
            Make(PrimitiveType.Cube, decorRoot, "SideTrim",
                 new Vector3(s * 1.0f, 0.26f, 0f), new Vector3(0.08f, 0.08f, 3.05f), gold);

            // Harness poles reaching the first pair of reindeer
            float poleLength = firstRowDistance - 1.3f;
            Make(PrimitiveType.Cube, decorRoot, "HarnessPole",
                 new Vector3(s * 0.9f, 0.9f, 1.4f + poleLength / 2f),
                 new Vector3(0.08f, 0.08f, poleLength), gold);
        }

        // Front and back trim
        Make(PrimitiveType.Cube, decorRoot, "FrontTrim",
             new Vector3(0f, 0.26f, 1.5f), new Vector3(2.05f, 0.08f, 0.08f), gold);
        Make(PrimitiveType.Cube, decorRoot, "BackTrim",
             new Vector3(0f, 0.26f, -1.5f), new Vector3(2.05f, 0.08f, 0.08f), gold);

        // Seat cushion and backrest
        Make(PrimitiveType.Cube, decorRoot, "Cushion",
             new Vector3(0f, 0.31f, -0.2f), new Vector3(1.5f, 0.12f, 1.0f), darkRed);
        Make(PrimitiveType.Cube, decorRoot, "Backrest",
             new Vector3(0f, 0.7f, -1.4f), new Vector3(1.9f, 0.9f, 0.15f), red);
        Make(PrimitiveType.Cube, decorRoot, "BackrestTop",
             new Vector3(0f, 1.17f, -1.4f), new Vector3(1.95f, 0.08f, 0.2f), gold);

        // Sack of gifts at the back
        Make(PrimitiveType.Sphere, decorRoot, "Sack",
             new Vector3(0f, 0.55f, -2.1f), new Vector3(1.0f, 0.9f, 1.0f), new Color(0.55f, 0.4f, 0.25f));
        Make(PrimitiveType.Sphere, decorRoot, "SackKnot",
             new Vector3(0f, 1.05f, -2.1f), new Vector3(0.22f, 0.22f, 0.22f), gold);

        GameObject giftA = Make(PrimitiveType.Cube, decorRoot, "Gift",
             new Vector3(-0.65f, 0.4f, -1.9f), new Vector3(0.4f, 0.4f, 0.4f), new Color(0.1f, 0.6f, 0.25f));
        giftA.transform.localRotation = Quaternion.Euler(0f, 20f, 0f);

        GameObject giftB = Make(PrimitiveType.Cube, decorRoot, "Gift",
             new Vector3(0.65f, 0.35f, -1.95f), new Vector3(0.35f, 0.35f, 0.35f), new Color(0.2f, 0.4f, 0.95f));
        giftB.transform.localRotation = Quaternion.Euler(0f, -25f, 0f);

        // Candy canes at the front corners
        BuildCandyCane(new Vector3(-0.95f, 0.25f, 1.4f));
        BuildCandyCane(new Vector3(0.95f, 0.25f, 1.4f));

        // Bell and lantern at the front
        Make(PrimitiveType.Sphere, decorRoot, "Bell",
             new Vector3(0f, 0.2f, 1.62f), new Vector3(0.16f, 0.16f, 0.16f), gold);

        GameObject lantern = Make(PrimitiveType.Sphere, decorRoot, "Lantern",
             new Vector3(0f, 0.55f, 1.6f), new Vector3(0.3f, 0.3f, 0.3f), new Color(1f, 0.9f, 0.5f));
        lantern.GetComponent<Renderer>().material.EnableKeyword("_EMISSION");
        lantern.GetComponent<Renderer>().material.SetColor("_EmissionColor", new Color(1f, 0.8f, 0.3f) * 2f);

        GameObject lightObj = new GameObject("LanternLight");
        lightObj.transform.SetParent(decorRoot, false);
        lightObj.transform.localPosition = new Vector3(0f, 0.8f, 1.6f);

        Light lantLight = lightObj.AddComponent<Light>();
        lantLight.type = LightType.Point;
        lantLight.color = new Color(1f, 0.85f, 0.55f);
        lantLight.range = 8f;
        lantLight.intensity = 1.5f;

        // String lights along the rails
        for (int i = 0; i < 9; i++)
        {
            float z = -1.4f + i * 0.35f;
            AddBulb(new Vector3(-1.02f, 0.3f, z), i);
            AddBulb(new Vector3(1.02f, 0.3f, z), i + 1);
        }

        for (int j = 0; j < 5; j++)
        {
            AddBulb(new Vector3(-0.8f + j * 0.4f, 0.3f, 1.52f), j + 2);
        }
    }

    private void BuildCandyCane(Vector3 basePos)
    {
        Color candyRed = new Color(0.85f, 0.1f, 0.15f);

        for (int i = 0; i < 5; i++)
        {
            Color c = (i % 2 == 0) ? Color.white : candyRed;
            Make(PrimitiveType.Cylinder, decorRoot, "Cane",
                 basePos + Vector3.up * (0.1f + i * 0.2f),
                 new Vector3(0.07f, 0.1f, 0.07f), c);
        }

        GameObject hook = Make(PrimitiveType.Cylinder, decorRoot, "CaneHook",
                 basePos + new Vector3(0.1f, 1.0f, 0f),
                 new Vector3(0.07f, 0.12f, 0.07f), candyRed);
        hook.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
    }

    private void AddBulb(Vector3 localPos, int index)
    {
        Color[] palette =
        {
            new Color(1f, 0.15f, 0.15f),
            new Color(0.2f, 1f, 0.3f),
            new Color(1f, 0.9f, 0.2f),
            new Color(0.3f, 0.5f, 1f)
        };

        Color c = palette[index % palette.Length];

        GameObject go = Make(PrimitiveType.Sphere, decorRoot, "Bulb",
                             localPos, Vector3.one * 0.14f, c);

        Renderer rend = go.GetComponent<Renderer>();
        rend.material.EnableKeyword("_EMISSION");

        Bulb b = new Bulb();
        b.renderer = rend;
        b.color = c;
        b.groupA = (index % 2 == 0);
        bulbs.Add(b);
    }

    private void UpdateLights()
    {
        bool phaseOn = Mathf.Repeat(Time.time, 1f) < 0.5f;

        foreach (Bulb b in bulbs)
        {
            bool lit = b.groupA ? phaseOn : !phaseOn;

            Color dim = new Color(b.color.r * 0.25f, b.color.g * 0.25f, b.color.b * 0.25f, 1f);

            b.renderer.material.color = lit ? b.color : dim;
            b.renderer.material.SetColor("_EmissionColor", lit ? b.color * 2f : Color.black);
        }
    }

    // ---------------------------------------------------------------- reindeer

    private void BuildReindeer()
    {
        string[] names =
        {
            "Dasher", "Dancer", "Prancer", "Vixen",
            "Comet", "Cupid", "Donner", "Blitzen"
        };

        // Eight reindeer in four pairs
        for (int i = 0; i < 8; i++)
        {
            int row = i / 2;
            int side = (i % 2 == 0) ? -1 : 1;

            AddReindeer(names[i],
                        firstRowDistance + row * rowSpacing,
                        side * sideOffset,
                        false,
                        i * 0.7f);
        }

        // Rudolph leads at the front
        AddReindeer("Rudolph", firstRowDistance + 4 * rowSpacing, 0f, true, 0f);
    }

    private void AddReindeer(string reindeerName, float forward, float side,
                             bool isRudolph, float phase)
    {
        Color brown = new Color(0.55f, 0.35f, 0.2f);
        Color tan = new Color(0.92f, 0.85f, 0.7f);
        Color dark = new Color(0.1f, 0.07f, 0.05f);
        Color gold = new Color(0.95f, 0.75f, 0.2f);

        Reindeer r = new Reindeer();
        r.offsetForward = forward;
        r.offsetSide = side;
        r.phase = phase;

        GameObject rootObj = new GameObject(reindeerName);
        rootObj.transform.SetParent(reindeerRoot, false);
        r.root = rootObj.transform;

        GameObject modelObj = new GameObject("Model");
        modelObj.transform.SetParent(rootObj.transform, false);
        r.model = modelObj.transform;

        Transform m = r.model;

        // Body (a capsule lying along the forward direction)
        GameObject body = Make(PrimitiveType.Capsule, m, "Body",
                               new Vector3(0f, 1.25f, 0f), new Vector3(0.7f, 0.8f, 0.7f), brown);
        body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        // Legs on pivots so they can swing
        float[] legX = { -0.22f, 0.22f, -0.22f, 0.22f };
        float[] legZ = { 0.5f, 0.5f, -0.5f, -0.5f };
        r.legs = new Transform[4];

        for (int k = 0; k < 4; k++)
        {
            GameObject pivot = new GameObject("LegPivot");
            pivot.transform.SetParent(m, false);
            pivot.transform.localPosition = new Vector3(legX[k], 0.95f, legZ[k]);

            Make(PrimitiveType.Cylinder, pivot.transform, "Leg",
                 new Vector3(0f, -0.45f, 0f), new Vector3(0.14f, 0.45f, 0.14f), brown);
            Make(PrimitiveType.Sphere, pivot.transform, "Hoof",
                 new Vector3(0f, -0.9f, 0f), new Vector3(0.17f, 0.12f, 0.17f), dark);

            r.legs[k] = pivot.transform;
        }

        // Neck and head
        GameObject neck = Make(PrimitiveType.Capsule, m, "Neck",
                               new Vector3(0f, 1.6f, 0.8f), new Vector3(0.3f, 0.4f, 0.3f), brown);
        neck.transform.localRotation = Quaternion.Euler(40f, 0f, 0f);

        Make(PrimitiveType.Sphere, m, "Head",
             new Vector3(0f, 1.95f, 1.12f), new Vector3(0.38f, 0.36f, 0.55f), brown);

        // Nose (Rudolph's glows)
        Color noseColor = isRudolph ? new Color(1f, 0.1f, 0.1f) : dark;
        GameObject nose = Make(PrimitiveType.Sphere, m, "Nose",
                               new Vector3(0f, 1.88f, 1.42f), Vector3.one * 0.17f, noseColor);

        if (isRudolph)
        {
            nose.transform.localScale = Vector3.one * 0.24f;

            Renderer noseRend = nose.GetComponent<Renderer>();
            noseRend.material.EnableKeyword("_EMISSION");
            noseRend.material.SetColor("_EmissionColor", new Color(1f, 0.1f, 0.1f) * 3f);

            GameObject lightObj = new GameObject("NoseLight");
            lightObj.transform.SetParent(m, false);
            lightObj.transform.localPosition = new Vector3(0f, 1.88f, 1.6f);

            Light noseLight = lightObj.AddComponent<Light>();
            noseLight.type = LightType.Point;
            noseLight.color = new Color(1f, 0.15f, 0.1f);
            noseLight.range = 6f;
            noseLight.intensity = 2f;
            r.noseLight = noseLight;
        }

        // Eyes
        Make(PrimitiveType.Sphere, m, "Eye",
             new Vector3(-0.12f, 2.0f, 1.25f), Vector3.one * 0.07f, dark);
        Make(PrimitiveType.Sphere, m, "Eye",
             new Vector3(0.12f, 2.0f, 1.25f), Vector3.one * 0.07f, dark);

        // Antlers
        for (int s = -1; s <= 1; s += 2)
        {
            GameObject antler = Make(PrimitiveType.Cylinder, m, "Antler",
                 new Vector3(s * 0.13f, 2.25f, 1.05f), new Vector3(0.035f, 0.25f, 0.035f), tan);
            antler.transform.localRotation = Quaternion.Euler(0f, 0f, -s * 20f);

            GameObject branch = Make(PrimitiveType.Cylinder, m, "AntlerBranch",
                 new Vector3(s * 0.24f, 2.4f, 1.05f), new Vector3(0.03f, 0.12f, 0.03f), tan);
            branch.transform.localRotation = Quaternion.Euler(0f, 0f, -s * 60f);
        }

        // Tail and harness bell
        Make(PrimitiveType.Sphere, m, "Tail",
             new Vector3(0f, 1.35f, -0.85f), Vector3.one * 0.15f, Color.white);
        Make(PrimitiveType.Sphere, m, "HarnessBell",
             new Vector3(0f, 1.55f, 0.95f), Vector3.one * 0.12f, gold);

        reindeer.Add(r);
    }

    private void UpdateReindeer()
    {
        Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);

        if (flatForward.sqrMagnitude < 0.001f)
        {
            flatForward = Vector3.forward;
        }

        flatForward.Normalize();
        Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward);

        float gaitSpeed = Mathf.Clamp01(speed / 6f);
        gaitTime += Time.deltaTime * (2f + speed * 0.9f);

        foreach (Reindeer r in reindeer)
        {
            Vector3 pos = transform.position
                          + flatForward * r.offsetForward
                          + flatRight * r.offsetSide;

            // Stand on the ground (including the ramp)
            float groundY = transform.position.y - sled.groundOffset;
            Vector3 normal = Vector3.up;

            RaycastHit hit;
            if (sled.groundLayers.value != 0 &&
                Physics.Raycast(pos + Vector3.up * 50f, Vector3.down, out hit, 120f,
                                sled.groundLayers, QueryTriggerInteraction.Ignore))
            {
                groundY = hit.point.y;
                normal = hit.normal;
            }

            pos.y = groundY;
            r.root.position = pos;

            Quaternion target = Quaternion.FromToRotation(Vector3.up, normal)
                                * Quaternion.LookRotation(flatForward);

            if (!r.placed)
            {
                r.root.rotation = target;
                r.placed = true;
            }
            else
            {
                r.root.rotation = Quaternion.Slerp(r.root.rotation, target, 10f * Time.deltaTime);
            }

            // Gallop animation
            float t = gaitTime + r.phase;

            for (int k = 0; k < 4; k++)
            {
                float legPhase = (k == 0 || k == 3) ? 0f : Mathf.PI;
                float angle = Mathf.Sin(t + legPhase) * 35f * gaitSpeed;
                r.legs[k].localRotation = Quaternion.Euler(angle, 0f, 0f);
            }

            r.model.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(t)) * 0.12f * gaitSpeed, 0f);

            if (r.noseLight != null)
            {
                r.noseLight.intensity = 2f + Mathf.Sin(Time.time * 3f) * 0.6f;
            }
        }
    }
}