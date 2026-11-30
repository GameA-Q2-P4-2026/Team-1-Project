using UnityEngine;

public static class GameCursor
{
    public static bool UIOpen { get; private set; }
    public static int LastClosedFrame { get; private set; } = -1;

    public static void SetUI(bool open)
    {
        if (UIOpen && !open)
            LastClosedFrame = Time.frameCount;

        UIOpen = open;
        Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = open;
    }
}