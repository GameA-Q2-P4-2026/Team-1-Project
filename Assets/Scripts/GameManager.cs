using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    public enum GameStage
    {
        OpeningLetter,
        WalkingToSled,
        DrivingUpMountain,
        AtGrinchHouse,
        ChoosingPath,
        FightingGrinch,
        Maze,
        CollectingPresents,
        LeavingHouse,
        DrivingDownMountain,
        DeliveringPresents,
        ReturningToSled,
        Completed
    }

    public GameStage currentStage = GameStage.OpeningLetter;

    public int presentsCollected = 0;
    public int presentsDelivered = 0;
    public int totalPresents = 10;

    public bool fightWon = false;
    public bool mazeCompleted = false;

    [Header("Hearts")]
    public int maxHearts = 3;
    public int hearts = 3;
    public bool gameOver = false;

    public GameObject victoryPanel;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        hearts = maxHearts;
        gameOver = false;
        currentStage = GameStage.OpeningLetter;
    }

    public void ChangeStage(GameStage newStage)
    {
        currentStage = newStage;
        Debug.Log("Current Stage: " + newStage);
    }

    public void StartWalkingToSled() { ChangeStage(GameStage.WalkingToSled); }
    public void StartDrivingUp() { ChangeStage(GameStage.DrivingUpMountain); }
    public void ReachGrinchHouse() { ChangeStage(GameStage.AtGrinchHouse); }
    public void StartChoosingPath() { ChangeStage(GameStage.ChoosingPath); }
    public void StartFight() { ChangeStage(GameStage.FightingGrinch); }
    public void StartMaze() { ChangeStage(GameStage.Maze); }
    public void StartDrivingDown() { ChangeStage(GameStage.DrivingDownMountain); }
    public void StartDelivering() { ChangeStage(GameStage.DeliveringPresents); }

    public void WinFight()
    {
        fightWon = true;
        ChangeStage(GameStage.CollectingPresents);
    }

    public void AddPresent()
    {
        if (presentsCollected >= totalPresents)
        {
            return;
        }

        presentsCollected++;

        Debug.Log("Presents collected: " + presentsCollected + "/" + totalPresents);

        if (presentsCollected >= totalPresents)
        {
            if (currentStage == GameStage.Maze)
            {
                mazeCompleted = true;
            }

            ChangeStage(GameStage.LeavingHouse);
        }
    }

    public void DeliverPresent()
    {
        if (presentsCollected <= presentsDelivered)
        {
            return;
        }

        presentsDelivered++;

        Debug.Log("Presents delivered: " + presentsDelivered + "/" + totalPresents);

        if (presentsDelivered >= totalPresents)
        {
            ChangeStage(GameStage.ReturningToSled);
        }
    }

    public void LoseHeart()
    {
        if (gameOver)
        {
            return;
        }

        hearts = Mathf.Max(0, hearts - 1);
        Debug.Log("Santa lost a heart! Hearts left: " + hearts);

        if (hearts <= 0)
        {
            gameOver = true;
            GameCursor.SetUI(true);
            Debug.Log("GAME OVER");
        }
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void CompleteGame()
    {
        ChangeStage(GameStage.Completed);

        if (victoryPanel != null)
        {
            victoryPanel.SetActive(true);
        }

        GameCursor.SetUI(true);

        Debug.Log("SANTA SAVED CHRISTMAS!");
    }
}