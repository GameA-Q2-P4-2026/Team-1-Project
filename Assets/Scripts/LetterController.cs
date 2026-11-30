using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LetterController : MonoBehaviour
{
    public GameObject letterPanel;
    public Button closeButton;

    [TextArea(8, 20)]
    public string letterBody =
        "Dear Santa,\n\n" +
        "Terrible news! The Grinch has crept down from his cave on the mountain and STOLEN 10 presents meant for the children of Whoville!\n\n" +
        "Please hop into your sled, drive up the mountain road and get them back. Be careful - the Grinch does not play fair!\n\n" +
        "When you have all 10, bring them back down and give them to the Whos, and save Christmas.\n\n" +
        "Hurry!\n" +
        "- The Whos of Whoville\n\n" +
        "Tip: WASD = move   Space = jump   E = interact   Right-click = look around";

    private void Start()
    {
        BuildLetterText();

        letterPanel.SetActive(true);
        GameCursor.SetUI(true);

        GameManager.Instance.ChangeStage(GameManager.GameStage.OpeningLetter);

        closeButton.onClick.AddListener(CloseLetter);
    }

    private void BuildLetterText()
    {
        TextMeshProUGUI target = null;

        foreach (TextMeshProUGUI t in letterPanel.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (closeButton != null && t.transform.IsChildOf(closeButton.transform))
            {
                continue;
            }

            target = t;
            break;
        }

        if (target == null)
        {
            GameObject go = new GameObject("LetterText", typeof(RectTransform));
            go.transform.SetParent(letterPanel.transform, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.08f, 0.22f);
            rt.anchorMax = new Vector2(0.92f, 0.92f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            target = go.AddComponent<TextMeshProUGUI>();
        }

        target.text = letterBody;
        target.color = new Color(0.25f, 0.12f, 0.05f);
        target.enableAutoSizing = true;
        target.fontSizeMin = 18f;
        target.fontSizeMax = 40f;
        target.alignment = TextAlignmentOptions.TopLeft;
        target.raycastTarget = false;

        Image bg = letterPanel.GetComponent<Image>();

        if (bg != null)
        {
            bg.color = new Color(0.98f, 0.93f, 0.78f, 1f);
        }

        if (closeButton != null)
        {
            RectTransform b = closeButton.GetComponent<RectTransform>();
            b.anchorMin = new Vector2(0.5f, 0f);
            b.anchorMax = new Vector2(0.5f, 0f);
            b.pivot = new Vector2(0.5f, 0f);
            b.anchoredPosition = new Vector2(0f, 30f);
            b.sizeDelta = new Vector2(240f, 60f);

            closeButton.transform.SetAsLastSibling();
        }
    }

    private void CloseLetter()
    {
        letterPanel.SetActive(false);
        GameCursor.SetUI(false);

        GameManager.Instance.StartWalkingToSled();

        Debug.Log("Santa has read the letter!");
    }
}