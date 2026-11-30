using UnityEngine;

// Saved player settings (they are remembered between plays).
// Change them from the pause menu (press Esc).
public static class GameSettings
{
    private static bool loaded;
    private static float vol = 1f;
    private static float mouse = 1f;
    private static float shake = 1f;
    private static bool reduce;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        Load();
        AudioListener.volume = vol;
    }

    private static void Load()
    {
        if (loaded)
        {
            return;
        }

        loaded = true;
        vol = PlayerPrefs.GetFloat("set_volume", 1f);
        mouse = PlayerPrefs.GetFloat("set_mouse", 1f);
        shake = PlayerPrefs.GetFloat("set_shake", 1f);
        reduce = PlayerPrefs.GetInt("set_reduce", 0) == 1;
    }

    public static void Save()
    {
        PlayerPrefs.SetFloat("set_volume", vol);
        PlayerPrefs.SetFloat("set_mouse", mouse);
        PlayerPrefs.SetFloat("set_shake", shake);
        PlayerPrefs.SetInt("set_reduce", reduce ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static float MasterVolume
    {
        get { Load(); return vol; }
        set { Load(); vol = Mathf.Clamp01(value); AudioListener.volume = vol; }
    }

    // 0.3 = slow, 1 = normal, 2.5 = fast
    public static float MouseMult
    {
        get { Load(); return mouse; }
        set { Load(); mouse = Mathf.Clamp(value, 0.3f, 2.5f); }
    }

    // 0 = no screen shake, 1 = full shake
    public static float ShakeMult
    {
        get { Load(); return shake; }
        set { Load(); shake = Mathf.Clamp01(value); }
    }

    // Makes the lights-out strobing and white flashes much gentler
    public static bool ReduceFlashing
    {
        get { Load(); return reduce; }
        set { Load(); reduce = value; }
    }
}