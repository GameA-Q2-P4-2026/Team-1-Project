using UnityEngine;

// Testing menu. Press F1 to open or close it, then click a button to jump somewhere.
// This replaces your old DebugSkip.cs - delete the old one first (or paste over it).
// REMOVE THIS FILE before you share the game.
public class DebugSkip : MonoBehaviour
{
    private bool open;
    private string msg = "";
    private float msgUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (FindAnyObjectByType<DebugSkip>() == null)
        {
            GameObject g = new GameObject("DebugSkip");
            g.AddComponent<DebugSkip>();
            DontDestroyOnLoad(g);
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1))
        {
            open = !open;
        }
    }

    private void Say(string s)
    {
        msg = s;
        msgUntil = Time.unscaledTime + 3f;
    }

    private bool Btn(ref float y, string text)
    {
        bool hit = GUI.Button(new Rect(20f, y, 320f, 34f), text);
        y += 40f;
        return hit;
    }

    private void OnGUI()
    {
        if (Time.unscaledTime < msgUntil)
        {
            GUI.Label(new Rect(20f, Screen.height - 40f, 600f, 30f), msg);
        }

        if (!open)
        {
            GUI.Label(new Rect(Screen.width - 190f, Screen.height - 28f, 190f, 24f), "F1 = debug menu");
            return;
        }

        GameManager gm = GameManager.Instance;
        float y = 60f;

        GUI.Box(new Rect(10f, 10f, 340f, 480f), "DEBUG (F1 to close)");

        if (gm == null)
        {
            GUI.Label(new Rect(20f, 40f, 300f, 24f), "No GameManager yet.");
            return;
        }

        GUI.Label(new Rect(20f, 34f, 320f, 24f), "Stage: " + gm.currentStage + "   Presents: " + gm.presentsCollected);

        if (Btn(ref y, "Lower Wing (basement + chase)"))
        {
            HauntedWing.StartTest();
            open = false;
        }

        if (Btn(ref y, "Go to Maze stage with 4 presents"))
        {
            gm.presentsCollected = 4;
            gm.ChangeStage(GameManager.GameStage.Maze);
            Say("Maze stage. The Lower Wing starts by itself at 4 presents.");
            open = false;
        }

        if (Btn(ref y, "Burn Whoville (maze path)"))
        {
            gm.mazeCompleted = true;
            gm.presentsCollected = gm.totalPresents;
            gm.presentsDelivered = 0;
            gm.ChangeStage(GameManager.GameStage.DeliveringPresents);
            Say("Whoville is burning.");
            open = false;
        }

        if (Btn(ref y, "Deliver all presents (start boss)"))
        {
            gm.presentsDelivered = gm.totalPresents;
            Say("All presents delivered.");
            open = false;
        }

        if (Btn(ref y, "Start the bow boss fight"))
        {
            BowBossFight.Begin();
            open = false;
        }

        if (Btn(ref y, "Full hearts"))
        {
            gm.hearts = gm.maxHearts;
            gm.gameOver = false;
            Say("Hearts refilled.");
        }

        if (Btn(ref y, "Stage: Delivering presents"))
        {
            gm.ChangeStage(GameManager.GameStage.DeliveringPresents);
            open = false;
        }

        if (Btn(ref y, "Stage: Completed (credits)"))
        {
            gm.ChangeStage(GameManager.GameStage.Completed);
            open = false;
        }
    }
}