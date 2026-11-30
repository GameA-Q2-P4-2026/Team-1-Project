using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class DialogueManager : MonoBehaviour
{
    public GameObject dialoguePanel;
    public TMP_Text dialogueText;

    public Button fightButton;
    public Button mazeButton;
    public Button continueButton;

    public GrinchController grinch;

    private void Start()
    {
        dialoguePanel.SetActive(false);

        fightButton.onClick.AddListener(ChooseFight);
        mazeButton.onClick.AddListener(ChooseMaze);
        continueButton.onClick.AddListener(CloseDialogue);
    }

    public void StartGrinchDialogue()
    {
        dialoguePanel.SetActive(true);
        GameCursor.SetUI(true);

        dialogueText.text =
            "GRINCH: HAHAHA! You actually came here, Santa! " +
            "You will NEVER get the presents back!";

        fightButton.gameObject.SetActive(true);
        mazeButton.gameObject.SetActive(true);
        continueButton.gameObject.SetActive(false);
    }

    private void ChooseFight()
    {
        CloseDialogue();     // hide panel and re-lock cursor so Santa can aim and click
        grinch.StartFight();
    }

    private void ChooseMaze()
    {
        grinch.ChooseMaze(); // starts the maze and closes the dialogue
    }

    public void ShowVictoryDialogue()
    {
        dialoguePanel.SetActive(true);
        GameCursor.SetUI(true);

        dialogueText.text =
            "GRINCH: NOOOOO! YOU BEAT ME! " +
            "TAKE YOUR STUPID PRESENTS!";

        fightButton.gameObject.SetActive(false);
        mazeButton.gameObject.SetActive(false);
        continueButton.gameObject.SetActive(true);
    }

    public void CloseDialogue()
    {
        dialoguePanel.SetActive(false);
        GameCursor.SetUI(false);
    }
}