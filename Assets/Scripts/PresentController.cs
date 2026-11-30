using UnityEngine;

public class PresentController : Interactable
{
    public enum Source { GrinchPile, Maze }
    public Source source = Source.GrinchPile;

    private bool collected = false;

    public override void Interact()
    {
        if (collected)
            return;

        GameManager.GameStage stage = GameManager.Instance.currentStage;

        bool allowed =
            (source == Source.GrinchPile && stage == GameManager.GameStage.CollectingPresents) ||
            (source == Source.Maze && stage == GameManager.GameStage.Maze);

        if (!allowed)
            return;

        collected = true;

        GameManager.Instance.AddPresent();

        Debug.Log("Present collected!");

        gameObject.SetActive(false);
    }
}