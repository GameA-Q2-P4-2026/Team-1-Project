using UnityEngine;

public class PetSpawner : MonoBehaviour
{
    [Header("Where the pets live")]
    public Transform center;           // leave empty to use Santa's starting spot
    public float radius = 14f;
    public LayerMask groundLayers;     // leave as Nothing to use the Ground layer

    [Header("How many")]
    public int dogs = 4;
    public int cats = 4;

    [Header("Speed")]
    public float dogSpeed = 2.5f;
    public float catSpeed = 1.5f;

    private readonly Color[] dogColors =
    {
        new Color(0.55f, 0.35f, 0.2f),
        new Color(0.85f, 0.65f, 0.4f),
        new Color(0.15f, 0.15f, 0.15f),
        new Color(0.9f, 0.9f, 0.85f),
        new Color(0.9f, 0.7f, 0.3f)
    };

    private readonly Color[] catColors =
    {
        new Color(0.5f, 0.5f, 0.55f),
        new Color(0.95f, 0.55f, 0.2f),
        new Color(0.1f, 0.1f, 0.1f),
        new Color(0.95f, 0.95f, 0.95f),
        new Color(0.95f, 0.88f, 0.7f)
    };

    private void Start()
    {
        Vector3 c = Vector3.zero;

        if (center != null)
        {
            c = center.position;
        }
        else
        {
            SantaMovement santa = FindAnyObjectByType<SantaMovement>();
            if (santa != null)
            {
                c = santa.transform.position;
            }
        }

        if (groundLayers.value == 0)
        {
            groundLayers = LayerMask.GetMask("Ground");
        }

        for (int i = 0; i < dogs; i++)
        {
            Spawn(PetController.Kind.Dog, c, dogSpeed,
                  dogColors[Random.Range(0, dogColors.Length)]);
        }

        for (int i = 0; i < cats; i++)
        {
            Spawn(PetController.Kind.Cat, c, catSpeed,
                  catColors[Random.Range(0, catColors.Length)]);
        }
    }

    private void Spawn(PetController.Kind kind, Vector3 c, float speed, Color color)
    {
        Vector3 pos = c;

        // Find a free spot (not inside Santa, the sled or a wall)
        for (int tries = 0; tries < 30; tries++)
        {
            Vector2 r = Random.insideUnitCircle * radius;
            Vector3 p = new Vector3(c.x + r.x, c.y, c.z + r.y);

            if (!Physics.CheckSphere(new Vector3(p.x, c.y - 0.5f, p.z), 0.6f,
                                     ~groundLayers.value, QueryTriggerInteraction.Ignore))
            {
                pos = p;
                break;
            }
        }

        // Fallback height if no ground is found: about 1 unit below Santa
        pos.y = c.y - 1f;

        GameObject go = new GameObject(kind == PetController.Kind.Dog ? "Dog" : "Cat");
        go.transform.SetParent(transform, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        PetController pc = go.AddComponent<PetController>();
        pc.Setup(kind, c, radius, speed, groundLayers, color);

        Physics.SyncTransforms();
    }
}