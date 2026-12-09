using TMPro;
using UnityEngine;

// LEVEL MARKER: put these inside your own level art so the game still works.
//
// Add Component > Level Marker and pick what it does. "Ground" goes ON your
// terrain/floor object; the others go on empty GameObjects you position:
//
//   Ground           This object and everything under it is walkable ground
//                    (sets the "Ground" layer and adds MeshColliders where missing).
//                    Put it on your terrain / floor / roads.
//
//   SleepingWho      A Who that gets a present. Place it on the bed, facing the door.
//                    Optional child named "GiftSpot" = where the gift box appears.
//                    Optional child with a TextMeshPro = the floating "Z z z".
//
//   MoveSceneObject  Moves an object that already exists in the scene to this
//                    spot, e.g. InsideSpawn, OutsideSpawn, EntranceDoor, ExitDoor,
//                    Grinch, UpPoint1 ... UpPoint4 (the sled road).
//
//   HideSceneObject  Hides an object in the scene, e.g. the grey "Whoville"
//                    platform under your town. Tick "Keep Collider" to still walk on it.
//
// Markers work in area prefabs from the Asset Library AND if you place them by
// hand in the scene. They show as colored icons in the Scene view only.

public class LevelMarker : MonoBehaviour
{
    public enum Role { Ground, SleepingWho, MoveSceneObject, HideSceneObject }

    public Role role = Role.Ground;

    [Tooltip("SleepingWho: the Who's name. Move/Hide: the exact name of the scene object.")]
    public string targetName = "";

    [Tooltip("MoveSceneObject: also copy this marker's rotation.")]
    public bool copyRotation = true;

    [Tooltip("MoveSceneObject: also set the object's size (leave at 0,0,0 to keep its size).")]
    public Vector3 setScale = Vector3.zero;

    [Tooltip("HideSceneObject: hide the art but keep its collider so it can still be walked on.")]
    public bool keepCollider = false;

    private void Awake()
    {
        if (role == Role.Ground)
        {
            MakeGround();
        }
        else if (role == Role.SleepingWho)
        {
            MakeSleepingWho();
        }
        else if (role == Role.MoveSceneObject)
        {
            MoveTarget();   // before other scripts read the position in their Start
        }
        else if (role == Role.HideSceneObject)
        {
            HideTarget();
        }
    }

    private void Start()
    {
        // Again, in case a level builder moved it after our Awake
        if (role == Role.MoveSceneObject)
        {
            MoveTarget();
        }
    }

    private void MoveTarget()
    {
        Transform t = FindSceneObject(targetName);

        if (t == null)
        {
            return;
        }

        t.position = transform.position;

        if (copyRotation)
        {
            t.rotation = transform.rotation;
        }

        if (setScale != Vector3.zero)
        {
            t.localScale = setScale;
        }
    }

    private void HideTarget()
    {
        Transform t = FindSceneObject(targetName);

        if (t == null)
        {
            return;
        }

        if (keepCollider)
        {
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = false;
            }
        }
        else
        {
            t.gameObject.SetActive(false);
        }
    }

    // ------------------------------------------------------------ roles

    private void MakeGround()
    {
        int layer = LayerMask.NameToLayer("Ground");

        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (layer >= 0)
            {
                t.gameObject.layer = layer;
            }

            MeshFilter mf = t.GetComponent<MeshFilter>();

            if (mf != null && mf.sharedMesh != null && t.GetComponent<Collider>() == null
                && t.GetComponent<TMP_Text>() == null)
            {
                t.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            }
        }
    }

    private void MakeSleepingWho()
    {
        if (GetComponent<Collider>() == null)
        {
            // Same reach as the code-built houses: from the bed out toward the door
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0f, 0.9f);
            box.size = new Vector3(1.9f, 2.0f, 3.4f);
        }

        SleepingWho sw = GetComponent<SleepingWho>();

        if (sw == null)
        {
            sw = gameObject.AddComponent<SleepingWho>();
        }

        sw.presentsToGive = 1;

        if (!string.IsNullOrEmpty(targetName))
        {
            sw.whoName = targetName;
        }

        Transform spot = transform.Find("GiftSpot");
        sw.giftSpot = spot != null ? spot : transform;
        sw.zText = GetComponentInChildren<TextMeshPro>();
    }

    private Transform FindSceneObject(string objName)
    {
        if (string.IsNullOrEmpty(objName))
        {
            Debug.LogWarning("LevelMarker on " + name + ": type the scene object's name in Target Name.");
            return null;
        }

        Transform areaRoot = transform.root;

        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.name == objName && !t.IsChildOf(areaRoot))
            {
                return t;
            }
        }

        Debug.LogWarning("LevelMarker on " + name + ": no scene object named \"" + objName + "\".");
        return null;
    }

    // ------------------------------------------------------------ scene view icons

    private void OnDrawGizmos()
    {
        Color[] colors =
        {
            new Color(0.4f, 0.9f, 0.4f),    // Ground
            new Color(1f, 0.85f, 0.2f),     // SleepingWho
            new Color(0.3f, 0.7f, 1f),      // MoveSceneObject
            new Color(1f, 0.35f, 0.35f)     // HideSceneObject
        };

        Gizmos.color = colors[(int)role];
        Gizmos.DrawWireSphere(transform.position, 0.6f);
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * 1.5f);
    }
}
