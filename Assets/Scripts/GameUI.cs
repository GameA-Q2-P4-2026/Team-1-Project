using UnityEngine;
using TMPro;

public class GameUI : MonoBehaviour
{
    public TMP_Text collectedText;
    public TMP_Text deliveredText;
    public TMP_Text objectiveText;

    private void Update()
    {
        if (GameManager.Instance == null)
            return;

        collectedText.text =
            "Presents: " + GameManager.Instance.presentsCollected + "/10";

        deliveredText.text =
            "Delivered: " + GameManager.Instance.presentsDelivered + "/10";

        UpdateObjective();
    }

    private void UpdateObjective()
    {
        switch (GameManager.Instance.currentStage)
        {
            case GameManager.GameStage.OpeningLetter:
                objectiveText.text = "Read the letter";
                break;
            case GameManager.GameStage.WalkingToSled:
                objectiveText.text = "Find your sled";
                break;
            case GameManager.GameStage.DrivingUpMountain:
                objectiveText.text = "Drive up the mountain";
                break;
            case GameManager.GameStage.AtGrinchHouse:
                objectiveText.text = "Enter the Grinch's house";
                break;
            case GameManager.GameStage.ChoosingPath:
                objectiveText.text = "Choose Fight or Maze";
                break;
            case GameManager.GameStage.FightingGrinch:
                objectiveText.text = "Click the Grinch 20 times!";
                break;
            case GameManager.GameStage.Maze:
                objectiveText.text = "Find all 10 presents";
                break;
            case GameManager.GameStage.CollectingPresents:
                objectiveText.text = "Collect all 10 presents";
                break;
            case GameManager.GameStage.LeavingHouse:
                objectiveText.text = "Leave the Grinch's house and return to your sled";
                break;
            case GameManager.GameStage.DrivingDownMountain:
                objectiveText.text = "Drive down the mountain";
                break;
            case GameManager.GameStage.DeliveringPresents:
                objectiveText.text = "Deliver presents to the Whos";
                break;
            case GameManager.GameStage.ReturningToSled:
                objectiveText.text = "Return to your sled";
                break;
            case GameManager.GameStage.Completed:
                objectiveText.text = "Christmas is saved!";
                break;
        }
    }
}