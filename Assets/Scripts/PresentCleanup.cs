using UnityEngine;

public class PresentCleanup : MonoBehaviour
{
    [Tooltip("Drag the leftover present pile(s) here")]
    public GameObject[] hideWhenLeaving;

    private bool done;

    private void Update()
    {
        if (done || GameManager.Instance == null)
        {
            return;
        }

        if (GameManager.Instance.currentStage != GameManager.GameStage.LeavingHouse)
        {
            return;
        }

        done = true;

        foreach (GameObject go in hideWhenLeaving)
        {
            if (go != null)
            {
                go.SetActive(false);
            }
        }

        // Also hide any Grinch-pile presents that are still around
        PresentController[] all =
            FindObjectsByType<PresentController>();

        foreach (PresentController p in all)
        {
            if (p.source == PresentController.Source.GrinchPile)
            {
                p.gameObject.SetActive(false);
            }
        }
    }
}