using System;
using UnityEngine;

/// <summary>
/// Persistent settings for Zaphire First Surge pause Options (Pause A style audio/display).
/// No SoundManager buses yet — Music/SFX volumes combine into AudioListener.volume.
/// </summary>
public static class GameSettings
{
    const string PrefPrefix = "ZaphireFS_Settings_";
    const string PrefMaster = PrefPrefix + "MasterVolume"; // legacy
    const string PrefMusic = PrefPrefix + "MusicVolume";
    const string PrefSfx = PrefPrefix + "SfxVolume";
    const string PrefMute = PrefPrefix + "Muted"; // legacy combined mute
    const string PrefMusicMute = PrefPrefix + "MusicMute";
    const string PrefSfxMute = PrefPrefix + "SfxMute";
    const string PrefFullscreen = PrefPrefix + "Fullscreen";
    const string PrefResWidth = PrefPrefix + "ResWidth";
    const string PrefResHeight = PrefPrefix + "ResHeight";
    const string PrefResRefresh = PrefPrefix + "ResRefresh";

    public static float MasterVolume => EffectiveListenerVolume();
    public static float MusicVolume { get; private set; } = 1f;
    public static float SfxVolume { get; private set; } = 1f;
    public static bool Muted => MusicMuted && SfxMuted;
    public static bool MusicMuted { get; private set; }
    public static bool SfxMuted { get; private set; }
    public static bool Fullscreen { get; private set; } = true;
    public static int ResolutionWidth { get; private set; }
    public static int ResolutionHeight { get; private set; }
    public static int ResolutionRefreshRate { get; private set; }

    public static bool SupportsResolutionList
    {
        get
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return false;
#else
            return true;
#endif
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void BootLoad()
    {
        Load();
        ApplyAudio();
        ApplyDisplay();
    }

    public static void Load()
    {
        float legacyMaster = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMaster, 1f));
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMusic, legacyMaster));
        SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfx, legacyMaster));

        bool legacyMute = PlayerPrefs.GetInt(PrefMute, 0) != 0;
        MusicMuted = PlayerPrefs.GetInt(PrefMusicMute, legacyMute ? 1 : 0) != 0;
        SfxMuted = PlayerPrefs.GetInt(PrefSfxMute, legacyMute ? 1 : 0) != 0;

        Fullscreen = PlayerPrefs.GetInt(PrefFullscreen, Screen.fullScreen ? 1 : 0) != 0;
        ResolutionWidth = PlayerPrefs.GetInt(PrefResWidth, Screen.width);
        ResolutionHeight = PlayerPrefs.GetInt(PrefResHeight, Screen.height);
        ResolutionRefreshRate = PlayerPrefs.GetInt(PrefResRefresh, 0);
    }

    public static void Save()
    {
        PlayerPrefs.SetFloat(PrefMusic, MusicVolume);
        PlayerPrefs.SetFloat(PrefSfx, SfxVolume);
        PlayerPrefs.SetFloat(PrefMaster, EffectiveListenerVolume());
        PlayerPrefs.SetInt(PrefMusicMute, MusicMuted ? 1 : 0);
        PlayerPrefs.SetInt(PrefSfxMute, SfxMuted ? 1 : 0);
        PlayerPrefs.SetInt(PrefMute, Muted ? 1 : 0);
        PlayerPrefs.SetInt(PrefFullscreen, Fullscreen ? 1 : 0);
        PlayerPrefs.SetInt(PrefResWidth, ResolutionWidth);
        PlayerPrefs.SetInt(PrefResHeight, ResolutionHeight);
        PlayerPrefs.SetInt(PrefResRefresh, ResolutionRefreshRate);
        PlayerPrefs.Save();
    }

    public static void SetMasterVolume(float value)
    {
        // Legacy single slider: keep Music/SFX in sync.
        float v = Mathf.Clamp01(value);
        MusicVolume = v;
        SfxVolume = v;
        Save();
        ApplyAudio();
    }

    public static void SetMusicVolume(float value)
    {
        MusicVolume = Mathf.Clamp01(value);
        Save();
        ApplyAudio();
    }

    public static void SetSfxVolume(float value)
    {
        SfxVolume = Mathf.Clamp01(value);
        Save();
        ApplyAudio();
    }

    public static void SetMuted(bool muted)
    {
        MusicMuted = muted;
        SfxMuted = muted;
        Save();
        ApplyAudio();
    }

    public static void ToggleMuted() => SetMuted(!Muted);

    public static void SetMusicMuted(bool muted)
    {
        MusicMuted = muted;
        Save();
        ApplyAudio();
    }

    public static void ToggleMusicMuted() => SetMusicMuted(!MusicMuted);

    public static void SetSfxMuted(bool muted)
    {
        SfxMuted = muted;
        Save();
        ApplyAudio();
    }

    public static void ToggleSfxMuted() => SetSfxMuted(!SfxMuted);

    public static void SetFullscreen(bool fullscreen)
    {
        Fullscreen = fullscreen;
        Save();
        ApplyDisplay();
    }

    public static void ToggleFullscreen() => SetFullscreen(!Fullscreen);

    public static void SetResolution(int width, int height, int refreshRate = 0)
    {
        if (!SupportsResolutionList) return;
        ResolutionWidth = Mathf.Max(1, width);
        ResolutionHeight = Mathf.Max(1, height);
        ResolutionRefreshRate = Mathf.Max(0, refreshRate);
        Save();
        ApplyDisplay();
    }

    static float EffectiveListenerVolume()
    {
        float music = MusicMuted ? 0f : MusicVolume;
        float sfx = SfxMuted ? 0f : SfxVolume;
        return Mathf.Clamp01((music + sfx) * 0.5f);
    }

    public static void ApplyAudio()
    {
        AudioListener.volume = EffectiveListenerVolume();
    }

    public static void ApplyDisplay()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        Screen.fullScreen = Fullscreen;
#else
        if (SupportsResolutionList && ResolutionWidth > 0 && ResolutionHeight > 0)
        {
            FullScreenMode mode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (ResolutionRefreshRate > 0)
            {
                var rate = new RefreshRate { numerator = (uint)ResolutionRefreshRate, denominator = 1u };
                Screen.SetResolution(ResolutionWidth, ResolutionHeight, mode, rate);
            }
            else
            {
                Screen.SetResolution(ResolutionWidth, ResolutionHeight, mode);
            }
        }
        else
        {
            Screen.fullScreen = Fullscreen;
        }
#endif
    }

    public static Resolution[] GetSortedResolutions()
    {
        Resolution[] raw = Screen.resolutions;
        if (raw == null || raw.Length == 0)
            return Array.Empty<Resolution>();

        Resolution[] copy = (Resolution[])raw.Clone();
        Array.Sort(copy, (a, b) =>
        {
            int w = a.width.CompareTo(b.width);
            if (w != 0) return w;
            int h = a.height.CompareTo(b.height);
            if (h != 0) return h;
            return a.refreshRateRatio.value.CompareTo(b.refreshRateRatio.value);
        });
        return copy;
    }

    public static int FindClosestResolutionIndex(Resolution[] list)
    {
        if (list == null || list.Length == 0) return 0;
        int best = 0;
        long bestScore = long.MaxValue;
        for (int i = 0; i < list.Length; i++)
        {
            Resolution r = list[i];
            long dw = r.width - ResolutionWidth;
            long dh = r.height - ResolutionHeight;
            long score = dw * dw + dh * dh;
            if (score < bestScore)
            {
                bestScore = score;
                best = i;
            }
        }
        return best;
    }
}
