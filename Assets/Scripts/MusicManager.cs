using System.Collections;
using UnityEngine;

public class MusicManager : MonoBehaviour
{
    [Header("Optional: drag your own audio files here (they replace the built-in music)")]
    public AudioClip christmasMusic;
    public AudioClip fightMusic;
    public AudioClip mazeMusic;
    public AudioClip creditsMusic;     // put the Such Great Heights instrumental here

    [Header("Volume")]
    [Range(0f, 1f)] public float volume = 0.6f;
    public float fadeSeconds = 1.5f;
    public KeyCode muteKey = KeyCode.M;

    private enum Track { Christmas = 0, Fight = 1, Maze = 2, Credits = 3 }

    private readonly AudioSource[] sources = new AudioSource[4];
    private Track current = Track.Christmas;
    private bool ready;
    private bool muted;

    private IEnumerator Start()
    {
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = true;
            s.spatialBlend = 0f;
            s.volume = 0f;
            sources[i] = s;
        }

        // Build the music one piece per frame so the game doesn't freeze
        yield return null;
        sources[0].clip = christmasMusic != null ? christmasMusic : MusicSynth.Christmas();

        yield return null;
        sources[1].clip = fightMusic != null ? fightMusic : MusicSynth.Fight();

        yield return null;
        sources[2].clip = mazeMusic != null ? mazeMusic : MusicSynth.Maze();

        yield return null;
        sources[3].clip = creditsMusic != null ? creditsMusic : MusicSynth.CreditsFallback();

        foreach (AudioSource s in sources)
        {
            s.Play();
        }

        ready = true;
    }

    private void Update()
    {
        if (!ready || sources[0] == null)
        {
            return;
        }

        if (Input.GetKeyDown(muteKey))
        {
            muted = !muted;
        }

        Track want = Wanted();

        if (want != current)
        {
            // Fight, maze and credits music start from the beginning
            if (want != Track.Christmas && sources[(int)want] != null)
            {
                sources[(int)want].time = 0f;
            }

            current = want;
        }

        float step = volume * Time.unscaledDeltaTime / Mathf.Max(0.05f, fadeSeconds);

        for (int i = 0; i < sources.Length; i++)
        {
            if (sources[i] == null)
            {
                continue;
            }

            float target = (!muted && i == (int)current) ? volume : 0f;
            sources[i].volume = Mathf.MoveTowards(sources[i].volume, target, step);
        }
    }

    private Track Wanted()
    {
        GameManager gm = GameManager.Instance;

        if (gm == null)
        {
            return Track.Christmas;
        }

        switch (gm.currentStage)
        {
            case GameManager.GameStage.FightingGrinch:
                return Track.Fight;
            case GameManager.GameStage.Maze:
                return Track.Maze;
            case GameManager.GameStage.Completed:
                return EndScreens.CreditsPlaying ? Track.Credits : Track.Christmas;
            default:
                return Track.Christmas;
        }
    }
}