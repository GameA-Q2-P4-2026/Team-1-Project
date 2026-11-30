using UnityEngine;

public static class MusicSynth
{
    public const int SampleRate = 22050;
    private const double TwoPi = 6.283185307179586;

    public enum Wave { Sine, Square, Saw, Bell, Pluck }

    private static readonly System.Random rng = new System.Random(2024);

    // ---------- Basic tools ----------

    public static float[] NewBuffer(float seconds)
    {
        return new float[Mathf.CeilToInt(seconds * SampleRate)];
    }

    public static float Freq(int midi)
    {
        return 440f * Mathf.Pow(2f, (midi - 69) / 12f);
    }

    private static float Osc(Wave wave, double phase)
    {
        double p = phase - System.Math.Floor(phase);

        switch (wave)
        {
            case Wave.Square:
                return p < 0.5 ? 0.5f : -0.5f;
            case Wave.Saw:
                return (float)(2.0 * p - 1.0) * 0.6f;
            case Wave.Bell:
                return (float)(System.Math.Sin(phase * TwoPi) * 0.6
                             + System.Math.Sin(phase * 2.0 * TwoPi) * 0.25
                             + System.Math.Sin(phase * 4.2 * TwoPi) * 0.15);
            case Wave.Pluck:
                return (float)(System.Math.Sin(phase * TwoPi) * 0.55
                             + System.Math.Sin(phase * 2.0 * TwoPi) * 0.3
                             + System.Math.Sin(phase * 3.0 * TwoPi) * 0.15);
            default:
                return (float)System.Math.Sin(phase * TwoPi);
        }
    }

    public static void Tone(float[] buf, float start, float dur, int midi, Wave wave,
                            float vol, float attack, float decay, float release)
    {
        if (midi <= 0)
        {
            return;
        }

        double inc = Freq(midi) / (double)SampleRate;
        int s0 = Mathf.RoundToInt(start * SampleRate);
        int n = Mathf.CeilToInt((dur + release) * SampleRate);
        int len = buf.Length;
        double phase = 0.0;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;

            float env = attack > 0f ? Mathf.Min(1f, t / attack) : 1f;

            if (decay > 0f)
            {
                env *= Mathf.Exp(-decay * t);
            }

            if (t > dur)
            {
                env *= Mathf.Max(0f, 1f - (t - dur) / release);

                if (env < 0.0005f)
                {
                    break;
                }
            }

            phase += inc;
            buf[(s0 + i) % len] += Osc(wave, phase) * env * vol;
        }
    }

    public static void Kick(float[] buf, float start, float vol)
    {
        int s0 = Mathf.RoundToInt(start * SampleRate);
        int n = (int)(0.28f * SampleRate);
        double phase = 0.0;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            double f = 45.0 + 120.0 * System.Math.Exp(-t * 28.0);
            phase += f / SampleRate;

            float s = (float)System.Math.Sin(phase * TwoPi) * Mathf.Exp(-t * 11f) * vol;
            buf[(s0 + i) % buf.Length] += s;
        }
    }

    public static void Snare(float[] buf, float start, float vol)
    {
        int s0 = Mathf.RoundToInt(start * SampleRate);
        int n = (int)(0.2f * SampleRate);

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            float tone = Mathf.Sin(6.2832f * 190f * t) * 0.35f;

            float s = (noise * 0.7f + tone) * Mathf.Exp(-t * 20f) * vol;
            buf[(s0 + i) % buf.Length] += s;
        }
    }

    public static void Hat(float[] buf, float start, float vol)
    {
        int s0 = Mathf.RoundToInt(start * SampleRate);
        int n = (int)(0.06f * SampleRate);
        float prev = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            float hp = noise - prev;
            prev = noise;

            buf[(s0 + i) % buf.Length] += hp * 0.5f * Mathf.Exp(-t * 70f) * vol;
        }
    }

    public static void Echo(float[] buf, float delaySeconds, float feedback)
    {
        int d = Mathf.RoundToInt(delaySeconds * SampleRate);

        for (int i = d; i < buf.Length; i++)
        {
            buf[i] += buf[i - d] * feedback;
        }
    }

    public static AudioClip MakeClip(string name, float[] buf, float peak)
    {
        float max = 0.0001f;

        for (int i = 0; i < buf.Length; i++)
        {
            float a = Mathf.Abs(buf[i]);
            if (a > max)
            {
                max = a;
            }
        }

        float gain = peak / max;

        for (int i = 0; i < buf.Length; i++)
        {
            buf[i] = Mathf.Clamp(buf[i] * gain, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(name, buf.Length, 1, SampleRate, false);
        clip.SetData(buf, 0);
        return clip;
    }

    // ---------- Helpers ----------

    private static void Melody(float[] buf, float startSec, float bpm, int[] midi, float[] beats,
                               Wave wave, float vol, int transpose, float decay)
    {
        float beat = 60f / bpm;
        float t = startSec;

        for (int i = 0; i < midi.Length; i++)
        {
            float dur = beats[i] * beat;

            if (midi[i] > 0)
            {
                Tone(buf, t, dur * 0.9f, midi[i] + transpose, wave, vol, 0.005f, decay, 0.15f);
            }

            t += dur;
        }
    }

    // Bass on beats 1 and 3, a triad on beats 2 and 4
    private static void ChordBars(float[] buf, float startSec, float bpm, int[] roots, bool[] minor, float vol)
    {
        float beat = 60f / bpm;

        for (int b = 0; b < roots.Length; b++)
        {
            float t0 = startSec + b * 4f * beat;
            int r = roots[b];
            int third = minor[b] ? 3 : 4;

            Tone(buf, t0, beat * 1.8f, r, Wave.Pluck, vol * 1.2f, 0.005f, 2.5f, 0.1f);
            Tone(buf, t0 + 2f * beat, beat * 1.8f, r, Wave.Pluck, vol, 0.005f, 2.5f, 0.1f);

            for (int k = 1; k <= 3; k += 2)
            {
                float tk = t0 + k * beat;
                Tone(buf, tk, beat * 0.9f, r + 12, Wave.Pluck, vol * 0.5f, 0.005f, 3f, 0.08f);
                Tone(buf, tk, beat * 0.9f, r + 12 + third, Wave.Pluck, vol * 0.5f, 0.005f, 3f, 0.08f);
                Tone(buf, tk, beat * 0.9f, r + 19, Wave.Pluck, vol * 0.5f, 0.005f, 3f, 0.08f);
            }
        }
    }

    // ---------- Tracks ----------

    // Jingle Bells and Deck the Halls (both public domain)
    public static AudioClip Christmas()
    {
        const float bpm = 132f;
        float beat = 60f / bpm;
        float[] buf = NewBuffer(beat * 64f);

        int[] jb =
        {
            64, 64, 64,   64, 64, 64,   64, 67, 60, 62,   64,
            65, 65, 65, 65,   65, 64, 64, 64, 64,   64, 62, 62, 64,   62, 67
        };
        float[] jbLen =
        {
            1, 1, 2,   1, 1, 2,   1, 1, 1.5f, 0.5f,   4,
            1, 1, 1.5f, 0.5f,   1, 1, 1, 0.5f, 0.5f,   1, 1, 1, 1,   2, 2
        };

        Melody(buf, 0f, bpm, jb, jbLen, Wave.Bell, 0.34f, 0, 2.2f);
        ChordBars(buf, 0f, bpm, new[] { 48, 48, 48, 48, 53, 48, 55, 55 }, new bool[8], 0.16f);

        // Sleigh-bell sparkle
        for (int i = 0; i < 32; i++)
        {
            Tone(buf, i * beat, 0.2f, 100, Wave.Bell, 0.035f, 0.002f, 14f, 0.05f);
        }

        int[] dh = { 67, 65, 64, 62, 60, 62, 64, 60, 62, 64, 65, 62, 64, 62, 60, 59, 60 };
        float[] dhLen = { 1.5f, 0.5f, 1, 1, 1, 1, 1, 1, 0.5f, 0.5f, 0.5f, 0.5f, 1.5f, 0.5f, 1, 1, 2 };

        float t1 = 32f * beat;
        Melody(buf, t1, bpm, dh, dhLen, Wave.Bell, 0.34f, 0, 2.2f);
        ChordBars(buf, t1, bpm, new[] { 48, 48, 55, 48 }, new bool[4], 0.16f);

        float t2 = 48f * beat;
        Melody(buf, t2, bpm, dh, dhLen, Wave.Bell, 0.26f, 12, 2.2f);
        ChordBars(buf, t2, bpm, new[] { 48, 48, 55, 48 }, new bool[4], 0.16f);

        return MakeClip("ChristmasMusic", buf, 0.8f);
    }

    public static AudioClip Fight()
    {
        const float bpm = 150f;
        float beat = 60f / bpm;
        const int bars = 16;
        float[] buf = NewBuffer(bars * 4f * beat);

        int[] roots = { 45, 45, 41, 43 };
        int[][] arps =
        {
            new[] { 69, 72, 76, 72, 69, 72, 76, 81 },
            new[] { 69, 72, 76, 72, 69, 72, 76, 81 },
            new[] { 65, 69, 72, 69, 65, 69, 72, 77 },
            new[] { 67, 71, 74, 71, 67, 71, 74, 79 }
        };

        for (int b = 0; b < bars; b++)
        {
            float t0 = b * 4f * beat;
            int p = b % 4;

            for (int k = 0; k < 4; k++)
            {
                Kick(buf, t0 + k * beat, 0.8f);
            }

            Snare(buf, t0 + beat, 0.45f);
            Snare(buf, t0 + 3f * beat, 0.45f);

            for (int e = 0; e < 8; e++)
            {
                float te = t0 + e * beat * 0.5f;

                Hat(buf, te, e % 2 == 0 ? 0.16f : 0.26f);

                int bass = roots[p] + (e % 4 == 3 ? 12 : 0);
                Tone(buf, te, beat * 0.4f, bass, Wave.Saw, 0.22f, 0.005f, 5f, 0.05f);
                Tone(buf, te, beat * 0.4f, arps[p][e], Wave.Square, 0.09f, 0.004f, 6f, 0.04f);
            }

            if (b >= 8)
            {
                Tone(buf, t0, 4f * beat, roots[p] + 24, Wave.Saw, 0.07f, 0.05f, 0f, 0.2f);
            }
        }

        return MakeClip("FightMusic", buf, 0.85f);
    }

    public static AudioClip Maze()
    {
        const float length = 32f;
        float[] buf = NewBuffer(length);

        // Slow drone pads
        Tone(buf, 0f, 28f, 45, Wave.Sine, 0.30f, 4f, 0f, 4f);
        Tone(buf, 0f, 28f, 52, Wave.Sine, 0.16f, 5f, 0f, 4f);
        Tone(buf, 0f, 27f, 60, Wave.Sine, 0.08f, 6f, 0f, 5f);

        // Quiet heartbeat
        for (float t = 0f; t < length; t += 2f)
        {
            Kick(buf, t, 0.22f);
            Kick(buf, t + 0.3f, 0.12f);
        }

        // Sparse, uneasy bells
        float[] times = { 1.5f, 4f, 6.5f, 9f, 12.5f, 15f, 17.5f, 20f, 22.5f, 25f, 28f, 30f };
        int[] notes = { 76, 81, 82, 79, 76, 74, 81, 82, 72, 76, 79, 82 };

        for (int i = 0; i < times.Length; i++)
        {
            Tone(buf, times[i], 1.4f, notes[i], Wave.Bell, 0.28f, 0.005f, 1.8f, 0.4f);
        }

        Echo(buf, 0.5f, 0.45f);

        return MakeClip("MazeMusic", buf, 0.8f);
    }

    // Original gentle tune, used until you add your own credits music
    public static AudioClip CreditsFallback()
    {
        const float bpm = 96f;
        float beat = 60f / bpm;
        const int bars = 16;
        float[] buf = NewBuffer(bars * 4f * beat);

        int[] roots = { 48, 43, 45, 41 };
        int[][] arps =
        {
            new[] { 64, 67, 72, 76, 72, 67, 64, 67 },
            new[] { 62, 67, 71, 74, 71, 67, 62, 67 },
            new[] { 64, 69, 72, 76, 72, 69, 64, 69 },
            new[] { 65, 69, 72, 77, 72, 69, 65, 69 }
        };
        int[][] tops =
        {
            new[] { 79, 76 },
            new[] { 74, 79 },
            new[] { 76, 72 },
            new[] { 77, 72 }
        };

        for (int b = 0; b < bars; b++)
        {
            float t0 = b * 4f * beat;
            int p = b % 4;

            Tone(buf, t0, 4f * beat, roots[p] + 12, Wave.Sine, 0.14f, 0.4f, 0f, 0.6f);

            for (int e = 0; e < 8; e++)
            {
                Tone(buf, t0 + e * beat * 0.5f, beat, arps[p][e], Wave.Bell, 0.2f, 0.005f, 3f, 0.1f);
            }

            Tone(buf, t0, 2f * beat, tops[p][0], Wave.Bell, 0.2f, 0.01f, 1.2f, 0.3f);
            Tone(buf, t0 + 2f * beat, 2f * beat, tops[p][1], Wave.Bell, 0.2f, 0.01f, 1.2f, 0.3f);
        }

        Echo(buf, 0.6f, 0.35f);

        return MakeClip("CreditsMusic", buf, 0.8f);
    }
}