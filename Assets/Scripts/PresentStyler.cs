using UnityEngine;

public class PresentStyler : MonoBehaviour
{
    private void Start()
    {
        PresentController[] all =
            FindObjectsByType<PresentController>(FindObjectsInactive.Include);

        foreach (PresentController p in all)
        {
            PresentBuilder.DecorateRandom(p.gameObject);
        }
    }
}